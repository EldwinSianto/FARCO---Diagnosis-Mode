using System.Linq;
using FarcoDiagnosis.Data;
using FarcoDiagnosis.DiagnosisMode;
using FarcoDiagnosis.ML;
using FarcoDiagnosis.UI;
using UnityEngine;

namespace FarcoDiagnosis.DiagnosisMode
{
    /// <summary>
    /// Harness untuk menguji mekanik ekstraksi SEBELUM layout UI fase-dua dibuat.
    ///
    /// Yang dilakukan:
    /// - menyalakan klik frasa di narasi
    /// - memakai tombol "Lanjut" yang sudah ada sebagai "Konfirmasi Ekstraksi"
    /// - menjalankan inference atas vektor PEMAIN, bukan gejala sebenarnya
    /// - mencetak ModelReading + skor F1 ke Console
    ///
    /// PASANG DI: GameObject DiagnosisController, di samping DiagnosisUIController.
    /// Field narrativeSelector di-assign dari komponen di GameObject teks narasi.
    ///
    /// Ini SENGAJA belum menyembunyikan 4 kandidat di fase ekstraksi. Menyembunyikannya
    /// wajib untuk versi yang dimainkan pemain (kalau kandidat terlihat duluan, pemain
    /// menebak dulu lalu mengklik gejala yang mendukung tebakannya — yang terukur jadi
    /// confirmation bias, bukan kualitas anamnesis), tapi itu butuh perubahan layout
    /// yang lebih besar. Harness ini fokus membuktikan pipeline-nya jalan.
    /// </summary>
    public class ExtractionTestHarness : MonoBehaviour
    {
        [SerializeField] NarrativeExtractionSelector narrativeSelector;
        [SerializeField] FarcoDiagnosis.UI.DiagnosisUIView view;
        [SerializeField] Unity.InferenceEngine.ModelAsset modelAsset;

        SentisDiagnosisInferenceService _inference;
        DiagnosisController _controller;
        PatientData _current;

        void Start()
        {
            _controller = GetComponent<DiagnosisController>();

            var meta = ModelMetadata.Load();
            _inference = new SentisDiagnosisInferenceService(modelAsset, meta);

            _controller.OnNewCaseReady += HandleNewCase;

            narrativeSelector.OnSelectionChanged += n =>
                Debug.Log($"[Ekstraksi] {n} frasa dipilih");

            // Tombol "Lanjut" dipakai ulang sebagai konfirmasi ekstraksi.
            view.btnLanjut.onClick.AddListener(ConfirmExtraction);
        }

        void HandleNewCase(PatientData patient)
        {
            _current = patient;

            // SetNarrative dipanggil DiagnosisUIView.ShowPatient, bukan di sini —
            // supaya tidak ada dua penulis untuk teks yang sama.
            Debug.Log($"[Kasus] jawaban={patient.correctAnswer} | " +
                      $"gejala sebenarnya: {string.Join(", ", patient.narrativeData.TrueSymptoms)}");
        }

        void ConfirmExtraction()
        {
            if (narrativeSelector.IsLocked) return;
            narrativeSelector.Lock();

            var selected = narrativeSelector.SelectedIds;
            var score = ExtractionScore.Compute(selected, _current.narrativeData.TrueSymptoms);

            if (narrativeSelector.SelectedCount == 0)
            {
                // Vektor kosong selalu memetakan ke satu kelas yang sama, apapun
                // pasiennya. Menjalankan inference di sini akan memberi pemain
                // jawaban gratis yang kebetulan sering benar.
                Debug.LogWarning("[ModelReading] Data tidak cukup untuk dianalisis. " +
                                 $"{score}");
                return;
            }

            var vector = narrativeSelector.BuildSymptomVector();
            var result = _inference.Predict(vector);

            if (result.SortedByConfidenceDesc == null) return;

            var top1 = result.SortedByConfidenceDesc[0];
            bool passesGate = top1.Probability >= 0.70f && result.Top1Margin >= 0.20f;

            Debug.Log(
                $"[ModelReading] {top1.ConditionName} ({top1.Probability:F3}), " +
                $"margin {result.Top1Margin:F3} — {(passesGate ? "yakin" : "RAGU, tawarkan Periksa Ulang")}\n" +
                $"[Skor Ekstraksi] {score}\n" +
                $"  terlewat : {(score.MissedSymptoms.Any() ? string.Join(", ", score.MissedSymptoms) : "-")}\n" +
                $"  salah    : {(score.WronglySelected.Any() ? string.Join(", ", score.WronglySelected) : "-")}\n" +
                $"[Pembanding] jawaban sebenarnya = {_current.correctAnswer}");
        }

        void OnDestroy() => _inference?.Dispose();
    }
}

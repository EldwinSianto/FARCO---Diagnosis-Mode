using FarcoDiagnosis.Data;
using FarcoDiagnosis.DiagnosisMode;
using FarcoDiagnosis.ML;
using Unity.InferenceEngine;   // package com.unity.ai.inference 2.2+. Versi 2.1 ke bawah: using Unity.Sentis;
using UnityEngine;

namespace FarcoDiagnosis.Bootstrap
{
    /// <summary>
    /// Script SEMENTARA untuk testing loop Diagnosis Mode tanpa UI.
    ///
    /// PERUBAHAN: seed dataset & fallback cases dihapus - kasus diambil dari
    /// case_pool.json. Ditambah probe verifikasi model ONNX di Start().
    ///
    /// Cara pakai: taruh script ini di GameObject yang SAMA dengan
    /// DiagnosisController (dan JANGAN barengan dengan DiagnosisUIController),
    /// lalu Play. Hasil tiap case muncul di Console.
    /// </summary>
    [RequireComponent(typeof(DiagnosisController))]
    public class DiagnosisModeTestBootstrap : MonoBehaviour
    {
        [SerializeField] ModelAsset modelAsset;   // drag farco_symptom_mlp.onnx ke sini

        DiagnosisController _controller;
        SentisDiagnosisInferenceService _inference;

        readonly System.Random _simRng = new System.Random();
        PatientData _pendingPatientForSim;

        void Start()
        {
            _controller = GetComponent<DiagnosisController>();

            var meta = ModelMetadata.Load();
            _inference = new SentisDiagnosisInferenceService(modelAsset, meta);

            RunModelProbe();

            var generator = new CasePoolPatientGenerator();

            _controller.Initialize(generator);
            _controller.OnNewCaseReady += HandleNewCase;
            _controller.OnCaseResolved += HandleCaseResolved;

            _controller.RequestNewCase();
        }

        /// <summary>
        /// VERIFIKASI SEMENTARA - hapus setelah UI ekstraksi gejala selesai.
        ///
        /// Sampai UI ekstraksi ada, model ONNX ter-load tapi tidak pernah dipanggil
        /// siapapun (jawaban datang dari case_pool.json). Jadi "game jalan normal"
        /// TIDAK membuktikan integrasi ONNX benar. Probe ini membuktikannya.
        ///
        /// Harapan: itching + rash saja -> "Alergi" dengan confidence ~1,000.
        /// Kalau keluar kelas lain, urutan fitur atau urutan kelas tertukar.
        /// </summary>
        void RunModelProbe()
        {
            var probe = new float[FeatureSchema.FeatureCount];
            probe[System.Array.IndexOf(FeatureSchema.SymptomOrder, "itching")] = 1f;
            probe[System.Array.IndexOf(FeatureSchema.SymptomOrder, "rash")]    = 1f;

            var r = _inference.Predict(probe);
            if (r.SortedByConfidenceDesc == null || r.SortedByConfidenceDesc.Length == 0)
            {
                Debug.LogError("[Probe] Inference gagal - cek modelAsset sudah di-assign di Inspector.");
                return;
            }

            var top1 = r.SortedByConfidenceDesc[0];
            Debug.Log($"[Probe] itching+rash -> {top1.ConditionName} ({top1.Probability:F3}), margin {r.Top1Margin:F3}");

            if (top1.ConditionName != "Alergi")
                Debug.LogError($"[Probe] GAGAL: harusnya 'Alergi', dapat '{top1.ConditionName}'. " +
                               "Cek feature_order / class_order di metadata.json.");
        }

        void HandleNewCase(PatientData patient)
        {
            Debug.Log(
                $"[Case Baru] {patient.patientName} (umur {patient.age})\n" +
                $"TTV: suhu={patient.temperatureC:F1}C, HR={patient.heartRateBpm:F0}bpm, " +
                $"SpO2={patient.spo2Percent:F0}%, RR={patient.respiratoryRate:F0}, " +
                $"TD={patient.systolicBp:F0}/{patient.diastolicBp:F0}\n" +
                $"Narasi: \"{patient.narrative}\"\n" +
                $"Kandidat: {string.Join(", ", patient.candidateConditions)}\n" +
                $"(Correct answer - jangan di-UI-kan, ini cuma buat debug: {patient.correctAnswer})"
            );

            // SIMULASI PEMAIN - menggantikan tombol UI yang belum ada.
            // ~60% "pemain" pilih jawaban benar, ~40% pilih salah satu kandidat
            // lain secara acak. Delay 1.5 detik, jauh lebih cepat dari timer kasus,
            // supaya path ini yang kejadian duluan, bukan TimedOut.
            _pendingPatientForSim = patient;
            Invoke(nameof(SimulatePlayerAnswer), 1.5f);
        }

        void SimulatePlayerAnswer()
        {
            var patient = _pendingPatientForSim;
            if (patient == null) return;

            string chosen;
            if (_simRng.NextDouble() < 0.6)
            {
                chosen = patient.correctAnswer;
            }
            else
            {
                var wrongOptions = patient.candidateConditions.FindAll(c => c != patient.correctAnswer);
                chosen = wrongOptions.Count > 0
                    ? wrongOptions[_simRng.Next(wrongOptions.Count)]
                    : patient.correctAnswer; // fallback kalau kandidat cuma 1
            }

            Debug.Log($"[Simulasi Pemain] Memilih: {chosen}");
            _controller.SubmitAnswer(chosen);
        }

        void HandleCaseResolved(CaseOutcome outcome, PatientData patient)
        {
            Debug.Log($"[Hasil] {outcome} untuk pasien {patient.patientName}. Jawaban benar: {patient.correctAnswer}");

            // Auto lanjut ke case berikutnya setelah 1 detik, biar kelihatan loop-nya jalan terus.
            Invoke(nameof(RequestNext), 1f);
        }

        void RequestNext() => _controller.RequestNewCase();

        void OnDestroy()
        {
            _inference?.Dispose();
        }
    }
}

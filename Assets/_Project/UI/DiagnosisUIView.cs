using System;
using System.Collections.Generic;
using FarcoDiagnosis.Data;
using FarcoDiagnosis.DiagnosisMode;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FarcoDiagnosis.UI
{
    /// <summary>
    /// Nyimpen semua referensi ke elemen UI Diagnosis Mode dan expose method
    /// untuk update tampilan + event untuk input pemain. Nggak ada logic game
    /// di sini sama sekali - itu tugas DiagnosisUIController.
    ///
    /// Field-field ini di-assign OTOMATIS oleh DiagnosisUIBuilder (Editor script),
    /// jangan di-drag manual di Inspector kecuali kamu tahu persis yang kamu lakukan.
    /// </summary>
    public class DiagnosisUIView : MonoBehaviour
    {
        [Header("Panel Tampilan Pasien")]
        public Image patientPortraitImage;

        [Header("Panel Data Pemeriksaan (TTV)")]
        public TMP_Text suhuValueText;
        public TMP_Text spo2ValueText;
        public TMP_Text heartRateValueText;
        public TMP_Text respirationValueText;
        public TMP_Text bloodPressureValueText;
        public Button btnPilihDiagnosis;

        [Header("Panel Pasien (Narasi)")]
        public TMP_Text narrativeText;
        public Button btnKembali;
        public Button btnLanjut;

        [Header("Guidebook")]
        public Button btnGuidebook;
        public GameObject guidebookOverlay;
        public Button btnCloseGuidebook;

        [Header("Candidate Selection Overlay")]
        public GameObject candidateOverlay;
        public Button[] candidateButtons;   // ukuran = CaseQualityGate.CandidateAnswerCount
        public TMP_Text[] candidateLabels;  // paralel dengan candidateButtons

        [Header("Feedback Overlay")]
        public GameObject feedbackOverlay;
        public TMP_Text feedbackText;
        public Button btnFeedbackContinue;

        public event Action<string> OnCandidateChosen;
        public event Action OnPilihDiagnosisClicked;
        public event Action OnGuidebookOpenClicked;
        public event Action OnGuidebookCloseClicked;
        public event Action OnFeedbackContinueClicked;

        void Awake()
        {
            btnPilihDiagnosis.onClick.AddListener(() => OnPilihDiagnosisClicked?.Invoke());
            btnGuidebook.onClick.AddListener(() => OnGuidebookOpenClicked?.Invoke());
            btnCloseGuidebook.onClick.AddListener(() => OnGuidebookCloseClicked?.Invoke());
            btnFeedbackContinue.onClick.AddListener(() => OnFeedbackContinueClicked?.Invoke());

            for (int i = 0; i < candidateButtons.Length; i++)
            {
                int capturedIndex = i; // penting: closure per-index, jangan pakai variabel loop langsung
                candidateButtons[i].onClick.AddListener(() =>
                    OnCandidateChosen?.Invoke(candidateLabels[capturedIndex].text));
            }

            SetGuidebookVisible(false);
            SetCandidateOverlayVisible(false);
            SetFeedbackVisible(false);
        }

        public void ShowPatient(PatientData patient)
        {
            suhuValueText.text = $"{patient.temperatureC:F1} °C";
            spo2ValueText.text = $"{patient.spo2Percent:F0}%";
            heartRateValueText.text = $"{patient.heartRateBpm:F0} BPM";
            respirationValueText.text = $"{patient.respiratoryRate:F0} kali/menit";
            bloodPressureValueText.text = $"{patient.systolicBp:F0}/{patient.diastolicBp:F0} mmHg";
            // PENTING: kalau ada NarrativeExtractionSelector di GameObject teks narasi,
            // DIA yang memegang teks — kita cuma menyerahkan datanya. Menulis
            // narrativeText.text langsung di sini akan MENGHAPUS tag <link> yang
            // dipasang selector, dan klik pemain jadi tidak terdeteksi sama sekali
            // tanpa error apa pun.
            var selector = narrativeText.GetComponent<NarrativeExtractionSelector>();
            if (selector != null && patient.narrativeData != null)
                selector.SetNarrative(patient.narrativeData);
            else
                narrativeText.text = patient.narrative;

            // TODO: patient.spriteId belum ada mapping ke Sprite asli - masih placeholder
            // kosong sampai ada asset portrait. Isi mapping-nya di sini nanti.
            patientPortraitImage.sprite = null;

            for (int i = 0; i < candidateButtons.Length; i++)
            {
                bool hasCandidate = i < patient.candidateConditions.Count;
                candidateButtons[i].gameObject.SetActive(hasCandidate);
                if (hasCandidate)
                    candidateLabels[i].text = patient.candidateConditions[i];
            }
        }

        public void ShowFeedback(CaseOutcome outcome, string correctAnswer)
        {
            feedbackText.text = outcome switch
            {
                CaseOutcome.Correct => "Benar! Penanganan tepat.",
                CaseOutcome.Incorrect => $"Kurang tepat. Jawaban yang benar: {correctAnswer}",
                CaseOutcome.TimedOut => "Waktu habis!",
                _ => ""
            };
            SetFeedbackVisible(true);
            SetCandidateOverlayVisible(false);
        }

        public void SetGuidebookVisible(bool visible) => guidebookOverlay.SetActive(visible);
        public void SetCandidateOverlayVisible(bool visible) => candidateOverlay.SetActive(visible);
        public void SetFeedbackVisible(bool visible) => feedbackOverlay.SetActive(visible);
    }
}

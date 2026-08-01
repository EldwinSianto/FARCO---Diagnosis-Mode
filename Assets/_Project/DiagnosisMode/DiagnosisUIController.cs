using FarcoDiagnosis.Data;
using FarcoDiagnosis.ML;
using Unity.InferenceEngine;   // package com.unity.ai.inference 2.2+. Versi 2.1 ke bawah: using Unity.Sentis;
using UnityEngine;

namespace FarcoDiagnosis.DiagnosisMode
{
    /// <summary>
    /// Penghubung antara logic (DiagnosisController) dan tampilan (DiagnosisUIView).
    ///
    /// PERUBAHAN:
    /// - Seed dataset & fallback cases dihapus. Kasus diambil dari case_pool.json
    ///   (StreamingAssets/FARCO/) yang sudah lolos confidence gate saat build time.
    /// - Inference service sekarang pakai model ONNX asli, dan menerima float[]
    ///   (vektor gejala) bukan PatientData.
    ///
    /// CATATAN: _inference belum dipanggil siapapun sampai UI ekstraksi gejala
    /// (TMP link clicking) selesai dibuat. Yang memanggil Predict() nanti adalah
    /// vektor hasil klik pemain, BUKAN gejala sebenarnya dari PatientData.
    ///
    /// JANGAN pasang script ini bersamaan dengan DiagnosisModeTestBootstrap di
    /// GameObject yang sama - keduanya memanggil Initialize() dan RequestNewCase().
    /// </summary>
    [RequireComponent(typeof(DiagnosisController))]
    public class DiagnosisUIController : MonoBehaviour
    {
        [SerializeField] FarcoDiagnosis.UI.DiagnosisUIView view;
        [SerializeField] ModelAsset modelAsset;   // drag farco_symptom_mlp.onnx ke sini

        DiagnosisController _controller;
        SentisDiagnosisInferenceService _inference;
        PatientData _currentPatient;

        void Start()
        {
            _controller = GetComponent<DiagnosisController>();

            var meta = ModelMetadata.Load();
            _inference = new SentisDiagnosisInferenceService(modelAsset, meta);

            var generator = new CasePoolPatientGenerator();

            _controller.Initialize(generator);
            _controller.OnNewCaseReady += HandleNewCase;
            _controller.OnCaseResolved += HandleCaseResolved;

            view.OnPilihDiagnosisClicked += () => view.SetCandidateOverlayVisible(true);
            view.OnCandidateChosen += HandleCandidateChosen;
            view.OnGuidebookOpenClicked += () => view.SetGuidebookVisible(true);
            view.OnGuidebookCloseClicked += () => view.SetGuidebookVisible(false);
            view.OnFeedbackContinueClicked += HandleFeedbackContinue;

            _controller.RequestNewCase();
        }

        void HandleNewCase(PatientData patient)
        {
            _currentPatient = patient;
            view.ShowPatient(patient);
        }

        void HandleCandidateChosen(string chosenCondition)
        {
            view.SetCandidateOverlayVisible(false);
            _controller.SubmitAnswer(chosenCondition);
        }

        void HandleCaseResolved(CaseOutcome outcome, PatientData patient)
        {
            view.ShowFeedback(outcome, patient.correctAnswer);
        }

        void HandleFeedbackContinue()
        {
            view.SetFeedbackVisible(false);
            _controller.RequestNewCase();
        }

        void OnDestroy()
        {
            _inference?.Dispose();
        }
    }
}

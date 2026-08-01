using System;
using FarcoDiagnosis.Core;
using FarcoDiagnosis.Data;
using UnityEngine;

namespace FarcoDiagnosis.DiagnosisMode
{
    public enum CaseOutcome { Correct, Incorrect, TimedOut }

    /// <summary>
    /// Orkestrasi Core Loop untuk Diagnosis Mode (lihat GDD > Concept > Core Loop
    /// dan > Diagnosis Mode > Interaksi pemain, langkah 1-5).
    ///
    /// UI belum di-wire di sini secara sengaja - controller ini exposes events,
    /// biar tim UI bisa subscribe tanpa controller perlu tahu detail UI Toolkit /
    /// uGUI yang dipakai.
    ///
    /// PERUBAHAN: generator sekarang CasePoolPatientGenerator, bukan PatientGenerator.
    /// Kasus tidak lagi di-generate lalu diuji confidence gate saat runtime - seluruh
    /// ruang input (2048 vektor) sudah divalidasi saat build time, hasilnya case_pool.json.
    /// </summary>
    public class DiagnosisController : MonoBehaviour
    {
        [SerializeField] GameTimer timer;
        [SerializeField] float caseDurationSeconds = 60f; // "misal 1 menit" - GDD

        CasePoolPatientGenerator _generator; // di-assign lewat Initialize()
        PatientData _currentPatient;

        public event Action<PatientData> OnNewCaseReady;
        public event Action<CaseOutcome, PatientData> OnCaseResolved;

        public void Initialize(CasePoolPatientGenerator generator)
        {
            _generator = generator;
            timer.OnTimeUp += HandleTimeUp;
        }

        public void RequestNewCase()
        {
            _currentPatient = _generator.GenerateCase();
            if (_currentPatient == null)
            {
                Debug.LogError("DiagnosisController: gagal ambil case dari pool (cek case_pool.json di StreamingAssets).");
                return;
            }

            OnNewCaseReady?.Invoke(_currentPatient);
            timer.StartTimer(caseDurationSeconds);
        }

        /// <summary>
        /// Dipanggil UI saat pemain menekan "confirm" setelah memilih satu
        /// kandidat kondisi. Menandai kandidat sebagai "eliminated" di UI
        /// TIDAK memanggil method ini dan TIDAK mengirim apapun ke model -
        /// sesuai GDD: "Tindakan ini membantu reasoning tetapi tidak
        /// mengubah input model."
        /// </summary>
        public void SubmitAnswer(string selectedCondition)
        {
            if (_currentPatient == null) return;

            timer.StopTimer();

            bool correct = string.Equals(
                selectedCondition,
                _currentPatient.correctAnswer,
                StringComparison.OrdinalIgnoreCase);

            OnCaseResolved?.Invoke(correct ? CaseOutcome.Correct : CaseOutcome.Incorrect, _currentPatient);
        }

        void HandleTimeUp()
        {
            if (_currentPatient == null) return;
            OnCaseResolved?.Invoke(CaseOutcome.TimedOut, _currentPatient);
        }

        void OnDestroy()
        {
            if (timer != null) timer.OnTimeUp -= HandleTimeUp;
        }
    }
}

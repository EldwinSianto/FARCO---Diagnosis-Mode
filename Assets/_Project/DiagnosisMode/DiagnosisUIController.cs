using System.Collections;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
using FarcoDiagnosis.Audio;
using FarcoDiagnosis.Data;
using FarcoDiagnosis.ML;
using Unity.InferenceEngine;   // package com.unity.ai.inference 2.2+. Versi 2.1 ke bawah: using Unity.Sentis;
using UnityEngine;

namespace FarcoDiagnosis.DiagnosisMode
{
    /// <summary>
    /// Penghubung antara logic (DiagnosisController) dan tampilan (DiagnosisUIView).
    ///
    /// PERUBAHAN LAYOUT BACKGROUND KLINIK:
    /// - Narasi jadi overlay, dibuka dari tombol di papan TTV.
    /// - Narasi + guidebook BOLEH terbuka bersamaan. Candidate & feedback tetap modal.
    ///
    /// PANEL TTV + ELIMINASI DIGABUNG:
    /// - Tidak ada lagi gerbang "_eliminationDone". Panel eliminasi permanen di
    ///   papan TTV, jadi tidak perlu dipaksa dibuka lebih dulu.
    /// - TELEPON yang jadi konfirmasi. Konsekuensinya coretan pemain tetap
    ///   terlihat sampai detik pengiriman, tidak seperti alur lama yang menutup
    ///   overlay eliminasi sebelum pemain menekan telepon.
    /// - Pengaman "semua kandidat dicoret" pindah ke view: telepon otomatis
    ///   non-interactable, jadi tidak perlu dicek lagi di sini.
    ///
    /// JANGAN pasang script ini bersamaan dengan DiagnosisModeTestBootstrap di
    /// GameObject yang sama - keduanya memanggil Initialize() dan RequestNewCase().
    /// </summary>
    [RequireComponent(typeof(DiagnosisController))]
    public class DiagnosisUIController : MonoBehaviour
    {
        [SerializeField] FarcoDiagnosis.UI.DiagnosisUIView view;
        [SerializeField] ModelAsset modelAsset;   // drag farco_symptom_mlp.onnx ke sini
        [SerializeField] float splashDuration = 3f;

        [Header("Sesi")]
        [Tooltip("Berapa kasus per pemain sebelum kembali ke home screen.\n\n" +
                 "Mulai dari 1 untuk throughput booth. Naikkan ke 2 kalau " +
                 "antreannya ternyata longgar - kasus pertama biasanya habis " +
                 "untuk memahami antarmuka, kasus kedua barulah pemain " +
                 "benar-benar bermain.")]
        [SerializeField] int casesPerSession = 1;

        [Header("Tombol darurat booth")]
        // Kombinasinya Ctrl + R, ditahan. Sengaja dipatok di kode, bukan field
        // KeyCode di Inspector: dua sistem input punya enum tombol yang
        // BERBEDA (KeyCode vs Key), jadi satu field tidak bisa melayani
        // keduanya tanpa tabel pemetaan yang cuma menambah titik gagal.
        //
        // Bukan satu tombol seperti Esc: pemain penasaran akan menekannya dan
        // mereset permainannya sendiri di tengah kasus.
        [Tooltip("Detik. Ctrl+R harus DITAHAN selama ini, bukan sekali tekan - " +
                 "pengaman terakhir supaya tidak tereset karena tidak sengaja.")]
        [SerializeField] float resetHoldSeconds = 1f;

        int _caseIndex;
        float _resetHeld;

        DiagnosisController _controller;
        FarcoDiagnosis.Core.GameTimer _timer;
        CasePoolPatientGenerator _generator;
        string _modelAnswer;
        SentisDiagnosisInferenceService _inference;
        PatientData _currentPatient;

        void Start()
        {
            _controller = GetComponent<DiagnosisController>();

            // GameTimer ada di GameObject yang sama (di-assign ke DiagnosisController
            // lewat Inspector). OnTick sebelumnya tidak ada yang mendengarkan, jadi
            // timernya berjalan tanpa pernah ditampilkan.
            _timer = GetComponent<FarcoDiagnosis.Core.GameTimer>();
            if (_timer != null) _timer.OnTick += view.SetTimer;
            else Debug.LogWarning("DiagnosisUIController: GameTimer tidak ditemukan " +
                                  "di GameObject ini. Plat timer akan diam di 00:00.");

            var meta = ModelMetadata.Load();
            _inference = new SentisDiagnosisInferenceService(modelAsset, meta);

            _generator = new CasePoolPatientGenerator();

            _controller.Initialize(_generator);
            _controller.OnNewCaseReady  += HandleNewCase;
            _controller.OnCaseResolved  += HandleCaseResolved;

            view.OnNarrativeOpenClicked  += () => view.SetNarrativeVisible(true);
            view.OnNarrativeCloseClicked += () => view.SetNarrativeVisible(false);

            // Guidebook sengaja TIDAK menutup narasi. Pemain harus bisa
            // membandingkan gejala di narasi dengan tabel di guidebook
            // sambil timer jalan.
            //
            // btnGuidebook (buku di meja) di-treat sebagai TOGGLE - klik pertama
            // buka, klik kedua tutup. Playtest menunjukkan pemain sering salah
            // klik mencari tombol tutup, jadi klik ulang ke buku juga harus
            // menutup. btnCloseGuidebook tetap ada sebagai jalur tutup cadangan.
            //
            // CATATAN: toggle ini hanya berfungsi kalau GuidebookPanel (parent
            // btnGuidebook) berada SETELAH GuidebookOverlay di Hierarchy -
            // kalau tidak, background overlay menutupi tombol buku dan klik
            // kedua tidak pernah sampai ke btnGuidebook.
            view.OnGuidebookOpenClicked  += () =>
            {
                bool akanTampil = !view.IsGuidebookVisible();
                view.SetGuidebookVisible(akanTampil);

                // Bunyi buka dan tutup dibedakan. Toggle tanpa pembeda audio
                // membuat pemain ragu apakah kliknya terdaftar - masalah yang
                // sama yang bikin mereka mencari-cari tombol tutup.
                if (SfxPlayer.Instance != null)
                {
                    if (akanTampil) SfxPlayer.Instance.PlayBookOpen();
                    else            SfxPlayer.Instance.PlayBookClose();
                }
            };
            view.OnGuidebookCloseClicked += () => view.SetGuidebookVisible(false);

            // Panel eliminasi permanen - OnEliminationOpenClicked dan
            // OnEliminationConfirmClicked sengaja TIDAK di-subscribe lagi.
            // Tombol BtnElim dan BtnKonfirmasi boleh dihapus dari scene.

            view.OnPilihDiagnosisClicked += HandlePilihDiagnosis;
            view.OnCandidateChosen       += HandleCandidateChosen;
            view.OnFeedbackContinueClicked += HandleFeedbackContinue;
            view.OnStartClicked            += HandleStart;

            ShowHome();
        }

        /// <summary>
        /// Sesi TIDAK mulai sendiri. Ini inti perbaikannya untuk booth: dulu
        /// Start() langsung memanggil SplashThenNewCase(), jadi timer sudah
        /// berjalan sebelum ada orang yang duduk.
        /// </summary>
        void ShowHome()
        {
            _caseIndex = 0;
            view.SetHomeVisible(true);
            view.SetSplashVisible(false);
            view.SetFeedbackVisible(false);
            view.SetHomeHint("Baca keluhan pasien, tandai gejalanya di narasi, " +
                             "lalu tentukan diagnosis lewat telepon.");
        }

        void HandleStart()
        {
            view.SetHomeVisible(false);
            StartCoroutine(SplashThenNewCase());
        }

        /// <summary>
        /// Splash HARUS selesai sebelum RequestNewCase().
        ///
        /// RequestNewCase() memanggil timer.StartTimer() langsung setelah
        /// OnNewCaseReady. Kalau splash ditampilkan sesudahnya, pemain kehilangan
        /// splashDuration detik dari waktu bermainnya tanpa bisa berbuat apa-apa.
        /// </summary>
        IEnumerator SplashThenNewCase()
        {
            view.SetSplashVisible(true);
            view.SetSplashProgress(0f);

            // Musik diredam, TIDAK dihentikan. Splash muncul sebelum setiap
            // pasien, jadi menghentikannya akan membuat musik putus-nyala tiap
            // ~60 detik. Peredaman menandai jeda antar kasus tanpa itu.
            if (BgmPlayer.Instance != null) BgmPlayer.Instance.DuckForSplash();

            float t = 0f;
            while (t < splashDuration)
            {
                t += Time.deltaTime;
                view.SetSplashProgress(t / splashDuration);
                yield return null;
            }

            view.SetSplashProgress(1f);
            view.SetSplashVisible(false);

            if (BgmPlayer.Instance != null) BgmPlayer.Instance.RestoreAfterSplash();

            _controller.RequestNewCase();
        }

        void Update()
        {
            // Jaring pengaman booth: kalau game tersangkut di state apa pun -
            // overlay yang tidak mau tutup, pemain kabur di tengah kasus,
            // timer jalan tanpa orang - penjaga bisa memulihkannya tanpa
            // menutup aplikasi dan menunggu Unity load ulang.
            bool ditahan = CtrlRDitahan();

            if (!ditahan) { _resetHeld = 0f; return; }

            _resetHeld += Time.unscaledDeltaTime;
            if (_resetHeld < resetHoldSeconds) return;

            _resetHeld = 0f;
            ForceReturnHome();
        }

        /// <summary>
        /// Dikompilasi sesuai sistem input yang aktif.
        ///
        /// Dengan Active Input Handling = "Both", KEDUA simbol terdefinisi dan
        /// cabang Input System yang dipakai. Dengan "Input System Package"
        /// saja, memanggil UnityEngine.Input melempar InvalidOperationException
        /// TIAP FRAME - Console penuh 999+ error dan jadi tidak terpakai.
        /// </summary>
        static bool CtrlRDitahan()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb == null) return false;
            return (kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed) && kb.rKey.isPressed;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl))
                   && Input.GetKey(KeyCode.R);
#else
            return false;
#endif
        }

        /// <summary>
        /// Pulihkan ke home screen dari state apa pun.
        ///
        /// Urutannya penting: timer dihentikan LEBIH DULU. Kalau tidak, dia
        /// terus berjalan di balik home screen dan OnTimeUp akan menyala saat
        /// pemain berikutnya baru membaca aturan.
        /// </summary>
        public void ForceReturnHome()
        {
            StopAllCoroutines();               // batalkan splash yang sedang jalan
            if (_timer != null) _timer.StopTimer();

            view.SetFeedbackVisible(false);
            view.SetGuidebookVisible(false);
            view.SetNarrativeVisible(false);
            view.SetCandidateOverlayVisible(false);
            view.UnlockExtraction();
            view.SetEliminationInteractable(true);

            if (BgmPlayer.Instance != null) BgmPlayer.Instance.RestoreAfterSplash();

            Debug.Log("[FARCO] Reset paksa ke home screen.");
            ShowHome();
        }

        void HandleNewCase(PatientData patient)
        {
            _caseIndex++;
            _currentPatient = patient;
            _modelAnswer = null;
            view.UnlockExtraction();
            view.ShowPatient(patient);
        }

        /// <summary>
        /// Telepon = konfirmasi. Tidak ada gerbang eliminasi lagi.
        ///
        /// Keputusan lama tetap berlaku: mencoret TIDAK pernah diwajibkan, karena
        /// pada sebagian kasus semua kandidat konsisten dengan TTV dan jawaban
        /// benarnya justru "tidak mencoret apa-apa".
        ///
        /// Kasus "semua kandidat dicoret" tidak diperiksa di sini - view sudah
        /// mematikan tombol telepon, jadi handler ini tidak akan terpanggil.
        /// </summary>
        void HandlePilihDiagnosis()
        {
            // Vektor kosong = model tidak punya apa-apa untuk disimpulkan.
            // Keluarannya akan jadi kelas mayoritas, dan itu bukan hasil
            // penalaran pemain. Kembalikan ke narasi, jangan kirim.
            if (view.SelectedSymptomCount == 0)
            {
                // Bunyi DITOLAK, bukan bunyi telepon diangkat. Dulu keduanya
                // sama, dan itu menyesatkan: pemain mendengar telepon berbunyi
                // lalu melihat narasi terbuka, dan mengira jawabannya sudah
                // terkirim padahal belum.
                if (SfxPlayer.Instance != null) SfxPlayer.Instance.PlayPhoneBlocked();

                view.SetNarrativeVisible(true);
                return;
            }

            if (SfxPlayer.Instance != null) SfxPlayer.Instance.PlayPhonePickup();

            view.SetNarrativeVisible(false);
            view.SetGuidebookVisible(false);
            view.LockExtraction();
            view.SetEliminationInteractable(false);

            _modelAnswer = RunInference();
            _controller.SubmitAnswer(_modelAnswer);
        }

        /// <summary>
        /// Model dijalankan atas vektor HASIL EKSTRAKSI PEMAIN, lalu keluarannya
        /// disaring: ambil probabilitas tertinggi di antara kandidat yang TIDAK
        /// dicoret pemain.
        ///
        /// Penyaringan itu yang memberi eliminasi konsekuensi nyata - mencoret
        /// jawaban yang benar akan memaksa hasil yang salah, walau ekstraksinya
        /// sempurna.
        /// </summary>
        string RunInference()
        {
            var patient = _currentPatient;
            if (patient == null) return null;

            var vector = view.BuildPlayerSymptomVector();
            if (vector == null) return patient.candidateConditions[0];

            var result = _inference.Predict(vector);
            if (result.SortedByConfidenceDesc == null || result.SortedByConfidenceDesc.Length == 0)
                return patient.candidateConditions[0];

            var dicoret = view.GetEliminated();

            foreach (var cp in result.SortedByConfidenceDesc)
            {
                if (!patient.candidateConditions.Contains(cp.ConditionName)) continue;
                if (dicoret.Contains(cp.ConditionName)) continue;
                return cp.ConditionName;
            }

            // Jalur ini sekarang praktis tidak terjangkau: view mematikan tombol
            // telepon kalau semua kandidat dicoret. Dipertahankan sebagai jaring
            // pengaman kalau nanti ada jalur submit lain.
            foreach (var cp in result.SortedByConfidenceDesc)
                if (patient.candidateConditions.Contains(cp.ConditionName))
                    return cp.ConditionName;

            return patient.candidateConditions[0];
        }

        void HandleCandidateChosen(string chosenCondition)
        {
            view.SetCandidateOverlayVisible(false);
            _controller.SubmitAnswer(chosenCondition);
        }

        void HandleCaseResolved(CaseOutcome outcome, PatientData patient)
        {
            LogEliminationAccuracy(patient);
            view.ShowFeedback(outcome, patient.correctAnswer, _modelAnswer,
                              SusunPenjelasan(patient));
        }

        /// <summary>
        /// Penjelasan singkat KENAPA hasilnya begitu.
        ///
        /// Dulu umpan balik detail ditunda sampai akhir permainan. Dengan satu
        /// kasus per sesi, akhir permainan JATUH DI SINI - jadi tidak ada lagi
        /// alasan menundanya, dan ini satu-satunya kesempatan pemain belajar
        /// sebelum meninggalkan booth.
        ///
        /// Dibatasi paling banyak tiga baris: pemain booth sedang berdiri,
        /// antrean menunggu, dan dinding teks tidak akan dibaca.
        /// </summary>
        string SusunPenjelasan(PatientData patient)
        {
            if (patient == null) return null;

            var baris = new System.Collections.Generic.List<string>();

            // 1. Kualitas anamnesis - dimensi terpisah dari benar/salah diagnosis.
            //    Ini yang membedakan "benar karena paham" dari "benar karena beruntung".
            var gejalaAsli = new System.Collections.Generic.HashSet<string>();
            foreach (var kv in patient.symptoms)
                if (kv.Value) gejalaAsli.Add(kv.Key);

            var skor = ExtractionScore.Compute(view.SelectedSymptomIds, gejalaAsli);

            // Kalimat sengaja dipendekkan. Versi panjang meluber keluar panel
            // dan menabrak papan TTV. Petunjuk soal negasi/masa lampau tetap
            // ada, tapi diringkas jadi contoh, bukan penjelasan.
            if (skor.FalsePositives > 0)
                baris.Add($"<b>{skor.FalsePositives}</b> tanda keliru - awas kata " +
                          "\"tidak\" dan \"kemarin\".");

            if (skor.FalseNegatives > 0)
                baris.Add($"<b>{skor.FalseNegatives}</b> gejala terlewat.");

            if (skor.FalsePositives == 0 && skor.FalseNegatives == 0 && skor.TruePositives > 0)
                baris.Add("Semua gejala tercatat tepat.");

            // 2. Eliminasi TTV.
            if (_generator != null)
            {
                var dicoret = view.GetEliminated();
                int keliru = 0, terlewat = 0;
                foreach (var cond in patient.candidateConditions)
                {
                    bool mustahil = !_generator.IsTtvConsistent(patient, cond);
                    if (dicoret.Contains(cond) && !mustahil) keliru++;
                    else if (!dicoret.Contains(cond) && mustahil) terlewat++;
                }

                if (keliru > 0)
                    baris.Add($"<b>{keliru}</b> coretan keliru - tanda vitalnya masih cocok.");
                else if (terlewat > 0)
                    baris.Add($"<b>{terlewat}</b> kondisi bisa dicoret dari tanda vital.");
            }

            if (baris.Count == 0) return null;
            if (baris.Count > 3) baris.RemoveRange(3, baris.Count - 3);
            return string.Join("\n", baris);
        }

        /// <summary>
        /// Nilai ketepatan coretan terhadap ttv_profiles.json.
        /// Sengaja hanya di-log, tidak ditampilkan saat bermain - sesuai keputusan
        /// bahwa umpan balik diberikan setelah permainan selesai.
        /// </summary>
        void LogEliminationAccuracy(PatientData patient)
        {
            if (_generator == null || patient == null) return;

            var ditandai = view.GetEliminated();
            int benar = 0, salah = 0, terlewat = 0;

            foreach (var cond in patient.candidateConditions)
            {
                bool mustahil = !_generator.IsTtvConsistent(patient, cond);
                bool dicoret  = ditandai.Contains(cond);

                if (dicoret && mustahil) benar++;
                else if (dicoret && !mustahil) salah++;
                else if (!dicoret && mustahil) terlewat++;
            }

            Debug.Log($"[FARCO] Eliminasi - tepat {benar}, keliru {salah}, terlewat {terlewat}");
        }

        void HandleFeedbackContinue()
        {
            view.SetFeedbackVisible(false);

            if (_caseIndex >= casesPerSession)
            {
                // Sesi selesai. Kembali ke home screen supaya pemain berikutnya
                // mulai dari nol - bukan menyambar timer yang sudah jalan.
                ShowHome();
                return;
            }

            StartCoroutine(SplashThenNewCase());
        }

        void OnDestroy()
        {
            // Lepas listener supaya tidak menunjuk ke view yang sudah dihancurkan
            // saat scene di-reload.
            if (_timer != null && view != null) _timer.OnTick -= view.SetTimer;
            _inference?.Dispose();
        }
    }
}

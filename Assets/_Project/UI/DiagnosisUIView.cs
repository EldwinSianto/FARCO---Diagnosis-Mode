using System;
using System.Collections.Generic;
using FarcoDiagnosis.Audio;
using FarcoDiagnosis.Data;
using FarcoDiagnosis.DiagnosisMode;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FarcoDiagnosis.UI
{
    /// <summary>
    /// Referensi elemen UI Diagnosis Mode. Nggak ada logic game di sini.
    ///
    /// PERUBAHAN LAYOUT BACKGROUND KLINIK:
    /// - Narasi pindah jadi OVERLAY, dibuka dari tombol di papan TTV.
    /// - Narasi pakai CanvasGroup, BUKAN SetActive. Alasannya di SetNarrativeVisible().
    /// - Guidebook dan narasi boleh terbuka BERSAMAAN (side-by-side), karena
    ///   membandingkan gejala vs guidebook itu core loop-nya.
    ///
    /// Semua field di bawah di-assign MANUAL di Inspector. DiagnosisUIBuilder
    /// sudah dihapus, jadi nggak akan ada yang menimpa referensimu lagi.
    /// </summary>
    public class DiagnosisUIView : MonoBehaviour
    {
        [Header("Panel Tampilan Pasien")]
        public Image patientPortraitImage;   // di-anchor ke bukaan jendela resepsionis

        // Drag semua sprite dari Assets/_Project/Arts/Patients/ ke sini.
        // Dipilih ACAK dan LEPAS dari kondisi penyakit - jangan dikaitkan,
        // supaya penampilan pasien tidak membangun asosiasi dengan diagnosis.
        public Sprite[] patientSprites;

        [Header("Panel Data Pemeriksaan (TTV) - di dalam papan biru")]
        public TMP_Text suhuValueText;
        public TMP_Text spo2ValueText;
        public TMP_Text heartRateValueText;
        public TMP_Text respirationValueText;
        public TMP_Text bloodPressureValueText;

        // OPSIONAL. Drag label "SpO2" dan "Tekanan Darah" ke sini supaya ikut
        // diredupkan. Dua nilai ini TIDAK dipakai IsTtvConsistent() dan tidak
        // ada di tabel guidebook - kalau ditampilkan sama mencoloknya dengan
        // suhu/nadi/napas, pemain membuang waktu mencocokkannya ke buku.
        public TMP_Text spo2LabelText;
        public TMP_Text bloodPressureLabelText;

        // OPSIONAL. Satu baris kecil di bawah grid TTV.
        public TMP_Text ttvHintText;


        public Button btnPilihDiagnosis;     // sekarang di-anchor ke TELEPON di meja

        [Header("Narasi (overlay)")]
        public TMP_Text narrativeText;
        // KETIGA FIELD DI BAWAH SENGAJA KOSONG dan itu bukan kesalahan setup.
        //
        // Rencana awal: narasi tampil sebagai overlay yang dibuka dari tombol di
        // papan TTV. Rencana itu dibatalkan - narasi sekarang tampil permanen di
        // bar dialog bawah, jadi tidak ada yang perlu dibuka atau ditutup.
        //
        // Dulu ketiganya melempar LogError tiap Play. Tiga error yang tidak bisa
        // ditindaklanjuti muncul setiap kali justru berbahaya: error asli jadi
        // tenggelam di antaranya dan orang berhenti membaca Console.
        //
        // Kalau overlay narasi dihidupkan lagi, isi ketiganya dan SetNarrativeVisible()
        // langsung berfungsi kembali tanpa perubahan kode.
        public CanvasGroup narrativeGroup;   // opsional - lihat catatan di atas
        public Button btnOpenNarrative;      // opsional
        public Button btnCloseNarrative;     // opsional

        // Dipakai ExtractionTestHarness sebagai tombol konfirmasi ekstraksi.
        // Harness yang mendaftarkan listener-nya sendiri, jadi JANGAN di-bind di Awake().
        // Jangan dihapus selama ExtractionTestHarness.cs masih ada di project.
        public Button btnKembali;
        public Button btnLanjut;

        [Header("Timer")]
        public TMP_Text timerText;

        [Header("Eliminasi (PERMANEN, di dalam papan TTV)")]
        // Bukan overlay lagi - anchor-nya di bagian bawah papan, di bawah grid
        // TTV, dan GameObject-nya selalu aktif.
        public GameObject eliminationOverlay;
        public Button btnOpenElimination;     // OPSIONAL - boleh dihapus
        public Button btnConfirmElimination;  // OPSIONAL - boleh dihapus
        public Button[] eliminationButtons;   // 4 - urutannya sama dengan kandidat
        public TMP_Text[] eliminationLabels;

        // OPSIONAL - affordance eksplisit. Satu Image kecil (~24x24) per baris,
        // ditaruh di kiri label di dalam Horizontal Layout Group yang sama.
        //
        // TIDAK berupa ikon silang/centang bergambar - itu butuh sprite baru
        // dari tim Art, dan booth-nya sudah dikejar waktu. Sebagai gantinya:
        // kotak polos (Source Image = None) yang warnanya berubah. Solid-color
        // rect tidak perlu anti-aliasing dan tetap tajam di grid pixel, beda
        // dengan garis diagonal X yang akan terlihat pecah di resolusi rendah.
        //
        // Kosong = redup transparan (belum dicoret).
        // Tercoret = merah solid.
        //
        // Kalau nanti tim Art sempat bikin sprite silang/centang asli, drag ke
        // iconCrossedSprite/iconEmptySprite - kode otomatis pakai sprite itu
        // dan berhenti memakai warna polos.
        public Image[] eliminationIcons;
        public Sprite iconEmptySprite;      // opsional
        public Sprite iconCrossedSprite;    // opsional

        static readonly Color IconEmptyColor   = new Color(1f, 1f, 1f, 0.18f);
        static readonly Color IconCrossedColor = new Color(0.78f, 0.16f, 0.16f, 1f);

        [Header("Home screen")]
        // Layar awal sesi. Sengaja TERPISAH dari splash: splash muncul tiap
        // kasus, home screen cuma di batas sesi.
        //
        // Ini yang menutup masalah booth "pemain berikutnya masuk di tengah
        // timer yang sudah jalan" - sesi tidak bisa lagi berjalan tanpa henti.
        public GameObject homePanel;
        public UnityEngine.UI.Button btnStart;
        public TMP_Text homeHintText;

        [Header("Splash")]
        public GameObject splashPanel;
        public Image stethoscopeFill;   // Image Type = Filled, Horizontal, Origin Left

        [Header("Guidebook (overlay) - buku di meja")]
        public Button btnGuidebook;
        public GameObject guidebookOverlay;
        public Button btnCloseGuidebook;

        [Header("Candidate Selection Overlay")]
        public GameObject candidateOverlay;
        public Button[] candidateButtons;
        public TMP_Text[] candidateLabels;

        [Header("Feedback Overlay")]
        public GameObject feedbackOverlay;
        public TMP_Text feedbackText;
        public Button btnFeedbackContinue;

        public event Action<string> OnCandidateChosen;
        public event Action OnPilihDiagnosisClicked;
        public event Action OnNarrativeOpenClicked;
        public event Action OnNarrativeCloseClicked;
        public event Action OnGuidebookOpenClicked;
        public event Action OnGuidebookCloseClicked;
        public event Action OnFeedbackContinueClicked;
        public event Action OnStartClicked;
        public event Action OnEliminationOpenClicked;
        public event Action OnEliminationConfirmClicked;

        // State eliminasi dipegang view karena murni urusan tampilan.
        // Controller cuma membaca hasilnya lewat GetEliminated().
        bool[] _eliminated = new bool[0];
        string[] _candidates = new string[0];

        void Awake()
        {
            Bind(btnPilihDiagnosis,  () => OnPilihDiagnosisClicked?.Invoke(),  nameof(btnPilihDiagnosis));
            Bind(btnOpenNarrative,   () => OnNarrativeOpenClicked?.Invoke(),   nameof(btnOpenNarrative), false);
            Bind(btnCloseNarrative,  () => OnNarrativeCloseClicked?.Invoke(),  nameof(btnCloseNarrative), false);
            Bind(btnGuidebook,       () => OnGuidebookOpenClicked?.Invoke(),   nameof(btnGuidebook));
            Bind(btnCloseGuidebook,  () => OnGuidebookCloseClicked?.Invoke(),  nameof(btnCloseGuidebook));
            Bind(btnFeedbackContinue,() => OnFeedbackContinueClicked?.Invoke(),nameof(btnFeedbackContinue));
            Bind(btnStart,           () => OnStartClicked?.Invoke(),            nameof(btnStart), false);
            // required:false - dua tombol ini sisa arsitektur lama. Kalau sudah
            // dihapus dari scene, jangan spam error di Console.
            Bind(btnOpenElimination, () => OnEliminationOpenClicked?.Invoke(),  nameof(btnOpenElimination), false);
            Bind(btnConfirmElimination,() => OnEliminationConfirmClicked?.Invoke(),nameof(btnConfirmElimination), false);

            for (int i = 0; i < eliminationButtons.Length; i++)
            {
                int captured = i;
                if (eliminationButtons[i] == null) continue;
                eliminationButtons[i].onClick.AddListener(() => ToggleElimination(captured));
            }

            for (int i = 0; i < candidateButtons.Length; i++)
            {
                int captured = i;
                candidateButtons[i].onClick.AddListener(() =>
                    OnCandidateChosen?.Invoke(candidateLabels[captured].text));
            }

            SetNarrativeVisible(false);
            SetGuidebookVisible(false);
            SetCandidateOverlayVisible(false);
            SetFeedbackVisible(false);

            // Panel eliminasi PERMANEN. Dulu false di sini.
            SetEliminationVisible(true);
            DimSecondaryTtv();
        }

        /// <summary>
        /// SpO2 dan Tekanan Darah diredupkan karena tidak ada di tabel guidebook
        /// dan tidak diperiksa IsTtvConsistent(). Tetap ditampilkan demi kesan
        /// klinis, tapi jelas bukan alat eliminasi.
        /// </summary>
        void DimSecondaryTtv()
        {
            // spo2ValueText sekarang memuat baris gabungan SpO2 + Tekanan Darah.
            var redup = new Color(0.55f, 0.60f, 0.66f);
            if (spo2ValueText != null)          spo2ValueText.color          = redup;
            if (bloodPressureValueText != null) bloodPressureValueText.color = redup;
            if (spo2LabelText != null)          spo2LabelText.color          = redup;
            if (bloodPressureLabelText != null) bloodPressureLabelText.color = redup;

            if (ttvHintText != null)
                ttvHintText.text = "SUHU / NADI / NAPAS = ADA DI GUIDE BOOK";
        }

        static void Bind(Button b, UnityEngine.Events.UnityAction a, string fieldName, bool required = true)
        {
            if (b == null)
            {
                if (required) Debug.LogError($"DiagnosisUIView: {fieldName} belum di-assign.");
                return;
            }
            b.onClick.AddListener(a);
        }

        public void ShowPatient(PatientData patient)
        {
            // Satuan sengaja dipendekkan. Silkscreen mengubah semua huruf kecil
            // jadi kapital, jadi "kali/menit" membengkak jadi "KALI/MENIT" dan
            // meluber keluar papan. Satuan mmHg dibuang - labelnya sudah bilang
            // "Tekanan Darah", tidak ada satuan lain yang mungkin.
            // Kode HANYA menulis nilai. Label, ukuran font, dan posisi baris
            // seluruhnya diatur di Editor - jangan dipindahkan ke sini lagi.
            // Rich text <size=..%> pada Silkscreen memaksa ukuran glyph pecahan
            // dan hasilnya selalu lebih lembek daripada label yang diatur pada
            // ukuran nativenya (masalah yang sama dengan README bagian font).
            // SEMUA di-guard null. Baris TTV boleh sengaja dihapus dari panel
            // (mis. Tekanan Darah dibuang untuk merebut ruang vertikal), dan
            // kalau begitu field-nya jadi Missing di Inspector.
            //
            // Tanpa guard, satu field kosong melempar NullReferenceException di
            // TENGAH ShowPatient() - SetupElimination() di bawah tidak pernah
            // jalan, nama kandidat tidak pernah ditulis, dan tombol eliminasi
            // tetap bertuliskan "Button". Gejalanya jauh dari penyebabnya.
            if (suhuValueText != null)
                suhuValueText.text          = $"{patient.temperatureC:F1}\u00b0C";
            if (spo2ValueText != null)
                spo2ValueText.text          = $"{patient.spo2Percent:F0}%";
            if (heartRateValueText != null)
                heartRateValueText.text     = $"{patient.heartRateBpm:F0} BPM";
            if (respirationValueText != null)
                respirationValueText.text   = $"{patient.respiratoryRate:F0}/MNT";
            if (bloodPressureValueText != null)
                bloodPressureValueText.text = $"{patient.systolicBp:F0}/{patient.diastolicBp:F0}";

            DimSecondaryTtv();

            // PENTING: kalau ada NarrativeExtractionSelector di GameObject teks narasi,
            // DIA yang memegang teks. Nulis narrativeText.text langsung di sini akan
            // MENGHAPUS tag <link>, dan klik pemain nggak terdeteksi tanpa error apa pun.
            var selector = narrativeText != null
                ? narrativeText.GetComponent<NarrativeExtractionSelector>()
                : null;
            if (selector != null && patient.narrativeData != null)
                selector.SetNarrative(patient.narrativeData);
            else if (narrativeText != null)
                narrativeText.text = patient.narrative;

            ShowRandomPatientSprite();

            for (int i = 0; i < candidateButtons.Length; i++)
            {
                bool has = i < patient.candidateConditions.Count;
                candidateButtons[i].gameObject.SetActive(has);
                if (has) candidateLabels[i].text = patient.candidateConditions[i];
            }

            SetupElimination(patient.candidateConditions);

            SetNarrativeVisible(false);
        }

        // ---------- eliminasi ----------

        void SetupElimination(System.Collections.Generic.List<string> candidates)
        {
            _candidates = candidates.ToArray();
            _eliminated = new bool[_candidates.Length];

            for (int i = 0; i < eliminationButtons.Length; i++)
            {
                bool has = i < _candidates.Length;
                if (eliminationButtons[i] != null)
                    eliminationButtons[i].gameObject.SetActive(has);
                if (eliminationIcons != null && i < eliminationIcons.Length && eliminationIcons[i] != null)
                    eliminationIcons[i].gameObject.SetActive(has);
            }
            SetEliminationInteractable(true);
            RepaintElimination();
        }

        public void ToggleElimination(int index)
        {
            if (index < 0 || index >= _eliminated.Length) return;
            _eliminated[index] = !_eliminated[index];

            // Aksi yang PALING SERING diulang di game ini - pemain bisa mencoret
            // dan membatalkan berkali-kali dalam satu kasus. Clip-nya harus
            // pendek (di bawah 0,2 dtk) dan pelan, kalau tidak akan melelahkan.
            if (SfxPlayer.Instance != null)
                SfxPlayer.Instance.PlayEliminationToggle(_eliminated[index]);

            RepaintElimination();
        }

        void RepaintElimination()
        {
            for (int i = 0; i < eliminationLabels.Length && i < _candidates.Length; i++)
            {
                if (eliminationLabels[i] == null) continue;
                bool off = _eliminated[i];
                eliminationLabels[i].text  = off ? $"<s>{_candidates[i]}</s>" : _candidates[i];
                eliminationLabels[i].color = off
                    ? new Color(0.55f, 0.60f, 0.66f)
                    : new Color(0.09f, 0.14f, 0.18f);
            }

            if (eliminationIcons != null)
            {
                for (int i = 0; i < eliminationIcons.Length && i < _candidates.Length; i++)
                {
                    if (eliminationIcons[i] == null) continue;
                    bool off = _eliminated[i];

                    if (iconEmptySprite != null && iconCrossedSprite != null)
                        eliminationIcons[i].sprite = off ? iconCrossedSprite : iconEmptySprite;
                    else
                        eliminationIcons[i].color = off ? IconCrossedColor : IconEmptyColor;
                }
            }

            // Telepon = tombol kirim. Kalau SEMUA kandidat dicoret, tidak ada
            // yang tersisa untuk dikirim - dulu sistem diam-diam jatuh ke top-1
            // dan mengabaikan coretan pemain. Sekarang teleponnya mati sampai
            // pemain membatalkan minimal satu coretan.
            if (btnPilihDiagnosis != null)
                btnPilihDiagnosis.interactable = !AllCandidatesEliminated();
        }

        /// <summary>Semua kandidat dicoret - tidak ada jawaban yang bisa dikirim.</summary>
        public bool AllCandidatesEliminated()
        {
            if (_eliminated.Length == 0) return false;
            for (int i = 0; i < _eliminated.Length; i++)
                if (!_eliminated[i]) return false;
            return true;
        }

        /// <summary>
        /// Dimatikan setelah pemain mengangkat telepon, dinyalakan lagi di kasus
        /// baru. Tanpa ini pemain masih bisa mencoret-coret saat feedback tampil,
        /// dan coretan itu tidak berpengaruh apa-apa - membingungkan.
        /// </summary>
        public void SetEliminationInteractable(bool on)
        {
            for (int i = 0; i < eliminationButtons.Length; i++)
                if (eliminationButtons[i] != null) eliminationButtons[i].interactable = on;
        }

        /// <summary>Nama kondisi yang dicoret pemain.</summary>
        public System.Collections.Generic.HashSet<string> GetEliminated()
        {
            var set = new System.Collections.Generic.HashSet<string>();
            for (int i = 0; i < _eliminated.Length; i++)
                if (_eliminated[i]) set.Add(_candidates[i]);
            return set;
        }

        /// <summary>
        /// Dipertahankan untuk kompatibilitas. Di arsitektur sekarang panel
        /// eliminasi permanen, jadi ini praktis hanya dipanggil dengan true.
        /// </summary>
        public void SetEliminationVisible(bool visible)
        {
            if (eliminationOverlay != null) eliminationOverlay.SetActive(visible);
        }

        /// <summary>
        /// Kandidat yang sudah dicoret dimatikan di overlay telepon.
        /// Ini yang membuat eliminasi punya konsekuensi - kalau cuma penanda
        /// visual, pemain bisa mengabaikannya sepenuhnya.
        /// </summary>
        public void ApplyEliminationToCandidates()
        {
            var gone = GetEliminated();
            for (int i = 0; i < candidateButtons.Length; i++)
            {
                if (!candidateButtons[i].gameObject.activeSelf) continue;
                bool blocked = gone.Contains(candidateLabels[i].text);
                candidateButtons[i].interactable = !blocked;
                var c = candidateLabels[i].color;
                candidateLabels[i].color = new Color(c.r, c.g, c.b, blocked ? 0.35f : 1f);
            }
        }

        /// <summary>
        /// Pilih sprite pasien acak. Sengaja tidak memakai patient.spriteId dan
        /// tidak dikaitkan ke kondisi penyakit.
        ///
        /// Konsekuensinya: memanggil ShowPatient() dua kali untuk kasus yang SAMA
        /// akan mengganti wajahnya. Di alur sekarang itu tidak terjadi, tapi kalau
        /// nanti ada tombol "ulangi kasus", simpan indeksnya di PatientData.
        /// </summary>
        void ShowRandomPatientSprite()
        {
            if (patientPortraitImage == null) return;

            if (patientSprites == null || patientSprites.Length == 0)
            {
                patientPortraitImage.enabled = false;
                return;
            }

            int i = UnityEngine.Random.Range(0, patientSprites.Length);
            patientPortraitImage.sprite  = patientSprites[i];
            patientPortraitImage.enabled = patientSprites[i] != null;
        }

        /// <summary>
        /// Dipanggil tiap frame lewat GameTimer.OnTick.
        ///
        /// mspace=0.75em memaksa semua digit selebar 24px pada Font Size 32.
        /// Tanpa ini angka '1' yang 4px lebih sempit akan menggeser seluruh baris
        /// tiap kali muncul/hilang, dan timer terlihat bergoyang.
        ///
        /// CeilToInt, bukan FloorToInt: supaya detik pertama tampil 01:00,
        /// bukan langsung 00:59.
        /// </summary>
        public void SetTimer(float remainingSeconds)
        {
            if (timerText == null) return;

            int total = Mathf.CeilToInt(Mathf.Max(remainingSeconds, 0f));
            int m = total / 60;
            int s = total % 60;
            timerText.text = $"WAKTU: <mspace=0.75em>{m:00}:{s:00}</mspace>";
        }

        public void SetSplashVisible(bool visible)
        {
            if (splashPanel != null) splashPanel.SetActive(visible);
        }

        public void SetHomeVisible(bool visible)
        {
            if (homePanel != null) homePanel.SetActive(visible);
        }

        /// <summary>
        /// Baris di home screen. Sebelum main berisi aturan singkat; sesudah
        /// sesi selesai berisi hasil.
        ///
        /// Aturan ditaruh di SINI dan bukan di dalam permainan karena begitu
        /// kasus dimuat timer langsung jalan - tidak ada lagi momen tenang
        /// untuk membaca.
        /// </summary>
        public void SetHomeHint(string teks)
        {
            if (homeHintText != null) homeHintText.text = teks;
        }

        /// <summary>progress 0..1 - kabel stetoskop tergambar dari earpiece ke lingkaran.</summary>
        public void SetSplashProgress(float progress)
        {
            if (stethoscopeFill != null) stethoscopeFill.fillAmount = Mathf.Clamp01(progress);
        }

        /// <summary>
        /// modelAnswer = kesimpulan model dari gejala yang DITANDAI PEMAIN.
        /// Ditampilkan terpisah dari jawaban benar supaya pemain melihat
        /// hubungan sebab-akibat: catatan yang keliru menghasilkan kesimpulan
        /// yang keliru. Tanpa ini, salah terasa acak.
        /// </summary>
        public void ShowFeedback(CaseOutcome outcome, string correctAnswer,
                                 string modelAnswer = null, string penjelasan = null)
        {
            string lapor = string.IsNullOrEmpty(modelAnswer)
                ? ""
                : $"\n\nDari gejala yang kamu catat, sistem menyimpulkan: <b>{modelAnswer}</b>";

            string judul = outcome switch
            {
                CaseOutcome.Correct   => "<b>TEPAT</b>",
                CaseOutcome.Incorrect => $"<b>BELUM TEPAT</b>\nKondisi pasien sebenarnya: <b>{correctAnswer}</b>",
                CaseOutcome.TimedOut  => $"<b>WAKTU HABIS</b>\nKondisi pasien sebenarnya: <b>{correctAnswer}</b>",
                _ => ""
            };

            feedbackText.text = judul + lapor +
                (string.IsNullOrEmpty(penjelasan) ? "" : "\n\n" + penjelasan);
            SetFeedbackVisible(true);
            SetCandidateOverlayVisible(false);
            SetNarrativeVisible(false);
            SetGuidebookVisible(false);
        }

        /// <summary>
        /// PAKAI CanvasGroup, JANGAN SetActive.
        ///
        /// Kalau GameObject narasi inactive saat scene load, Awake() di
        /// NarrativeExtractionSelector nggak pernah jalan, jadi _text tetap null.
        /// Lalu ShowPatient() -> SetNarrative() -> Repaint() -> _text.text
        /// = NullReferenceException di kasus PERTAMA.
        ///
        /// GetComponent<>() tetap mengembalikan komponen pada objek inactive,
        /// jadi guard "if (selector != null)" di ShowPatient lolos dan nggak nolong.
        ///
        /// Bonus: TMP baru generate textInfo (termasuk linkInfo) kalau objeknya
        /// aktif. FindIntersectingLink butuh itu.
        /// </summary>
        public void SetNarrativeVisible(bool visible)
        {
            if (narrativeGroup == null) return;
            narrativeGroup.alpha          = visible ? 1f : 0f;
            narrativeGroup.interactable   = visible;
            narrativeGroup.blocksRaycasts = visible;
        }

        public bool IsNarrativeVisible => narrativeGroup != null && narrativeGroup.alpha > 0.5f;

        // ---------- jembatan ke ekstraksi pemain ----------

        NarrativeExtractionSelector Selector =>
            narrativeText != null ? narrativeText.GetComponent<NarrativeExtractionSelector>() : null;

        /// <summary>Vektor 11 gejala HASIL KLIK PEMAIN - bukan gejala asli pasien.</summary>
        public float[] BuildPlayerSymptomVector() => Selector?.BuildSymptomVector();

        public int SelectedSymptomCount => Selector != null ? Selector.SelectedCount : 0;

        /// <summary>Id gejala yang ditandai pemain - dipakai untuk skor anamnesis.</summary>
        public System.Collections.Generic.HashSet<string> SelectedSymptomIds =>
            Selector != null ? Selector.SelectedIds
                             : new System.Collections.Generic.HashSet<string>();

        public void LockExtraction()   { Selector?.Lock(); }
        public void UnlockExtraction() { Selector?.Unlock(); }

        public void SetGuidebookVisible(bool visible)      => guidebookOverlay.SetActive(visible);

        /// <summary>
        /// Dipakai controller untuk membuat btnGuidebook TOGGLE (buka lalu tutup)
        /// alih-alih cuma buka. Lihat catatan Hierarchy di header class ini -
        /// toggle cuma berfungsi kalau GuidebookPanel dirender di ATAS overlay.
        /// </summary>
        public bool IsGuidebookVisible() => guidebookOverlay != null && guidebookOverlay.activeSelf;

        public void SetCandidateOverlayVisible(bool v)     => candidateOverlay.SetActive(v);
        public void SetFeedbackVisible(bool visible)       => feedbackOverlay.SetActive(visible);
    }
}

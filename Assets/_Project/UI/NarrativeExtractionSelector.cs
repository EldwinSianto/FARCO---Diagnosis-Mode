using System;
using System.Collections.Generic;
using System.Linq;
using FarcoDiagnosis.Audio;
using FarcoDiagnosis.Data;
using FarcoDiagnosis.DiagnosisMode;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace FarcoDiagnosis.UI
{
    /// <summary>
    /// Membuat frasa di narasi bisa diklik pemain.
    ///
    /// PASANG DI: GameObject yang punya TMP_Text narasi
    /// (DiagnosisUI > LeftColumn > ... > narrativeText).
    ///
    /// SYARAT:
    /// - TMP_Text harus punya Raycast Target = ON (Inspector, komponen TextMeshProUGUI)
    /// - Scene harus punya EventSystem (sudah ada di scene-mu)
    ///
    /// Cara kerjanya: NarrativeData menyimpan narasi sebagai daftar segmen, dan
    /// tiap segmen di-render dengan tag &lt;link&gt;. Saat pemain klik,
    /// TMP_TextUtilities.FindIntersectingLink mengembalikan indeks link yang kena.
    ///
    /// Kenapa pakai &lt;link&gt; per FRASA, bukan per KATA: gejala di sini adalah
    /// frasa ("Perut saya mulas dan saya sudah beberapa kali ke kamar mandi"),
    /// dan kata seperti "sakit" muncul di banyak konteks berbeda. Klik per kata
    /// akan ambigu.
    /// </summary>
    [RequireComponent(typeof(TMP_Text))]
    public class NarrativeExtractionSelector : MonoBehaviour, IPointerClickHandler
    {
        [SerializeField] string highlightHex = "#FFCC0055";

        TMP_Text _text;
        Camera _uiCamera;
        NarrativeData _data;
        readonly HashSet<string> _selected = new HashSet<string>();

        /// <summary>Terkunci setelah pemain konfirmasi — klik tidak lagi berefek.</summary>
        public bool IsLocked { get; private set; }

        /// <summary>Dipanggil tiap toggle. Argumen = jumlah frasa terpilih.</summary>
        public event Action<int> OnSelectionChanged;

        void Awake()
        {
            _text = GetComponent<TMP_Text>();
            _text.raycastTarget = true;

            var canvas = GetComponentInParent<Canvas>();
            _uiCamera = (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay)
                ? canvas.worldCamera
                : null;   // ScreenSpaceOverlay wajib pakai null, bukan Camera.main
        }

        /// <summary>Dipanggil saat kasus baru muncul.</summary>
        public void SetNarrative(NarrativeData data)
        {
            _data = data;
            _selected.Clear();
            IsLocked = false;
            Repaint();
            OnSelectionChanged?.Invoke(0);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (IsLocked || _data == null) return;

            int idx = TMP_TextUtilities.FindIntersectingLink(_text, eventData.position, _uiCamera);
            if (idx == -1) return;

            string id = _text.textInfo.linkInfo[idx].GetLinkID();

            bool ditandai = _selected.Add(id);
            if (!ditandai) _selected.Remove(id);

            // BUNYINYA HARUS SAMA untuk gejala asli maupun decoy.
            //
            // Kalau klik ke frasa decoy (negasi / masa lampau) berbunyi beda,
            // pemain mendapat umpan balik gratis soal jawabannya dan seluruh
            // sistem decoy runtuh - simulasi menunjukkan tanpa decoy yang
            // berfungsi, spam-click bisa mencapai ~100% benar.
            //
            // Jangan pernah bercabang di sini berdasarkan
            // FeatureSchema.SymptomOrder.Contains(id).
            if (SfxPlayer.Instance != null)
                SfxPlayer.Instance.PlaySymptomTag(ditandai);

            Repaint();
            OnSelectionChanged?.Invoke(_selected.Count);
        }

        void Repaint()
        {
            if (_data != null)
                _text.text = _data.Render(_selected, highlightHex);
        }

        /// <summary>
        /// Kunci vektor permanen. WAJIB dipanggil sebelum inference.
        ///
        /// Kalau pemain boleh revisi bebas setelah melihat output model, dia akan
        /// brute-force: klik acak, lihat confidence, ubah, ulang sampai model
        /// yakin. Model berubah dari alat bantu jadi mesin jawaban dan konsekuensi
        /// ekstraksi hilang sepenuhnya.
        /// </summary>
        public void Lock() => IsLocked = true;

        /// <summary>Buka kunci untuk mekanik "Periksa Ulang" — batasi 1x dan beri biaya waktu.</summary>
        public void Unlock() => IsLocked = false;

        /// <summary>
        /// Vektor 11-bit hasil ekstraksi pemain.
        ///
        /// Decoy negasi/lampau IKUT menyalakan bit gejalanya (lihat
        /// NarrativeSegment.MapsToFeature): mengklik "Saya tidak merasa mual"
        /// berarti pemain salah mencatat nausea=1, dan model memang harus
        /// terganggu. Tanpa ini, klik-semua = ekstraksi sempurna.
        /// </summary>
        public float[] BuildSymptomVector() =>
            _data != null ? _data.BuildVector(_selected) : new float[FeatureSchema.FeatureCount];

        public HashSet<string> SelectedIds => new HashSet<string>(_selected);

        public int SelectedCount => _selected.Count;

        /// <summary>Berapa decoy yang tertangkap pemain.</summary>
        public int DecoyHits =>
            _selected.Count(id => !FeatureSchema.SymptomOrder.Contains(id));
    }
}

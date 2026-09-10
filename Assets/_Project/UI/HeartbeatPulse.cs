using UnityEngine;
using UnityEngine.UI;

namespace FarcoDiagnosis.UI
{
    /// <summary>
    /// Denyut jantung untuk splash screen.
    ///
    /// Memakai KECERAHAN WARNA, bukan scale. Sprite pixel art yang di-scale
    /// dengan faktor pecahan akan merusak grid pikselnya - piksel jadi berkelip
    /// karena tepi blok tidak lagi jatuh tepat di grid layar. Di splash yang
    /// diam dan diperhatikan orang, kerlipan itu justru paling kelihatan.
    ///
    /// Ritmenya "lub-dub": dua denyut berdekatan lalu jeda panjang. Denyut
    /// tunggal berirama rata terbaca sebagai animasi loading biasa, bukan jantung.
    ///
    /// Pasang di GameObject yang punya komponen Image (mis. StethoscopeTrack).
    /// </summary>
    [RequireComponent(typeof(Image))]
    public class HeartbeatPulse : MonoBehaviour
    {
        [Tooltip("Denyut per menit. 60-80 terasa tenang, di atas 100 terasa panik.")]
        [SerializeField] float bpm = 72f;

        [Tooltip("Seberapa terang saat puncak denyut. 1 = tanpa perubahan.")]
        [SerializeField] float peakBrightness = 1.35f;

        [Tooltip("Jeda antara 'lub' dan 'dub', dalam detik.")]
        [SerializeField] float dubDelay = 0.16f;

        [Tooltip("Kekuatan denyut kedua relatif terhadap yang pertama.")]
        [Range(0f, 1f)]
        [SerializeField] float dubStrength = 0.6f;

        Image _image;
        Color _baseColor;
        float _t;

        void Awake()
        {
            _image = GetComponent<Image>();
            _baseColor = _image.color;
        }

        void OnEnable()
        {
            _t = 0f;
        }

        void OnDisable()
        {
            // Kembalikan ke warna asal, kalau tidak warnanya tertinggal
            // di nilai acak saat splash disembunyikan.
            if (_image != null) _image.color = _baseColor;
        }

        void Update()
        {
            float period = 60f / Mathf.Max(bpm, 1f);
            _t = (_t + Time.deltaTime) % period;

            float pulse = Spike(_t) + dubStrength * Spike(_t - dubDelay);
            pulse = Mathf.Clamp01(pulse);

            float mul = Mathf.Lerp(1f, peakBrightness, pulse);
            _image.color = new Color(
                Mathf.Clamp01(_baseColor.r * mul),
                Mathf.Clamp01(_baseColor.g * mul),
                Mathf.Clamp01(_baseColor.b * mul),
                _baseColor.a);
        }

        /// <summary>
        /// Naik cepat lalu turun pelan - bentuk yang sama dengan grafik EKG.
        /// Naik simetris turun akan terasa seperti napas, bukan detak.
        /// </summary>
        static float Spike(float t)
        {
            if (t < 0f) return 0f;
            const float rise = 0.05f;
            const float fall = 0.22f;
            if (t < rise) return t / rise;
            if (t < rise + fall) return 1f - (t - rise) / fall;
            return 0f;
        }
    }
}

using UnityEngine;

namespace FarcoDiagnosis.Audio
{
    /// <summary>
    /// Pemutar BGM tunggal untuk Diagnosis Mode.
    ///
    /// KENAPA PERLU SINGLETON, bukan AudioSource biasa di scene:
    /// alur permainan memanggil RequestNewCase() berulang kali tanpa batas
    /// (HandleFeedbackContinue). Kalau AudioSource-nya ikut siklus kasus atau
    /// scene di-reload, musiknya mulai ulang tiap pasien - sangat terasa dan
    /// merusak kesan satu sesi berkelanjutan.
    ///
    /// Taruh script ini di GameObject DontDestroyOnLoad yang sudah ada.
    ///
    /// FORMAT AUDIO: pakai OGG atau WAV, JANGAN MP3. Encoder MP3 menambah
    /// padding hening di awal dan akhir file, dan itu terdengar sebagai jeda
    /// tiap kali loop berputar. OGG tidak punya masalah ini.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class BgmPlayer : MonoBehaviour
    {
        public static BgmPlayer Instance { get; private set; }

        [Header("Track")]
        public AudioClip bgmClip;

        [Header("Volume")]
        // Sengaja rendah. SFX di game ini fungsional (mengonfirmasi klik gejala
        // dan coretan pemain), jadi BGM tidak boleh menutupinya. Di booth yang
        // ramai, prioritasnya kejelasan umpan balik - bukan atmosfer.
        [Range(0f, 1f)] public float volume = 0.3f;

        [Tooltip("Detik. Dipakai untuk fade-in awal maupun naik/turun saat splash.")]
        public float fadeSeconds = 1.5f;

        [Header("Peredaman saat splash")]
        // Splash muncul SEBELUM SETIAP pasien, bukan sekali di awal, jadi
        // menghentikan musik tiap splash akan membuatnya putus-nyala tiap ~60
        // detik - jauh lebih mengganggu daripada masalah yang mau diperbaiki.
        // Diredam saja: musik tidak pernah berhenti, tapi splash tetap terasa
        // sebagai jeda antar kasus.
        //
        // Set 0 kalau mau splash benar-benar senyap.
        [Range(0f, 1f)] public float splashVolumeScale = 0.25f;

        AudioSource _source;
        float _target;      // volume yang dituju sekarang

        void Awake()
        {
            // Kalau sudah ada instance lain, objek ini duplikat - musnahkan diri
            // sendiri supaya tidak ada dua track berbunyi bersamaan.
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);

            _source = GetComponent<AudioSource>();
            _source.clip        = bgmClip;
            _source.loop        = true;
            _source.playOnAwake = false;
            _source.volume      = 0f;

            // Mulai dalam keadaan teredam - splash pertama muncul lebih dulu.
            _target = volume * splashVolumeScale;

            if (bgmClip != null) _source.Play();
        }

        void Update()
        {
            // Fade dua arah, naik maupun turun. Coroutine tidak dipakai supaya
            // tetap benar walau timeScale diubah nanti (mis. fitur pause).
            if (_source == null) return;
            if (Mathf.Approximately(_source.volume, _target)) return;

            float langkah = fadeSeconds <= 0f
                ? 1f
                : Time.unscaledDeltaTime / fadeSeconds;

            _source.volume = Mathf.MoveTowards(_source.volume, _target, langkah);
        }

        /// <summary>Dipanggil controller saat splash mulai.</summary>
        public void DuckForSplash() => _target = volume * splashVolumeScale;

        /// <summary>Dipanggil controller saat splash selesai dan kasus mulai.</summary>
        public void RestoreAfterSplash() => _target = volume;

        /// <summary>Kalau nanti mau meredam BGM saat feedback tampil.</summary>
        public void SetVolume(float v)
        {
            volume  = Mathf.Clamp01(v);
            _target = Mathf.Min(_target, volume);
        }
    }
}

using UnityEngine;

namespace FarcoDiagnosis.Audio
{
    /// <summary>
    /// Pemutar efek suara. Dipasang di GameObject yang sama dengan BgmPlayer.
    ///
    /// PENTING - kenapa AudioSource-nya dibuat lewat kode, bukan Add Component:
    /// BgmPlayer memakai GetComponent&lt;AudioSource&gt;() untuk mencari sumbernya.
    /// Kalau kamu menambah AudioSource kedua lewat Inspector di objek yang sama,
    /// BgmPlayer bisa mengambil yang SALAH - musiknya jadi tidak loop, atau SFX
    /// yang di-loop tanpa henti. Gejalanya membingungkan dan susah dilacak.
    ///
    /// Dengan AddComponent() di Awake(), AudioSource milik SFX baru ada SETELAH
    /// BgmPlayer.Awake() selesai memilih miliknya. Urutannya dijamin aman.
    ///
    /// SFX pakai PlayOneShot supaya bunyi yang bertumpuk tidak saling memotong -
    /// pemain sering mengklik cepat, dan suara yang terpotong terasa seperti
    /// klik yang tidak terdaftar.
    /// </summary>
    public class SfxPlayer : MonoBehaviour
    {
        public static SfxPlayer Instance { get; private set; }

        [Header("Guidebook (buku di meja)")]
        [Tooltip("Saat buku dibuka. Cari: page turn, book open.")]
        public AudioClip bookOpen;
        [Tooltip("Saat buku ditutup. Cari: book close, book thud.")]
        public AudioClip bookClose;

        [Header("Telepon (kirim diagnosis)")]
        [Tooltip("Saat telepon diangkat untuk mengirim. PENDEK saja - feedback " +
                 "muncul segera setelahnya, suara panjang akan bertabrakan.")]
        public AudioClip phonePickup;

        [Tooltip("Saat telepon ditekan TAPI pemain belum menandai gejala apa pun. " +
                 "Cari: error beep, denied, buzz. Harus jelas berbeda dari " +
                 "phonePickup - kalau mirip, pemain mengira pengirimannya berhasil.")]
        public AudioClip phoneBlocked;

        [Header("Opsional - tambahan nanti")]
        [Tooltip("Saat pemain MENANDAI frasa di narasi. Aksi paling sering " +
                 "diulang di game ini - 5-8 klik per kasus. Harus di bawah " +
                 "0,2 dtk. WAJIB sama untuk gejala asli maupun decoy.")]
        public AudioClip symptomTag;

        [Tooltip("Saat tanda DIBATALKAN. Boleh dikosongkan - hilangnya sorotan " +
                 "sudah jadi konfirmasi visualnya.")]
        public AudioClip symptomUntag;
        [Tooltip("Saat kandidat DICORET di papan TTV. Cari: pen stroke, marker " +
                 "write. Harus pendek (<0,2 dtk) dan pelan - ini aksi yang " +
                 "paling sering diulang di seluruh game.")]
        public AudioClip eliminationToggle;

        [Tooltip("Saat coretan DIBATALKAN. Menghapus tanda bukan menulis, jadi " +
                 "jangan pakai bunyi pena lagi di sini - cari eraser, soft tick, " +
                 "atau undo blip. Boleh dikosongkan: batal-coret jadi senyap, " +
                 "dan hilangnya coretan sudah jadi konfirmasi visualnya.")]
        public AudioClip eliminationUntoggle;

        [Header("Volume")]
        // Lebih tinggi dari BGM (0.3) karena SFX di sini fungsional:
        // tugasnya mengonfirmasi bahwa klik pemain terdaftar.
        [Range(0f, 1f)] public float volume = 0.7f;

        AudioSource _source;

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(this); return; }
            Instance = this;

            _source = gameObject.AddComponent<AudioSource>();
            _source.playOnAwake  = false;
            _source.loop         = false;
            _source.spatialBlend = 0f;   // 2D - posisi objek tidak boleh berpengaruh
        }

        /// <summary>Aman dipanggil walau clip-nya belum di-assign.</summary>
        public void Play(AudioClip clip, float pitch = 1f)
        {
            if (clip == null || _source == null) return;
            _source.pitch = pitch;
            _source.PlayOneShot(clip, volume);
        }

        public void PlayBookOpen()          => Play(bookOpen);
        public void PlayBookClose()         => Play(bookClose);
        public void PlayPhonePickup()       => Play(phonePickup);
        public void PlayPhoneBlocked()      => Play(phoneBlocked);
        public void PlaySymptomTag(bool ditandai) =>
            Play(ditandai ? symptomTag : symptomUntag);
        /// <summary>
        /// Dua clip terpisah, bukan satu clip dengan pitch berbeda.
        ///
        /// Mencoret dan membatalkan coretan adalah aksi yang berbeda jenisnya,
        /// bukan versi tinggi-rendah dari aksi yang sama. Bunyi pena yang
        /// diturunkan nadanya tetap terdengar seperti menulis, padahal pemain
        /// sedang menghapus.
        /// </summary>
        public void PlayEliminationToggle(bool dicoret) =>
            Play(dicoret ? eliminationToggle : eliminationUntoggle);

        /// <summary>
        /// Pemanggilan statis yang aman - tidak meledak kalau SfxPlayer belum
        /// ada di scene. Audio tidak boleh pernah menjatuhkan gameplay.
        /// </summary>
        public static void Fire(System.Func<SfxPlayer, AudioClip> pilih)
        {
            if (Instance == null) return;
            Instance.Play(pilih(Instance));
        }
    }
}

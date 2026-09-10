using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FarcoDiagnosis.Data;
using UnityEngine;

namespace FarcoDiagnosis.DiagnosisMode
{
    [Serializable]
    public class PooledCase
    {
        public string[] symptoms;
        public int[] vector;
        public string answer;
        public float confidence;
        public float margin;
        public string[] candidates;
    }

    [Serializable]
    public class TtvRange { public float min, max, mean, std; }

    [Serializable]
    public class TtvProfile
    {
        public TtvRange temperature_c, heart_rate_bpm, spo2_percent;
        public TtvRange respiratory_rate, systolic_bp, diastolic_bp;
    }

    /// <summary>
    /// PENGGANTI PatientGenerator lama.
    ///
    /// Kenapa loop generate-retry dihapus: ruang input model sekarang cuma 2^11 = 2048
    /// vektor, jadi SELURUHNYA sudah dievaluasi terhadap confidence gate saat build
    /// time oleh train_export_mlp.py. Hasilnya case_pool.json — semua kasus di dalamnya
    /// dijamin lolos gate. Tidak ada lagi yang perlu diulang, dan parameter
    /// MaxGenerationAttempts = 20 serta fallback case jadi tidak relevan.
    ///
    /// File yang dibutuhkan di Assets/StreamingAssets/FARCO/:
    ///   case_pool.json, ttv_profiles.json
    /// </summary>
    public class CasePoolPatientGenerator
    {
        readonly List<PooledCase> _pool;
        readonly Dictionary<string, TtvProfile> _ttv;
        readonly System.Random _rng;

        /// <summary>
        /// Bobot sampling per kelas. Default 1.0 = seragam.
        /// Rekomendasi dari ablation study: naikkan Nyeri Otot / Maag / Pilek,
        /// turunkan Demam — di kelas itulah ekstraksi pemain paling menentukan.
        /// </summary>
        public Dictionary<string, float> ClassWeights = new Dictionary<string, float>
        {
            { "Nyeri Otot",   3.0f },
            { "Maag",         2.0f },
            { "Pilek",        2.0f },
            { "Sakit Kepala", 1.5f },
            { "Alergi",       1.0f },
            { "Diare",        1.0f },
            { "Flu",          1.0f },
            { "Demam",        0.3f },
        };

        public CasePoolPatientGenerator(int? seed = null)
        {
            _rng  = seed.HasValue ? new System.Random(seed.Value) : new System.Random();
            _pool = LoadPool();
            _ttv  = LoadTtvProfiles();

            if (_pool.Count == 0)
                throw new Exception("CasePoolPatientGenerator: case_pool.json kosong.");
        }

        public PatientData GenerateCase()
        {
            var c = PickWeighted();

            var p = new PatientData
            {
                patientName        = "Pasien " + _rng.Next(1000, 9999),
                age                = _rng.Next(16, 65),
                predictedCondition = c.answer,
                correctAnswer      = c.answer,
                candidateConditions = Shuffle(c.candidates.ToList()),
            };

            foreach (var key in FeatureSchema.SymptomOrder)
                p.symptoms[key] = c.symptoms.Contains(key);

            ApplyTtv(p, c.answer);

            // Narasi kini berbentuk segmen supaya UI bisa render ulang tiap toggle.
            p.narrativeData = NarrativeBuilder.Build(p, _rng);
            p.narrative     = p.narrativeData.PlainText;   // fallback untuk kode lama

            return p;
        }

        /// <summary>
        /// TTV DIGENERATE DARI KELAS JAWABAN, bukan acak.
        ///
        /// Ini wajib. Jawaban sekarang ditentukan gejala saja, jadi kalau TTV
        /// diambil independen, bisa muncul pasien bersuhu 39°C yang jawabannya
        /// "Alergi" — padahal guidebook menyatakan rentang Alergi 36,3–37,4°C.
        /// Pemain yang mengeliminasi Alergi dengan benar menurut guidebook justru
        /// akan salah. Kontradiksi ini tidak akan memunculkan error apapun.
        /// </summary>
        void ApplyTtv(PatientData p, string condition)
        {
            if (!_ttv.TryGetValue(condition, out var prof))
            {
                Debug.LogError($"CasePoolPatientGenerator: tidak ada profil TTV untuk '{condition}'");
                return;
            }

            p.temperatureC    = Mathf.Round(Sample(prof.temperature_c) * 10f) / 10f;
            p.heartRateBpm    = Mathf.Round(Sample(prof.heart_rate_bpm));
            p.spo2Percent     = Mathf.Round(Sample(prof.spo2_percent));
            p.respiratoryRate = Mathf.Round(Sample(prof.respiratory_rate));
            p.systolicBp      = Mathf.Round(Sample(prof.systolic_bp));
            p.diastolicBp     = Mathf.Round(Sample(prof.diastolic_bp));

            // aturan konsistensi dari GDD
            if (p.systolicBp <= p.diastolicBp)
                p.diastolicBp = p.systolicBp - 30f;
        }

        /// <summary>
        /// Apakah TTV pasien masih mungkin untuk kondisi ini?
        ///
        /// Dipakai untuk menilai eliminasi pemain. Deterministik: satu saja nilai
        /// di luar rentang [min, max] profil, kondisi itu mustahil.
        ///
        /// HANYA memeriksa suhu, denyut jantung, dan frekuensi napas.
        ///
        /// SpO2 dan tekanan darah SENGAJA diabaikan. Ketiganya cuma menyumbang
        /// sisa 1,76 vs 1,91 kandidat - hampir tidak menambah daya pisah - tapi
        /// menggandakan ukuran tabel di guidebook dari 24 sel jadi 48. Kalau
        /// keenamnya diperiksa sementara guidebook hanya memuat tiga, pemain bisa
        /// mengeliminasi dengan benar menurut buku lalu dinilai keliru oleh sistem,
        /// tanpa cara apapun untuk mengetahui penyebabnya.
        ///
        /// Kalau nanti guidebook diperluas ke enam fitur, tinggal aktifkan lagi
        /// tiga baris yang dikomentari di bawah.
        ///
        /// Catatan penting: karena ApplyTtv() menyampel dari profil KELAS JAWABAN,
        /// jawaban benar dijamin selalu konsisten. Konsekuensinya sekitar 51% kasus
        /// hanya menyisakan satu kandidat setelah eliminasi yang benar — artinya
        /// separuh pemain bisa mendapat jawaban dari mekanik ini saja, tanpa
        /// membaca narasi. Kalau itu tidak diinginkan, lebarkan rentang di
        /// ttv_profiles.json sampai saling tumpang tindih (tidak perlu ubah kode,
        /// filenya ada di StreamingAssets).
        /// </summary>
        public bool IsTtvConsistent(PatientData p, string condition)
        {
            if (p == null || !_ttv.TryGetValue(condition, out var prof)) return true;

            return In(prof.temperature_c,    p.temperatureC)
                && In(prof.heart_rate_bpm,   p.heartRateBpm)
                && In(prof.respiratory_rate, p.respiratoryRate);
             // && In(prof.spo2_percent,     p.spo2Percent)
             // && In(prof.systolic_bp,      p.systolicBp)
             // && In(prof.diastolic_bp,     p.diastolicBp);
        }

        static bool In(TtvRange r, float v)
        {
            // Toleransi 0.05 karena nilai yang ditampilkan sudah dibulatkan
            // (Mathf.Round di ApplyTtv). Tanpa ini, nilai yang persis di batas
            // rentang bisa dianggap di luar hanya karena pembulatan.
            return r != null && v >= r.min - 0.05f && v <= r.max + 0.05f;
        }

        /// <summary>Normal(mean, std) di-clamp ke [min, max] kelas — sama seperti dataset.</summary>
        float Sample(TtvRange r)
        {
            double u1 = 1.0 - _rng.NextDouble(), u2 = 1.0 - _rng.NextDouble();
            double z = Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Sin(2.0 * Math.PI * u2);
            return Mathf.Clamp((float)(r.mean + r.std * z), r.min, r.max);
        }

        PooledCase PickWeighted()
        {
            float total = _pool.Sum(c => Weight(c.answer));
            float roll = (float)_rng.NextDouble() * total;
            foreach (var c in _pool)
            {
                roll -= Weight(c.answer);
                if (roll <= 0f) return c;
            }
            return _pool[_pool.Count - 1];
        }

        float Weight(string cls) =>
            ClassWeights.TryGetValue(cls, out var w) ? w : 1f;

        List<string> Shuffle(List<string> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = _rng.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
            return list;
        }

        // ---------- loading ----------

        static string PathIn(string file) =>
            Path.Combine(Application.streamingAssetsPath, "FARCO", file);

        static List<PooledCase> LoadPool()
        {
            string json = File.ReadAllText(PathIn("case_pool.json"));
            // JsonUtility tidak bisa parse array di root, jadi dibungkus dulu.
            return JsonUtility.FromJson<PoolWrapper>("{\"items\":" + json + "}").items.ToList();
        }

        static Dictionary<string, TtvProfile> LoadTtvProfiles()
        {
            string json = File.ReadAllText(PathIn("ttv_profiles.json"));
            var dict = new Dictionary<string, TtvProfile>();

            int profStart = json.IndexOf("\"profiles\"", StringComparison.Ordinal);
            int open = json.IndexOf('{', profStart);

            foreach (var cls in FeatureSchema.ConditionClasses)
            {
                int k = json.IndexOf("\"" + cls + "\"", open, StringComparison.Ordinal);
                if (k < 0) continue;
                int b = json.IndexOf('{', k);
                int e = MatchBrace(json, b);
                dict[cls] = JsonUtility.FromJson<TtvProfile>(json.Substring(b, e - b + 1));
            }
            return dict;
        }

        static int MatchBrace(string s, int open)
        {
            int d = 0;
            for (int i = open; i < s.Length; i++)
            {
                if (s[i] == '{') d++;
                else if (s[i] == '}') { d--; if (d == 0) return i; }
            }
            throw new FormatException("ttv_profiles.json: kurung tidak seimbang");
        }

        [Serializable] class PoolWrapper { public PooledCase[] items; }
    }
}

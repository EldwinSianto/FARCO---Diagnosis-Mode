using System;
using System.Collections.Generic;

namespace FarcoDiagnosis.Data
{
    /// <summary>
    /// PERUBAHAN PENTING vs versi scaffold:
    /// Model sekarang HANYA menerima 11 gejala biner. 6 TTV BUKAN lagi input model —
    /// TTV dipakai pemain untuk eliminasi manual lewat guidebook.
    /// FeatureCount berubah 17 -> 11. Kalau masih ada kode yang menyusun feature
    /// vector dari TTV, itu bug (tensor shape mismatch saat runtime).
    ///
    /// Sumber kebenaran urutan fitur & kelas = metadata.json di StreamingAssets.
    /// Konstanta di bawah adalah fallback + dipakai ModelMetadata untuk validasi silang.
    /// </summary>
    public static class FeatureSchema
    {
        /// <summary>Ditampilkan ke pemain, TIDAK masuk model.</summary>
        public static readonly string[] TtvOrder =
        {
            "temperature_c",
            "heart_rate_bpm",
            "spo2_percent",
            "respiratory_rate",
            "systolic_bp",
            "diastolic_bp",
        };

        /// <summary>Urutan input tensor model. WAJIB sama dengan metadata.feature_order.</summary>
        public static readonly string[] SymptomOrder =
        {
            "cough",
            "runny_nose",
            "sore_throat",
            "headache",
            "muscle_pain",
            "nausea",
            "vomiting",
            "diarrhea",
            "stomach_pain",
            "itching",
            "rash",
        };

        public const int FeatureCount = 11;   // 11 gejala biner, TTV tidak termasuk

        /// <summary>Urutan kolom output model. WAJIB sama dengan metadata.class_order.</summary>
        public static readonly string[] ConditionClasses =
        {
            "Alergi", "Demam", "Diare", "Flu", "Maag",
            "Nyeri Otot", "Pilek", "Sakit Kepala",
        };
    }

    [Serializable]
    public class PatientData
    {
        public string patientName;
        public int age;
        public string spriteId;

        // TTV — hanya untuk ditampilkan & dieliminasi pemain, bukan input model
        public float temperatureC;
        public float heartRateBpm;
        public float spo2Percent;
        public float respiratoryRate;
        public float systolicBp;
        public float diastolicBp;

        // Gejala biner sebenarnya (kunci jawaban ekstraksi)
        public Dictionary<string, bool> symptoms = new Dictionary<string, bool>();

        public string narrative;

        /// <summary>
        /// Narasi berbentuk segmen + kunci jawaban ekstraksi.
        /// Dipakai NarrativeExtractionSelector untuk render frasa clickable.
        /// Field 'narrative' di atas hanya versi teks polos untuk log/fallback.
        /// </summary>
        [NonSerialized] public FarcoDiagnosis.DiagnosisMode.NarrativeData narrativeData;

        // Berasal dari case pool yang sudah lolos gate saat build time
        public string predictedCondition;
        public string correctAnswer;
        public List<string> candidateConditions = new List<string>(4);

        /// <summary>
        /// Vektor gejala SEBENARNYA (kunci jawaban). Dipakai untuk skor F1 ekstraksi,
        /// BUKAN untuk inference runtime — inference runtime memakai vektor pemain.
        /// </summary>
        public float[] ToSymptomVector()
        {
            var vec = new float[FeatureSchema.FeatureCount];
            for (int i = 0; i < FeatureSchema.SymptomOrder.Length; i++)
            {
                var key = FeatureSchema.SymptomOrder[i];
                vec[i] = (symptoms.TryGetValue(key, out var active) && active) ? 1f : 0f;
            }
            return vec;
        }
    }
}

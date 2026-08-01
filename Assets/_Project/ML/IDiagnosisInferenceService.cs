namespace FarcoDiagnosis.ML
{
    public struct ConditionProbability
    {
        public string ConditionName;
        public float Probability;
    }

    public struct InferenceResult
    {
        public ConditionProbability[] SortedByConfidenceDesc; // index 0 = top-1

        public float Top1Margin => SortedByConfidenceDesc.Length >= 2
            ? SortedByConfidenceDesc[0].Probability - SortedByConfidenceDesc[1].Probability
            : SortedByConfidenceDesc[0].Probability;
    }

    /// <summary>
    /// PERUBAHAN vs scaffold: Predict() sekarang menerima float[] (vektor gejala),
    /// BUKAN PatientData.
    ///
    /// Alasannya arsitektural, bukan kosmetik. Inference runtime dijalankan atas
    /// vektor hasil EKSTRAKSI PEMAIN, bukan atas data pasien. Kalau signature-nya
    /// tetap menerima PatientData, akan sangat mudah tanpa sengaja memanggil
    /// inference dengan gejala sebenarnya — dan itu menghapus seluruh konsekuensi
    /// mekanik ekstraksi tanpa gejala error apapun.
    ///
    /// Panjang vector WAJIB = FeatureSchema.FeatureCount (11),
    /// urutan WAJIB = FeatureSchema.SymptomOrder.
    /// </summary>
    public interface IDiagnosisInferenceService
    {
        InferenceResult Predict(float[] symptomVector);
    }
}

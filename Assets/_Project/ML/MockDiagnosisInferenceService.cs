using System.Linq;
using FarcoDiagnosis.Data;

namespace FarcoDiagnosis.ML
{
    /// <summary>
    /// Versi lama mock ini mengarang distribusi acak. Itu sudah tidak berguna
    /// sekarang: karena input model cuma 11 bit, mock yang benar bisa dibuat
    /// DETERMINISTIK dari lookup_table.json — output-nya identik dengan model asli.
    ///
    /// Mock ini dipertahankan hanya untuk unit test tanpa ModelAsset. Kalau kamu
    /// mau versi yang benar-benar setara model, pakai LookupInferenceService
    /// dengan lookup_table.json.
    /// </summary>
    public class MockDiagnosisInferenceService : IDiagnosisInferenceService
    {
        readonly System.Random _rng = new System.Random();

        public InferenceResult Predict(float[] symptomVector)
        {
            var classes = FeatureSchema.ConditionClasses;
            int target = _rng.Next(classes.Length);

            var raw = new float[classes.Length];
            for (int i = 0; i < raw.Length; i++)
                raw[i] = (float)_rng.NextDouble() * 0.1f;
            raw[target] = 0.75f + (float)_rng.NextDouble() * 0.17f;

            float sum = raw.Sum();
            var probs = raw
                .Select((v, i) => new ConditionProbability
                {
                    ConditionName = classes[i],
                    Probability = v / sum
                })
                .OrderByDescending(p => p.Probability)
                .ToArray();

            return new InferenceResult { SortedByConfidenceDesc = probs };
        }
    }
}

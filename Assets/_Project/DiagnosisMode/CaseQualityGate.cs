using FarcoDiagnosis.ML;

namespace FarcoDiagnosis.DiagnosisMode
{
    /// <summary>
    /// Parameter persis dari tabel GDD (Concept > Primary Mechanics >
    /// Machine Learning Patient Generation). Kalau parameter ini berubah
    /// di GDD, update di sini saja - jangan hardcode angka di tempat lain.
    /// </summary>
    public static class CaseQualityGate
    {
        public const float MinTop1Confidence = 0.70f;
        public const float MinTop1MinusTop2Margin = 0.20f;
        public const int MaxGenerationAttempts = 20;
        public const int CandidateAnswerCount = 4;

        public static bool Passes(InferenceResult result)
        {
            if (result.SortedByConfidenceDesc.Length == 0) return false;

            float top1 = result.SortedByConfidenceDesc[0].Probability;
            if (top1 < MinTop1Confidence) return false;

            if (result.Top1Margin < MinTop1MinusTop2Margin) return false;

            return true;
        }
    }
}

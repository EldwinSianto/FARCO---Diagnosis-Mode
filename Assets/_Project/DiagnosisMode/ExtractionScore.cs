using System.Collections.Generic;
using System.Linq;

namespace FarcoDiagnosis.DiagnosisMode
{
    /// <summary>
    /// Skor kualitas anamnesis — DIMENSI TERPISAH dari ketepatan diagnosis.
    ///
    /// KENAPA HARUS TERPISAH: ablation study menunjukkan pemain yang tidak
    /// mengklik apapun tetap mendapat diagnosis benar pada ~54% kasus, karena
    /// vektor kosong tetap menghasilkan output. Kalau menang/kalah hanya diukur
    /// dari diagnosis, pemain belajar bahwa ekstraksi tidak penting.
    ///
    /// Dengan F1 sebagai dimensi sendiri, empat kombinasi bisa dibedakan:
    ///   F1 tinggi + benar  -> ideal
    ///   F1 tinggi + salah  -> pemain mengabaikan model/guidebook
    ///   F1 rendah + benar  -> beruntung; feedback harus menegaskan ini
    ///   F1 rendah + salah  -> kegagalan sebenarnya
    /// </summary>
    public struct ExtractionScore
    {
        public int TruePositives;    // gejala aktif yang benar ditandai
        public int FalsePositives;   // decoy tertangkap / gejala tidak aktif ditandai
        public int FalseNegatives;   // gejala aktif yang terlewat

        public float Precision => TruePositives + FalsePositives == 0
            ? 0f : (float)TruePositives / (TruePositives + FalsePositives);

        public float Recall => TruePositives + FalseNegatives == 0
            ? 0f : (float)TruePositives / (TruePositives + FalseNegatives);

        public float F1 => 2 * TruePositives + FalsePositives + FalseNegatives == 0
            ? 0f : 2f * TruePositives / (2f * TruePositives + FalsePositives + FalseNegatives);

        public string[] MissedSymptoms;
        public string[] WronglySelected;

        public static ExtractionScore Compute(
            HashSet<string> playerSelection, HashSet<string> trueSymptoms)
        {
            var tp = playerSelection.Intersect(trueSymptoms).ToArray();
            var fp = playerSelection.Except(trueSymptoms).ToArray();
            var fn = trueSymptoms.Except(playerSelection).ToArray();

            return new ExtractionScore
            {
                TruePositives   = tp.Length,
                FalsePositives  = fp.Length,
                FalseNegatives  = fn.Length,
                MissedSymptoms  = fn,
                WronglySelected = fp,
            };
        }

        public override string ToString() =>
            $"F1={F1:F2} (TP={TruePositives} FP={FalsePositives} FN={FalseNegatives})";
    }
}

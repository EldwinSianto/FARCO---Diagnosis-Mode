using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using FarcoDiagnosis.Data;

namespace FarcoDiagnosis.DiagnosisMode
{
    /// <summary>Satu potong narasi. linkId kosong = teks biasa yang tidak bisa diklik.</summary>
    public class NarrativeSegment
    {
        public string LinkId;      // "cough", "decoy_neg_nausea", dst. — dipakai skor F1
        public string Text;
        public bool IsSymptom;     // true kalau ini gejala aktif sebenarnya

        /// <summary>
        /// Gejala yang MASUK VEKTOR kalau segmen ini diklik.
        /// Untuk gejala asli = LinkId itu sendiri.
        /// Untuk decoy negasi/lampau = gejala yang disebut kalimatnya, meski
        /// pasien menyangkal atau menyebutnya sudah lewat. Klik = pemain salah
        /// mencatat, dan model MEMANG harus terganggu.
        /// Null untuk decoy yang tidak punya padanan fitur (konteks, non-fitur).
        /// </summary>
        public string MapsToFeature;
    }

    /// <summary>
    /// Narasi + kunci jawaban ekstraksi. Disimpan di PatientData supaya UI bisa
    /// me-render ulang tiap kali pemain toggle pilihan, tanpa string surgery.
    /// </summary>
    public class NarrativeData
    {
        public List<NarrativeSegment> Segments = new List<NarrativeSegment>();

        /// <summary>Gejala aktif sebenarnya — pembanding untuk skor F1 ekstraksi.</summary>
        public HashSet<string> TrueSymptoms = new HashSet<string>();

        /// <summary>Semua LinkId yang bisa diklik, termasuk decoy.</summary>
        public IEnumerable<string> ClickableIds =>
            Segments.Where(s => !string.IsNullOrEmpty(s.LinkId)).Select(s => s.LinkId);

        /// <summary>
        /// Render ke rich text TMP. Segmen yang dipilih pemain dibungkus &lt;mark&gt;.
        /// Dipanggil ulang tiap toggle — murah, tidak ada alokasi besar.
        /// </summary>
        public string Render(HashSet<string> selected, string highlightHex = "#FFCC0055")
        {
            var sb = new StringBuilder();
            foreach (var seg in Segments)
            {
                if (string.IsNullOrEmpty(seg.LinkId))
                {
                    sb.Append(seg.Text).Append(' ');
                    continue;
                }

                bool on = selected != null && selected.Contains(seg.LinkId);
                sb.Append("<link=\"").Append(seg.LinkId).Append("\">");
                if (on) sb.Append("<mark=").Append(highlightHex).Append('>');
                sb.Append(seg.Text);
                if (on) sb.Append("</mark>");
                sb.Append("</link> ");
            }
            return sb.ToString().Trim();
        }

        /// <summary>
        /// Vektor 11-bit dari pilihan pemain. Decoy negasi/lampau ikut menyalakan
        /// bit gejalanya — inilah yang membuat klik-semua bukan strategi menang.
        /// </summary>
        public float[] BuildVector(HashSet<string> selected)
        {
            var vec = new float[FeatureSchema.FeatureCount];
            foreach (var seg in Segments)
            {
                if (string.IsNullOrEmpty(seg.MapsToFeature)) continue;
                if (!selected.Contains(seg.LinkId)) continue;

                int idx = System.Array.IndexOf(FeatureSchema.SymptomOrder, seg.MapsToFeature);
                if (idx >= 0) vec[idx] = 1f;
            }
            return vec;
        }

        /// <summary>Teks polos tanpa tag — untuk log/debug.</summary>
        public string PlainText =>
            string.Join(" ", Segments.Select(s => s.Text));
    }

    /// <summary>
    /// Menyusun narasi pasien dari gejala aktif + DECOY.
    ///
    /// KENAPA DECOY WAJIB: parameter GDD "Narrative symptom coverage = 100%"
    /// berarti semua gejala aktif terlihat di narasi. Tanpa decoy, setiap frasa
    /// yang bisa diklik ADALAH gejala aktif, jadi strategi optimal pemain adalah
    /// klik semua tanpa berpikir. Decoy membuat pemain harus membedakan gejala
    /// dari konteks — itulah anamnesis.
    ///
    /// Konsekuensinya parameter GDD itu perlu direvisi: cakupannya tetap 100%
    /// (semua gejala aktif ada di narasi), tapi narasi juga memuat frasa yang
    /// BUKAN gejala.
    /// </summary>
    public static class NarrativeBuilder
    {
        /// <summary>Berapa decoy per kasus. Dataset rata-rata 2,5 gejala aktif, jadi 2 decoy seimbang.</summary>
        public const int DecoyCount = 2;

        /// <summary>
        /// Minimal berapa decoy yang HARUS memetakan ke gejala (tipe negasi/lampau).
        /// Dengan 2, strategi klik-semua turun dari 100% jadi ~50% benar,
        /// sementara ekstraksi sempurna tetap 100%.
        /// </summary>
        public const int MinMappingDecoys = 2;

        static readonly Dictionary<string, string> Templates = new Dictionary<string, string>
        {
            { "cough",        "Sejak tadi pagi saya terus batuk." },
            { "runny_nose",   "Hidung saya berair dan terasa tidak nyaman." },
            { "sore_throat",  "Tenggorokan saya terasa sakit kalau menelan." },
            { "headache",     "Kepala saya terasa sakit." },
            { "muscle_pain",  "Otot-otot badan saya terasa pegal dan nyeri." },
            { "nausea",       "Saya merasa mual sejak beberapa jam lalu." },
            { "vomiting",     "Saya sempat muntah tadi." },
            { "diarrhea",     "Perut saya mulas dan saya sudah beberapa kali ke kamar mandi." },
            { "stomach_pain", "Perut saya terasa nyeri." },
            { "itching",      "Kulit saya terasa gatal." },
            { "rash",         "Muncul kemerahan di kulit saya." },
        };

        /// <summary>
        /// Decoy NON-FITUR: keluhan yang nyata secara medis tapi tidak ada di
        /// schema model. Menguji apakah pemain paham gejala mana yang dikenali
        /// sistem — inilah yang membuat Guidebook Bagian A punya fungsi.
        /// </summary>
        static readonly string[] DecoyNonFeature =
        {
            "Badan saya terasa lemas.",
            "Saya susah tidur beberapa hari ini.",
            "Nafsu makan saya berkurang.",
            "Mata saya terasa berat.",
        };

        /// <summary>
        /// Decoy KONTEKS: latar belakang, bukan keluhan. Menguji pemisahan
        /// gejala dari cerita.
        /// </summary>
        static readonly string[] DecoyContext =
        {
            "Saya baru pulang kerja lembur semalam.",
            "Tadi siang saya belum sempat makan.",
            "Saya baru saja kehujanan di jalan.",
            "Kemarin saya begadang mengerjakan tugas.",
        };

        /// <summary>
        /// Decoy TEMPORAL: gejala di masa lampau yang sudah tidak ada.
        /// Menguji pembacaan status saat ini. Template diisi nama gejala yang
        /// TIDAK aktif pada pasien ini.
        /// </summary>
        static readonly Dictionary<string, string> DecoyPastTense = new Dictionary<string, string>
        {
            { "cough",        "Minggu lalu saya sempat batuk, tapi sekarang sudah berhenti." },
            { "headache",     "Kemarin kepala saya sakit, hari ini sudah tidak." },
            { "diarrhea",     "Beberapa hari lalu saya diare, sekarang sudah normal." },
            { "itching",      "Bulan lalu kulit saya sempat gatal, sekarang sudah sembuh." },
            { "muscle_pain",  "Sehabis olahraga minggu lalu badan saya pegal, tapi sudah hilang." },
        };

        /// <summary>
        /// Decoy NEGASI: menyebut gejala sambil menyangkalnya. Paling menuntut
        /// ketelitian. Hanya dipakai untuk gejala yang TIDAK aktif.
        /// </summary>
        static readonly Dictionary<string, string> DecoyNegation = new Dictionary<string, string>
        {
            { "nausea",       "Saya tidak merasa mual sama sekali." },
            { "vomiting",     "Saya tidak sampai muntah." },
            { "cough",        "Saya tidak batuk." },
            { "sore_throat",  "Tenggorokan saya tidak sakit." },
            { "rash",         "Tidak ada kemerahan di kulit saya." },
        };

        public static NarrativeData Build(PatientData patient, System.Random rng = null)
        {
            rng ??= new System.Random();
            var data = new NarrativeData();

            var active = FeatureSchema.SymptomOrder
                .Where(k => patient.symptoms.TryGetValue(k, out var v) && v)
                .ToList();
            var inactive = FeatureSchema.SymptomOrder.Except(active).ToList();

            foreach (var key in active)
            {
                if (!Templates.TryGetValue(key, out var sentence))
                {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                    throw new Exception(
                        $"NarrativeBuilder: tidak ada template untuk gejala '{key}'. " +
                        "Tambahkan ke Templates supaya coverage tetap 100%.");
#else
                    continue;
#endif
                }
                data.Segments.Add(new NarrativeSegment
                {
                    LinkId = key, Text = sentence, IsSymptom = true, MapsToFeature = key
                });
                data.TrueSymptoms.Add(key);
            }

            foreach (var decoy in PickDecoys(inactive, DecoyCount, rng))
                data.Segments.Add(decoy);

            // Acak urutan supaya decoy tidak selalu di akhir — kalau tidak,
            // pemain belajar "kalimat terakhir selalu jebakan" tanpa membaca.
            Shuffle(data.Segments, rng);

            if (data.Segments.Count == 0)
            {
                data.Segments.Add(new NarrativeSegment
                {
                    LinkId = null,
                    Text = "Saya merasa kurang enak badan, tapi tidak yakin apa penyebabnya."
                });
            }

            return data;
        }

        static IEnumerable<NarrativeSegment> PickDecoys(
            List<string> inactive, int count, System.Random rng)
        {
            var bag = new List<NarrativeSegment>();

            foreach (var s in DecoyNonFeature)
                bag.Add(new NarrativeSegment { LinkId = "decoy_nf_" + Hash(s), Text = s });

            foreach (var s in DecoyContext)
                bag.Add(new NarrativeSegment { LinkId = "decoy_ctx_" + Hash(s), Text = s });

            var mapping = new List<NarrativeSegment>();
            foreach (var key in inactive)
            {
                if (DecoyPastTense.TryGetValue(key, out var past))
                    mapping.Add(new NarrativeSegment
                    {
                        LinkId = "decoy_past_" + key, Text = past, MapsToFeature = key
                    });

                if (DecoyNegation.TryGetValue(key, out var neg))
                    mapping.Add(new NarrativeSegment
                    {
                        LinkId = "decoy_neg_" + key, Text = neg, MapsToFeature = key
                    });
            }

            Shuffle(bag, rng);
            Shuffle(mapping, rng);

            // Decoy yang memetakan fitur DIUTAMAKAN. Kalau semua decoy tidak
            // memetakan apa-apa, mengklik semua frasa = ekstraksi sempurna, dan
            // spam jadi strategi menang (terukur 100% benar sebelum perbaikan ini).
            var chosen = mapping.Take(Math.Min(MinMappingDecoys, mapping.Count)).ToList();
            foreach (var d in mapping.Skip(chosen.Count).Concat(bag))
            {
                if (chosen.Count >= count) break;
                chosen.Add(d);
            }
            Shuffle(chosen, rng);
            return chosen;
        }

        static string Hash(string s) => Math.Abs(s.GetHashCode() % 9973).ToString();

        static void Shuffle<T>(IList<T> list, System.Random rng)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }

        /// <summary>Kompatibilitas: dipakai kode lama yang cuma butuh string.</summary>
        public static string BuildNarrative(PatientData patient) => Build(patient).PlainText;
    }
}

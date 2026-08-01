using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace FarcoDiagnosis.Data
{
    /// <summary>
    /// Loader untuk metadata.json hasil train_export_mlp.py.
    /// Ini SATU-SATUNYA sumber kebenaran untuk urutan fitur, urutan kelas,
    /// parameter gate, dan distractor map. Jangan hardcode ulang di tempat lain.
    ///
    /// Taruh metadata.json di Assets/StreamingAssets/FARCO/metadata.json
    /// </summary>
    [Serializable]
    public class GateConfig
    {
        public float min_top1;
        public float min_margin;
        public int min_symptoms;
        public int max_symptoms;
    }

    public class ModelMetadata
    {
        public string ModelVersion;
        public string[] FeatureOrder;
        public string[] ClassOrder;
        public string OnnxInputName;
        public GateConfig Gate;
        public Dictionary<string, string[]> DistractorMap;

        public static ModelMetadata Load(string relativePath = "FARCO/metadata.json")
        {
            string path = Path.Combine(Application.streamingAssetsPath, relativePath);
            if (!File.Exists(path))
                throw new FileNotFoundException($"ModelMetadata: tidak ketemu di {path}");

            var meta = ParseMinimal(File.ReadAllText(path));
            meta.Validate();
            return meta;
        }

        /// <summary>
        /// JsonUtility tidak bisa handle Dictionary, jadi parsing manual seperlunya.
        /// Kalau project sudah pakai Newtonsoft.Json, ganti method ini dengan
        /// JsonConvert.DeserializeObject dan hapus parser di bawah.
        /// </summary>
        static ModelMetadata ParseMinimal(string json)
        {
            var wrapper = JsonUtility.FromJson<Wrapper>(json);
            var meta = new ModelMetadata
            {
                ModelVersion  = wrapper.model_version,
                FeatureOrder  = wrapper.feature_order,
                ClassOrder    = wrapper.class_order,
                OnnxInputName = wrapper.onnx_input_name,
                Gate          = wrapper.gate,
                DistractorMap = new Dictionary<string, string[]>(),
            };

            // distractor_map di-parse terpisah karena JsonUtility tak dukung dictionary
            int start = json.IndexOf("\"distractor_map\"", StringComparison.Ordinal);
            if (start >= 0)
            {
                int open  = json.IndexOf('{', start);
                int close = FindMatchingBrace(json, open);
                string block = json.Substring(open + 1, close - open - 1);

                foreach (var entry in SplitTopLevelEntries(block))
                {
                    int colon = entry.IndexOf(':');
                    string key = entry.Substring(0, colon).Trim().Trim('"');
                    string arr = entry.Substring(colon + 1).Trim().Trim('[', ']');
                    var vals = new List<string>();
                    foreach (var v in arr.Split(','))
                    {
                        string s = v.Trim().Trim('"');
                        if (!string.IsNullOrEmpty(s)) vals.Add(s);
                    }
                    meta.DistractorMap[key] = vals.ToArray();
                }
            }
            return meta;
        }

        static int FindMatchingBrace(string s, int open)
        {
            int depth = 0;
            for (int i = open; i < s.Length; i++)
            {
                if (s[i] == '{') depth++;
                else if (s[i] == '}') { depth--; if (depth == 0) return i; }
            }
            throw new FormatException("metadata.json: kurung distractor_map tidak seimbang");
        }

        static IEnumerable<string> SplitTopLevelEntries(string block)
        {
            int depth = 0, last = 0;
            for (int i = 0; i < block.Length; i++)
            {
                if (block[i] == '[') depth++;
                else if (block[i] == ']') depth--;
                else if (block[i] == ',' && depth == 0)
                {
                    yield return block.Substring(last, i - last);
                    last = i + 1;
                }
            }
            if (last < block.Length) yield return block.Substring(last);
        }

        /// <summary>
        /// Gagal cepat kalau metadata tidak cocok dengan FeatureSchema.
        /// Ini menangkap kasus "model diganti tapi lupa update C#" — bug paling
        /// berbahaya karena tidak crash, cuma menghasilkan diagnosis yang salah diam-diam.
        /// </summary>
        public void Validate()
        {
            if (FeatureOrder == null || FeatureOrder.Length != FeatureSchema.FeatureCount)
                throw new Exception($"metadata: feature_order {FeatureOrder?.Length} != FeatureCount {FeatureSchema.FeatureCount}");

            for (int i = 0; i < FeatureOrder.Length; i++)
                if (FeatureOrder[i] != FeatureSchema.SymptomOrder[i])
                    throw new Exception($"metadata: feature_order[{i}]='{FeatureOrder[i]}' != SymptomOrder[{i}]='{FeatureSchema.SymptomOrder[i]}'");

            if (ClassOrder == null || ClassOrder.Length != FeatureSchema.ConditionClasses.Length)
                throw new Exception("metadata: jumlah class_order tidak cocok");

            for (int i = 0; i < ClassOrder.Length; i++)
                if (ClassOrder[i] != FeatureSchema.ConditionClasses[i])
                    throw new Exception($"metadata: class_order[{i}]='{ClassOrder[i]}' != ConditionClasses[{i}]='{FeatureSchema.ConditionClasses[i]}'");
        }

        [Serializable]
        class Wrapper
        {
            public string model_version;
            public string[] feature_order;
            public string[] class_order;
            public string onnx_input_name;
            public GateConfig gate;
        }
    }
}

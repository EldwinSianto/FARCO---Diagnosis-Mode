// =====================================================================
// Ditulis untuk package com.unity.ai.inference 2.2+ (namespace Unity.InferenceEngine).
// Kalau versi ter-install masih 2.1 atau lebih lama, namespace-nya "Unity.Sentis" —
// ganti baris `using` di bawah saja, sisa API-nya identik.
//
// Model yang dipakai: farco_symptom_mlp.onnx
//   - input  : "input", shape [1, 11] float  (11 gejala biner)
//   - output : "probabilities", shape [1, 8] float (urutan = metadata.class_order)
//   - graph  : Cast, MatMul, Add, Relu, Softmax — semua domain ai.onnx, opset 15
//
// PENTING: file .onnx harus berada di folder Assets BIASA (mis. Assets/_Project/ML/),
// bukan di StreamingAssets. Unity melewati StreamingAssets saat import, jadi file
// di sana tidak pernah menjadi ModelAsset dan tidak bisa di-drag ke Inspector.
//
// CATATAN: model Random Forest TIDAK bisa dipakai di sini. Graph RF berisi
// operator TreeEnsembleClassifier dari domain ai.onnx.ml, yang tidak ada di
// daftar operator yang didukung Inference Engine.
// =====================================================================

using System.Linq;
using FarcoDiagnosis.Data;
using Unity.InferenceEngine;
using UnityEngine;

namespace FarcoDiagnosis.ML
{
    public class SentisDiagnosisInferenceService : IDiagnosisInferenceService, System.IDisposable
    {
        readonly Model _model;
        readonly Worker _worker;
        readonly string[] _classOrder;

        /// <summary>True kalau model berhasil dimuat. Kalau false, Predict() akan mengembalikan default.</summary>
        public bool IsReady => _worker != null;

        /// <param name="modelAsset">farco_symptom_mlp.onnx yang sudah di-drop ke folder Assets.</param>
        /// <param name="metadata">
        /// Hasil ModelMetadata.Load(). Urutan kelas diambil dari sini supaya kalau
        /// model diganti, cukup ganti .onnx + metadata.json tanpa menyentuh C#.
        /// </param>
        public SentisDiagnosisInferenceService(ModelAsset modelAsset, ModelMetadata metadata)
        {
            _classOrder = metadata.ClassOrder;

            if (modelAsset == null)
            {
                Debug.LogError(
                    "SentisDiagnosisInferenceService: field 'Model Asset' belum di-assign di Inspector.\n" +
                    "Perbaiki: pastikan farco_symptom_mlp.onnx ada di folder Assets biasa " +
                    "(mis. Assets/_Project/ML/, BUKAN StreamingAssets), lalu drag file itu " +
                    "ke field 'Model Asset' pada komponen ini.");
                return;
            }

            _model = ModelLoader.Load(modelAsset);
            _worker = new Worker(_model, BackendType.CPU);   // model ini mungil, CPU sudah cukup

            Debug.Log($"[FARCO] model dimuat: {modelAsset.name} ({_classOrder.Length} kelas)");
        }

        public InferenceResult Predict(float[] symptomVector)
        {
            if (!IsReady)
                return default;

            if (symptomVector == null || symptomVector.Length != FeatureSchema.FeatureCount)
            {
                Debug.LogError(
                    $"SentisDiagnosisInferenceService: panjang vector {symptomVector?.Length} " +
                    $"!= {FeatureSchema.FeatureCount}. Cek apakah masih ada kode yang " +
                    "menyusun feature vector 17-fitur (TTV + gejala) versi lama.");
                return default;
            }

            using var input = new Tensor<float>(
                new TensorShape(1, FeatureSchema.FeatureCount), symptomVector);

            _worker.Schedule(input);

            var output = _worker.PeekOutput() as Tensor<float>;
            using var cpu = output.ReadbackAndClone();
            float[] probs = cpu.DownloadToArray();

            var sorted = probs
                .Select((p, i) => new ConditionProbability
                {
                    ConditionName = _classOrder[i],
                    Probability = p
                })
                .OrderByDescending(p => p.Probability)
                .ToArray();

            return new InferenceResult { SortedByConfidenceDesc = sorted };
        }

        public void Dispose() => _worker?.Dispose();
    }
}

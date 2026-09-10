using System.Collections.Generic;
using System.Linq;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace FarcoDiagnosis.UI
{
    /// <summary>
    /// ALAT DIAGNOSTIK SEMENTARA — hapus setelah masalah klik selesai.
    ///
    /// Pasang di GameObject mana saja di scene (mis. DiagnosisController).
    /// Tiap kali kamu klik, komponen ini mencetak SEMUA elemen UI yang kena
    /// raycast di titik itu, berurutan dari paling atas.
    ///
    /// Elemen paling atas itulah yang menerima klik. Kalau NarrativeText tidak
    /// ada di posisi pertama, yang di atasnya adalah penyebabnya.
    ///
    /// Penyebab paling sering, berurutan:
    ///   1. Overlay (Guidebook/Candidate/Feedback) disembunyikan lewat
    ///      CanvasGroup alpha=0 tapi Blocks Raycasts MASIH menyala — tetap
    ///      menelan klik walau tidak terlihat.
    ///   2. Sprite panel/background baru dengan Raycast Target menyala,
    ///      posisinya di bawah NarrativeText dalam urutan Hierarchy (= render
    ///      di ATAS-nya).
    ///   3. NarrativeText sendiri Raycast Target-nya mati.
    ///   4. Komponen NarrativeExtractionSelector hilang (mis. UI di-rebuild).
    /// </summary>
    public class UIClickDebugger : MonoBehaviour
    {
        [SerializeField] bool logEveryClick = true;

        void Update()
        {
            if (!logEveryClick) return;
            if (!Input.GetMouseButtonDown(0)) return;
            if (EventSystem.current == null)
            {
                Debug.LogError("[ClickDebug] Tidak ada EventSystem di scene — semua klik UI mati.");
                return;
            }

            var data = new PointerEventData(EventSystem.current) { position = Input.mousePosition };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(data, hits);

            var sb = new StringBuilder();
            sb.AppendLine($"[ClickDebug] {hits.Count} elemen kena raycast di {Input.mousePosition}:");

            for (int i = 0; i < hits.Count; i++)
            {
                var go = hits[i].gameObject;
                string mark = i == 0 ? " <== YANG MENERIMA KLIK" : "";
                sb.AppendLine($"  {i}. {Path(go)}{mark}");

                var cg = go.GetComponentInParent<CanvasGroup>();
                if (cg != null && cg.alpha < 0.01f && cg.blocksRaycasts)
                    sb.AppendLine($"      !! CanvasGroup '{cg.name}' alpha=0 TAPI blocksRaycasts=ON — ini menelan klik walau tak terlihat.");
            }

            if (hits.Count == 0)
                sb.AppendLine("  (tidak ada) — cek Canvas punya GraphicRaycaster, dan Raycast Target menyala di elemen target.");

            Debug.Log(sb.ToString());
            ReportNarrativeState();
        }

        void ReportNarrativeState()
        {
            var sel = FindFirstObjectByType<NarrativeExtractionSelector>(FindObjectsInactive.Include);
            if (sel == null)
            {
                Debug.LogError("[ClickDebug] NarrativeExtractionSelector TIDAK ADA di scene. " +
                               "Pasang ulang di GameObject NarrativeText (hilang kalau UI di-rebuild).");
                return;
            }

            var txt = sel.GetComponent<TMP_Text>();
            if (txt == null) { Debug.LogError("[ClickDebug] Selector tidak menempel di TMP_Text."); return; }

            var g = txt as Graphic;
            bool raycast = g != null && g.raycastTarget;
            bool hasLinks = txt.textInfo != null && txt.textInfo.linkCount > 0;

            Debug.Log($"[ClickDebug] NarrativeText: aktif={txt.gameObject.activeInHierarchy}, " +
                      $"RaycastTarget={raycast}, richText={txt.richText}, " +
                      $"jumlah <link>={(txt.textInfo != null ? txt.textInfo.linkCount : -1)}, " +
                      $"terkunci={sel.IsLocked}" +
                      (!raycast   ? "\n  !! Raycast Target MATI — nyalakan di Extra Settings komponen TextMeshProUGUI." : "") +
                      (!txt.richText ? "\n  !! Rich Text MATI — tag <link> tidak akan diproses." : "") +
                      (!hasLinks  ? "\n  !! TIDAK ADA <link> di teks — kemungkinan ada kode lain menimpa narrativeText.text setelah selector me-render." : "") +
                      (sel.IsLocked ? "\n  !! Selector TERKUNCI — klik memang diabaikan sampai kasus berikutnya." : ""));
        }

        static string Path(GameObject go)
        {
            var parts = new List<string>();
            var t = go.transform;
            while (t != null) { parts.Add(t.name); t = t.parent; }
            parts.Reverse();
            return string.Join(" > ", parts);
        }
    }
}

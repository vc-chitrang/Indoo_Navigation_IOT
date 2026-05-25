using UnityEngine;
using UnityEngine.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using TMPro;

/// One-shot tool — Tools > Indoor Nav > Fix UI Layout.
///
/// • Moves DebugLabel out of InfoPanel into a new DebugPanel wrapper
///   (with semi-transparent Image background) anchored at bottom-right.
/// • Shrinks InfoPanel to fit only RoomLabel + StatusLabel.
/// • Ensures MinimapPanel is 1024×1024 centered.
///
/// Image and TextMeshProUGUI cannot share the same GameObject, so the
/// background Image lives on the DebugPanel parent, DebugLabel is its child.
public static class FixUILayout
{
    const string ScenePath = "Assets/Scenes/IndoorNavigation_FloorPlan.unity";

    [MenuItem("Tools/Indoor Nav/Fix UI Layout")]
    public static void Run()
    {
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        if (!scene.IsValid()) { Debug.LogError("[FixUI] Could not open scene."); return; }

        var canvas       = GameObject.Find("Canvas");
        var infoPanel    = GameObject.Find("InfoPanel");
        var debugLabel   = GameObject.Find("DebugLabel");
        var minimapPanel = GameObject.Find("MinimapPanel");

        if (canvas == null || infoPanel == null || debugLabel == null)
        {
            Debug.LogError("[FixUI] Missing Canvas / InfoPanel / DebugLabel. Aborting.");
            return;
        }

        // ── 1. Remove LayoutElement (belonged to InfoPanel's VLG) ─────────────
        var le = debugLabel.GetComponent<LayoutElement>();
        if (le != null) Object.DestroyImmediate(le);

        // ── 2. Create DebugPanel wrapper (has background Image) ───────────────
        //    Guard: skip creation if it already exists from a previous run.
        GameObject debugPanel = GameObject.Find("DebugPanel");
        if (debugPanel == null)
        {
            debugPanel = new GameObject("DebugPanel", typeof(RectTransform));
            debugPanel.transform.SetParent(canvas.transform, false);

            var bg = debugPanel.AddComponent<Image>();
            bg.color = new Color(0f, 0f, 0f, 0.70f);
        }

        // ── 3. Reparent DebugLabel into DebugPanel ────────────────────────────
        debugLabel.transform.SetParent(debugPanel.transform, false);

        // DebugLabel stretches to fill DebugPanel with 10 px inner padding
        var dlRT = debugLabel.GetComponent<RectTransform>();
        dlRT.anchorMin = Vector2.zero;
        dlRT.anchorMax = Vector2.one;
        dlRT.pivot     = new Vector2(0.5f, 0.5f);
        dlRT.offsetMin = new Vector2(10f,  10f);
        dlRT.offsetMax = new Vector2(-10f, -10f);

        var tmp = debugLabel.GetComponent<TextMeshProUGUI>();
        if (tmp != null)
        {
            tmp.fontSize           = 22;
            tmp.color              = Color.white;
            tmp.alignment          = TextAlignmentOptions.BottomLeft;
            tmp.enableWordWrapping = true;
        }

        // ── 4. Anchor DebugPanel at bottom-right ──────────────────────────────
        var dpRT = debugPanel.GetComponent<RectTransform>();
        dpRT.anchorMin        = new Vector2(1f, 0f);   // bottom-right anchor point
        dpRT.anchorMax        = new Vector2(1f, 0f);
        dpRT.pivot            = new Vector2(1f, 0f);   // bottom-right pivot
        dpRT.anchoredPosition = new Vector2(-12f, 12f);// 12 px inset from screen edge
        dpRT.sizeDelta        = new Vector2(450f, 260f);

        // ── 5. Shrink InfoPanel to just RoomLabel + StatusLabel ───────────────
        var ipRT = infoPanel.GetComponent<RectTransform>();
        ipRT.sizeDelta = new Vector2(440f, 160f);   // was 420×350

        // ── 6. Ensure MinimapPanel is exactly 1024×1024 centered ─────────────
        if (minimapPanel != null)
        {
            var mmRT = minimapPanel.GetComponent<RectTransform>();
            mmRT.anchorMin        = new Vector2(0.5f, 0.5f);
            mmRT.anchorMax        = new Vector2(0.5f, 0.5f);
            mmRT.pivot            = new Vector2(0.5f, 0.5f);
            mmRT.anchoredPosition = Vector2.zero;
            mmRT.sizeDelta        = new Vector2(1024f, 1024f);
        }

        // ── 7. Save ───────────────────────────────────────────────────────────
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        Debug.Log("[FixUI] Done:");
        Debug.Log("[FixUI]   DebugPanel  → Canvas root, bottom-right 450×260, dark bg");
        Debug.Log("[FixUI]   DebugLabel  → child of DebugPanel, fills parent");
        Debug.Log("[FixUI]   InfoPanel   → 440×160 (room + status only)");
        Debug.Log("[FixUI]   MinimapPanel→ 1024×1024 centered");
        Debug.Log("[FixUI] Scene saved.");
    }
}

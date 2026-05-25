using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.UI;
using TMPro;
using System.IO;

/// One-shot editor tool — Tools > Indoor Nav > Setup Phase 4 Scene.
/// Creates all Phase 4 GameObjects, wires every reference, saves scene.
/// Safe to re-run: cleans previous setup before rebuilding.
public static class Phase4SceneSetup
{
    [MenuItem("Tools/Indoor Nav/Setup Phase 4 Scene")]
    public static void SetupScene()
    {
        // Ensure sprite assets exist first (synchronous import)
        Sprite squareSprite = GetOrCreateSprite("Assets/Sprites/WhiteSquare.png", isCircle: false);
        Sprite circleSprite = GetOrCreateSprite("Assets/Sprites/WhiteCircle.png", isCircle: true);

        CleanExistingSetup();

        // Room zones removed — positioning is beacon-anchor-only now.
        // Keeping CreateRoom calls so legacy scene cleanup still works if re-run.

        // UserMarker prefab
        GameObject markerPrefab = CreateUserMarkerPrefab(circleSprite);

        // FloorPlanManager
        var fpmGO = new GameObject("FloorPlanManager");
        var fpm   = fpmGO.AddComponent<FloorPlanManager>();
        fpm.userMarkerPrefab = markerPrefab;
        fpm.markerMoveSpeed  = 3f;

        // BLEReceiver — name MUST match exactly for UnitySendMessage
        var bleReceiverGO        = new GameObject("BLEReceiver");
        var bridge               = bleReceiverGO.AddComponent<BLEBridge>();
        bridge.floorPlanManager  = fpm;

        // BLESimulator (editor-only tester) — Phase 7 walking-path simulator
        var simGO            = new GameObject("BLESimulator");
        var sim              = simGO.AddComponent<BLESimulator>();
        sim.enableSimulation = true;
        sim.updateInterval   = 1f;
        sim.bleBridge        = bridge;

        // Canvas + TMP labels
        SetupCanvas(fpm);

        // Camera
        ConfigureCamera();

        // Persist
        EditorSceneManager.MarkSceneDirty(
            UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();

        Debug.Log("[Phase4Setup] Done — all GameObjects created and wired. Press Play to test.");
    }

    // ── Sprite helpers ────────────────────────────────────────────────────────

    /// Creates a white 128x128 PNG sprite asset (once) with PPU=100 so scale == world units.
    static Sprite GetOrCreateSprite(string assetPath, bool isCircle)
    {
        var existing = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        if (existing != null) return existing;

        if (!Directory.Exists("Assets/Sprites"))
            AssetDatabase.CreateFolder("Assets", "Sprites");

        const int size = 128;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        float center = size / 2f;
        float radius = center - 1f;

        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            if (isCircle)
            {
                float dx = x - center, dy = y - center;
                tex.SetPixel(x, y, (dx * dx + dy * dy <= radius * radius) ? Color.white : Color.clear);
            }
            else
            {
                tex.SetPixel(x, y, Color.white);
            }
        }
        tex.Apply();

        File.WriteAllBytes(assetPath, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);

        var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
        if (importer != null)
        {
            importer.textureType         = TextureImporterType.Sprite;
            importer.spriteImportMode    = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 100f;
            importer.filterMode          = FilterMode.Bilinear;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
    }

    // ── Scene builders ────────────────────────────────────────────────────────

    static void CleanExistingSetup()
    {
        string[] names = {
            "Room_Bedroom", "Room_Kitchen", "Room_Hall",
            "FloorPlanManager", "BLEReceiver", "BLESimulator", "Canvas"
        };
        foreach (string n in names)
        {
            var go = GameObject.Find(n);
            if (go != null) Object.DestroyImmediate(go);
        }
    }

    static RoomData CreateRoom(string goName, Vector3 pos, Vector3 scale,
                                string beaconId, string roomName, Sprite sprite)
    {
        var go = new GameObject(goName);
        go.transform.position   = pos;
        go.transform.localScale = scale;

        var sr    = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color  = new Color(0.85f, 0.85f, 0.85f, 1f);

        var rd      = go.AddComponent<RoomData>();
        rd.beaconId = beaconId;
        rd.roomName = roomName;

        var anchor = new GameObject("MarkerAnchor");
        anchor.transform.SetParent(go.transform, false);
        anchor.transform.localPosition = Vector3.zero;
        rd.markerAnchor = anchor.transform;

        return rd;
    }

    static GameObject CreateUserMarkerPrefab(Sprite circleSprite)
    {
        if (!Directory.Exists("Assets/Prefabs"))
            AssetDatabase.CreateFolder("Assets", "Prefabs");

        var go = new GameObject("UserMarker");
        go.transform.localScale = new Vector3(0.3f, 0.3f, 1f);

        var sr    = go.AddComponent<SpriteRenderer>();
        sr.sprite = circleSprite;
        sr.color  = new Color(0.18f, 0.52f, 0.89f, 1f);
        sr.sortingOrder = 1;    // Renders on top of room sprites

        go.AddComponent<UserMarker>();

        const string prefabPath = "Assets/Prefabs/UserMarker.prefab";
        var prefabAsset = PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
        Object.DestroyImmediate(go);

        Debug.Log($"[Phase4Setup] UserMarker prefab saved → {prefabPath}");
        return prefabAsset;
    }

    static void SetupCanvas(FloorPlanManager fpm)
    {
        var canvasGO = new GameObject("Canvas");
        var canvas   = canvasGO.AddComponent<Canvas>();
        canvas.renderMode   = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;

        var scaler = canvasGO.AddComponent<CanvasScaler>();
        scaler.uiScaleMode         = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080, 1920);

        canvasGO.AddComponent<GraphicRaycaster>();

        // RoomLabel — bold 36pt, anchored top-center
        var roomLabelGO = new GameObject("RoomLabel");
        roomLabelGO.transform.SetParent(canvasGO.transform, false);
        var roomTmp       = roomLabelGO.AddComponent<TextMeshProUGUI>();
        roomTmp.text      = "Locating...";
        roomTmp.fontSize  = 36;
        roomTmp.fontStyle = FontStyles.Bold;
        roomTmp.alignment = TextAlignmentOptions.Center;
        roomTmp.color     = Color.black;

        var roomRect              = roomLabelGO.GetComponent<RectTransform>();
        roomRect.anchorMin        = new Vector2(0f, 1f);
        roomRect.anchorMax        = new Vector2(1f, 1f);
        roomRect.pivot            = new Vector2(0.5f, 1f);
        roomRect.anchoredPosition = new Vector2(0f, -20f);
        roomRect.sizeDelta        = new Vector2(0f, 60f);

        // StatusLabel — 18pt, below RoomLabel
        var statusLabelGO = new GameObject("StatusLabel");
        statusLabelGO.transform.SetParent(canvasGO.transform, false);
        var statusTmp       = statusLabelGO.AddComponent<TextMeshProUGUI>();
        statusTmp.text      = "Scanning for beacons...";
        statusTmp.fontSize  = 18;
        statusTmp.alignment = TextAlignmentOptions.Center;
        statusTmp.color     = new Color(0.3f, 0.3f, 0.3f, 1f);

        var statusRect              = statusLabelGO.GetComponent<RectTransform>();
        statusRect.anchorMin        = new Vector2(0f, 1f);
        statusRect.anchorMax        = new Vector2(1f, 1f);
        statusRect.pivot            = new Vector2(0.5f, 1f);
        statusRect.anchoredPosition = new Vector2(0f, -90f);
        statusRect.sizeDelta        = new Vector2(0f, 40f);

        // statusLabel field removed from FloorPlanManager in the UI redesign —
        // the TMP label still exists in the scene for legacy compatibility but
        // is no longer driven by the manager. DebugPanelController owns status.
    }

    static void ConfigureCamera()
    {
        var cam = Camera.main;
        if (cam == null)
        {
            Debug.LogWarning("[Phase4Setup] No MainCamera — skipping camera config.");
            return;
        }
        cam.orthographic        = true;
        cam.orthographicSize    = 4f;
        cam.transform.position  = new Vector3(-0.5f, -0.25f, -10f);
        cam.backgroundColor     = new Color(0.96f, 0.96f, 0.96f, 1f);
        cam.clearFlags          = CameraClearFlags.SolidColor;
    }
}

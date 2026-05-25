using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using TMPro;
using System.IO;

/// One-shot editor tool — Tools > Indoor Nav > Setup BeaconAnchorFindingScene.
/// Creates the BeaconAnchorFindingScene from scratch: floor plan sprite, camera,
/// marker prefab, AnchorFinder manager, and the full UI panel — all wired.
public static class AnchorFinderSceneSetup
{
    // ── Config ─────────────────────────────────────────────────────────────
    const string FloorPlanTexPath = "Assets/UI/FloorPlan-Measurement.png";
    const string ScenePath        = "Assets/Scenes/BeaconAnchorFindingScene.unity";
    const string PrefabsFolder    = "Assets/Prefabs";
    const string MarkerPrefabPath = "Assets/Prefabs/ClickMarkerPrefab.prefab";

    const int    ImgWidthPx       = 1206;
    const int    ImgHeightPx      = 733;
    const float  FloorWidthM      = 42f;
    const float  FloorHeightM     = 28f;

    [MenuItem("Tools/Indoor Nav/Setup BeaconAnchorFindingScene")]
    public static void Run()
    {
        EnsureFolder("Assets/Scenes");
        EnsureFolder(PrefabsFolder);

        // 1. Reimport FloorPlan.png as Sprite with PPU = imgWidth / floorWidth.
        var floorSprite = PrepareFloorPlanSprite();
        if (floorSprite == null)
        {
            Debug.LogError("[AnchorFinderSetup] Failed to prepare FloorPlan sprite. Aborting.");
            return;
        }

        // 2. Ensure TMP Essentials are imported (font asset etc).
        EnsureTMPEssentials();

        // 3. Create the marker prefab (red circle + TMP label + ClickMarker component).
        GameObject markerPrefab = CreateOrUpdateMarkerPrefab();

        // 4. Create the empty scene at the target path and load it.
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // 5. Build the scene contents.
        var cam              = CreateCamera();
        var floorPlanGO      = CreateFloorPlanBackground(floorSprite);
        var (anchorFinderGO, anchorFinder) = CreateAnchorFinderManager(floorPlanGO, markerPrefab, cam);
        var ui               = CreateUI();
        WireUI(anchorFinder, ui);

        // 6. Save scene.
        EditorSceneManager.SaveScene(scene, ScenePath);
        Debug.Log($"[AnchorFinderSetup] Scene saved → {ScenePath}");
        Debug.Log("[AnchorFinderSetup] DONE. Press Play and click on the floor plan.");
    }

    // ── Helpers ────────────────────────────────────────────────────────────
    static void EnsureFolder(string folderPath)
    {
        if (!AssetDatabase.IsValidFolder(folderPath))
        {
            var parent = Path.GetDirectoryName(folderPath).Replace('\\', '/');
            var leaf   = Path.GetFileName(folderPath);
            if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }
    }

    static Sprite PrepareFloorPlanSprite()
    {
        var importer = AssetImporter.GetAtPath(FloorPlanTexPath) as TextureImporter;
        if (importer == null)
        {
            Debug.LogError($"[AnchorFinderSetup] Texture not found at {FloorPlanTexPath}");
            return null;
        }

        float ppu = (float)ImgWidthPx / FloorWidthM; // 1206/42 = 28.71

        bool dirty = false;
        if (importer.textureType != TextureImporterType.Sprite)
        {
            importer.textureType = TextureImporterType.Sprite; dirty = true;
        }
        if (importer.spriteImportMode != SpriteImportMode.Single)
        {
            importer.spriteImportMode = SpriteImportMode.Single; dirty = true;
        }
        if (!Mathf.Approximately(importer.spritePixelsPerUnit, ppu))
        {
            importer.spritePixelsPerUnit = ppu; dirty = true;
        }
        if (importer.filterMode != FilterMode.Bilinear)
        {
            importer.filterMode = FilterMode.Bilinear; dirty = true;
        }
        if (importer.textureCompression != TextureImporterCompression.Uncompressed)
        {
            importer.textureCompression = TextureImporterCompression.Uncompressed; dirty = true;
        }
        if (dirty)
        {
            importer.SaveAndReimport();
            Debug.Log($"[AnchorFinderSetup] Reimported FloorPlan.png as Sprite (PPU={ppu:F2}).");
        }

        return AssetDatabase.LoadAssetAtPath<Sprite>(FloorPlanTexPath);
    }

    static void EnsureTMPEssentials()
    {
        var defaultFont = TMP_Settings.defaultFontAsset;
        if (defaultFont == null)
        {
            // TMP Essentials not imported. Attempt to import the package from TMP's package folder.
            string essentials = "Packages/com.unity.ugui/Package Resources/TMP Essential Resources.unitypackage";
            if (File.Exists(essentials))
            {
                AssetDatabase.ImportPackage(essentials, false);
                Debug.Log("[AnchorFinderSetup] Imported TMP Essential Resources.");
            }
            else
            {
                Debug.LogWarning("[AnchorFinderSetup] TMP Essentials package not found. " +
                                 "Text may not render — run Window > TextMeshPro > Import TMP Essential Resources.");
            }
        }
    }

    static Sprite GetOrCreateCircleSprite()
    {
        // Try the built-in "Knob" UI sprite first.
        var knob = Resources.GetBuiltinResource<Sprite>("UI/Skin/Knob.psd");
        if (knob != null) return knob;

        // Fallback — generate a 64x64 red circle on demand and save as an asset so the prefab is stable.
        const string genPath = "Assets/Prefabs/GeneratedCircle.png";
        if (!File.Exists(genPath))
        {
            int size = 64;
            var tex  = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px   = new Color32[size * size];
            float r2 = (size / 2f - 1f) * (size / 2f - 1f);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = x - size / 2f + 0.5f;
                float dy = y - size / 2f + 0.5f;
                px[y * size + x] = (dx * dx + dy * dy) <= r2
                    ? new Color32(255, 255, 255, 255)
                    : new Color32(0, 0, 0, 0);
            }
            tex.SetPixels32(px); tex.Apply();
            File.WriteAllBytes(genPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(genPath, ImportAssetOptions.ForceUpdate);

            var imp = AssetImporter.GetAtPath(genPath) as TextureImporter;
            if (imp != null)
            {
                imp.textureType         = TextureImporterType.Sprite;
                imp.spriteImportMode    = SpriteImportMode.Single;
                imp.spritePixelsPerUnit = 64f;
                imp.alphaIsTransparency = true;
                imp.SaveAndReimport();
            }
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(genPath);
    }

    // ── Marker prefab ──────────────────────────────────────────────────────
    static GameObject CreateOrUpdateMarkerPrefab()
    {
        var circleSprite = GetOrCreateCircleSprite();

        // Build the prefab contents in a temporary GameObject.
        var root = new GameObject("ClickMarkerPrefab");
        root.transform.localScale = new Vector3(0.4f, 0.4f, 1f);

        var sr = root.AddComponent<SpriteRenderer>();
        sr.sprite        = circleSprite;
        sr.color         = Color.red;
        sr.sortingOrder  = 10;

        // 3D TextMeshPro label child.
        var label = new GameObject("Label");
        label.transform.SetParent(root.transform, false);
        label.transform.localPosition = new Vector3(0f, 0.6f, 0f);
        // Scale up to compensate for parent's 0.4 downscale so text reads at ~0.3 effective size.
        label.transform.localScale    = new Vector3(2.5f, 2.5f, 1f);

        var tmp = label.AddComponent<TextMeshPro>();
        tmp.text         = "#?\nPixel: (?, ?)\nReal:  (?, ?)";
        tmp.fontSize     = 0.3f;
        tmp.alignment    = TextAlignmentOptions.Center;
        tmp.color        = Color.white;
        tmp.outlineColor = Color.black;
        tmp.outlineWidth = 0.2f;
        // Mesh sorting: render above the floor plan sprite.
        var labelMR = label.GetComponent<MeshRenderer>();
        if (labelMR != null) labelMR.sortingOrder = 11;

        var cm = root.AddComponent<ClickMarker>();
        cm.markerSprite = sr;
        cm.labelText    = tmp;

        // Save as prefab and clean up the temp instance.
        var savedPrefab = PrefabUtility.SaveAsPrefabAsset(root, MarkerPrefabPath);
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();
        Debug.Log($"[AnchorFinderSetup] Marker prefab saved → {MarkerPrefabPath}");
        return savedPrefab;
    }

    // ── Scene objects ──────────────────────────────────────────────────────
    static Camera CreateCamera()
    {
        var camGO = new GameObject("Main Camera");
        camGO.tag = "MainCamera";
        camGO.transform.position = new Vector3(21f, 14f, -10f);

        var cam = camGO.AddComponent<Camera>();
        cam.orthographic       = true;
        cam.orthographicSize   = 16f;
        cam.clearFlags         = CameraClearFlags.SolidColor;
        cam.backgroundColor    = new Color(0.12f, 0.12f, 0.14f, 1f);
        cam.nearClipPlane      = 0.3f;
        cam.farClipPlane       = 1000f;

        camGO.AddComponent<AudioListener>();
        return cam;
    }

    static GameObject CreateFloorPlanBackground(Sprite floorSprite)
    {
        var go = new GameObject("FloorPlanBackground");
        go.transform.position   = new Vector3(21f, 14f, 0.1f);
        go.transform.localScale = Vector3.one;

        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite       = floorSprite;
        sr.sortingOrder = 0;
        return go;
    }

    static (GameObject, AnchorFinder) CreateAnchorFinderManager(
        GameObject floorPlanGO, GameObject markerPrefab, Camera cam)
    {
        var go = new GameObject("AnchorFinderManager");
        var af = go.AddComponent<AnchorFinder>();
        af.floorPlanSprite    = floorPlanGO.GetComponent<SpriteRenderer>();
        af.imageWidthPixels   = ImgWidthPx;
        af.imageHeightPixels  = ImgHeightPx;
        af.floorWidthMetres   = FloorWidthM;
        af.floorHeightMetres  = FloorHeightM;
        af.markerPrefab       = markerPrefab;
        af.mainCamera         = cam;
        return (go, af);
    }

    // ── UI panel ───────────────────────────────────────────────────────────
    class UIRefs
    {
        public TextMeshProUGUI latestPixel, latestMetres, markerCount, history;
        public Button copyLast, copyAll;
    }

    static UIRefs CreateUI()
    {
        // EventSystem
        var es = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

        // Canvas
        var canvasGO = new GameObject("Canvas",
            typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas         = canvasGO.GetComponent<Canvas>();
        canvas.renderMode  = RenderMode.ScreenSpaceOverlay;
        var scaler         = canvasGO.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);

        // InfoPanel anchored top-right
        var panelGO = CreateUIObject("InfoPanel", canvasGO.transform);
        var panelRT = panelGO.GetComponent<RectTransform>();
        panelRT.anchorMin = new Vector2(1f, 1f);
        panelRT.anchorMax = new Vector2(1f, 1f);
        panelRT.pivot     = new Vector2(1f, 1f);
        panelRT.anchoredPosition = new Vector2(-20f, -20f);
        panelRT.sizeDelta = new Vector2(420f, 600f);
        var panelImg = panelGO.AddComponent<Image>();
        panelImg.color = new Color(0f, 0f, 0f, 0.7f);

        // Vertical layout for the text rows
        var layout = panelGO.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(14, 14, 14, 14);
        layout.spacing = 8f;
        layout.childAlignment = TextAnchor.UpperLeft;
        layout.childControlWidth  = true;
        layout.childControlHeight = false;
        layout.childForceExpandWidth  = true;
        layout.childForceExpandHeight = false;

        // Helper local
        var refs = new UIRefs();
        refs.latestPixel  = AddText(panelGO.transform, "LatestPixel",   "Pixel: (click to set)",   22, FontStyles.Normal);
        refs.latestMetres = AddText(panelGO.transform, "LatestMetres",  "Real (m): (click to set)", 22, FontStyles.Normal);
        refs.markerCount  = AddText(panelGO.transform, "MarkerCount",   "Markers: 0",              20, FontStyles.Normal);
        AddText(panelGO.transform, "Title",         "ANCHOR FINDER TOOL", 24, FontStyles.Bold).transform.SetAsFirstSibling();
        AddText(panelGO.transform, "Instructions",
            "Left click  = add marker\n" +
            "Right click = remove last\n" +
            "C key       = clear all",
            16, FontStyles.Italic);

        refs.history = AddText(panelGO.transform, "History", "History:", 14, FontStyles.Normal);

        // Buttons
        refs.copyLast = AddButton(panelGO.transform, "CopyLastButton", "Copy Last to Clipboard");
        refs.copyAll  = AddButton(panelGO.transform, "CopyAllButton",  "Copy All to Clipboard");

        return refs;
    }

    static GameObject CreateUIObject(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go;
    }

    static TextMeshProUGUI AddText(Transform parent, string name, string text, int fontSize, FontStyles style)
    {
        var go = CreateUIObject(name, parent);
        var le = go.AddComponent<LayoutElement>();
        le.minHeight = fontSize + 6f;
        var tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.text      = text;
        tmp.fontSize  = fontSize;
        tmp.color     = Color.white;
        tmp.fontStyle = style;
        tmp.alignment = TextAlignmentOptions.TopLeft;
        tmp.enableWordWrapping = true;
        return tmp;
    }

    static Button AddButton(Transform parent, string name, string label)
    {
        var go = CreateUIObject(name, parent);
        var le = go.AddComponent<LayoutElement>();
        le.minHeight = 44f;
        var img = go.AddComponent<Image>();
        img.color = new Color(0.25f, 0.5f, 0.8f, 1f);
        var btn = go.AddComponent<Button>();
        btn.targetGraphic = img;

        var txtGO = CreateUIObject("Text", go.transform);
        var trt = txtGO.GetComponent<RectTransform>();
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.offsetMin = Vector2.zero;
        trt.offsetMax = Vector2.zero;
        var tmp = txtGO.AddComponent<TextMeshProUGUI>();
        tmp.text      = label;
        tmp.fontSize  = 18;
        tmp.color     = Color.white;
        tmp.alignment = TextAlignmentOptions.Center;
        return btn;
    }

    static void WireUI(AnchorFinder af, UIRefs ui)
    {
        af.latestPixelText  = ui.latestPixel;
        af.latestMetresText = ui.latestMetres;
        af.markerCountText  = ui.markerCount;
        af.historyText      = ui.history;

        // Wire button OnClick via UnityEvent persistent listeners
        UnityEditor.Events.UnityEventTools.AddPersistentListener(
            ui.copyLast.onClick, af.CopyLastToClipboard);
        UnityEditor.Events.UnityEventTools.AddPersistentListener(
            ui.copyAll.onClick,  af.CopyAllToClipboard);
    }
}

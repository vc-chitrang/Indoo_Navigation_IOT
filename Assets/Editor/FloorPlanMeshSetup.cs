using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.IO;

/// One-shot editor tool — Tools > Indoor Nav > Setup Floor Plan Mesh.
/// Creates a 3D Plane that displays Assets/UI/FloorPlan.png on it.
/// Plane scale matches the source image's 1206x733 aspect ratio.
public static class FloorPlanMeshSetup
{
    const string FloorPlanTexPath  = "Assets/UI/FloorPlan.png";
    const string MaterialPath      = "Assets/Materials/FloorPlanMaterial.mat";
    const float  ImageWidthPx      = 1206f;
    const float  ImageHeightPx     = 733f;
    const float  TargetWidthUnits  = 12f;   // Final plane width in world units

    [MenuItem("Tools/Indoor Nav/Setup Floor Plan Mesh")]
    public static void SetupFloorPlanMesh()
    {
        // 1. Make the texture usable for materials (Default type, not Sprite).
        var importer = AssetImporter.GetAtPath(FloorPlanTexPath) as TextureImporter;
        if (importer == null)
        {
            Debug.LogError($"[FloorPlanMesh] Texture not found at {FloorPlanTexPath}");
            return;
        }
        if (importer.textureType != TextureImporterType.Default)
        {
            importer.textureType = TextureImporterType.Default;
            importer.SaveAndReimport();
            Debug.Log("[FloorPlanMesh] Reimported FloorPlan.png as Default texture type.");
        }

        var floorTex = AssetDatabase.LoadAssetAtPath<Texture2D>(FloorPlanTexPath);
        if (floorTex == null)
        {
            Debug.LogError("[FloorPlanMesh] Failed to load FloorPlan texture.");
            return;
        }

        // 2. Create or update material using URP/Unlit (URP project).
        if (!Directory.Exists("Assets/Materials"))
            AssetDatabase.CreateFolder("Assets", "Materials");

        var shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null)
        {
            Debug.LogWarning("[FloorPlanMesh] URP/Unlit shader not found — falling back to Standard.");
            shader = Shader.Find("Standard");
        }

        var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, MaterialPath);
        }
        else
        {
            mat.shader = shader;
        }

        // URP/Unlit uses "_BaseMap"; Standard uses "_MainTex". Set both for safety.
        if (mat.HasProperty("_BaseMap"))  mat.SetTexture("_BaseMap",  floorTex);
        if (mat.HasProperty("_MainTex"))  mat.SetTexture("_MainTex",  floorTex);
        mat.mainTexture = floorTex;

        EditorUtility.SetDirty(mat);
        AssetDatabase.SaveAssets();
        Debug.Log($"[FloorPlanMesh] Material ready → {MaterialPath} (shader: {shader.name})");

        // 3. Remove any existing plane from a previous run.
        var existing = GameObject.Find("FloorPlanPlane");
        if (existing != null) Object.DestroyImmediate(existing);

        // 4. Create the Plane primitive (default 10x10 units lying on XZ plane).
        var plane    = GameObject.CreatePrimitive(PrimitiveType.Plane);
        plane.name   = "FloorPlanPlane";

        // Scale to match image aspect ratio. Plane is 10 units per axis at scale 1,
        // so scaleX * 10 = width, scaleZ * 10 = height in world units.
        float widthUnits  = TargetWidthUnits;
        float heightUnits = widthUnits * (ImageHeightPx / ImageWidthPx);
        plane.transform.localScale = new Vector3(widthUnits / 10f, 1f, heightUnits / 10f);
        plane.transform.position   = Vector3.zero;

        // Remove the default collider — not needed for a display surface.
        var col = plane.GetComponent<Collider>();
        if (col != null) Object.DestroyImmediate(col);

        // 5. Assign the material.
        plane.GetComponent<MeshRenderer>().sharedMaterial = mat;

        // 6. Persist.
        EditorSceneManager.MarkSceneDirty(
            UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();

        Debug.Log($"[FloorPlanMesh] Done — Plane {widthUnits:F2} x {heightUnits:F2} units created.");
    }
}

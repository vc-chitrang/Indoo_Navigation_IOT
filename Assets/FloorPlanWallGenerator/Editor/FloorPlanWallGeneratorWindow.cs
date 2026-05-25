using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace FloorPlanWallGen
{
    public class FloorPlanWallGeneratorWindow : EditorWindow
    {
        // Known real-world width of the floor plan in metres
        private const float KnownPlanWidthMetres = 13.16f;
        private const string RootName = "GeneratedWalls";

        private Sprite _sprite;
        private float _wallHeight = 1.5f;
        private float _wallThickness = 0.15f;
        private int _darkThreshold = 80;
        private float _minWallLength = 0.05f;
        private float _pixelsPerMetre = 0f;   // 0 = auto
        private bool _overridePPM = false;

        private string _status = "Assign a floor plan sprite to begin.";
        private List<WallSegment> _previewSegments;

        [MenuItem("Window/Floor Plan/Wall Generator")]
        public static void ShowWindow()
        {
            var win = GetWindow<FloorPlanWallGeneratorWindow>("Wall Generator");
            win.minSize = new Vector2(340, 280);
        }

        private void OnGUI()
        {
            GUILayout.Label("Floor Plan Wall Generator", EditorStyles.boldLabel);
            EditorGUILayout.Space(4);

            // ── Sprite field ──────────────────────────────────────────────
            _sprite = (Sprite)EditorGUILayout.ObjectField(
                "Floor Plan Sprite", _sprite, typeof(Sprite), false);

            // ── Parameters ───────────────────────────────────────────────
            _wallHeight     = EditorGUILayout.FloatField("Wall Height (m)", _wallHeight);
            _wallThickness  = EditorGUILayout.FloatField("Wall Thickness (m)", _wallThickness);
            _darkThreshold  = EditorGUILayout.IntSlider("Pixel Dark Threshold", _darkThreshold, 0, 255);
            _minWallLength  = EditorGUILayout.FloatField("Min Wall Length (m)", _minWallLength);

            _overridePPM = EditorGUILayout.Toggle("Override Pixels/Metre", _overridePPM);
            if (_overridePPM)
                _pixelsPerMetre = EditorGUILayout.FloatField("Pixels Per Metre", _pixelsPerMetre);
            else
            {
                float auto = _sprite != null
                    ? _sprite.texture.width / KnownPlanWidthMetres
                    : 0f;
                EditorGUI.BeginDisabledGroup(true);
                EditorGUILayout.FloatField("Pixels Per Metre (auto)", auto);
                EditorGUI.EndDisabledGroup();
            }

            EditorGUILayout.Space(6);

            // ── Readable check ────────────────────────────────────────────
            if (_sprite != null)
            {
                Texture2D tex = _sprite.texture;
                if (!tex.isReadable)
                {
                    EditorGUILayout.HelpBox(
                        "Texture is not readable. Click 'Fix Import Settings' to enable Read/Write.",
                        MessageType.Error);

                    if (GUILayout.Button("Fix Import Settings"))
                        FixTextureImport(tex);

                    return; // Don't draw action buttons until fixed
                }
            }

            // ── Action buttons ────────────────────────────────────────────
            EditorGUILayout.BeginHorizontal();

            EditorGUI.BeginDisabledGroup(_sprite == null);

            if (GUILayout.Button("Preview Edges"))
                PreviewEdges();

            if (GUILayout.Button("Generate Walls"))
                GenerateWalls();

            EditorGUI.EndDisabledGroup();

            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(4);
            EditorGUILayout.HelpBox(_status, MessageType.None);
        }

        // ── Preview (Gizmos drawn in OnDrawGizmosSelected via SceneView) ──
        private void PreviewEdges()
        {
            _previewSegments = RunAnalyzer();
            if (_previewSegments == null) return;

            _status = $"Preview: {_previewSegments.Count} wall segments detected. Check Scene View.";
            SceneView.duringSceneGui -= DrawPreviewGizmos;
            SceneView.duringSceneGui += DrawPreviewGizmos;
            SceneView.RepaintAll();
        }

        private void DrawPreviewGizmos(SceneView sv)
        {
            if (_previewSegments == null) return;

            Handles.color = Color.magenta;
            float halfH = _wallHeight * 0.5f;

            foreach (var seg in _previewSegments)
            {
                Vector3 start = seg.StartWorld + Vector3.up * halfH;
                Vector3 end   = seg.EndWorld   + Vector3.up * halfH;
                Handles.DrawLine(start, end, 2f);
            }
        }

        // ── Generate ──────────────────────────────────────────────────────
        private void GenerateWalls()
        {
            // Remove any previous preview gizmos
            SceneView.duringSceneGui -= DrawPreviewGizmos;
            _previewSegments = null;

            List<WallSegment> segments = RunAnalyzer();
            if (segments == null) return;

            // Clear or create root
            GameObject existingRoot = GameObject.Find(RootName);
            if (existingRoot != null)
            {
                Undo.DestroyObjectImmediate(existingRoot);
            }

            GameObject root = new GameObject(RootName);
            Undo.RegisterCreatedObjectUndo(root, "Generate Walls");

            Material wallMat = new Material(Shader.Find("Standard"))
            {
                color = new Color(0.55f, 0.35f, 0.15f)
            };

            foreach (WallSegment seg in segments)
            {
                Vector3 mid = (seg.StartWorld + seg.EndWorld) * 0.5f + Vector3.up * (_wallHeight * 0.5f);

                GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Undo.RegisterCreatedObjectUndo(wall, "Generate Walls");

                wall.name = seg.Orientation == WallOrientation.Horizontal ? "Wall_H" : "Wall_V";
                wall.transform.SetParent(root.transform, true);
                wall.transform.position = mid;

                wall.transform.localScale = seg.Orientation == WallOrientation.Horizontal
                    ? new Vector3(seg.LengthMetres, _wallHeight, _wallThickness)
                    : new Vector3(_wallThickness, _wallHeight, seg.LengthMetres);

                wall.GetComponent<MeshRenderer>().sharedMaterial = wallMat;
            }

            _status = $"Done — {segments.Count} walls generated under '{RootName}'.";
            Debug.Log($"[FloorPlanWallGenerator] Generated {segments.Count} wall cubes.");
        }

        // ── Shared analyzer call ──────────────────────────────────────────
        private List<WallSegment> RunAnalyzer()
        {
            if (_sprite == null)
            {
                _status = "No sprite assigned.";
                return null;
            }

            Texture2D tex = _sprite.texture;
            if (!tex.isReadable)
            {
                _status = "Texture not readable — click 'Fix Import Settings'.";
                return null;
            }

            float ppm = _overridePPM && _pixelsPerMetre > 0f
                ? _pixelsPerMetre
                : tex.width / KnownPlanWidthMetres;

            _status = "Analyzing…";
            Repaint();

            List<WallSegment> segments = FloorPlanTextureAnalyzer.Analyze(
                tex, ppm, _darkThreshold, _minWallLength);

            return segments;
        }

        // ── Texture import fix ────────────────────────────────────────────
        private static void FixTextureImport(Texture2D tex)
        {
            string path = AssetDatabase.GetAssetPath(tex);
            if (string.IsNullOrEmpty(path)) return;

            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) return;

            importer.isReadable = true;
            importer.textureType = TextureImporterType.Sprite;
            EditorUtility.SetDirty(importer);
            importer.SaveAndReimport();

            Debug.Log($"[FloorPlanWallGenerator] Fixed import settings for {path}");
        }

        private void OnDestroy()
        {
            SceneView.duringSceneGui -= DrawPreviewGizmos;
        }
    }
}

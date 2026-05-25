using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;     // New Input System
using TMPro;
using System.Collections.Generic;

/// Main controller for the BeaconAnchorFindingScene.
/// Attach to a manager GameObject in the scene.
///
/// Workflow:
///   1. User clicks anywhere on the floor plan
///   2. Click position (screen coords) -> world coords -> pixel coords on image -> metres
///   3. A marker is spawned at the click position with label showing both
///   4. Latest values shown in UI panel
///   5. User can copy values manually, or click "Copy Last" button
public class AnchorFinder : MonoBehaviour
{
    [Header("Floor Plan Image (in scene)")]
    [Tooltip("The SpriteRenderer showing the floor plan in the scene")]
    public SpriteRenderer floorPlanSprite;

    [Header("Floor Plan Dimensions")]
    [Tooltip("Width of the floor plan image in pixels")]
    public int imageWidthPixels = 1206;

    [Tooltip("Height of the floor plan image in pixels")]
    public int imageHeightPixels = 733;

    [Tooltip("Real-world width of the floor plan in metres")]
    public float floorWidthMetres = 42f;

    [Tooltip("Real-world height of the floor plan in metres")]
    public float floorHeightMetres = 28f;

    [Header("Marker Prefab")]
    [Tooltip("Prefab spawned at each click. Must have ClickMarker component.")]
    public GameObject markerPrefab;

    [Header("UI Output")]
    public TextMeshProUGUI latestPixelText;
    public TextMeshProUGUI latestMetresText;
    public TextMeshProUGUI markerCountText;
    public TextMeshProUGUI historyText;

    [Header("Camera")]
    public Camera mainCamera;

    // Internal state
    private List<MarkerData> markers = new List<MarkerData>();
    private MarkerData lastMarker = null;

    void Start()
    {
        if (mainCamera == null) mainCamera = Camera.main;

        UpdateUI();
        Debug.Log("[AnchorFinder] Ready. Click anywhere on the floor plan to mark a point.");
        Debug.Log($"[AnchorFinder] Floor: {floorWidthMetres}m x {floorHeightMetres}m");
        Debug.Log($"[AnchorFinder] Image: {imageWidthPixels} x {imageHeightPixels} pixels");
    }

    void Update()
    {
        var mouse    = Mouse.current;
        var keyboard = Keyboard.current;
        if (mouse == null) return;          // No mouse device connected

        // Left mouse click = add marker
        if (mouse.leftButton.wasPressedThisFrame)
            HandleClick();

        // Right mouse click = remove last marker
        if (mouse.rightButton.wasPressedThisFrame)
            RemoveLastMarker();

        // 'C' key = clear all markers
        if (keyboard != null && keyboard.cKey.wasPressedThisFrame)
            ClearAllMarkers();
    }

    private void HandleClick()
    {
        // Ignore clicks on UI
        if (UnityEngine.EventSystems.EventSystem.current != null &&
            UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject())
            return;

        // New Input System: read mouse position as Vector2, then convert to world
        Vector2 screenPos  = Mouse.current.position.ReadValue();
        Vector3 mouseWorld = mainCamera.ScreenToWorldPoint(new Vector3(screenPos.x, screenPos.y, 0f));
        mouseWorld.z = 0f;

        // Convert world -> pixel position on the floor plan image
        if (!WorldToPixel(mouseWorld, out Vector2 pixelPos))
        {
            Debug.LogWarning("[AnchorFinder] Click was outside the floor plan area.");
            return;
        }

        // Convert pixel -> metres using the formula
        Vector2 metresPos = PixelToMetres(pixelPos);

        // Spawn marker
        SpawnMarker(mouseWorld, pixelPos, metresPos);
    }


    private bool WorldToPixel(Vector3 worldPos, out Vector2 pixelPos)
    {
        pixelPos = Vector2.zero;
        if (floorPlanSprite == null) return false;

        Bounds b = floorPlanSprite.bounds;

        // Reject clicks outside the sprite bounds
        if (worldPos.x < b.min.x || worldPos.x > b.max.x ||
            worldPos.y < b.min.y || worldPos.y > b.max.y)
            return false;

        // Normalize click position within sprite (0..1 on each axis)
        float normX = (worldPos.x - b.min.x) / b.size.x;
        float normY = (worldPos.y - b.min.y) / b.size.y;

        // Image pixels: X increases right (matches world)
        // Image pixels: Y increases DOWN (opposite of world) — flip
        pixelPos.x = normX * imageWidthPixels;
        pixelPos.y = (1f - normY) * imageHeightPixels;
        return true;
    }

    private Vector2 PixelToMetres(Vector2 pixelPos)
    {
        // The core formula. Y is flipped: image Y goes down, world Y goes up.
        float realX = (pixelPos.x / imageWidthPixels) * floorWidthMetres;
        float realY = ((imageHeightPixels - pixelPos.y) / imageHeightPixels) * floorHeightMetres;
        return new Vector2(realX, realY);
    }

    private void SpawnMarker(Vector3 worldPos, Vector2 pixelPos, Vector2 metresPos)
    {
        int index = markers.Count + 1;

        // Spawn marker prefab at world position
        GameObject markerObj = Instantiate(markerPrefab, worldPos, Quaternion.identity);
        markerObj.name = $"Marker_{index}";

        // Configure the marker
        ClickMarker mk = markerObj.GetComponent<ClickMarker>();
        if (mk != null) mk.SetMarker(index, metresPos, pixelPos);

        // Store data
        MarkerData data = new MarkerData
        {
            index     = index,
            pixelPos  = pixelPos,
            metresPos = metresPos,
            visual    = markerObj,
            label     = $"Marker_{index}"
        };
        markers.Add(data);
        lastMarker = data;

        // Log to console — easy to copy values from Unity Console
        Debug.Log(
            $"[AnchorFinder] Marker #{index} placed:\n" +
            $"  Pixel:  ({pixelPos.x:F0}, {pixelPos.y:F0})\n" +
            $"  Metres: ({metresPos.x:F2}, {metresPos.y:F2})"
        );

        UpdateUI();
    }

    public void RemoveLastMarker()
    {
        if (markers.Count == 0) return;
        MarkerData last = markers[markers.Count - 1];
        if (last.visual != null) Destroy(last.visual);
        markers.RemoveAt(markers.Count - 1);
        lastMarker = markers.Count > 0 ? markers[markers.Count - 1] : null;
        UpdateUI();
        Debug.Log("[AnchorFinder] Last marker removed.");
    }

    public void ClearAllMarkers()
    {
        foreach (var m in markers)
            if (m.visual != null) Destroy(m.visual);
        markers.Clear();
        lastMarker = null;
        UpdateUI();
        Debug.Log("[AnchorFinder] All markers cleared.");
    }

    /// Public method — wire to a UI "Copy Last" button
    public void CopyLastToClipboard()
    {
        if (lastMarker == null) return;
        string copyText =
            $"realWorldX = {lastMarker.metresPos.x:F2};\n" +
            $"realWorldY = {lastMarker.metresPos.y:F2};";
        GUIUtility.systemCopyBuffer = copyText;
        Debug.Log($"[AnchorFinder] Copied to clipboard:\n{copyText}");
    }

    /// Public method — wire to a UI "Copy All" button
    public void CopyAllToClipboard()
    {
        if (markers.Count == 0) return;
        var sb = new System.Text.StringBuilder();
        foreach (var m in markers)
        {
            sb.AppendLine($"// {m.label}");
            sb.AppendLine($"realWorldX = {m.metresPos.x:F2};");
            sb.AppendLine($"realWorldY = {m.metresPos.y:F2};");
            sb.AppendLine();
        }
        GUIUtility.systemCopyBuffer = sb.ToString();
        Debug.Log($"[AnchorFinder] Copied all {markers.Count} markers to clipboard.");
    }

    private void UpdateUI()
    {
        if (markerCountText != null)
            markerCountText.text = $"Markers: {markers.Count}";

        if (lastMarker != null)
        {
            if (latestPixelText != null)
                latestPixelText.text =
                    $"Pixel: ({lastMarker.pixelPos.x:F0}, {lastMarker.pixelPos.y:F0})";

            if (latestMetresText != null)
                latestMetresText.text =
                    $"Real (m): X={lastMarker.metresPos.x:F2}  Y={lastMarker.metresPos.y:F2}";
        }
        else
        {
            if (latestPixelText  != null) latestPixelText.text  = "Pixel: (click to set)";
            if (latestMetresText != null) latestMetresText.text = "Real (m): (click to set)";
        }

        if (historyText != null)
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("History:");
            foreach (var m in markers)
            {
                sb.AppendLine(
                    $"#{m.index}  px({m.pixelPos.x:F0},{m.pixelPos.y:F0})  " +
                    $"m({m.metresPos.x:F2},{m.metresPos.y:F2})"
                );
            }
            historyText.text = sb.ToString();
        }
    }
}

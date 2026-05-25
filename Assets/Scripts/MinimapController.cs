using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Controls the minimap display.
/// Keeps a second orthographic camera focused on the floor plan,
/// rendering to a RenderTexture displayed in a 512×512 UI panel.
///
/// The minimap camera always keeps the user marker (blue dot) centred.
/// </summary>
public class MinimapController : MonoBehaviour
{
    [Header("Minimap Camera")]
    [Tooltip("A second orthographic camera used ONLY for minimap rendering")]
    public Camera minimapCamera;

    [Header("Minimap Display")]
    [Tooltip("RawImage in a UI panel that shows the minimap RenderTexture")]
    public RawImage minimapDisplay;

    [Header("Player Tracking")]
    [Tooltip("The user marker GameObject (blue dot)")]
    public GameObject playerMarker;

    [Header("Minimap Settings")]
    [Tooltip("Size of the visible area in the minimap (in metres)")]
    [Range(10f, 50f)]
    public float minimapViewSize = 25f;

    [Tooltip("Offset from player position where minimap camera looks")]
    public Vector3 cameraOffset = new Vector3(0f, 0f, -10f);

    private void LateUpdate()
    {
        // Auto-discover the UserMarker the first time FloorPlanManager spawns it.
        // GameObject.Find is called every frame while null, but returns quickly
        // (< 0.1 ms) until the marker exists; cached afterwards so no ongoing cost.
        if (playerMarker == null)
            playerMarker = GameObject.Find("UserMarker");

        if (playerMarker == null || minimapCamera == null) return;

        // Keep the minimap camera directly above the player marker so the blue dot
        // always appears at the exact centre of the minimap RenderTexture.
        minimapCamera.transform.position = playerMarker.transform.position + cameraOffset;

        // orthographicSize = half-height of the visible area in world units (metres).
        // Aspect of the 512×512 RT is 1 so half-width == half-height == viewSize*0.5.
        minimapCamera.orthographicSize = minimapViewSize * 0.5f;
    }
}

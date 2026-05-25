using UnityEngine;

/// <summary>
/// Attach to each beacon anchor GameObject in the scene.
/// Set realWorldX/Y to the position found via BeaconAnchorFindingScene tool.
/// Transform Position auto-syncs to those metre values.
///
/// The beacon's real-world position in metres (measured from bottom-left origin).
/// These values come directly from the pixel-to-metres conversion in the tool.
/// </summary>
public class BeaconAnchor : MonoBehaviour
{
    [Header("Beacon Identity")]
    [Tooltip("Must match ESP32 beacon ID exactly: BEACON_A, BEACON_B, BEACON_C")]
    public string beaconId;

    [Tooltip("Human-readable room label: Bedroom, Kitchen, Hall, etc")]
    public string roomName;

    [Header("Real World Position (metres from floor plan bottom-left origin)")]
    [Tooltip("From BeaconAnchorFindingScene: click beacon, copy X value")]
    public float realWorldX;

    [Tooltip("From BeaconAnchorFindingScene: click beacon, copy Y value")]
    public float realWorldY;

    [Header("Signal Calibration")]
    [Tooltip(
        "RSSI measured at exactly 1 metre from THIS beacon (dBm).\n" +
        "How to calibrate: hold phone 1 m from beacon → read RSSI in Kotlin app → enter here.\n" +
        "Each beacon can differ by ±3–6 dBm depending on PCB antenna quality.\n" +
        "Default -59 is a reasonable starting point.")]
    public int txPowerAt1m = -59;

    [Header("Debug Visualisation")]
    public bool  showGizmo   = true;
    public Color gizmoColor  = Color.cyan;
    public float gizmoRadius = 0.3f;

    void OnValidate()
    {
        // Auto-sync Transform position to real-world metre values.
        // This fires when you type into realWorldX/Y in the Inspector.
        transform.position = new Vector3(realWorldX, realWorldY, 0f);
    }

    /// <summary>
    /// Right-click the BeaconAnchor component header → "Update Real World Position"
    /// Reads the current Transform position and writes it back into realWorldX/Y.
    /// Use this after dragging the anchor to a new spot on the floor plan.
    /// </summary>
    [ContextMenu("Update Real World Position")]
    void UpdateRealWorldPosition()
    {
        realWorldX = transform.position.x;
        realWorldY = transform.position.y;

#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(this);
        UnityEditor.SceneManagement.EditorSceneManager.SaveOpenScenes();
        Debug.Log($"[BeaconAnchor] {beaconId} updated → realWorldX={realWorldX:F3}  realWorldY={realWorldY:F3}  (scene saved)");
#endif
    }

    void OnDrawGizmos()
    {
        if (!showGizmo) return;
        Gizmos.color = gizmoColor;
        Gizmos.DrawWireSphere(transform.position, gizmoRadius);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawSphere(transform.position, gizmoRadius * 0.5f);
    }
}

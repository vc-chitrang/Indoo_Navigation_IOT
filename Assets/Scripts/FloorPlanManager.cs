using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// Main manager for the floor plan scene.
/// Drives positioning of the blue dot user marker via trilateration.
///
/// Responsibilities:
///   • Receive beacon readings (beaconId, RSSI) from BLEBridge
///   • Convert RSSI → distance per calibrated anchor (txPowerAt1m)
///   • Track per-beacon staleness so trilateration only uses fresh data
///   • Block position updates until 3 fresh beacons are active
///   • Move the UserMarker (snap for instant response — Kalman already smooths)
///
/// Public state for the new UI controllers:
///   ActiveBeaconCount         — beacons whose last reading is within freshness window
///   IsReadyForPositioning     — true when 3 fresh beacons exist
///   GetActiveBeaconSnapshots()— sorted (nearest first) snapshot for DebugPanel
///
/// Attach to a GameObject named "FloorPlanManager" in the scene.
/// </summary>
public class FloorPlanManager : MonoBehaviour
{
    [Header("Beacon Anchors")]
    [Tooltip("Drag all BeaconAnchor GameObjects from the scene here")]
    public BeaconAnchor[] beaconAnchors;

    [Header("Coordinate Mapper")]
    public CoordinateMapper coordinateMapper;

    [Header("User Marker")]
    [Tooltip("Prefab: a GameObject with SpriteRenderer (blue dot) and UserMarker component")]
    public GameObject userMarkerPrefab;

    [Tooltip("How fast the marker moves toward the target (units/sec). " +
             "Set high (20+) for instant response — Kalman + trilateration already smooth.")]
    public float markerMoveSpeed = 20f;

    [Header("Staleness")]
    [Tooltip("Beacon is considered fresh while its last reading is within this many seconds. " +
             "After this, it is excluded from trilateration and from the debug panel.")]
    public float beaconFreshnessSeconds = 3f;

    [Tooltip("Number of fresh beacons required before the position is updated and the " +
             "Waiting-for-beacons overlay is hidden.")]
    public int requiredBeaconCount = 3;

    // ── Internal state ────────────────────────────────────────────────────

    private Dictionary<string, BeaconAnchor> anchorByBeaconId = new();

    // Per-beacon state (key = beaconId).
    private readonly Dictionary<string, float> latestDistances   = new();
    private readonly Dictionary<string, int>   latestRssi        = new();
    private readonly Dictionary<string, float> latestUpdateTime  = new();   // Time.time of last reading
    private readonly Dictionary<string, float> updateIntervalSec = new();   // gap between last 2 readings

    private GameObject userMarker;
    private Vector3    markerTargetPosition;
    private bool       markerInitialised = false;

    // ── Public surface for new UI controllers ────────────────────────────────

    /// <summary>Snapshot of a single beacon for diagnostic UI. Read-only.</summary>
    public struct BeaconSnapshot
    {
        public string beaconId;
        public string roomName;
        public int    rssi;
        public float  distanceMetres;
        public float  ageSeconds;          // time since last reading
        public float  updateIntervalSec;   // gap between previous two readings
        public bool   isFresh;
    }

    /// <summary>How many beacons are currently fresh (within freshnessThreshold).</summary>
    public int ActiveBeaconCount { get; private set; }

    /// <summary>True when there are enough fresh beacons for trilateration.</summary>
    public bool IsReadyForPositioning => ActiveBeaconCount >= requiredBeaconCount;

    /// <summary>
    /// All known beacons (fresh or stale), sorted nearest-first by distance.
    /// Used by DebugPanelController to render the live list.
    /// </summary>
    public List<BeaconSnapshot> GetBeaconSnapshots()
    {
        var now  = Time.time;
        var list = new List<BeaconSnapshot>(latestDistances.Count);
        foreach (var kv in latestDistances)
        {
            string id    = kv.Key;
            float  dist  = kv.Value;
            float  last  = latestUpdateTime.TryGetValue(id, out float t) ? t : 0f;
            float  age   = now - last;

            anchorByBeaconId.TryGetValue(id, out BeaconAnchor anchor);
            list.Add(new BeaconSnapshot
            {
                beaconId          = id,
                roomName          = anchor != null ? anchor.roomName : "?",
                rssi              = latestRssi.TryGetValue(id, out int r) ? r : 0,
                distanceMetres    = dist,
                ageSeconds        = age,
                updateIntervalSec = updateIntervalSec.TryGetValue(id, out float iv) ? iv : 0f,
                isFresh           = age <= beaconFreshnessSeconds
            });
        }
        list.Sort((a, b) => a.distanceMetres.CompareTo(b.distanceMetres));
        return list;
    }

    /// <summary>How many *expected* beacons (from the Inspector wiring) the user needs.</summary>
    public int RequiredBeaconCount => requiredBeaconCount;

    // ── Lifecycle ────────────────────────────────────────────────────────────

    void Start()
    {
        foreach (var anchor in beaconAnchors)
            if (!string.IsNullOrEmpty(anchor.beaconId))
                anchorByBeaconId[anchor.beaconId] = anchor;

        if (userMarkerPrefab != null)
        {
            userMarker      = Instantiate(userMarkerPrefab);
            userMarker.name = "UserMarker";

            int fpLayer = LayerMask.NameToLayer("FloorPlan");
            if (fpLayer >= 0) SetLayerRecursive(userMarker, fpLayer);

            userMarker.SetActive(false);   // hidden until 3 fresh beacons arrive
        }

        Debug.Log($"[FloorPlanManager] Started — {beaconAnchors.Length} anchors, " +
                  $"requireBeacons={requiredBeaconCount}, freshness={beaconFreshnessSeconds}s");
    }

    void Update()
    {
        // Recompute active count using current freshness window.
        ActiveBeaconCount = CountFreshBeacons();

        // Smoothly slide the marker toward the latest computed position.
        if (userMarker != null && markerInitialised)
        {
            userMarker.transform.position = Vector3.Lerp(
                userMarker.transform.position,
                markerTargetPosition,
                Time.deltaTime * markerMoveSpeed
            );
        }
    }

    // ── Public API — called by BLEBridge per UDP datagram ────────────────────

    public void SetActiveRoom(string beaconId, int rssi, string roomName)
    {
        // Look up per-beacon calibration (txPowerAt1m). Fall back to -65.
        int txPower = -65;
        if (anchorByBeaconId.TryGetValue(beaconId, out BeaconAnchor anchor))
            txPower = anchor.txPowerAt1m;

        float distance = DistanceCalculator.RssiToMetres(rssi, txPower);
        float now      = Time.time;

        // Track update interval (gap between current and previous reading).
        if (latestUpdateTime.TryGetValue(beaconId, out float prev))
            updateIntervalSec[beaconId] = now - prev;

        latestDistances[beaconId]  = distance;
        latestRssi[beaconId]       = rssi;
        latestUpdateTime[beaconId] = now;

        // Position is only recomputed when enough fresh beacons exist.
        // We must call CountFreshBeacons() here because Update() may not have
        // run yet between the previous packet and this one.
        ActiveBeaconCount = CountFreshBeacons();

        if (ActiveBeaconCount >= requiredBeaconCount)
            UpdateUserMarkerPosition();

        // Lightweight debug log — heavy panel rendering is done by DebugPanelController.
        Debug.Log($"[FloorPlanManager] {beaconId} | rssi={rssi} | dist={distance:F2}m | " +
                  $"activeBeacons={ActiveBeaconCount}");
    }

    /// <summary>Forwarded by BLEBridge for "Signal lost" / "Weak signal" status.</summary>
    public void SetScanningStatus(string text)
    {
        Debug.Log($"[FloorPlanManager] status: {text}");
    }

    // ── Position computation ─────────────────────────────────────────────────

    private void UpdateUserMarkerPosition()
    {
        if (coordinateMapper == null)
        {
            Debug.LogWarning("[FloorPlanManager] CoordinateMapper not assigned!");
            return;
        }

        // Build readings list using ONLY fresh beacons. Stale ones are skipped so
        // trilateration never uses an old distance from a beacon that timed out.
        var readings = new List<(BeaconAnchor, float)>();
        float now = Time.time;
        foreach (var (beaconId, distance) in latestDistances)
        {
            if (!latestUpdateTime.TryGetValue(beaconId, out float t)) continue;
            if (now - t > beaconFreshnessSeconds) continue;          // stale → skip
            if (!anchorByBeaconId.TryGetValue(beaconId, out var anchor)) continue;
            readings.Add((anchor, distance));
        }

        // Sort nearest-first so CoordinateMapper.ComputeTrilateral uses the three
        // strongest (= most reliable) beacons for the circle intersection.
        readings.Sort((a, b) => a.Item2.CompareTo(b.Item2));

        if (readings.Count < requiredBeaconCount) return;

        Vector2 computedPos  = coordinateMapper.ComputePosition(readings);
        markerTargetPosition = new Vector3(computedPos.x, computedPos.y, -0.1f);

        if (!markerInitialised && userMarker != null)
        {
            userMarker.transform.position = markerTargetPosition;
            userMarker.SetActive(true);
            markerInitialised = true;
            Debug.Log("[FloorPlanManager] User marker placed at first valid position");
        }
    }

    // ── Helpers ──────────────────────────────────────────────────────────────

    private int CountFreshBeacons()
    {
        int n   = 0;
        float t = Time.time;
        foreach (var kv in latestUpdateTime)
            if (t - kv.Value <= beaconFreshnessSeconds) n++;
        return n;
    }

    private static void SetLayerRecursive(GameObject go, int layer)
    {
        go.layer = layer;
        foreach (Transform child in go.transform)
            SetLayerRecursive(child.gameObject, layer);
    }
}

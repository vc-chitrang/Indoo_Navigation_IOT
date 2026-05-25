using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// EDITOR-ONLY testing tool. Simulates a person walking through the office and
/// emits the three corresponding beacon readings each tick so trilateration can
/// be exercised without phones or ESP32s in the loop.
///
/// ── How it works ─────────────────────────────────────────────────────────────
///   1. At Start, finds the three BeaconAnchor components in the scene and reads
///      their real-world positions (so repositioning beacons does not require
///      editing this script).
///   2. Computes the triangle centroid and average edge length.
///   3. Generates an orbit path around the centroid sized to the triangle.
///   4. Every updateInterval seconds, advances the walker along the path,
///      computes its distance to each beacon, converts that distance to RSSI
///      using the same path-loss model as DistanceCalculator, adds a small
///      noise term, and sends "BEACON_X,RSSI,RoomName" payloads to BLEBridge.
///
/// DISABLE this component (or set enableSimulation = false) before building for
/// Android — runtime guards also prevent any sends outside the Editor.
/// </summary>
public class BLESimulator : MonoBehaviour
{
    [Header("Settings")]
    [Tooltip("Master switch — uncheck before Android builds")]
    public bool enableSimulation = true;

    [Tooltip("Seconds between simulated beacon updates")]
    public float updateInterval = 1.0f;

    [Tooltip("Walking speed in metres per second along the simulated path")]
    public float walkSpeed = 2.0f;

    [Tooltip("Random noise added to each simulated distance (metres). " +
             "Models RSSI jitter so trilateration error handling can be exercised.")]
    public float distanceNoiseMetres = 0.2f;

    [Tooltip("Path orbit radius as a multiple of the average beacon-to-beacon distance. " +
             "1.0 = path passes near each beacon, 1.5 = wider loop, 0.5 = inside the triangle")]
    public float pathScale = 1.0f;

    [Tooltip("Number of waypoints around the orbit path")]
    [Range(4, 24)]
    public int waypointCount = 8;

    [Header("Target")]
    public BLEBridge bleBridge;

    // Path-loss model — must match DistanceCalculator.PATH_LOSS_EXPONENT for
    // the round-trip RSSI ↔ distance conversion to be self-consistent.
    private const float PATH_LOSS_EXPONENT = 2.5f;

    // Per-beacon runtime data discovered from the scene at Start().
    private struct SimulatedBeacon
    {
        public string  beaconId;       // "BEACON_A"
        public string  roomName;       // "Act"
        public Vector2 position;       // real-world metres
        public int     txPowerAt1m;    // calibrated, falls back to -65
    }
    private readonly List<SimulatedBeacon> beacons = new();

    private Vector2[] walkingPath;
    private int       currentWaypointIndex = 0;
    private float     distanceAlongSegment = 0f;   // 0–1 between waypoints
    private float     timer = 0f;

    // ─────────────────────────────────────────────────────────────────────────

    void Start()
    {
        DiscoverBeacons();
        BuildWalkingPath();
    }

    void Update()
    {
        if (!Application.isEditor) return;     // Never runs on Android builds
        if (!enableSimulation || bleBridge == null) return;
        if (beacons.Count < 3 || walkingPath == null || walkingPath.Length < 2) return;

        timer += Time.deltaTime;
        if (timer < updateInterval) return;
        timer = 0f;

        AdvanceWalker();
        Vector2 currentPos = CurrentWalkerPosition();

        // Emit a payload for each beacon based on simulated distance + noise.
        var distancesForLog = new System.Text.StringBuilder();
        foreach (var beacon in beacons)
        {
            float distance = Vector2.Distance(currentPos, beacon.position);
            distance += Random.Range(-distanceNoiseMetres, distanceNoiseMetres);
            distance  = Mathf.Max(0.1f, distance);

            int rssi    = RssiFromDistance(distance, beacon.txPowerAt1m);
            string payload = $"{beacon.beaconId},{rssi},{beacon.roomName}";

            bleBridge.OnBeaconData(payload);
            distancesForLog.Append($" {beacon.beaconId}={distance:F1}m({rssi}dBm)");
        }

        Debug.Log($"[BLESimulator] pos=({currentPos.x:F1}, {currentPos.y:F1}){distancesForLog}");
    }

    // ─── Beacon discovery ────────────────────────────────────────────────────

    private void DiscoverBeacons()
    {
        beacons.Clear();
        var found = FindObjectsOfType<BeaconAnchor>();
        foreach (var anchor in found)
        {
            if (string.IsNullOrEmpty(anchor.beaconId)) continue;
            beacons.Add(new SimulatedBeacon
            {
                beaconId     = anchor.beaconId,
                roomName     = string.IsNullOrEmpty(anchor.roomName) ? "Unknown" : anchor.roomName,
                position     = new Vector2(anchor.realWorldX, anchor.realWorldY),
                txPowerAt1m  = anchor.txPowerAt1m
            });
        }

        if (beacons.Count < 3)
        {
            Debug.LogWarning(
                $"[BLESimulator] Found only {beacons.Count} BeaconAnchor(s). " +
                "Trilateration needs 3 — simulator will idle until anchors are present."
            );
            return;
        }

        Debug.Log($"[BLESimulator] Discovered {beacons.Count} beacons: " +
                  string.Join(", ", beacons.ConvertAll(b => b.beaconId)));
    }

    // ─── Walking path generation ─────────────────────────────────────────────

    private void BuildWalkingPath()
    {
        if (beacons.Count < 3) { walkingPath = null; return; }

        // Triangle centroid — natural centre of the beacon constellation.
        Vector2 centroid = (beacons[0].position + beacons[1].position + beacons[2].position) / 3f;

        // Use the average edge length as a natural radius scale so the path adapts
        // automatically when the user repositions beacons in the scene.
        float edgeAvg = (
            Vector2.Distance(beacons[0].position, beacons[1].position) +
            Vector2.Distance(beacons[1].position, beacons[2].position) +
            Vector2.Distance(beacons[0].position, beacons[2].position)
        ) / 3f;

        float radius = Mathf.Max(0.5f, edgeAvg * 0.5f * pathScale);

        walkingPath = new Vector2[waypointCount];
        for (int i = 0; i < waypointCount; i++)
        {
            float angle = (i / (float)waypointCount) * Mathf.PI * 2f;
            walkingPath[i] = centroid + new Vector2(
                Mathf.Cos(angle) * radius,
                Mathf.Sin(angle) * radius * 0.7f   // slight ellipse so X and Y both vary
            );
        }

        Debug.Log($"[BLESimulator] Path built — centroid=({centroid.x:F1}, {centroid.y:F1})  " +
                  $"radius={radius:F1}m  waypoints={waypointCount}");
    }

    // ─── Walker movement ────────────────────────────────────────────────────

    private void AdvanceWalker()
    {
        Vector2 from = walkingPath[currentWaypointIndex];
        Vector2 to   = walkingPath[(currentWaypointIndex + 1) % walkingPath.Length];
        float segmentLength = Vector2.Distance(from, to);
        if (segmentLength < 0.001f)
        {
            currentWaypointIndex = (currentWaypointIndex + 1) % walkingPath.Length;
            return;
        }

        float metresThisTick = walkSpeed * updateInterval;
        distanceAlongSegment += metresThisTick / segmentLength;

        while (distanceAlongSegment >= 1f)
        {
            distanceAlongSegment -= 1f;
            currentWaypointIndex = (currentWaypointIndex + 1) % walkingPath.Length;
        }
    }

    private Vector2 CurrentWalkerPosition()
    {
        Vector2 from = walkingPath[currentWaypointIndex];
        Vector2 to   = walkingPath[(currentWaypointIndex + 1) % walkingPath.Length];
        return Vector2.Lerp(from, to, distanceAlongSegment);
    }

    // ─── Distance ↔ RSSI conversion ──────────────────────────────────────────

    /// <summary>
    /// Inverse of DistanceCalculator.RssiToMetres:
    ///   distance = 10 ^ ((TxPower − RSSI) / (10 · n))
    ///   ⇒  RSSI  = TxPower − 10 · n · log10(distance)
    /// </summary>
    private static int RssiFromDistance(float distanceMetres, int txPowerAt1m)
    {
        float d = Mathf.Max(0.1f, distanceMetres);
        float rssi = txPowerAt1m - 10f * PATH_LOSS_EXPONENT * Mathf.Log10(d);
        return Mathf.RoundToInt(rssi);
    }

    // ─── Gizmo: visualise the walking path in the Scene view ────────────────

    void OnDrawGizmosSelected()
    {
        if (walkingPath == null || walkingPath.Length < 2) return;
        Gizmos.color = new Color(0.9f, 0.6f, 0.1f, 0.8f);
        for (int i = 0; i < walkingPath.Length; i++)
        {
            Vector2 a = walkingPath[i];
            Vector2 b = walkingPath[(i + 1) % walkingPath.Length];
            Gizmos.DrawLine(new Vector3(a.x, a.y, 0f), new Vector3(b.x, b.y, 0f));
            Gizmos.DrawWireSphere(new Vector3(a.x, a.y, 0f), 0.15f);
        }
    }
}

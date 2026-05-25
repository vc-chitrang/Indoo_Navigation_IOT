using UnityEngine;

// CRITICAL: The GameObject this script is attached to MUST be named exactly "BLEReceiver".
// Kotlin calls UnitySendMessage("BLEReceiver", "OnBeaconData", payload).
public class BLEBridge : MonoBehaviour
{
    [Header("Target")]
    public FloorPlanManager floorPlanManager;

    private float lastMessageTime = 0f;
    // 30 s gives enough headroom for Android background BLE scan gaps + EWMA warmup
    private const float SIGNAL_TIMEOUT_SECONDS  = 30f;
    private const float SIGNAL_WARNING_SECONDS  = 15f;   // show "weak" before "lost"
    private bool         signalWarningSent       = false;

    void Start()
    {
        if (gameObject.name != "BLEReceiver")
            Debug.LogError("[BLEBridge] GameObject MUST be named exactly 'BLEReceiver'.");

        if (floorPlanManager == null)
            Debug.LogError("[BLEBridge] FloorPlanManager not assigned in Inspector.");

        Debug.Log("[BLEBridge] Ready — waiting for Android BLE data");
    }

    void Update()
    {
        if (lastMessageTime <= 0f) return;   // No data has arrived yet — nothing to time out

        float elapsed = Time.time - lastMessageTime;

        // Tier 1 — 15 s: soft warning, position still shown
        if (!signalWarningSent && elapsed > SIGNAL_WARNING_SECONDS)
        {
            signalWarningSent = true;
            floorPlanManager?.SetScanningStatus("Weak signal — searching…");
            Debug.LogWarning("[BLEBridge] No beacon data for 15 s — weak signal");
        }

        // Tier 2 — 30 s: hard timeout, status updated (position marker stays visible)
        if (elapsed > SIGNAL_TIMEOUT_SECONDS)
        {
            lastMessageTime   = 0f;
            signalWarningSent = false;
            floorPlanManager?.SetScanningStatus("Signal lost — check Bluetooth");
            Debug.LogWarning("[BLEBridge] No beacon data for 30 s — signal lost");
        }
    }

    // Called by Kotlin: UnitySendMessage("BLEReceiver", "OnBeaconData", "BEACON_B,-65,Kitchen")
    // Payload format: "BEACON_ID,RSSI,RoomName"  — matches BeaconData.toUnityPayload()
    public void OnBeaconData(string payload)
    {
        lastMessageTime   = Time.time;
        signalWarningSent = false;   // Reset warning state on each fresh reading
        Debug.Log($"[BLEBridge] Received: {payload}");

        var parts = payload.Split(',');
        if (parts.Length != 3)
        {
            Debug.LogError($"[BLEBridge] Bad payload: '{payload}'. Expected: 'ID,RSSI,Room'");
            return;
        }

        string beaconId = parts[0].Trim();
        string roomName = parts[2].Trim();

        if (!int.TryParse(parts[1].Trim(), out int rssi))
        {
            Debug.LogError($"[BLEBridge] Cannot parse RSSI: '{parts[1]}'");
            return;
        }

        floorPlanManager?.SetActiveRoom(beaconId, rssi, roomName);
    }

    // Called by Kotlin: UnitySendMessage("BLEReceiver", "OnScanStarted", "")
    public void OnScanStarted(string payload)
    {
        Debug.Log("[BLEBridge] Android BLE scan started");
        floorPlanManager?.SetScanningStatus("Scanning for beacons...");
    }

    // Called by Kotlin: UnitySendMessage("BLEReceiver", "OnScanError", "error message")
    public void OnScanError(string errorMessage)
    {
        Debug.LogError($"[BLEBridge] Scan error: {errorMessage}");
        floorPlanManager?.SetScanningStatus($"BLE Error: {errorMessage}");
    }
}

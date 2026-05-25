using UnityEngine;

/// <summary>
/// Static utility class: converts BLE RSSI signal strength to distance in metres.
/// Uses the Log Distance Path Loss model.
///
/// No MonoBehaviour — call from anywhere: DistanceCalculator.RssiToMetres(rssi)
///
/// Formula: distance = 10 ^ ((TxPower - RSSI) / (10 * pathLossExponent))
/// </summary>
public static class DistanceCalculator
{
    // Path loss exponent — tune to your environment
    // 2.0  = open room, line of sight to all beacons
    // 2.5  = typical indoor office with some walls (RECOMMENDED for your office)
    // 3.0  = heavy obstruction, thick concrete, multiple room walls
    private const float PATH_LOSS_EXPONENT = 2.5f;

    /// <summary>
    /// Converts RSSI (dBm) to estimated distance in metres.
    ///
    /// Parameters:
    ///   rssi         = RSSI value from the phone's BLE scan (e.g. -65)
    ///   txPowerAt1m  = RSSI measured at exactly 1 metre from beacon.
    ///                  Must match TX_POWER value in ESP32 firmware (-59)
    ///
    /// Returns: distance in metres, clamped to 0.1–50 m range
    /// </summary>
    public static float RssiToMetres(int rssi, int txPowerAt1m = -59)
    {
        if (rssi == 0) return float.MaxValue;   // No signal

        float ratio    = (txPowerAt1m - rssi) / (10f * PATH_LOSS_EXPONENT);
        float distance = Mathf.Pow(10f, ratio);

        // Clamp to realistic indoor range
        return Mathf.Clamp(distance, 0.1f, 50f);
    }

    /// <summary>
    /// Returns signal quality as 0.0–1.0 based on distance.
    /// Useful for UI signal strength bars.
    /// </summary>
    public static float DistanceToQuality(float distanceMetres)
    {
        return Mathf.Clamp01(1f - (distanceMetres / 15f));
    }
}

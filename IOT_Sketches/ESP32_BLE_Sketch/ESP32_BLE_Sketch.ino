
#include <BLEDevice.h>
#include <BLEAdvertising.h>
#include <BLEUtils.h>

// ─── CONFIG — change these per beacon before flashing ────────────────────────
// ┌─────────────┬────────────┬──────────┬──────────────────────────────────────┐
// │ BEACON_ID   │ ROOM_NAME  │ COM Port │ CALIBRATION_RSSI_AT_1M               │
// ├─────────────┼────────────┼──────────┼──────────────────────────────────────┤
// │ "BEACON_A"  │ "Act"      │ COM9     │ -65  (Type-A, measured 2026-05-21)   │
// │ "BEACON_B"  │ "Transit"  │ COM3     │ -65  (Type-A identical, re-measure)  │
// │ "BEACON_C"  │ "Innovate" │ COM13    │ -65  (Type-A identical, re-measure)  │
// └─────────────┴────────────┴──────────┴──────────────────────────────────────┘
// ↓↓ Change BEACON_ID, ROOM_NAME, and CALIBRATION_RSSI_AT_1M below before flashing ↓↓
#define BEACON_ID   "BEACON_A"   // BEACON_A  |  BEACON_B  |  BEACON_C
#define ROOM_NAME   "CR7"    // Act       |  Transit   |  Innovate

// Hardware TX power — same for ALL three ESP32s. Do NOT change.
// ESP_PWR_LVL_P9 = +9 dBm (maximum output).
#define HW_TX_POWER  ESP_PWR_LVL_P9

// Calibration RSSI at 1 metre — reference only (NOT transmitted over BLE).
// All boards are now identical Type-A — default -65 is used until you re-measure.
// After measuring: update this value AND Unity BeaconAnchor Inspector → "Tx Power At 1m".
//   BEACON_A = -65  |  BEACON_B = -65 (pending)  |  BEACON_C = -65 (pending)
#define CALIBRATION_RSSI_AT_1M  -65

#define ADV_INTERVAL_MS  200     // Advertising interval in milliseconds
// ─────────────────────────────────────────────────────────────────────────────

// Shared service UUID — all beacons use the same UUID.
// Android filters on this UUID to find YOUR beacons and ignore everything else.
#define BEACON_UUID "e9cca419-463b-44dd-9295-d0d3729dd589"

BLEAdvertising* pAdvertising;

void setup() {
  Serial.begin(115200);
  Serial.println("=== Indoor Nav Beacon Starting ===");
  Serial.print("Beacon ID  : ");  Serial.println(BEACON_ID);
  Serial.print("Room       : ");  Serial.println(ROOM_NAME);
  Serial.print("TX Power   : +9 dBm (maximum)");
  Serial.println();

  // 1. Init BLE stack — device name = "IndoorNav_BEACON_X"
  //    Android reads this name from the scan result to identify the beacon.
  String deviceName = String("IndoorNav_") + BEACON_ID;
  BLEDevice::init(deviceName.c_str());

  // 2. ── SET MAXIMUM TX POWER ───────────────────────────────────────────────
  //    Must be called AFTER BLEDevice::init().
  //    ESP32-S3: use setPower(level) — the typed overload is deprecated on S3.
  //    Original ESP32: both forms work, so this single call is safe for all boards.
  BLEDevice::setPower(HW_TX_POWER);  // sets TX power for all packet types
  // ─────────────────────────────────────────────────────────────────────────

  // 3. Get the advertising handle
  pAdvertising = BLEDevice::getAdvertising();

  // 4. Build advertising data packet
  BLEAdvertisementData advData;
  advData.setFlags(0x06);               // General discoverable, no BR/EDR
  advData.setName(deviceName.c_str());  // Device name visible in scan

  // Manufacturer-specific data: company ID 0xFFFF + beacon ID payload
  String mfData = "";
  mfData += (char)0xFF;
  mfData += (char)0xFF;
  mfData += BEACON_ID;
  advData.setManufacturerData(mfData);
  pAdvertising->setAdvertisementData(advData);

  // 5. Scan response: include UUID for Android service UUID filter
  BLEAdvertisementData scanResp;
  scanResp.setCompleteServices(BLEUUID(BEACON_UUID));
  pAdvertising->setScanResponseData(scanResp);

  // 6. Set advertising interval (units of 0.625 ms)
  uint16_t intervalUnits = (ADV_INTERVAL_MS * 1000) / 625;
  pAdvertising->setMinInterval(intervalUnits);
  pAdvertising->setMaxInterval(intervalUnits);

  // 7. Start advertising indefinitely
  pAdvertising->start();

  Serial.println("Advertising started. Beacon is live.");
  Serial.print("UUID : "); Serial.println(BEACON_UUID);
  Serial.println("──────────────────────────────────────────");
  Serial.println("HOW TO CALIBRATE:");
  Serial.println("  Place phone exactly 1 m from this beacon.");
  Serial.println("  Read RSSI in Kotlin app, update CALIBRATION_RSSI_AT_1M,");
  Serial.println("  and set same value in Unity BeaconAnchor Inspector.");
}

void loop() {
  delay(5000);
  Serial.print("[ALIVE] ");
  Serial.print(BEACON_ID);
  Serial.print("  room=");
  Serial.print(ROOM_NAME);
  Serial.print("  txPower=+9dBm");
  Serial.println();
}

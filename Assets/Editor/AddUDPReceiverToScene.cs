using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

/// One-shot editor tool — Tools > Indoor Nav > Add UDPReceiver to FloorPlan Scene.
///
/// Opens IndoorNavigation_FloorPlan.unity, adds a UDPReceiver GameObject,
/// wires BLEBridge from the existing BLEReceiver GameObject, then saves.
///
/// Safe to run multiple times — it skips creation if UDPReceiver already exists.
public static class AddUDPReceiverToScene
{
    const string ScenePath = "Assets/Scenes/IndoorNavigation_FloorPlan.unity";

    [MenuItem("Tools/Indoor Nav/Add UDPReceiver to FloorPlan Scene")]
    public static void Run()
    {
        // ── 1. Load the target scene ──────────────────────────────────────────
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        if (!scene.IsValid())
        {
            Debug.LogError($"[AddUDPReceiver] Could not open scene at {ScenePath}");
            return;
        }

        // ── 2. Guard: skip if already added ──────────────────────────────────
        var existing = GameObject.Find("UDPReceiver");
        if (existing != null)
        {
            Debug.Log("[AddUDPReceiver] UDPReceiver already exists in the scene — nothing to do.");
            return;
        }

        // ── 3. Find BLEReceiver → BLEBridge ──────────────────────────────────
        var bleReceiverGO = GameObject.Find("BLEReceiver");
        if (bleReceiverGO == null)
        {
            Debug.LogError("[AddUDPReceiver] BLEReceiver GameObject not found in scene! " +
                           "Run Tools > Indoor Nav > Setup Phase5 IndoorNavigation_FloorPlan first.");
            return;
        }

        var bleBridge = bleReceiverGO.GetComponent<BLEBridge>();
        if (bleBridge == null)
        {
            Debug.LogError("[AddUDPReceiver] BLEBridge component not found on BLEReceiver!");
            return;
        }

        // ── 4. Create UDPReceiver GameObject ─────────────────────────────────
        var udpGO      = new GameObject("UDPReceiver");
        var udpReceiver = udpGO.AddComponent<UDPReceiver>();
        udpReceiver.listenPort = 7779;
        udpReceiver.bleBridge  = bleBridge;

        Debug.Log("[AddUDPReceiver] Created UDPReceiver GO and wired BLEBridge.");

        // ── 5. Save scene ─────────────────────────────────────────────────────
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        Debug.Log("[AddUDPReceiver] Scene saved. UDPReceiver is ready.");
        Debug.Log("[AddUDPReceiver] DONE — rebuild the Android APK and install both apps.");
    }
}

using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Collections.Concurrent;
using System.Threading;
using UnityEngine;

/// <summary>
/// Listens on UDP port 7779 (loopback) for BLE beacon payloads
/// sent by the companion Kotlin app running on the same Android device.
///
/// Architecture — two separate APKs, same physical device:
///   Kotlin BLE app  →  UDP datagram  →  127.0.0.1:7779  →  Unity app
///
/// Payload format (matches BLEBridge / BeaconData.toUnityPayload()):
///   "BEACON_ID,RSSI,RoomName"   e.g. "BEACON_A,-65,Zone A"
///
/// Thread safety:
///   UDP datagrams arrive on a background thread.
///   Messages are queued in a ConcurrentQueue and dispatched on
///   Unity's main thread inside Update() before being forwarded to BLEBridge.
///
/// Android requirements:
///   • Kotlin app manifest: android.permission.INTERNET  (added)
///   • Unity default Android manifest already includes INTERNET permission.
/// </summary>
public class UDPReceiver : MonoBehaviour
{
    [Header("UDP Settings")]
    [Tooltip("UDP port to listen on — must match the port used by the Kotlin sender (default 7779)")]
    public int listenPort = 7779;

    [Header("Wiring")]
    [Tooltip("BLEBridge component that processes 'BEACON_ID,RSSI,RoomName' payloads")]
    public BLEBridge bleBridge;

    // ── Internal ──────────────────────────────────────────────────────────────

    // Background thread writes, main thread reads — ConcurrentQueue needs no explicit lock
    private readonly ConcurrentQueue<string> _messageQueue = new ConcurrentQueue<string>();

    private UdpClient    _udpClient;
    private Thread       _receiveThread;
    private volatile bool _running = false;

    // ── Unity lifecycle ───────────────────────────────────────────────────────

    void Start()
    {
        if (bleBridge == null)
        {
            Debug.LogError("[UDPReceiver] BLEBridge is not assigned! " +
                           "Drag the BLEReceiver GameObject's BLEBridge component here.");
            return;
        }

        try
        {
            // Bind to all interfaces on listenPort.
            // On Android, 127.0.0.1 datagrams from the Kotlin app are delivered here.
            _udpClient = new UdpClient(listenPort);
            _running   = true;

            _receiveThread = new Thread(ReceiveLoop)
            {
                IsBackground = true,   // Thread does not prevent process exit
                Name         = "UDPReceiverThread"
            };
            _receiveThread.Start();

            Debug.Log($"[UDPReceiver] Listening on UDP port {listenPort} — " +
                       "waiting for Kotlin BLE app datagrams.");
        }
        catch (SocketException se)
        {
            // Most likely cause: port already bound from a previous run
            Debug.LogError($"[UDPReceiver] Cannot bind to port {listenPort}: " +
                           $"{se.Message} (SocketError={se.SocketErrorCode})");
        }
        catch (Exception e)
        {
            Debug.LogError($"[UDPReceiver] Failed to start UDP listener: {e.Message}");
        }
    }

    void Update()
    {
        // Drain the queue on Unity's main thread — safe to call UnityEngine APIs here
        while (_messageQueue.TryDequeue(out string payload))
        {
            if (!string.IsNullOrWhiteSpace(payload))
            {
                Debug.Log($"[UDPReceiver] → forwarding to BLEBridge: \"{payload}\"");
                bleBridge.OnBeaconData(payload);
            }
        }
    }

    void OnDestroy()
    {
        _running = false;

        // Closing the socket unblocks UdpClient.Receive() on the background thread
        try { _udpClient?.Close(); }
        catch { /* suppress */ }

        // Wait up to 500 ms for the thread to exit gracefully
        _receiveThread?.Join(500);

        Debug.Log("[UDPReceiver] Stopped and cleaned up.");
    }

    // ── Background receive loop ───────────────────────────────────────────────

    private void ReceiveLoop()
    {
        // Reuse the endpoint object to avoid per-datagram heap allocations
        var remoteEP = new IPEndPoint(IPAddress.Any, 0);

        while (_running)
        {
            try
            {
                // Blocks until a datagram arrives — unblocked by Close() in OnDestroy
                byte[] data = _udpClient.Receive(ref remoteEP);

                if (data != null && data.Length > 0)
                {
                    string message = Encoding.UTF8.GetString(data).Trim();
                    if (!string.IsNullOrEmpty(message))
                        _messageQueue.Enqueue(message);
                }
            }
            catch (SocketException se)
                when (se.SocketErrorCode == SocketError.Interrupted ||
                      se.SocketErrorCode == SocketError.ConnectionReset)
            {
                // Socket was closed by OnDestroy — exit cleanly
                break;
            }
            catch (ObjectDisposedException)
            {
                // Socket was disposed by OnDestroy — exit cleanly
                break;
            }
            catch (Exception e)
            {
                // Log unexpected errors only while still running
                if (_running)
                    Debug.LogWarning($"[UDPReceiver] Receive error: {e.Message}");
            }
        }
    }
}

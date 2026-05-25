using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Text;

/// <summary>
/// Drives the full-screen Debug panel.
///
/// The panel is hidden by default. The user opens it with a small "DEBUG" button
/// in the bottom-right corner of the main screen and closes it with the close
/// button inside the panel. While open, the panel renders a live diagnostic
/// readout every frame:
///   • Total active (fresh) beacons / required
///   • Each beacon sorted nearest-first with RSSI, ~distance, age, update interval
///   • User position (Unity + real-world metres)
///   • Trilateration mode + readiness flag
///
/// Public references (wired in the Inspector):
///   panelRoot        — full-screen panel GameObject (the one with the dark BG)
///   openButton       — small bottom-right button on the main screen
///   closeButton      — close button inside the panel (top-right)
///   bodyText         — TMP text inside the panel that gets the live readout
///   manager          — FloorPlanManager to query
///   coordinateMapper — for Unity→real conversion (display only)
/// </summary>
public class DebugPanelController : MonoBehaviour
{
    [Header("References")]
    public GameObject       panelRoot;
    public Button           openButton;
    public Button           closeButton;
    public TextMeshProUGUI  bodyText;
    public FloorPlanManager manager;
    public CoordinateMapper coordinateMapper;

    [Header("Behaviour")]
    [Tooltip("Show this panel on first load? Useful for testing; turn off for production.")]
    public bool showOnStart = false;

    [Tooltip("Refresh rate of the live readout in Hz. 4 = updates 4× per second.")]
    [Range(1, 30)]
    public int refreshHz = 4;

    private float nextRefreshTime = 0f;
    private readonly StringBuilder sb = new(1024);

    void Start()
    {
        if (openButton  != null) openButton.onClick.AddListener(Show);
        if (closeButton != null) closeButton.onClick.AddListener(Hide);

        if (showOnStart) Show();
        else             Hide();
    }

    void Update()
    {
        if (panelRoot == null || !panelRoot.activeSelf) return;
        if (Time.unscaledTime < nextRefreshTime) return;
        nextRefreshTime = Time.unscaledTime + (1f / Mathf.Max(1, refreshHz));
        RenderBody();
    }

    public void Show()
    {
        if (panelRoot  != null) panelRoot.SetActive(true);
        if (openButton != null) openButton.gameObject.SetActive(false);
        // Force one immediate refresh so the user does not see stale text.
        nextRefreshTime = 0f;
        RenderBody();
    }

    public void Hide()
    {
        if (panelRoot  != null) panelRoot.SetActive(false);
        if (openButton != null) openButton.gameObject.SetActive(true);
    }

    // ── Body composition ─────────────────────────────────────────────────────

    private void RenderBody()
    {
        if (bodyText == null || manager == null) return;

        sb.Clear();

        // Header — beacon count + readiness flag
        int active   = manager.ActiveBeaconCount;
        int required = manager.RequiredBeaconCount;
        bool ready   = manager.IsReadyForPositioning;

        sb.AppendLine("<b>SYSTEM</b>");
        sb.AppendLine($"  Active beacons:  <b>{active}/{required}</b>  " +
                      (ready ? "<color=#7DE0A0>READY</color>" : "<color=#FFC857>WAITING</color>"));
        if (coordinateMapper != null)
            sb.AppendLine($"  Position mode:   {coordinateMapper.mode}");
        sb.AppendLine();

        // Beacon list — nearest first (sorted in FloorPlanManager).
        sb.AppendLine("<b>BEACONS (nearest first)</b>");
        var snaps = manager.GetBeaconSnapshots();
        if (snaps.Count == 0)
        {
            sb.AppendLine("  <i>No data yet — waiting for BLE…</i>");
        }
        else
        {
            foreach (var s in snaps)
            {
                string freshTag = s.isFresh
                    ? "<color=#7DE0A0>FRESH</color>"
                    : "<color=#E07D7D>STALE</color>";
                string intervalStr = s.updateIntervalSec > 0
                    ? $"every {s.updateIntervalSec*1000f:F0} ms"
                    : "—";
                sb.AppendLine(
                    $"  {s.beaconId}  ({s.roomName})\n" +
                    $"     {s.rssi} dBm   ~{s.distanceMetres:F2} m   {freshTag}\n" +
                    $"     age {s.ageSeconds:F1}s   {intervalStr}"
                );
            }
        }
        sb.AppendLine();

        // Marker position (real-world metres)
        if (coordinateMapper != null)
        {
            var marker = GameObject.Find("UserMarker");
            if (marker != null)
            {
                Vector3 unityPos = marker.transform.position;
                Vector2 realPos  = coordinateMapper.UnityToReal(unityPos);
                sb.AppendLine("<b>POSITION</b>");
                sb.AppendLine($"  Unity:   ({unityPos.x:F2}, {unityPos.y:F2})");
                sb.AppendLine($"  Real:    ({realPos.x:F2}m, {realPos.y:F2}m)");
            }
        }

        bodyText.text = sb.ToString();
    }
}

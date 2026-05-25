using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;
using System.Text;

/// <summary>
/// Full-screen "Waiting for beacons" modal overlay.
///
/// Shown whenever the [FloorPlanManager] does not yet have enough fresh beacons
/// for trilateration. Acts as a soft block — it covers the entire UI so the
/// user can't interact with stale data. As soon as all required beacons are
/// fresh, the overlay hides automatically.
///
/// References wired in the Inspector:
///   overlayRoot   — full-screen panel GameObject
///   titleText     — large headline text (e.g. "Waiting for beacons")
///   detailText    — sub-text showing which beacons are missing
///   manager       — FloorPlanManager to query
/// </summary>
public class WaitingOverlayController : MonoBehaviour
{
    [Header("References")]
    public GameObject       overlayRoot;
    public TextMeshProUGUI  titleText;
    public TextMeshProUGUI  detailText;
    public FloorPlanManager manager;

    [Header("Behaviour")]
    [Tooltip("How many times per second the detail text refreshes")]
    [Range(1, 10)]
    public int refreshHz = 4;

    private float nextRefreshTime = 0f;
    private readonly StringBuilder sb = new(256);

    void Start()
    {
        if (overlayRoot != null) overlayRoot.SetActive(true);   // start blocked
        if (titleText  != null)  titleText.text  = "Waiting for beacons";
        if (detailText != null)  detailText.text = "Scanning…";
    }

    void Update()
    {
        if (manager == null) return;

        bool ready = manager.IsReadyForPositioning;
        if (overlayRoot != null && overlayRoot.activeSelf == ready)
            overlayRoot.SetActive(!ready);

        if (!ready && Time.unscaledTime >= nextRefreshTime)
        {
            nextRefreshTime = Time.unscaledTime + (1f / Mathf.Max(1, refreshHz));
            RenderDetails();
        }
    }

    // ── Detail composition ───────────────────────────────────────────────────

    private void RenderDetails()
    {
        if (detailText == null) return;

        int active   = manager.ActiveBeaconCount;
        int required = manager.RequiredBeaconCount;

        sb.Clear();
        sb.AppendLine($"Connected to <b>{active}/{required}</b> beacons");
        sb.AppendLine();

        // Try to name the missing beacons by comparing against the configured anchors.
        var snaps = manager.GetBeaconSnapshots();
        var freshIds = new HashSet<string>();
        foreach (var s in snaps)
            if (s.isFresh) freshIds.Add(s.beaconId);

        var missing = new List<string>();
        if (manager.beaconAnchors != null)
        {
            foreach (var anchor in manager.beaconAnchors)
            {
                if (anchor == null || string.IsNullOrEmpty(anchor.beaconId)) continue;
                if (!freshIds.Contains(anchor.beaconId))
                    missing.Add(anchor.beaconId);
            }
        }

        if (missing.Count > 0)
        {
            sb.Append("Missing: ");
            for (int i = 0; i < missing.Count; i++)
            {
                if (i > 0) sb.Append(", ");
                sb.Append(missing[i]);
            }
            sb.AppendLine();
        }

        sb.AppendLine();
        sb.AppendLine("Tip: stay close to your beacons until all are detected.");

        detailText.text = sb.ToString();
    }
}

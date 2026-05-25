using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// Converts beacon distance readings into a user (X, Y) position on the Unity map.
///
/// Three positioning modes:
///   Nearest    — snap to nearest beacon anchor (Phase 4, simplest)
///   Weighted   — inverse-square weighted centroid     (Phase 5)
///   Trilateral — geometric 3-circle intersection      (Phase 7 — best accuracy)
///
/// Trilateral automatically falls back to Weighted when fewer than 3 beacons are
/// visible or the distances violate the triangle inequality.
///
/// Attach to FloorPlanManager or another persistent manager.
/// </summary>
public class CoordinateMapper : MonoBehaviour
{
    public enum PositionMode
    {
        Nearest,      // Snap to nearest beacon (Phase 4)
        Weighted,     // Weighted centroid      (Phase 5)
        Trilateral    // Circle-intersection    (Phase 7 — default, most accurate)
    }

    [Header("Position Computation Mode")]
    [Tooltip("Nearest = Phase 4, Weighted = Phase 5, Trilateral = Phase 7 (best accuracy)")]
    public PositionMode mode = PositionMode.Trilateral;

    [Header("Scale — Keep at 1.0")]
    [Tooltip("1.0 = 1 Unity unit per real metre (do not change)")]
    public float unitsPerMetre = 1.0f;

    [Tooltip("Real-world metres position of the floor plan bottom-left corner in Unity world")]
    public Vector2 floorPlanOrigin = Vector2.zero;

    /// <summary>
    /// Main entry point: given beacon distance readings, compute user position.
    ///
    /// Input:  List of (BeaconAnchor, distance in metres) pairs
    /// Output: Vector2 position in Unity world coordinates
    /// </summary>
    public Vector2 ComputePosition(List<(BeaconAnchor anchor, float distanceMetres)> readings)
    {
        if (readings == null || readings.Count == 0)
            return Vector2.zero;

        return mode switch
        {
            PositionMode.Nearest    => ComputeNearest(readings),
            PositionMode.Weighted   => ComputeWeightedCentroid(readings),
            PositionMode.Trilateral => ComputeTrilateral(readings),
            _                       => ComputeNearest(readings)
        };
    }

    /// <summary>Convert real-world metres to Unity world coordinates.</summary>
    public Vector3 RealToUnity(float realX, float realY)
    {
        return new Vector3(
            floorPlanOrigin.x + realX * unitsPerMetre,
            floorPlanOrigin.y + realY * unitsPerMetre,
            0f
        );
    }

    /// <summary>Convert Unity world coordinates back to real-world metres (for debug).</summary>
    public Vector2 UnityToReal(Vector3 unityPos)
    {
        return new Vector2(
            (unityPos.x - floorPlanOrigin.x) / unitsPerMetre,
            (unityPos.y - floorPlanOrigin.y) / unitsPerMetre
        );
    }

    // ── Private computation methods ───────────────────────────────────────

    /// Mode 1: Snap to the nearest beacon anchor
    private Vector2 ComputeNearest(List<(BeaconAnchor anchor, float distanceMetres)> readings)
    {
        var nearest = readings[0];
        foreach (var r in readings)
            if (r.distanceMetres < nearest.distanceMetres)
                nearest = r;

        return new Vector2(nearest.anchor.transform.position.x,
                           nearest.anchor.transform.position.y);
    }

    /// <summary>
    /// Mode 2: Weighted centroid — beacons closer to user get more influence.
    ///
    /// Formula: position = sum(weight_i × position_i) / sum(weight_i)
    /// Weight   = 1 / distance^2  (inverse square law)
    ///
    /// Example: at 1 m → weight 1.0 | at 2 m → 0.25 | at 4 m → 0.0625
    /// This makes nearby beacons dominate the calculation.
    /// </summary>
    private Vector2 ComputeWeightedCentroid(
        List<(BeaconAnchor anchor, float distanceMetres)> readings)
    {
        float   totalWeight = 0f;
        Vector2 weightedSum = Vector2.zero;

        foreach (var (anchor, distance) in readings)
        {
            float d      = Mathf.Max(distance, 0.1f);   // Avoid division by zero
            float weight = 1f / (d * d);                // Inverse square

            Vector2 anchorPos = new Vector2(anchor.transform.position.x,
                                            anchor.transform.position.y);
            weightedSum += weight * anchorPos;
            totalWeight += weight;
        }

        if (totalWeight == 0f)
            return new Vector2(readings[0].anchor.transform.position.x,
                               readings[0].anchor.transform.position.y);

        return weightedSum / totalWeight;
    }

    /// <summary>
    /// Mode 3 (Phase 7): geometric trilateration on the three strongest beacons.
    ///
    /// Solves the 3-circle intersection problem to find the position that best
    /// fits all distance constraints simultaneously. More accurate than weighted
    /// centroid because it treats distances as geometric constraints rather than
    /// influence weights, eliminating the "pull-toward-nearest-beacon" bias.
    ///
    /// Falls back to Weighted Centroid when:
    ///   • Fewer than 3 beacons are visible  (no triangle to solve)
    ///   • Distances violate the triangle inequality (physically impossible).
    ///
    /// Readings are pre-sorted by signal strength upstream in BleScanner, so the
    /// first three entries are the strongest signals — the most reliable inputs.
    /// </summary>
    private Vector2 ComputeTrilateral(
        List<(BeaconAnchor anchor, float distanceMetres)> readings)
    {
        if (readings.Count < 3)
        {
            Debug.Log($"[CoordinateMapper] Trilateration needs 3 beacons, " +
                      $"have {readings.Count} — falling back to weighted centroid.");
            return ComputeWeightedCentroid(readings);
        }

        var a = readings[0];
        var b = readings[1];
        var c = readings[2];

        if (!Trilateration.ValidateDistances(a.distanceMetres,
                                             b.distanceMetres,
                                             c.distanceMetres))
        {
            Debug.LogWarning(
                "[CoordinateMapper] Invalid triangle distances " +
                $"(da={a.distanceMetres:F1}  db={b.distanceMetres:F1}  dc={c.distanceMetres:F1}) " +
                "— falling back to weighted centroid."
            );
            return ComputeWeightedCentroid(readings);
        }

        Vector2 anchorA = new Vector2(a.anchor.transform.position.x,
                                      a.anchor.transform.position.y);
        Vector2 anchorB = new Vector2(b.anchor.transform.position.x,
                                      b.anchor.transform.position.y);
        Vector2 anchorC = new Vector2(c.anchor.transform.position.x,
                                      c.anchor.transform.position.y);

        return Trilateration.Solve(
            anchorA, a.distanceMetres,
            anchorB, b.distanceMetres,
            anchorC, c.distanceMetres
        );
    }
}

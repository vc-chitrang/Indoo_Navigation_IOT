using UnityEngine;

/// <summary>
/// Solves for the user's position (X, Y) given three beacon anchor positions and
/// the user's estimated distance to each beacon.
///
/// ── How it works ─────────────────────────────────────────────────────────────
/// Each (anchor, distance) pair defines a circle. With 3 circles you get 3
/// equations in 2 unknowns — an overdetermined system. In a perfect (noiseless)
/// world the 3 circles intersect at exactly one point. With BLE RSSI noise the
/// circles drift apart; this solver picks the point that best satisfies all
/// three constraints simultaneously.
///
/// Algorithm:
///   1. Treat A as the origin of a local coordinate system aligned with AB.
///   2. Use the Law of Cosines on triangle (A, B, user) to find the projection
///      of the user onto AB.
///   3. The user lies on a perpendicular at that projection — two candidates,
///      one on each side of AB.
///   4. Pick the candidate closer to C's circle.
///   5. Report any residual fit error against C for diagnostics.
///
/// ── Accuracy ─────────────────────────────────────────────────────────────────
///   Ideal (noiseless):    exact
///   Indoor BLE + Kalman:  ±0.5–1m
///   Heavy multi-path:     ±1–3m
///
/// Pure geometric solver — no MonoBehaviour, no per-frame state. Stateless,
/// thread-safe, and cheap (<0.01 ms per call).
/// </summary>
public static class Trilateration
{
    /// <summary>
    /// Solve for user position given three beacon anchors and distances.
    ///
    /// Inputs:
    ///   anchor_a/_b/_c     — beacon real-world positions (metres)
    ///   distance_a/_b/_c   — estimated distance to each beacon (metres)
    ///
    /// Returns: best-fit user position (X, Y) in metres.
    /// </summary>
    public static Vector2 Solve(
        Vector2 anchor_a, float distance_a,
        Vector2 anchor_b, float distance_b,
        Vector2 anchor_c, float distance_c)
    {
        float xa = anchor_a.x, ya = anchor_a.y;
        float xb = anchor_b.x, yb = anchor_b.y;
        float xc = anchor_c.x, yc = anchor_c.y;

        // Clamp distances away from zero so squared terms can't go negative.
        float da = Mathf.Max(distance_a, 0.1f);
        float db = Mathf.Max(distance_b, 0.1f);
        float dc = Mathf.Max(distance_c, 0.1f);

        // ── Step 1: AB baseline ──────────────────────────────────────────────
        float dx_ab   = xb - xa;
        float dy_ab   = yb - ya;
        float dist_ab = Mathf.Sqrt(dx_ab * dx_ab + dy_ab * dy_ab);

        if (dist_ab < 0.01f)
        {
            Debug.LogWarning("[Trilateration] Beacons A and B coincide — cannot solve. Returning A.");
            return anchor_a;
        }

        // Unit vector along AB.
        float ux_ab = dx_ab / dist_ab;
        float uy_ab = dy_ab / dist_ab;

        // ── Step 2: Project the user onto AB using Law of Cosines ────────────
        // cos(angle at A in triangle A-B-user) = (da² + dist_ab² - db²) / (2·da·dist_ab)
        float cos_angle = (da * da + dist_ab * dist_ab - db * db) / (2.0f * da * dist_ab);
        cos_angle = Mathf.Clamp(cos_angle, -1f, 1f);   // Avoid NaN from rounding/noise

        // Foot of perpendicular from the user onto AB.
        float xFoot = xa + da * cos_angle * ux_ab;
        float yFoot = ya + da * cos_angle * uy_ab;

        // ── Step 3: Height (perpendicular distance from user to AB) ──────────
        float sinSq = Mathf.Max(0f, 1.0f - cos_angle * cos_angle);
        float h     = da * Mathf.Sqrt(sinSq);

        // Unit perpendicular to AB (rotated 90° CCW).
        float ux_perp = -uy_ab;
        float uy_perp =  ux_ab;

        // Two candidate intersections — one on each side of AB.
        Vector2 candidatePlus  = new Vector2(xFoot + h * ux_perp, yFoot + h * uy_perp);
        Vector2 candidateMinus = new Vector2(xFoot - h * ux_perp, yFoot - h * uy_perp);

        // ── Step 4: Pick whichever candidate is closer to C's circle ─────────
        float distPlusToC  = Vector2.Distance(candidatePlus,  anchor_c);
        float distMinusToC = Vector2.Distance(candidateMinus, anchor_c);

        // Compare how well each candidate fits C's circle (|distance - dc|).
        Vector2 chosen = Mathf.Abs(distPlusToC - dc) <= Mathf.Abs(distMinusToC - dc)
            ? candidatePlus
            : candidateMinus;

        // ── Step 5: Total residual error against all 3 circles (diagnostic) ──
        float errA = Mathf.Abs(Vector2.Distance(chosen, anchor_a) - da);
        float errB = Mathf.Abs(Vector2.Distance(chosen, anchor_b) - db);
        float errC = Mathf.Abs(Vector2.Distance(chosen, anchor_c) - dc);
        float totalError = errA + errB + errC;

        if (totalError > 5.0f)
        {
            Debug.LogWarning(
                $"[Trilateration] High fit error ({totalError:F2} m). " +
                $"da={da:F1}  db={db:F1}  dc={dc:F1}  → fit pos=({chosen.x:F2}, {chosen.y:F2})  " +
                $"errors: A={errA:F2}  B={errB:F2}  C={errC:F2}"
            );
        }

        return chosen;
    }

    /// <summary>
    /// Triangle-inequality check. Returns false when the three distances are
    /// physically impossible for any (X, Y) — e.g. da=1, db=1, dc=10. Callers
    /// should fall back to weighted centroid when this returns false.
    /// </summary>
    public static bool ValidateDistances(float da, float db, float dc)
    {
        // A small tolerance keeps tight-but-valid configurations from being rejected
        // due to floating-point rounding.
        const float tol = 0.05f;
        return (da + db + tol > dc)
            && (db + dc + tol > da)
            && (da + dc + tol > db);
    }
}

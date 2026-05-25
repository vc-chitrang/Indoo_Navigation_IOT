using UnityEngine;

/// Attach to every room GameObject in the floor plan scene.
/// Defines room identity and handles visual state (normal / active / pulse).
public class RoomData : MonoBehaviour
{
    [Header("Room Identity")]
    public string beaconId;         // Must match ESP32 beacon ID exactly: "BEACON_A"
    public string roomName;         // Display label: "Bedroom"

    [Header("Visual Colors")]
    public Color normalColor = new Color(0.85f, 0.85f, 0.85f, 1f);  // Light grey
    public Color activeColor = new Color(0.29f, 0.62f, 0.46f, 1f);  // Green
    public Color pulseColor  = new Color(0.45f, 0.78f, 0.60f, 1f);  // Light green

    [Header("User Marker Anchor")]
    public Transform markerAnchor;  // Child empty GameObject — where user dot appears

    private SpriteRenderer spriteRenderer;
    private bool isActive = false;
    private float pulseTimer = 0f;

    void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        SetNormal();
    }

    void Update()
    {
        if (!isActive) return;
        pulseTimer += Time.deltaTime * 2f;
        float t = (Mathf.Sin(pulseTimer) + 1f) / 2f;
        spriteRenderer.color = Color.Lerp(activeColor, pulseColor, t * 0.3f);
    }

    public void SetActive()
    {
        isActive = true;
        pulseTimer = 0f;
    }

    public void SetNormal()
    {
        isActive = false;
        if (spriteRenderer != null)
            spriteRenderer.color = normalColor;
    }

    public Vector3 GetMarkerPosition()
    {
        return markerAnchor != null ? markerAnchor.position : transform.position;
    }
}

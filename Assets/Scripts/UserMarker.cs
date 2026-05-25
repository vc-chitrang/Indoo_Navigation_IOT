using UnityEngine;

/// Attach to the UserMarker prefab. Animated pulsing blue dot.
public class UserMarker : MonoBehaviour
{
    [Header("Animation")]
    public float pulseSpeed    = 2.0f;
    public float pulseMinScale = 0.8f;
    public float pulseMaxScale = 1.2f;

    [Header("Color")]
    public Color markerColor = new Color(0.18f, 0.52f, 0.89f, 1f);  // Blue

    private SpriteRenderer spriteRenderer;
    private float pulseTimer = 0f;
    private Vector3 baseScale;

    void Start()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer != null) spriteRenderer.color = markerColor;
        baseScale = transform.localScale;
    }

    void Update()
    {
        pulseTimer += Time.deltaTime * pulseSpeed;
        float scale = Mathf.Lerp(pulseMinScale, pulseMaxScale,
                                  (Mathf.Sin(pulseTimer) + 1f) / 2f);
        transform.localScale = baseScale * scale;
    }
}

using UnityEngine;

/// Plain data record for one click marker.
/// Stores pixel click, computed metres, and the in-scene visual reference.
[System.Serializable]
public class MarkerData
{
    public int       index;            // 1, 2, 3... for labelling
    public Vector2   pixelPos;         // Pixel position on the image
    public Vector2   metresPos;        // Computed real-world metres
    public GameObject visual;          // The instantiated marker GameObject
    public string    label;            // Optional user label "BeaconA" etc.
}

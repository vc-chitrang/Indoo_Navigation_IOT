using UnityEngine;
using TMPro;

/// Attach to each spawned marker prefab instance.
/// Holds the marker index and label text reference.
public class ClickMarker : MonoBehaviour
{
    [Header("Visual")]
    public SpriteRenderer markerSprite;
    public TextMeshPro    labelText;

    public void SetMarker(int index, Vector2 metresPos, Vector2 pixelPos)
    {
        if (labelText != null)
        {
            labelText.text =
                $"#{index}\n" +
                $"Pixel: ({pixelPos.x:F0}, {pixelPos.y:F0})\n" +
                $"Real:  ({metresPos.x:F2}m, {metresPos.y:F2}m)";
        }
    }

    public void SetColor(Color c)
    {
        if (markerSprite != null) markerSprite.color = c;
    }
}

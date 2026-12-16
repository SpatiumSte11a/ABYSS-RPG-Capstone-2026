using UnityEngine;

// Cosmetic only: finding traps and spending the turn remain in their existing systems.
public sealed class TrapSearchPulse : MonoBehaviour
{
    [SerializeField] private SpriteRenderer visual;
    [SerializeField, Min(0.05f)] private float duration = 0.65f;
    [SerializeField] private Color searchColor = new Color(0.72f, 0.85f, 1f, 0.48f);
    [SerializeField] private Color discoveryColor = new Color(1f, 0.82f, 0.38f, 0.9f);
    [Tooltip("Visible pixel bounds, excluding transparent sprite padding.")]
    [SerializeField] private Vector2 artworkSize = Vector2.one;
    [SerializeField] private Vector2 artworkCenter;
    private Vector3 origin;
    private float elapsed;
    private float diameter;
    private Color tint;

    public void Play(Vector3 center, float worldDiameter, bool discovery)
    {
        origin = center;
        diameter = worldDiameter;
        tint = discovery ? discoveryColor : searchColor;
        elapsed = 0f;
        enabled = true;
        Refresh(0f);
    }

    private void Update()
    {
        elapsed += Time.deltaTime;
        float progress = Mathf.Clamp01(elapsed / duration);
        Refresh(progress);
        if (progress >= 1f) Destroy(gameObject);
    }

    private void Refresh(float progress)
    {
        if (visual == null || visual.sprite == null) return;
        float size = Mathf.Lerp(0.25f, diameter, 1f - (1f - progress) * (1f - progress));
        transform.localScale = new Vector3(size / Mathf.Max(0.001f, artworkSize.x),
            size / Mathf.Max(0.001f, artworkSize.y), 1f);
        // The source pulse is drawn below its frame's center. Compensate as it expands,
        // so the visible ring stays centered on the player's feet at every size.
        transform.position = origin - Vector3.Scale((Vector3)artworkCenter, transform.localScale);
        Color color = tint;
        color.a *= 1f - progress;
        visual.color = color;
    }
}

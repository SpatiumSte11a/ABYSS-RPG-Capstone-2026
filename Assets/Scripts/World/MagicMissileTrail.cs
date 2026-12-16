using UnityEngine;

// 작은 잔상 네 개를 재사용한다. 피해·이동·턴 데이터에는 관여하지 않는다.
public sealed class MagicMissileTrail : MonoBehaviour
{
    [SerializeField] private SpriteRenderer visual;
    [SerializeField, Min(.02f)] private float spacing = .18f;
    [SerializeField, Range(0, 1)] private float opacity = .35f;
    private readonly SpriteRenderer[] echoes = new SpriteRenderer[4];
    private readonly Vector3[] positions = new Vector3[4];
    private Vector3 lastSample;
    private int samples;
    private bool started;

    private void Awake()
    {
        for (int i = 0; i < echoes.Length; i++)
        {
            var echo = new GameObject("Missile echo " + (i + 1)).AddComponent<SpriteRenderer>();
            echo.transform.SetParent(transform, false);
            echo.transform.localScale = Vector3.one * (.6f - i * .12f);
            echo.sharedMaterial = visual.sharedMaterial;
            echo.sortingLayerID = visual.sortingLayerID;
            echo.sortingOrder = visual.sortingOrder - 1;
            echo.enabled = false;
            echoes[i] = echo;
        }
    }

    private void LateUpdate()
    {
        if (visual == null || visual.sprite == null) return;
        if (!started) { lastSample = transform.position; started = true; }
        while (Vector3.Distance(lastSample, transform.position) >= spacing)
        {
            for (int i = positions.Length - 1; i > 0; i--) positions[i] = positions[i - 1];
            positions[0] = lastSample;
            lastSample = Vector3.MoveTowards(lastSample, transform.position, spacing);
            samples = Mathf.Min(samples + 1, echoes.Length);
        }
        for (int i = 0; i < echoes.Length; i++)
        {
            echoes[i].enabled = i < samples;
            echoes[i].sprite = visual.sprite;
            echoes[i].transform.position = positions[i];
            Color tint = visual.color;
            tint.a *= opacity * (1f - i / (float)echoes.Length);
            echoes[i].color = tint;
        }
    }
}

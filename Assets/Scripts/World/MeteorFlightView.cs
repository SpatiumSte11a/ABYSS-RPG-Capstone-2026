using System;
using System.Collections;
using UnityEngine;

// 운석 전용 연출. 마법진 앞의 부분만 보여주다가 가속한다. 일반 발사체와 피해·턴은 바꾸지 않는다.
public sealed class MeteorFlightView : MonoBehaviour
{
    [SerializeField] private SpriteRenderer visual;
    [SerializeField, Min(0.01f)] private float emergenceDuration = .25f;
    [SerializeField, Min(0)] private float emergenceDistance = .6f;
    [SerializeField, Min(1)] private float acceleration = 2.2f;
    [Tooltip("원본 그림 오른쪽의 투명 여백. 운석 앞끝을 착지점에 맞춘다")]
    [SerializeField, Min(0)] private float frontPaddingPixels = 3.5f;
    private Sprite original, slice;
    private int shownWidth;
    public bool HasClearedPortal { get; private set; }
    public float Duration(float fallSeconds) => emergenceDuration + Mathf.Max(.25f, fallSeconds);

    public void Launch(Vector3 from, Vector3 to, float fallSeconds, Action landed) =>
        StartCoroutine(Fly(from, to, fallSeconds, landed));

    private float FallProgress(float t) => Mathf.Pow(Mathf.Clamp01(t), acceleration);

    private static Sprite MakeSlice(Sprite source, int width)
    {
        Rect rect = source.rect;
        width = Mathf.Clamp(width, 1, Mathf.RoundToInt(rect.width));
        rect.x += rect.width - width;
        rect.width = width;
        // 오른쪽 앞끝을 기준점으로 잡아 잘라낸 폭이 달라져도 그림이 튀지 않는다.
        return Sprite.Create(source.texture, rect, new Vector2(1, .5f), source.pixelsPerUnit,
            0, SpriteMeshType.FullRect, Vector4.zero, false);
    }

    private void Draw(Vector3 anchor, Vector3 origin, Vector3 direction, float pixelSize)
    {
        transform.position = anchor;
        float exposed = Mathf.Max(0, Vector3.Dot(anchor - origin, direction));
        int width = Mathf.Clamp(Mathf.CeilToInt(exposed / pixelSize), 1, Mathf.RoundToInt(original.rect.width));
        HasClearedPortal = width == Mathf.RoundToInt(original.rect.width);
        if (slice != null && width == shownWidth) return;
        Sprite previous = slice;
        slice = MakeSlice(original, width);
        slice.name = "Meteor portal reveal";
        shownWidth = width;
        visual.sprite = slice;
        if (previous != null) Destroy(previous);
    }

    private IEnumerator Fly(Vector3 from, Vector3 to, float seconds, Action landed)
    {
        if (visual == null) visual = GetComponent<SpriteRenderer>();
        original = visual != null ? visual.sprite : null;
        if (original == null || (to - from).sqrMagnitude < .0001f)
        {
            landed?.Invoke();
            Destroy(gameObject);
            yield break;
        }
        Vector3 direction = (to - from).normalized;
        transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
        float pixelSize = Mathf.Abs(visual.transform.lossyScale.x) / original.pixelsPerUnit;
        float peekDistance = Mathf.Min(emergenceDistance, Vector3.Distance(from, to) * .4f);
        float elapsed = 0;
        while (elapsed < emergenceDuration)
        {
            // 앞부분을 천천히 드러낸 뒤 잠깐 머물러 알아볼 수 있게 한다.
            float t = Mathf.Clamp01(elapsed / emergenceDuration / .65f);
            Draw(from + direction * (peekDistance * Mathf.SmoothStep(0, 1, t)), from, direction, pixelSize);
            elapsed += Time.deltaTime;
            yield return null;
        }
        Vector3 start = from + direction * peekDistance;
        Vector3 end = to + direction * (frontPaddingPixels * pixelSize);
        float duration = Mathf.Max(.25f, seconds);
        elapsed = 0;
        while (elapsed < duration)
        {
            Draw(Vector3.Lerp(start, end, FallProgress(elapsed / duration)), from, direction, pixelSize);
            elapsed += Time.deltaTime;
            yield return null;
        }
        Draw(end, from, direction, pixelSize);
        landed?.Invoke();
        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        if (visual != null && original != null) visual.sprite = original;
        if (slice != null) Destroy(slice);
    }
}

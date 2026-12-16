using System;
using System.Collections;
using UnityEngine;

// 외형별 검은 분신만 그린다. 위치 교환, 이동, 피해, 턴은 처리하지 않는다.
public sealed class RogueAssassinationVfx : MonoBehaviour
{
    [Serializable] public sealed class AppearanceFrames
    {
        public CharacterAppearanceProfile appearance;
        public Sprite[] frames;
    }
    [SerializeField] private SpriteRenderer visual;
    [SerializeField] private AppearanceFrames[] appearances = Array.Empty<AppearanceFrames>();
    [SerializeField] private Sprite[] debrisSprites = Array.Empty<Sprite>();
    private Sprite[] selectedFrames;
    private Vector3 origin;
    private float direction, duration, contact, played;
    private SpriteRenderer targetVisual;
    private PlayerSkills playOwner;

    public static SpriteRenderer Body(Component unit)
    {
        if (unit == null) return null;
        Transform child = unit.transform.Find("Visual");
        return child != null ? child.GetComponent<SpriteRenderer>() : unit.GetComponentInChildren<SpriteRenderer>();
    }

    public static Vector3 NeckPoint(Component target)
    {
        if (target == null) return Vector3.zero;
        // 투명 여백이 포함된 bounds 대신 실제로 보이는 메시 높이를 쓴다.
        if (!VisibleBounds(Body(target), out Vector2 min, out Vector2 max)) return target.transform.position + Vector3.up * .5f;
        return new Vector3(target.transform.position.x, min.y + (max.y - min.y) * .76f, target.transform.position.z);
    }

    // 테스트에서도 호출할 수 있는 준비 단계. 실제 선택한 외형과 원본 픽셀 배율을 따른다.
    public bool Configure(PlayerSkills owner, EnemyController target, float contactTime)
    {
        if (owner == null || target == null || visual == null) return false;
        var appearance = owner.GetComponent<PlayerAppearance>();
        selectedFrames = null;
        if (appearance != null && appearances != null)
            foreach (var entry in appearances)
                if (entry != null && entry.appearance == appearance.Profile && entry.frames != null && entry.frames.Length > 0)
                { selectedFrames = entry.frames; break; }
        var source = Body(owner);
        Sprite sourceSprite = appearance != null ? appearance.CurrentSprite : null;
        if (sourceSprite == null && source != null) sourceSprite = source.sprite;
        if (selectedFrames == null && sourceSprite == null) return false;
        bool fallback = selectedFrames == null;
        Sprite shown = fallback ? sourceSprite : selectedFrames[0];
        targetVisual = Body(target);
        direction = target.TryGetComponent(out UnitFacing facing) && !facing.IsFacingRight ? -1f : 1f;

        // 원본 렌더러의 월드 배율을 따르고(부모 배율은 상쇄), 분신 프레임만 원본과의 PPU 차이를 보정한다.
        // 회전은 복사하지 않고 항상 똑바로 세운다.
        Vector3 sourceScale = source != null ? source.transform.lossyScale : Vector3.one;
        float pixelRatio = !fallback && shown != null && sourceSprite != null ? shown.pixelsPerUnit / sourceSprite.pixelsPerUnit : 1f;
        transform.rotation = Quaternion.identity;
        transform.localScale = Vector3.one;
        Vector3 inherited = visual.transform.lossyScale;
        transform.localScale = new Vector3(Ratio(Mathf.Abs(sourceScale.x) * pixelRatio, inherited.x), Ratio(Mathf.Abs(sourceScale.y) * pixelRatio, inherited.y), 1);

        // 분신의 발은 대상의 실제로 보이는 발(메시 최저점)에 맞춘다.
        float feetY = VisibleBounds(targetVisual, out Vector2 targetMin, out _) ? targetMin.y : target.transform.position.y;
        Vector3 feet = new Vector3(target.transform.position.x - direction * .45f, feetY, target.transform.position.z);

        visual.sprite = shown;
        visual.flipX = direction < 0;
        visual.flipY = false;
        // 분신 아틀라스는 발 피벗(12/64)이라 오프셋이 없다. 원본 스프라이트는 보이는 메시 최저점을 발로 올린다.
        float lift = fallback && LocalMinY(sourceSprite, out float minY) ? -minY * visual.transform.lossyScale.y : 0f;
        bool ownVisual = visual.transform == transform;
        origin = ownVisual ? feet + Vector3.up * lift : feet;
        transform.position = origin;
        if (!ownVisual)
        {
            visual.transform.localPosition = Vector3.zero;
            if (lift != 0f) visual.transform.position = feet + Vector3.up * lift;
        }

        visual.color = fallback ? new Color(.035f, .025f, .05f, .9f) : Color.white;
        if (targetVisual != null) { visual.sortingLayerID = targetVisual.sortingLayerID; visual.sortingOrder = targetVisual.sortingOrder - 1; }
        contact = Mathf.Max(.1f, contactTime);
        duration = contact * 2f; // 12프레임 중 6번이 기존 피해 시점에 맞는다.
        return true;
    }

    public void Play(PlayerSkills owner, EnemyController target, float contactTime)
    {
        if (!Configure(owner, target, contactTime)) { Destroy(gameObject); return; }
        playOwner = owner;
        AssassinationCinematicVfx.Begin(owner, target, contactTime, debrisSprites);
        StartCoroutine(Animate());
    }

    private static float Ratio(float wanted, float inherited) => Mathf.Abs(inherited) > 1e-5f ? wanted / Mathf.Abs(inherited) : wanted;

    // 실제 메시 정점(텍스처 읽기 불필요)을 flipX/flipY와 렌더러 변환까지 반영해 월드 범위로 만든다.
    private static bool VisibleBounds(SpriteRenderer body, out Vector2 min, out Vector2 max)
    {
        min = max = Vector2.zero;
        if (body == null || body.sprite == null) return false;
        Vector2[] vertices = body.sprite.vertices;
        if (vertices == null || vertices.Length == 0) return false;
        min = new Vector2(float.MaxValue, float.MaxValue);
        max = new Vector2(float.MinValue, float.MinValue);
        foreach (Vector2 v in vertices)
        {
            Vector2 p = body.transform.TransformPoint(new Vector3(body.flipX ? -v.x : v.x, body.flipY ? -v.y : v.y, 0f));
            min = Vector2.Min(min, p);
            max = Vector2.Max(max, p);
        }
        return true;
    }

    private static bool LocalMinY(Sprite sprite, out float minY)
    {
        minY = 0f;
        Vector2[] vertices = sprite != null ? sprite.vertices : null;
        if (vertices == null || vertices.Length == 0) return false;
        minY = float.MaxValue;
        foreach (Vector2 v in vertices) minY = Mathf.Min(minY, v.y);
        return true;
    }

    private IEnumerator Animate()
    {
        played = 0;
        while (played < duration)
        {
            if (visual == null) break;
            float t = played / duration;
            if (selectedFrames != null) visual.sprite = selectedFrames[Mathf.Min(selectedFrames.Length - 1, Mathf.FloorToInt(t * selectedFrames.Length))];
            else { Color tint = visual.color; tint.a = Mathf.Min(1, t * 6) * Mathf.Clamp01((1 - t) * 4) * .9f; visual.color = tint; }
            float reach = t < .5f ? Mathf.SmoothStep(0, .1f, t * 2) : Mathf.Lerp(.1f, 0, (t - .5f) * 2);
            transform.position = origin + Vector3.right * direction * reach;
            if (targetVisual != null) visual.sortingOrder = targetVisual.sortingOrder - 1;
            // 실제 명중 직후에는 분신만 잠깐 멈춘다(시각 전용, 전역 시간 불변).
            if (!AssassinationCinematicVfx.HoldsActor(playOwner)) played += Time.deltaTime;
            yield return null;
        }
        Destroy(gameObject);
    }

    // 접촉 전에 분신이 사라지면(시전 취소, 씬 종료) 확대/어둠도 함께 되돌린다.
    private void OnDestroy()
    {
        if (playOwner != null && played < contact) AssassinationCinematicVfx.Cancel(playOwner);
    }
}

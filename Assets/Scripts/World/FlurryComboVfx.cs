using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 연속 공격(예: 도적 집중 연격) 연출. 판정·피해·턴은 건드리지 않고 그림·멈칫·흔들림·소리만 더한다.
// WeaponSkillController가 타격마다 PlayHit을, 빨라지는 타격마다 Afterimage를, 끝나면 ShowTotal을 부른다.
// 값은 스킬 데이터의 Weapon Skill > Combo(WeaponSkillSettings.ComboStyle)에서 고친다.
//  - 베기 궤적: 칼날이 지나가듯 한쪽 끝에서 그려졌다가 가늘어지며 사라진다. 흰 심 + 스킬 색 테두리, 도트(32px = 1칸)
//  - 방향: 공격 방향에 비스듬히, 타격마다 반대쪽으로 번갈아 기울고 조금씩 흔들린다. 뒤로 갈수록 길고 밝다
//  - 마무리: X자 두 줄 + 화면 흔들림 + 잠깐 멈칫(게임 시간을 아주 짧게 늦춤)
public sealed class FlurryComboVfx : MonoBehaviour
{
    private const float PixelsPerUnit = 32f;
    private const string SortingLayer = "Effects";
    private static readonly Dictionary<Color32, Sprite> slashSprites = new();
    private static FlurryComboVfx hitStopRunner;
    private static float hitStopUntil;
    private const float HitStopScale = 0.06f;

    private SpriteRenderer view;
    private float life, delay, elapsed, length;
    private Vector3 baseScale;
    private bool reveal;
    private Color color;
    private bool isHitStopRunner;   // 멈칫을 풀어 주는 전용 오브젝트 (그림 없음)

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnPlay()
    {
        slashSprites.Clear();
        hitStopRunner = null;
        hitStopUntil = 0f;
    }

    // hitIndex번째 타격이 맞았을 때. finisher면 X자·흔들림·긴 멈칫
    public static void PlayHit(WeaponSkillSettings.ComboStyle style, Component owner, Vector3 caster, Vector3 target, int hitIndex, int hitCount, bool finisher)
    {
        if (!Application.isPlaying || style == null) return;
        Vector3 center = target + Vector3.up * style.slashHeight;
        Vector2 attack = (Vector2)(target - caster);
        float baseAngle = attack.sqrMagnitude > 0.0001f ? Mathf.Atan2(attack.y, attack.x) * Mathf.Rad2Deg : 0f;
        float growth = hitCount > 1 ? (float)hitIndex / (hitCount - 1) : 1f;

        // 원거리(화살·마법탄): 칼날 대신 명중 지점 반짝임. 마무리는 큰 반짝임 두 개 + 흔들림
        if (style.sparks)
        {
            Color spark = Color.Lerp(style.slashColor, Color.white, growth * 0.3f);
            if (finisher)
            {
                SkillFlourishVfx.Glint(center, spark, 2.2f, 0.3f);
                SkillFlourishVfx.Glint(center + (Vector3)(Random.insideUnitCircle * 0.15f), spark, 1.4f, 0.26f, 0.05f);
                CameraFollow sparkFollow = FindAnyObjectByType<CameraFollow>();
                if (sparkFollow != null && style.finisherShake > 0f) sparkFollow.Shake(style.finisherShake, style.finisherShakeTime);
                HitStop(style.finisherHitStop);
            }
            else
            {
                SkillFlourishVfx.Glint(center + (Vector3)(Random.insideUnitCircle * 0.1f), spark, Mathf.Lerp(1.1f, 1.6f, growth), 0.2f);
                HitStop(style.hitStop);
            }
            return;
        }

        if (finisher)
        {
            float length = style.finisherLength;
            Slash(center, baseAngle + 90f + 45f, length, style.slashColor, style.finisherLife, 0f, 1.25f);
            Slash(center, baseAngle + 90f - 45f, length, style.slashColor, style.finisherLife, 0.05f, 1.25f);
            CameraFollow follow = FindAnyObjectByType<CameraFollow>();
            if (follow != null && style.finisherShake > 0f) follow.Shake(style.finisherShake, style.finisherShakeTime);
            HitStop(style.finisherHitStop);
            if (owner != null) GameSfx.PlayFrom(SfxId.SwingHeavy, owner);
            return;
        }

        float side = hitIndex % 2 == 0 ? 1f : -1f;
        float jitter = Random.Range(-style.angleJitter, style.angleJitter);
        float angle = baseAngle + 90f + side * style.slashTilt + jitter;
        float scaledLength = Mathf.Lerp(style.slashLength, style.slashLength * style.growToward, growth);
        // 조금씩 다른 자리를 베도록 살짝 비킨다
        Vector3 offset = (Vector3)(Random.insideUnitCircle * 0.08f);
        Slash(center + offset, angle, scaledLength, Color.Lerp(style.slashColor, Color.white, growth * 0.35f), style.slashLife, 0f, Mathf.Lerp(0.85f, 1.1f, growth));
        HitStop(style.hitStop);
        if (owner != null) GameSfx.PlayFrom(SfxId.SwingDagger, owner);
    }

    // 빨라지는 타격의 잔상: 지금 플레이어 그림을 스킬 색으로 물들여 제자리에 잠깐 남긴다
    public static void Afterimage(Component owner, Color tint, float life)
    {
        if (!Application.isPlaying || owner == null) return;
        SpriteRenderer body = RogueAssassinationVfx.Body(owner);
        if (body == null || body.sprite == null || !body.enabled) return;
        var go = new GameObject("Flurry Afterimage");
        go.transform.SetPositionAndRotation(body.transform.position, body.transform.rotation);
        go.transform.localScale = body.transform.lossyScale;
        var renderer = go.AddComponent<SpriteRenderer>();
        renderer.sprite = body.sprite;
        renderer.flipX = body.flipX;
        renderer.flipY = body.flipY;
        renderer.sortingLayerID = body.sortingLayerID;
        renderer.sortingOrder = body.sortingOrder - 1;
        var vfx = go.AddComponent<FlurryComboVfx>();
        vfx.view = renderer;
        vfx.color = new Color(tint.r, tint.g, tint.b, 0.55f);
        vfx.life = Mathf.Max(0.05f, life);
        vfx.baseScale = go.transform.localScale;
        vfx.reveal = false;
        renderer.color = vfx.color;
    }

    // 마무리 뒤 합계: "5 HIT  87" (맞은 적 머리 위, 기존 피해 숫자와 같은 글자 프리팹)
    public static void ShowTotal(EnemyController target, int hits, int damage, Color color)
    {
        if (target == null || hits < 2 || !target.TryGetComponent(out UnitDamageText text)) return;
        text.ShowCustom(hits + " HIT  " + damage, Color.Lerp(color, Color.white, 0.35f));
    }

    private static void Slash(Vector3 center, float angle, float length, Color color, float life, float delay, float thickness)
    {
        Sprite sprite = SlashSprite(color);
        var go = new GameObject("Flurry Slash");
        float radians = angle * Mathf.Deg2Rad;
        Vector3 direction = new Vector3(Mathf.Cos(radians), Mathf.Sin(radians), 0f);
        // 그림의 왼쪽 끝(기준점)을 선의 시작에 두고 오른쪽으로 그어 나간다
        go.transform.position = center - direction * (length * 0.5f);
        go.transform.rotation = Quaternion.Euler(0f, 0f, angle);
        float native = sprite.rect.width / PixelsPerUnit;
        var renderer = go.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.sortingLayerName = SortingLayer;
        renderer.sortingOrder = 96;
        var vfx = go.AddComponent<FlurryComboVfx>();
        vfx.view = renderer;
        vfx.color = Color.white;
        vfx.life = Mathf.Max(0.05f, life);
        vfx.delay = delay;
        vfx.length = length / native;
        vfx.baseScale = new Vector3(vfx.length, thickness, 1f);
        vfx.reveal = true;
        go.transform.localScale = new Vector3(0f, thickness, 1f);
        renderer.enabled = delay <= 0f;
    }

    private void Update()
    {
        if (isHitStopRunner)
        {
            // 실제 시간이 다 됐거나 다른 곳이 시간을 바꿨으면 끝낸다(OnDestroy에서 원래 속도로 돌린다)
            if (Time.realtimeSinceStartup >= hitStopUntil || !Mathf.Approximately(Time.timeScale, HitStopScale))
                Destroy(gameObject);
            return;
        }
        if (view == null) { Destroy(gameObject); return; }
        if (delay > 0f)
        {
            delay -= Time.deltaTime;
            if (delay > 0f) return;
            view.enabled = true;
        }
        elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(elapsed / life);
        if (reveal)
        {
            // 앞 30%: 칼날이 지나가며 그려진다 / 뒤 70%: 가늘어지며 사라진다
            float draw = Mathf.Clamp01(t / 0.3f);
            float fade = Mathf.Clamp01((t - 0.3f) / 0.7f);
            transform.localScale = new Vector3(baseScale.x * (1f - (1f - draw) * (1f - draw)), baseScale.y * Mathf.Lerp(1f, 0.25f, fade), 1f);
            view.color = new Color(color.r, color.g, color.b, 1f - fade * fade);
        }
        else
        {
            view.color = new Color(color.r, color.g, color.b, color.a * (1f - t));
        }
        if (t >= 1f) Destroy(gameObject);
    }

    // 아주 짧게 게임 시간을 늦춰 '맞는 순간'에 멈칫한다(실제 시간 기준). 겹치면 긴 쪽까지. 다른 곳이 시간을 바꿨으면 손대지 않는다
    private static void HitStop(float seconds)
    {
        if (seconds <= 0f || !Application.isPlaying) return;
        if (!Mathf.Approximately(Time.timeScale, 1f) && !Mathf.Approximately(Time.timeScale, HitStopScale)) return;
        hitStopUntil = Mathf.Max(hitStopUntil, Time.realtimeSinceStartup + seconds);
        if (hitStopRunner == null)
        {
            var go = new GameObject("Flurry Hit Stop");
            hitStopRunner = go.AddComponent<FlurryComboVfx>();
            hitStopRunner.isHitStopRunner = true;
        }
        Time.timeScale = HitStopScale;
    }

    // 어떤 이유로든(씬 전환 포함) 풀어 주는 오브젝트가 사라지면 늦춘 시간을 반드시 되돌린다
    private void OnDestroy()
    {
        if (!isHitStopRunner) return;
        if (Mathf.Approximately(Time.timeScale, HitStopScale)) Time.timeScale = 1f;
        if (hitStopRunner == this) hitStopRunner = null;
    }

    // 플레이를 다시 시작했을 때 지난 플레이의 늦춘 시간이 남아 있지 않게
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RestoreTimeScale()
    {
        if (Mathf.Approximately(Time.timeScale, HitStopScale)) Time.timeScale = 1f;
    }

    // 48x11 도트 칼날 궤적. 양끝은 가늘고 가운데가 두꺼운 살짝 휜 줄. 흰 심 + 색 테두리 + 옅은 바깥선
    private static Sprite SlashSprite(Color tint)
    {
        Color32 key = tint;
        if (slashSprites.TryGetValue(key, out Sprite cached) && cached != null) return cached;
        const int width = 48, height = 11;
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "FlurrySlash" };
        var pixels = new Color32[width * height];
        Color32 core = new Color32(255, 255, 255, 255);
        Color32 edge = new Color32((byte)(tint.r * 255), (byte)(tint.g * 255), (byte)(tint.b * 255), 235);
        Color32 glow = new Color32((byte)(tint.r * 200), (byte)(tint.g * 200), (byte)(tint.b * 220), 110);
        float mid = (height - 1) * 0.5f;
        for (int x = 0; x < width; x++)
        {
            float t = x / (float)(width - 1);
            float half = Mathf.Pow(Mathf.Sin(Mathf.PI * t), 0.7f) * 3.6f;            // 두께(반지름, 픽셀)
            float bend = (t - 0.5f) * (t - 0.5f) * 8f - 1f;                            // 살짝 휜 칼날
            for (int y = 0; y < height; y++)
            {
                float d = Mathf.Abs(y - (mid + bend));
                Color32 c = new Color32(0, 0, 0, 0);
                if (half >= 0.5f)
                {
                    if (d <= half * 0.35f) c = core;
                    else if (d <= half) c = edge;
                    else if (d <= half + 1f) c = glow;
                }
                pixels[y * width + x] = c;
            }
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        Sprite sprite = Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0f, 0.5f), PixelsPerUnit);
        slashSprites[key] = sprite;
        return sprite;
    }
}

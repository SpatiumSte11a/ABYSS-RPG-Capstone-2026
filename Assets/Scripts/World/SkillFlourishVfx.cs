using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 스킬에 덧붙이는 작은 연출 모음. 판정·피해·턴·게임 시간은 건드리지 않는다(그림과 카메라 흔들림만).
// 모든 그림은 코드로 그린 도트(32px = 1칸)라 아트 파일이 필요 없다.
//  - Glint: 네 갈래 반짝임 (급소 찌르기 직전 칼끝, 치명타, 원거리 연타 명중)
//  - Crack: 바닥 금 (강타가 내려친 자리, 유닛 아래에 그려지고 잠시 뒤 사라짐)
//  - SmokeTrail: 두 지점 사이 연기 알갱이 줄 (그림자 교대)
//  - AfterimageTrail: 움직이는 동안 잔상을 일정 간격으로 남김 (회피 스텝)
//  - Stream / RisingMotes: 알갱이가 날아와 스며듦 (흡수), 몸에서 피어오름 (회복)
//  - DecoyMarker / AuraRing: 머리 위 표식, 발밑 원 (오래 붙어 있는 표시. 주인이 직접 지운다)
public sealed class SkillFlourishVfx : MonoBehaviour
{
    private const float PixelsPerUnit = 32f;
    private enum Mode { Pop, Fade, Mote }

    private static readonly Dictionary<string, Sprite> sprites = new();
    private static SkillFlourishVfx runner;

    private SpriteRenderer view;
    private Mode mode;
    private float life, elapsed, delay, size;
    private Color color;
    private Vector3 start, control, velocity;
    private Transform homing;
    private Vector3 homingOffset;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnPlay()
    {
        sprites.Clear();
        runner = null;
    }

    // ===== 한 번 재생 =====

    public static void Glint(Vector3 at, Color tint, float scale = 1f, float life = 0.22f, float delay = 0f)
    {
        if (!Application.isPlaying) return;
        Spawn("Glint", StarSprite(), at, Color.Lerp(tint, Color.white, 0.25f), Mode.Pop, life, scale, delay, 97);
    }

    public static void Crack(Vector3 at, float angle, float length, float life = 1.4f)
    {
        if (!Application.isPlaying) return;
        Sprite sprite = CrackSprite(Mathf.Abs(Mathf.RoundToInt(at.x * 7f + at.y * 13f)) % 3);
        var v = Spawn("Ground Crack", sprite, at, new Color(1f, 1f, 1f, 0.9f), Mode.Fade, life, 1f, 0f, 3, "World");
        v.transform.rotation = Quaternion.Euler(0f, 0f, angle);
        v.transform.localScale = new Vector3(length / (sprite.rect.width / PixelsPerUnit), 1f, 1f);
    }

    public static void SmokeTrail(Vector3 from, Vector3 to, Color tint, int puffs = 7)
    {
        if (!Application.isPlaying) return;
        for (int i = 0; i < puffs; i++)
        {
            float t = puffs > 1 ? i / (float)(puffs - 1) : 0f;
            Vector3 at = Vector3.Lerp(from, to, t) + (Vector3)(Random.insideUnitCircle * 0.12f) + Vector3.up * 0.25f;
            var v = Spawn("Shadow Puff", DotSprite(), at, new Color(tint.r, tint.g, tint.b, 0.75f), Mode.Pop, 0.45f, Random.Range(1.4f, 2.1f), t * 0.12f, 95);
            v.velocity = Vector3.up * 0.35f;
        }
    }

    // 날아와 스며드는 알갱이 (흡수). to를 따라간다
    public static void Stream(Vector3 from, Transform to, Color tint, int count = 8, float duration = 0.45f)
    {
        if (!Application.isPlaying || to == null) return;
        for (int i = 0; i < count; i++)
        {
            Vector3 jitter = (Vector3)(Random.insideUnitCircle * 0.25f);
            var v = Spawn("Drain Mote", DotSprite(), from + jitter + Vector3.up * 0.3f, tint, Mode.Mote, duration, Random.Range(0.8f, 1.2f), i * 0.03f, 97);
            v.start = v.transform.position;
            v.homing = to;
            v.homingOffset = Vector3.up * 0.35f;
            Vector3 mid = (v.start + to.position) * 0.5f;
            v.control = mid + (Vector3)(Random.insideUnitCircle.normalized * 0.7f) + Vector3.up * 0.4f;
        }
    }

    // 몸에서 피어오르는 알갱이 (회복)
    public static void RisingMotes(Transform around, Color tint, int count = 10)
    {
        if (!Application.isPlaying || around == null) return;
        for (int i = 0; i < count; i++)
        {
            Vector3 at = around.position + new Vector3(Random.Range(-0.35f, 0.35f), Random.Range(0f, 0.3f), 0f);
            var v = Spawn("Heal Mote", PlusSprite(), at, tint, Mode.Pop, Random.Range(0.5f, 0.75f), Random.Range(0.8f, 1.1f), i * 0.04f, 97);
            v.velocity = Vector3.up * Random.Range(0.7f, 1.1f);
        }
    }

    // 움직이는 동안 interval마다 잔상을 남긴다 (실제 이동은 건드리지 않음)
    public static void AfterimageTrail(Component owner, Color tint, float duration = 0.3f, float interval = 0.05f)
    {
        if (!Application.isPlaying || owner == null) return;
        Runner.StartCoroutine(TrailRoutine(owner, tint, duration, interval));
    }

    private static IEnumerator TrailRoutine(Component owner, Color tint, float duration, float interval)
    {
        float elapsed = 0f;
        while (elapsed < duration && owner != null)
        {
            FlurryComboVfx.Afterimage(owner, tint, 0.22f);
            yield return new WaitForSeconds(interval);
            elapsed += interval;
        }
    }

    // ===== 오래 붙는 표시 (반환한 오브젝트를 주인이 지운다) =====

    // 머리 위에서 위아래로 살짝 흔들리는 표식 (미끼 등). parent를 따라다닌다
    public static GameObject DecoyMarker(Transform parent, Color tint, float height = 1.05f)
    {
        if (!Application.isPlaying || parent == null) return null;
        var go = new GameObject("Decoy Marker");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = Vector3.up * height;
        var r = go.AddComponent<SpriteRenderer>();
        r.sprite = ChevronSprite();
        r.color = tint;
        r.sortingLayerName = "Effects";
        r.sortingOrder = 98;
        go.AddComponent<SkillFlourishBob>();
        return go;
    }

    // 발밑에서 천천히 숨 쉬는 타원 (버프가 켜진 동안). parent를 따라다닌다
    public static SpriteRenderer AuraRing(Transform parent, Color tint)
    {
        if (!Application.isPlaying || parent == null) return null;
        var go = new GameObject("Buff Aura Ring");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(0f, -0.38f, 0f);
        var r = go.AddComponent<SpriteRenderer>();
        r.sprite = RingSprite();
        r.color = tint;
        r.sortingLayerName = "World";
        r.sortingOrder = 3;
        return r;
    }

    // ===== 내부 =====

    private static MonoBehaviour Runner
    {
        get
        {
            if (runner == null)
            {
                var go = new GameObject("Skill Flourish Runner");
                runner = go.AddComponent<SkillFlourishVfx>();
                runner.mode = Mode.Fade;
                runner.life = float.PositiveInfinity;
            }
            return runner;
        }
    }

    private static SkillFlourishVfx Spawn(string name, Sprite sprite, Vector3 at, Color tint, Mode mode, float life, float size, float delay, int order, string layer = "Effects")
    {
        var go = new GameObject(name);
        go.transform.position = at;
        var r = go.AddComponent<SpriteRenderer>();
        r.sprite = sprite;
        r.sortingLayerName = layer;
        r.sortingOrder = order;
        r.color = tint;
        r.enabled = delay <= 0f;
        var v = go.AddComponent<SkillFlourishVfx>();
        v.view = r;
        v.mode = mode;
        v.life = Mathf.Max(0.05f, life);
        v.size = size;
        v.delay = delay;
        v.color = tint;
        go.transform.localScale = Vector3.one * size;
        return v;
    }

    private void Update()
    {
        if (view == null) return;   // 러너(코루틴 전용)는 그림이 없고 스스로 지우지 않는다
        if (delay > 0f)
        {
            delay -= Time.deltaTime;
            if (delay > 0f) return;
            view.enabled = true;
            if (mode == Mode.Mote) start = transform.position;
        }
        elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(elapsed / life);
        transform.position += velocity * Time.deltaTime;
        switch (mode)
        {
            case Mode.Pop:
                // 빠르게 커졌다가 천천히 줄며 사라진다
                float grow = t < 0.25f ? Mathf.SmoothStep(0.2f, 1.15f, t / 0.25f) : Mathf.Lerp(1.15f, 0.4f, (t - 0.25f) / 0.75f);
                transform.localScale = Vector3.one * size * grow;
                view.color = new Color(color.r, color.g, color.b, color.a * (t < 0.5f ? 1f : 1f - (t - 0.5f) * 2f));
                break;
            case Mode.Fade:
                // 대부분 그대로 있다가 끝에서 사라진다
                view.color = new Color(color.r, color.g, color.b, color.a * (t < 0.6f ? 1f : 1f - (t - 0.6f) / 0.4f));
                break;
            case Mode.Mote:
                Vector3 end = homing != null ? homing.position + homingOffset : start;
                float e = t * t;
                transform.position = (1 - e) * (1 - e) * start + 2 * (1 - e) * e * control + e * e * end;
                transform.localScale = Vector3.one * size * Mathf.Lerp(1f, 0.5f, t);
                break;
        }
        if (t >= 1f) Destroy(gameObject);
    }

    // ----- 도트 그림 (처음 쓸 때 한 번 만든다) -----

    private static Sprite Make(string key, int w, int h, System.Func<int, int, Color32> paint, Vector2 pivot)
    {
        if (sprites.TryGetValue(key, out Sprite cached) && cached != null) return cached;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = key };
        var px = new Color32[w * h];
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) px[y * w + x] = paint(x, y);
        tex.SetPixels32(px);
        tex.Apply(false, true);
        Sprite s = Sprite.Create(tex, new Rect(0, 0, w, h), pivot, PixelsPerUnit);
        sprites[key] = s;
        return s;
    }

    private static readonly Color32 Clear = new Color32(0, 0, 0, 0);
    private static readonly Color32 White = new Color32(255, 255, 255, 255);
    private static readonly Color32 Soft = new Color32(255, 255, 255, 150);

    // 9x9 네 갈래 별
    private static Sprite StarSprite() => Make("star", 9, 9, (x, y) =>
    {
        int dx = Mathf.Abs(x - 4), dy = Mathf.Abs(y - 4);
        if (dx == 0 && dy <= 4 || dy == 0 && dx <= 4) return dx + dy <= 1 ? White : (dx + dy <= 3 ? White : Soft);
        if (dx == 1 && dy == 1) return Soft;
        return Clear;
    }, new Vector2(0.5f, 0.5f));

    // 5x5 둥근 알갱이
    private static Sprite DotSprite() => Make("dot", 5, 5, (x, y) =>
    {
        int d = (x - 2) * (x - 2) + (y - 2) * (y - 2);
        return d <= 1 ? White : d <= 4 ? Soft : Clear;
    }, new Vector2(0.5f, 0.5f));

    // 5x5 십자 (회복)
    private static Sprite PlusSprite() => Make("plus", 5, 5, (x, y) =>
        (x == 2 && y >= 1 && y <= 3) || (y == 2 && x >= 1 && x <= 3) ? White : (x == 2 || y == 2) ? Soft : Clear,
        new Vector2(0.5f, 0.5f));

    // 9x6 아래를 가리키는 꺾쇠 (머리 위 표식)
    private static Sprite ChevronSprite() => Make("chevron", 9, 6, (x, y) =>
    {
        int row = 5 - y;                 // 위에서부터
        int left = row, right = 8 - row;
        if (row > 4) return Clear;
        return (x == left || x == right || x == left + 1 || x == right - 1) && left <= right ? White : Clear;
    }, new Vector2(0.5f, 0f));

    // 40x14 타원 테두리 (발밑 원)
    private static Sprite RingSprite() => Make("ring", 40, 14, (x, y) =>
    {
        float nx = (x - 19.5f) / 19.5f, ny = (y - 6.5f) / 6.5f;
        float r = nx * nx + ny * ny;
        if (r > 1f) return Clear;
        if (r > 0.72f) return White;
        if (r > 0.55f) return Soft;
        return new Color32(255, 255, 255, 28);
    }, new Vector2(0.5f, 0.5f));

    // 40x12 바닥 금 (지그재그, 가는 잔금 두어 개). variant로 모양을 조금 바꾼다
    private static Sprite CrackSprite(int variant)
    {
        return Make("crack" + variant, 40, 12, (x, y) =>
        {
            // 결정적인 지그재그: 같은 variant면 같은 모양
            float main = 6f + Mathf.Sin(x * 0.9f + variant * 2.1f) * 1.6f + Mathf.Sin(x * 2.3f + variant) * 0.8f;
            float edge = Mathf.Min(x, 39 - x) / 6f;          // 양끝은 가늘게
            float d = Mathf.Abs(y - main);
            if (d < 0.6f + Mathf.Min(1f, edge) * 0.6f) return new Color32(14, 10, 18, 235);
            if (d < 1.4f + Mathf.Min(1f, edge) * 0.4f) return new Color32(60, 52, 70, 120);
            // 잔금: 가운데 근처에서 위아래로 짧게 갈라진다
            int branch = 12 + variant * 6;
            if (Mathf.Abs(x - branch) <= 3 && Mathf.Abs(y - (main + (x - branch) * 0.9f)) < 0.6f) return new Color32(20, 16, 26, 200);
            if (Mathf.Abs(x - (branch + 12)) <= 2 && Mathf.Abs(y - (main - (x - branch - 12) * 1.1f)) < 0.6f) return new Color32(20, 16, 26, 200);
            return Clear;
        }, new Vector2(0.5f, 0.5f));
    }
}

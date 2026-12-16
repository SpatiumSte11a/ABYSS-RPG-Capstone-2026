using UnityEngine;
using UnityEngine.UI;

// 레벨 업 순간 플레이어에게 보여 주는 연출.
//  - 발밑에서 금빛 원이 퍼지고, 몸 뒤로 빛 기둥이 솟고, 반짝이가 위로 떠오른다.
//  - 머리 위에 "LEVEL UP!" 글자가 튀어나왔다가 사라진다 (한국어 설정이면 UITextLocalizer가 "레벨 업!"으로 바꾼다).
// 플레이어 프리팹은 건드리지 않는다. LevelUpEffectWatcher가 플레이어의 LevelChanged 이벤트에 연결하고,
// 레벨이 오를 때마다 Play()로 Resources/LevelUpEffect 프리팹을 하나 만든다 (끝나면 스스로 사라진다).
// 모양(색·시간·크기)은 Assets/Resources/LevelUpEffect.prefab에서 고친다. 그림은 코드에서 픽셀 단위로 만든다.
public sealed class LevelUpEffect : MonoBehaviour
{
    private const float PixelsPerUnit = 32f;

    [Tooltip("머리 위 글자에 쓸 프리팹 (Assets/Prefabs/FloatingText.prefab)")]
    [SerializeField] private FloatingText textPrefab;

    [Tooltip("조명을 받지 않는 스프라이트 재질 (어두운 던전에서도 밝게 보이게)")]
    [SerializeField] private Material unlitMaterial;

    [SerializeField] private string message = "LEVEL UP!";
    [SerializeField] private Color textColor = new Color(1f, 0.86f, 0.3f);
    [SerializeField] private Color glowColor = new Color(1f, 0.82f, 0.35f);
    [SerializeField] private Color sparkColor = new Color(1f, 0.97f, 0.75f);

    [Tooltip("연출 전체 시간(초)")]
    [SerializeField, Min(0.5f)] private float duration = 1.8f;

    [Tooltip("글자 크기 (픽셀)")]
    [SerializeField, Min(8)] private int fontSize = 16;

    [SerializeField, Range(4, 24)] private int sparkCount = 12;

    private static Sprite glowSprite, ringSprite, pillarSprite, sparkSprite;

    private Transform target;
    private Renderer targetBody;
    private float elapsed;

    private SpriteRenderer glow, ring, pillar;
    private SpriteRenderer[] sparks;
    private Vector2[] sparkStart;
    private float[] sparkDelay, sparkSpeed;
    private FloatingText label;
    private Text labelText;
    private Shadow[] labelShadows;
    private float bodyHeight = 1f;

    public static void Play(Transform player)
    {
        if (player == null) return;
        LevelUpEffect prefab = Resources.Load<LevelUpEffect>("LevelUpEffect");
        LevelUpEffect effect = prefab != null
            ? Instantiate(prefab)
            : new GameObject("LevelUpEffect").AddComponent<LevelUpEffect>();
        effect.Begin(player);
    }

    private void Begin(Transform player)
    {
        target = player;
        targetBody = FindBody(player);

        // 벽(Foreground)보다 앞에 표시하고, 메뉴 UI의 순서는 유지한다.
        int layer = SortingLayer.NameToID("Effects");
        int order = 0;
        if (targetBody != null) bodyHeight = Mathf.Max(0.5f, targetBody.bounds.size.y);

        EnsureSprites();
        glow = MakeSprite("Glow", glowSprite, layer, order - 2);
        ring = MakeSprite("Ring", ringSprite, layer, order - 1);
        pillar = MakeSprite("Pillar", pillarSprite, layer, order - 1);

        sparks = new SpriteRenderer[sparkCount];
        sparkStart = new Vector2[sparkCount];
        sparkDelay = new float[sparkCount];
        sparkSpeed = new float[sparkCount];
        for (int i = 0; i < sparkCount; i++)
        {
            // 앞뒤로 섞어서 몸을 감싸며 올라가는 것처럼 보이게 한다
            sparks[i] = MakeSprite("Spark", sparkSprite, layer, order + (i % 2 == 0 ? 1 : -1));
            float angle = (i + Random.Range(-0.3f, 0.3f)) / sparkCount * Mathf.PI * 2f;
            sparkStart[i] = new Vector2(Mathf.Cos(angle) * 0.42f, Mathf.Sin(angle) * 0.16f);
            sparkDelay[i] = Random.Range(0f, 0.55f);
            sparkSpeed[i] = Random.Range(0.9f, 1.5f);
        }

        if (textPrefab != null)
        {
            label = Instantiate(textPrefab, transform);
            label.ShowPersistent(message, textColor);
            labelText = label.GetComponentInChildren<Text>();
            if (labelText != null)
            {
                labelText.fontSize = fontSize;
                labelText.horizontalOverflow = HorizontalWrapMode.Overflow;
                labelText.verticalOverflow = VerticalWrapMode.Overflow;
                labelShadows = labelText.GetComponents<Shadow>();
            }
        }

        UpdateVisuals();
    }

    private void LateUpdate()
    {
        if (target == null)
        {
            Destroy(gameObject);
            return;
        }

        elapsed += Time.unscaledDeltaTime;
        UpdateVisuals();

        if (elapsed >= duration)
            Destroy(gameObject);
    }

    private void UpdateVisuals()
    {
        // 발 위치: 몸 스프라이트의 아래 끝. 몸을 못 찾으면 플레이어 위치
        Vector3 feet = target.position;
        if (targetBody != null)
        {
            Bounds bounds = targetBody.bounds;
            feet = new Vector3(bounds.center.x, bounds.min.y + 0.06f, target.position.z);
        }
        transform.position = feet;

        float t = elapsed / duration;

        // 발밑 빛: 빠르게 켜졌다가 끝에서 사라진다. 살짝 맥박친다
        float glowIn = Smooth(Mathf.Clamp01(elapsed / 0.18f));
        float glowOut = 1f - Smooth(Mathf.InverseLerp(0.6f, 1f, t));
        float pulse = 1f + 0.06f * Mathf.Sin(elapsed * 14f);
        glow.transform.localScale = Vector3.one * (0.7f + 0.3f * glowIn) * pulse;
        glow.color = WithAlpha(glowColor, 0.85f * glowIn * glowOut);

        // 퍼지는 고리: 0.7초 동안 넓어지며 옅어진다
        float ringT = Mathf.Clamp01(elapsed / 0.7f);
        ring.transform.localScale = Vector3.one * Mathf.Lerp(0.45f, 1.6f, EaseOut(ringT));
        ring.color = WithAlpha(Color.Lerp(Color.white, glowColor, ringT), 1f - ringT);

        // 빛 기둥: 아래에서 위로 솟았다가 가늘어지며 사라진다
        float rise = EaseOut(Mathf.Clamp01(elapsed / 0.3f));
        float pillarOut = 1f - Smooth(Mathf.InverseLerp(0.35f, 0.85f, t));
        float pillarScaleY = bodyHeight * 1.5f / (pillarSprite.rect.height / PixelsPerUnit);
        pillar.transform.localScale = new Vector3(Mathf.Lerp(1f, 0.55f, Mathf.InverseLerp(0.3f, 0.85f, t)), pillarScaleY * rise, 1f);
        pillar.color = WithAlpha(glowColor, 0.55f * pillarOut);

        // 반짝이: 원 둘레에서 출발해 흔들리며 위로 떠오른다
        for (int i = 0; i < sparks.Length; i++)
        {
            float life = (elapsed - sparkDelay[i]) / 0.9f;
            bool alive = life > 0f && life < 1f;
            sparks[i].enabled = alive;
            if (!alive) continue;
            float wobble = Mathf.Sin((elapsed + i) * 9f) * 0.04f;
            Vector2 start = sparkStart[i];
            sparks[i].transform.localPosition = Snap(new Vector3(
                start.x * (1f - 0.35f * life) + wobble,
                start.y + life * bodyHeight * 1.2f * sparkSpeed[i], 0f));
            // 깜빡이며 사라진다
            float twinkle = (Mathf.Floor(elapsed * 16f + i) % 3f) == 0f ? 0.55f : 1f;
            sparks[i].color = WithAlpha(sparkColor, (1f - life) * twinkle);
        }

        // 글자: 머리 위에서 커지며 튀어나왔다가(살짝 넘쳤다 돌아옴) 떠오르며 사라진다
        if (label != null)
        {
            float pop = Mathf.Clamp01(elapsed / 0.28f);
            float scale = pop < 1f ? BackOut(pop) : 1f;
            float textRise = 0.25f * EaseOut(Mathf.InverseLerp(0.2f, 1f, t));
            label.transform.localPosition = new Vector3(0f, bodyHeight + 0.3f + textRise, 0f);
            label.transform.localScale = Vector3.one * (textPrefab.transform.localScale.x * Mathf.Max(0.01f, scale));
            float fade = 1f - Smooth(Mathf.InverseLerp(0.72f, 1f, t));
            if (labelText != null)
            {
                // 금색과 흰색 사이를 빠르게 오가며 반짝인다 (처음 0.5초)
                float shine = elapsed < 0.5f ? 0.5f + 0.5f * Mathf.Sin(elapsed * 40f) : 0f;
                labelText.color = WithAlpha(Color.Lerp(textColor, Color.white, shine * 0.6f), fade);
                if (labelShadows != null)
                    foreach (Shadow shadow in labelShadows)
                    {
                        Color c = shadow.effectColor;
                        c.a = Mathf.Min(c.a, fade);
                        shadow.effectColor = c;
                    }
            }
        }
    }

    private SpriteRenderer MakeSprite(string objectName, Sprite sprite, int layer, int order)
    {
        var child = new GameObject(objectName);
        child.transform.SetParent(transform, false);
        var renderer = child.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.sortingLayerID = layer;
        renderer.sortingOrder = order;
        if (unlitMaterial != null) renderer.sharedMaterial = unlitMaterial;
        return renderer;
    }

    private static Renderer FindBody(Transform player)
    {
        // 플레이어 몸 = 가장 큰 SpriteRenderer (그림자·무기 같은 작은 것은 건너뛴다)
        Renderer best = null;
        float bestArea = 0f;
        foreach (SpriteRenderer renderer in player.GetComponentsInChildren<SpriteRenderer>())
        {
            if (!renderer.enabled || renderer.sprite == null) continue;
            float area = renderer.bounds.size.x * renderer.bounds.size.y;
            if (area > bestArea) { bestArea = area; best = renderer; }
        }
        return best;
    }

    // ---------- 픽셀 그림 (한 번만 만든다) ----------

    private static void EnsureSprites()
    {
        if (glowSprite != null) return;
        glowSprite = Build(40, 16, (x, y) =>
        {
            // 납작한 타원. 가운데가 밝고 바깥으로 갈수록 4단계로 옅어진다 (픽셀 느낌)
            float d = Ellipse(x, y, 40, 16);
            if (d > 1f) return 0f;
            return Mathf.Ceil((1f - d) * 4f) / 4f;
        });
        ringSprite = Build(48, 20, (x, y) =>
        {
            float d = Ellipse(x, y, 48, 20);
            return d <= 1f && d > 0.8f ? 1f : 0f;
        });
        pillarSprite = Build(14, 48, (x, y) =>
        {
            // 가운데가 밝은 세로 빛. 위쪽으로 갈수록 옅어진다
            float across = 1f - Mathf.Abs((x + 0.5f) / 14f * 2f - 1f);
            float up = 1f - (y + 0.5f) / 48f;
            float v = Mathf.Ceil(across * 3f) / 3f * Mathf.Ceil(up * 4f) / 4f;
            return v;
        }, pivotY: 0f);
        sparkSprite = Build(3, 3, (x, y) => x == 1 || y == 1 ? (x == 1 && y == 1 ? 1f : 0.6f) : 0f);
    }

    private delegate float PixelAlpha(int x, int y);

    private static Sprite Build(int width, int height, PixelAlpha alpha, float pivotY = 0.5f)
    {
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
            name = "LevelUpEffect"
        };
        var pixels = new Color32[width * height];
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                pixels[y * width + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha(x, y)));
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, pivotY), PixelsPerUnit);
    }

    private static float Ellipse(int x, int y, int width, int height)
    {
        float dx = (x + 0.5f) / width * 2f - 1f;
        float dy = (y + 0.5f) / height * 2f - 1f;
        return Mathf.Sqrt(dx * dx + dy * dy);
    }

    private static Vector3 Snap(Vector3 local) => new Vector3(
        Mathf.Round(local.x * PixelsPerUnit) / PixelsPerUnit,
        Mathf.Round(local.y * PixelsPerUnit) / PixelsPerUnit, 0f);

    private static Color WithAlpha(Color color, float alpha) { color.a = alpha; return color; }
    private static float Smooth(float t) => t * t * (3f - 2f * t);
    private static float EaseOut(float t) => 1f - (1f - t) * (1f - t);
    private static float BackOut(float t) { const float s = 2.2f; t -= 1f; return t * t * ((s + 1f) * t + s) + 1f; }
}

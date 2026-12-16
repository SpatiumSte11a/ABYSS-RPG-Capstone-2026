using UnityEngine;

// 맞는 순간 유닛 그림을 잠깐 Flash Color로 물들였다가 원래 색으로 되돌린다.
// SpriteRenderer의 Color만 잠깐 바꾸고 그림·머티리얼은 건드리지 않는다.
// UnitStats의 DamageTaken(실제로 데미지를 받은 순간)에만 반응한다.
// 능력치·장비 변경으로 최대 HP가 다시 계산될 때는 번쩍이지 않는다.
public class UnitHitFlash : MonoBehaviour
{
    [Tooltip("데미지를 알려줄 UnitStats. 컴포넌트를 붙이면 같은 오브젝트의 UnitStats가 자동으로 들어간다")]
    [SerializeField] private UnitStats stats;

    [Tooltip("번쩍일 유닛 그림. 컴포넌트를 붙이면 자식 'Visual'의 SpriteRenderer가 자동으로 들어간다")]
    [SerializeField] private SpriteRenderer sprite;

    [Tooltip("맞는 순간의 색. 그림 색에 곱해지므로 흰색은 변화가 없다")]
    [SerializeField] private Color flashColor = new Color(1f, 0.35f, 0.35f);

    [Tooltip("원래 색으로 돌아오는 데 걸리는 시간(초)")]
    [SerializeField, Min(0.01f)] private float duration = 0.15f;

    private Color startColor;
    private float flashTimeLeft;

    private void Awake()
    {
        if (sprite != null)
            startColor = sprite.color;
    }

    private void OnEnable()
    {
        if (stats != null)
            stats.DamageTaken += OnDamageTaken;
    }

    private void OnDisable()
    {
        if (stats != null)
            stats.DamageTaken -= OnDamageTaken;

        // 끄면 원래 색으로 되돌린다
        flashTimeLeft = 0f;

        if (sprite != null)
            sprite.color = startColor;
    }

    private void Start()
    {
        if (stats == null || sprite == null)
        {
            Debug.LogWarning($"{name}: UnitHitFlash의 Stats와 Sprite를 연결해 주세요.", this);
            enabled = false;
        }
    }

    private void OnDamageTaken(int damage)
    {
        flashTimeLeft = duration;
    }

    private void Update()
    {
        if (flashTimeLeft <= 0f)
            return;

        flashTimeLeft -= Time.deltaTime;

        // 처음엔 Flash Color, 시간이 지나면서 원래 색으로
        float strength = Mathf.Clamp01(flashTimeLeft / duration);
        sprite.color = Color.Lerp(startColor, flashColor, strength);
    }

    // Inspector에서 컴포넌트를 붙이는 순간 한 번 실행된다
    private void Reset()
    {
        stats = GetComponent<UnitStats>();
        sprite = GetComponentInChildren<SpriteRenderer>();
    }
}

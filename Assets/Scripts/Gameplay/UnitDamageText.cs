using System.Collections.Generic;
using UnityEngine;

// 맞으면 머리 위에 "-27", 회복하면 "+5"를 띄운다.
// Damage labels use the post-mitigation damage before the remaining-HP clamp.
// Healing labels still use actual restored HP.
//  - 기본 공격·무기 스킬은 CombatSystem 결과에 따라 MISS / DODGE / BLOCK / CRITICAL을 함께 띄운다.
//    불·얼음·화상 같은 일반 피해는 빨간 숫자만 띄운다.
//  - 능력치·장비가 바뀌어 최대 HP가 다시 계산될 때는 숫자를 띄우지 않는다.
// 숫자 모양은 Popup Prefab(Assets/Prefabs/FloatingText.prefab)에서 고치고, 이 컴포넌트는 내용·색·높이만 정한다.
public class UnitDamageText : MonoBehaviour
{
    [Tooltip("데미지와 회복을 알려줄 UnitStats. 컴포넌트를 붙이면 같은 오브젝트의 UnitStats가 자동으로 들어간다")]
    [SerializeField] private UnitStats stats;

    [Tooltip("띄울 글자 프리팹 (Assets/Prefabs/FloatingText.prefab)")]
    [SerializeField] private FloatingText popupPrefab;

    [Tooltip("숫자가 나타날 높이 (월드 단위, 1픽셀 = 0.03125). 유닛을 선택하면 Scene 뷰에 빨간 점으로 보인다")]
    [SerializeField] private float height = 1.2f;

    [SerializeField] private Color damageColor = new Color(1f, 0.35f, 0.35f);
    [SerializeField] private Color healColor = new Color(0.45f, 1f, 0.5f);

    [Header("Combat Result")]
    [SerializeField] private Color missColor = new Color(0.62f, 0.62f, 0.66f);
    [SerializeField] private Color dodgeColor = new Color(0.55f, 0.88f, 0.95f);
    [SerializeField] private Color blockColor = new Color(0.5f, 0.62f, 0.95f);
    [SerializeField] private Color criticalColor = new Color(1f, 0.8f, 0.3f);

    [Tooltip("치명타 숫자 글자 크기. 프리팹 Label의 기본 크기는 12")]
    [SerializeField, Min(1)] private int criticalNumberSize = 14;

    [Tooltip("글자 한 줄의 높이 (월드 단위). CRITICAL처럼 줄이 늘어나면 그만큼 위로 올려서 숫자 위치가 평소와 같게 한다")]
    [SerializeField] private float lineHeight = 0.45f;

    [Tooltip("빠르게 여러 번 맞았을 때 겹치지 않도록 이전 글자를 위로 밀어 올릴 때 둘 사이의 간격 (월드 단위, 1픽셀 = 0.03125)")]
    [SerializeField, Min(0f)] private float stackGap = 0.0625f;

    [Tooltip("켜면 표시한 숫자를 Console에 남긴다. 'ATTACK RESULT: Damage=..' 로그와 비교해서 확인할 때 쓴다")]
    [SerializeField] private bool logToConsole;

    private const float PixelsPerUnit = 32f;

    // 적이면 안개 속에 있을 때 글자를 띄우지 않는다(위치가 드러나지 않게). 플레이어는 null이라 항상 띄운다
    private EnemyController enemy;
    private FogOfWar fog;

    // 이 유닛이 띄운 글자 중 아직 보이는 것 (0번이 가장 최근). 위치를 정할 때만 쓰고 글자를 지우지는 않는다
    private readonly List<FloatingText> activePopups = new List<FloatingText>();

    private void Awake()
    {
        enemy = GetComponent<EnemyController>();
    }

    private void OnEnable()
    {
        if (stats == null)
            return;

        stats.HitDisplayReported += OnHitReported;
        stats.HealthRestored += OnHealthRestored;
    }

    private void OnDisable()
    {
        // 참조만 비운다. 이미 띄운 글자는 유닛이 죽어도 끝까지 보인다
        activePopups.Clear();

        if (stats == null)
            return;

        stats.HitDisplayReported -= OnHitReported;
        stats.HealthRestored -= OnHealthRestored;
    }

    private void Start()
    {
        if (stats == null || popupPrefab == null)
            Debug.LogWarning($"{name}: UnitDamageText의 Stats와 Popup Prefab을 연결해 주세요.", this);

        if (enemy != null)
            fog = FindAnyObjectByType<FogOfWar>();
    }

    // result가 null이면 일반 피해(불, 얼음 등)
    private void OnHitReported(CombatResult result, int damage)
    {
        if (result == null)
        {
            if (damage > 0)
                Show("-" + damage, damageColor);
            return;
        }

        if (result.dodged)
        {
            Show("DODGE", dodgeColor);
            return;
        }

        if (!result.hit)
        {
            Show("MISS", missColor);
            return;
        }

        // 치명타와 막기는 함께 일어날 수 있으므로 둘 다 적는다
        string labels = "";
        if (result.critical)
            labels += "CRITICAL\n";
        if (result.blocked)
            labels += "BLOCK\n";

        Color color = result.critical ? criticalColor : result.blocked ? blockColor : damageColor;

        if (damage <= 0)
        {
            // 막아서 0이 됐을 때는 '-0' 없이 글자만 (치명타였다면 CRITICAL도 함께)
            if (result.blocked)
                Show(labels.TrimEnd('\n'), color);
            return;
        }

        string number = "-" + damage;
        if (result.critical)
            number = "<size=" + criticalNumberSize + ">" + number + "</size>";

        Show(labels + number, color);
    }

    private void OnHealthRestored(int amount)
    {
        Show("+" + amount, healColor);
    }

    // 다른 연출이 같은 글자 프리팹·쌓기 규칙으로 글을 띄울 때 (예: 연속 공격 합계 "5 HIT  87")
    public void ShowCustom(string text, Color color) => Show(text, color);

    private void Show(string text, Color color)
    {
        // F8 디버그 전체 공개 중에는 적 그림처럼 글자도 보여준다
        bool revealAll = fog != null && fog.isActiveAndEnabled && fog.DebugRevealAll;
        bool townTrainingTarget =
            enemy != null &&
            enemy.IsPassiveTrainingTarget &&
            gameObject.scene.name == "Town" &&
            (fog == null || !fog.isActiveAndEnabled);

        if (enemy != null &&
            !townTrainingTarget &&
            !revealAll &&
            !enemy.IsVisibleToPlayer(fog))
            return;

        if (logToConsole)
            Debug.Log($"[DamageText] {name}: {text}", this);

        if (popupPrefab == null)
            return;

        // 유닛이 죽어서 사라져도 숫자는 끝까지 보이도록 유닛의 자식으로 붙이지 않는다
        // 줄이 늘어난 만큼 위로 올려서 아래 줄(숫자)이 체력바를 가리지 않게 한다
        int extraLines = text.Split('\n').Length - 1;
        Vector3 position = transform.position + Vector3.up * (height + extraLines * lineHeight * 0.5f);
        FloatingText popup = Instantiate(popupPrefab, position, Quaternion.identity);
        popup.Show(text, color);
        StackAbove(popup);
    }

    // 새 글자는 원래 자리에 두고, 아직 보이는 이전 글자를 그 위로 밀어 올린다.
    // 시작 위치끼리 비교한다. 먼저 뜬 글자는 언제나 더 많이 떠올라 있으므로 나중에도 겹치지 않는다.
    private void StackAbove(FloatingText newest)
    {
        activePopups.RemoveAll(popup => popup == null || popup.IsExpired);

        float limit = newest.StartTop + stackGap;
        foreach (FloatingText older in activePopups)
        {
            float overlap = limit - older.StartBottom;
            if (overlap > 0f)
                older.ShiftUp(Mathf.Ceil(overlap * PixelsPerUnit - 0.001f) / PixelsPerUnit);
            limit = older.StartTop + stackGap;
        }

        activePopups.Insert(0, newest);
    }

    // Inspector에서 컴포넌트를 붙이는 순간 한 번 실행된다
    private void Reset()
    {
        stats = GetComponent<UnitStats>();
    }

    // 플레이하지 않아도 숫자가 나타날 위치를 Scene 뷰에서 볼 수 있게 한다
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = damageColor;
        Gizmos.DrawWireSphere(transform.position + Vector3.up * height, 0.05f);
    }
}

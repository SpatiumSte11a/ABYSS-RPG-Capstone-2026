using UnityEngine;

// 적의 경계 상태를 머리 위에 계속 표시한다. 평상시와 안개 속에서는 숨긴다.
//   전투 "!" / 강한 공격 예고 중 빨간 "!!" / 허덕임 노란 "@" / 조사·수색 "?" / 시야 가장자리 의심 흰색 "!"
// 글자 모양은 Popup Prefab(Assets/Prefabs/FloatingText.prefab)에서 고친다.
// 상태는 EnemyController를 읽기만 한다.
public class EnemyAlertIcon : MonoBehaviour
{
    [Tooltip("상태를 읽을 EnemyController. 컴포넌트를 붙이면 같은 오브젝트의 EnemyController가 자동으로 들어간다")]
    [SerializeField] private EnemyController enemy;

    [Tooltip("띄울 글자 프리팹 (Assets/Prefabs/FloatingText.prefab)")]
    [SerializeField] private FloatingText popupPrefab;

    [Tooltip("표시가 나타날 높이 (월드 단위, 1픽셀 = 0.03125). 유닛을 선택하면 Scene 뷰에 노란 점으로 보인다")]
    [SerializeField] private float height = 1.2f;

    [SerializeField] private string text = "!";
    [SerializeField] private Color color = new Color(1f, 0.85f, 0.25f);

    [Header("Investigation")]
    [SerializeField] private string investigateText = "?";
    [SerializeField] private Color investigateColor = new Color(0.75f, 0.9f, 1f);
    [SerializeField] private string suspicionText = "!";
    [SerializeField] private Color suspicionColor = new Color(1f, 1f, 1f);

    [Header("Wind Up")]
    [Tooltip("강한 공격을 예고하는 동안(다음 턴에 돌진·강타) 표시")]
    [SerializeField] private string windUpText = "!!";
    [Tooltip("강한 공격을 예고하는 동안(다음 턴에 돌진·강타) 표시")]
    [SerializeField] private Color windUpColor = new Color(1f, 0.25f, 0.2f);

    [Header("Stagger")]
    [Tooltip("허덕이는(기절) 동안 표시")]
    [SerializeField] private string staggerText = "@";
    [Tooltip("허덕이는(기절) 동안 표시")]
    [SerializeField] private Color staggerColor = new Color(1f, 0.9f, 0.2f);

    private FloatingText mark;
    private EnemyAlertState lastAlertState;

    private void Start()
    {
        if (enemy == null || popupPrefab == null)
        {
            Debug.LogWarning($"{name}: EnemyAlertIcon의 Enemy와 Popup Prefab을 연결해 주세요.", this);
            enabled = false;
            return;
        }

        mark = Instantiate(popupPrefab, transform.position, Quaternion.identity);
        mark.gameObject.SetActive(false);
    }

    // 적이 이동한 뒤에 따라가도록 LateUpdate에서 갱신한다
    private void LateUpdate()
    {
        string content = text;
        Color markColor = color;
        bool show = enemy.IsRevealed && !enemy.IsDead && TryGetMark(out content, out markColor);

        // 플레이어를 발견해 전투 "!"가 뜨는 순간 몬스터별 소리 (스켈레톤 덜그럭·슬라임 꾸르륵·고블린 으르렁)
        if (enemy.AlertState == EnemyAlertState.Hostile && lastAlertState != EnemyAlertState.Hostile && !enemy.IsDead)
            GameSfx.CreatureAlert(enemy);
        lastAlertState = enemy.AlertState;

        if (mark.gameObject.activeSelf != show)
            mark.gameObject.SetActive(show);

        if (!show)
            return;

        mark.ShowPersistent(content, markColor);
        mark.transform.position = transform.position + Vector3.up * height;
    }

    private bool TryGetMark(out string content, out Color markColor)
    {
        content = text;
        markColor = color;

        switch (enemy.AlertState)
        {
            case EnemyAlertState.Hostile:
                if (enemy.Memory.StaggerTurnsRemaining > 0)
                {
                    content = staggerText;
                    markColor = staggerColor;
                }
                else if (enemy.Memory.PendingWindUp != EnemyWindUp.None)
                {
                    content = windUpText;
                    markColor = windUpColor;
                }
                return true;

            case EnemyAlertState.Searching:
                content = investigateText;
                markColor = investigateColor;
                return true;

            case EnemyAlertState.Investigating:
                bool suspicion = enemy.Memory.InvestigateReason == EnemyInvestigateReason.Suspicion;
                content = suspicion ? suspicionText : investigateText;
                markColor = suspicion ? suspicionColor : investigateColor;
                return true;

            default:
                return false;
        }
    }

    private void OnDisable()
    {
        if (mark != null)
            mark.gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        if (mark != null)
            Destroy(mark.gameObject);
    }

    // Inspector에서 컴포넌트를 붙이는 순간 한 번 실행된다
    private void Reset()
    {
        enemy = GetComponent<EnemyController>();
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = color;
        Gizmos.DrawWireSphere(transform.position + Vector3.up * height, 0.05f);
    }
}

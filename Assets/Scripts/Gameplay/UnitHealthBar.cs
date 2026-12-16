using UnityEngine;

// 유닛 머리 위에 체력바를 띄운다. 플레이어에는 붙이지 않는다 (플레이어 체력은 화면 아래 HUD에 나온다).
// 체력바 생김새는 Bar Prefab에서 고치고, 이 컴포넌트는 어떤 체력을 어느 높이에 띄울지만 정한다.
// 새 적에는 이 컴포넌트를 붙이고 Bar Prefab과 Height만 정하면 된다.
public class UnitHealthBar : MonoBehaviour
{
    // 기본 체력바 크기 (20 x 5 픽셀). Scene 뷰에 위치를 표시할 때만 쓴다
    private static readonly Vector3 GizmoSize = new Vector3(0.625f, 0.15625f, 0f);

    [Tooltip("체력을 읽을 UnitStats. 컴포넌트를 붙이면 같은 오브젝트의 UnitStats가 자동으로 들어간다")]
    [SerializeField] private UnitStats stats;

    [Tooltip("머리 위에 띄울 체력바 프리팹 (Assets/Prefabs/UnitHealthBar.prefab)")]
    [SerializeField] private HealthBarView barPrefab;

    [Tooltip("체력바 가운데 높이 (월드 단위, 1픽셀 = 0.03125). 유닛을 선택하면 Scene 뷰에 노란 상자로 위치가 보인다")]
    [SerializeField] private float height = 1f;

    private HealthBarView bar;
    private EnemyController enemy;

    // 체력바 가운데 높이. 머리 위 다른 표시(퀘스트·튜토리얼 화살표)가 체력바와 겹치지 않게 읽는다
    public float Height => height;

    // Start가 아니라 Awake에서 만든다.
    // EnemyController가 Start에서 자식 그림을 모아 안개 속에서 숨기는데, 그때 체력바도 포함되어야 한다.
    private void Awake()
    {
        if (stats == null || barPrefab == null)
        {
            Debug.LogWarning($"{name}: UnitHealthBar의 Stats와 Bar Prefab을 연결해 주세요.", this);
            enabled = false;
            return;
        }

        bar = Instantiate(barPrefab, transform);
        bar.transform.localPosition = new Vector3(0f, height, 0f);

        if (bar.Status != null)
            bar.Status.Bind(stats);
    }

    private void OnEnable()
    {
        if (stats != null)
        {
            stats.HealthChanged += OnHealthChanged;
            OnHealthChanged(stats.CurrentHealth, stats.MaxHealth);
        }

        if (bar != null)
            bar.gameObject.SetActive(true);
    }

    // 컴포넌트를 끄면 체력바도 숨긴다
    private void OnDisable()
    {
        if (stats != null)
            stats.HealthChanged -= OnHealthChanged;

        if (bar != null)
            bar.gameObject.SetActive(false);
    }

    private void Start()
    {
        enemy = GetComponent<EnemyController>();
        OnHealthChanged(stats.CurrentHealth, stats.MaxHealth);
    }

    // 보스는 화면 위 보스 체력바(BossHealthDisplay)에 체력·상태가 나오므로 머리 위 체력바를 숨긴다.
    // 보스 설정은 생성 뒤에 붙기도 해서 매 프레임 확인한다
    private void LateUpdate()
    {
        if (bar == null || enemy == null) return;
        bool show = !enemy.IsBoss;
        if (bar.gameObject.activeSelf != show) bar.gameObject.SetActive(show);
    }

    private void OnHealthChanged(int current, int max)
    {
        if (bar != null)
            bar.SetHealth(current, max);
    }

    // Inspector에서 컴포넌트를 붙이는 순간 한 번 실행된다
    private void Reset()
    {
        stats = GetComponent<UnitStats>();
    }

    // 플레이하지 않아도 체력바가 뜰 위치를 Scene 뷰에서 볼 수 있게 한다
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireCube(transform.TransformPoint(new Vector3(0f, height, 0f)), GizmoSize);
    }
}

using UnityEngine;

// 뛰어오를 때는 위로 길쭉하게, 착지할 때는 옆으로 납작하게 Visual의 크기를 바꾼다.
// 스프라이트 기준점(Pivot)이 발밑에 있어야 발이 바닥에 붙은 채로 늘어나고 줄어든다.
public class UnitSquash : MonoBehaviour
{
    [Tooltip("높이와 착지 순간을 알려 줄 UnitHop")]
    [SerializeField] private UnitHop hop;

    [Tooltip("크기를 바꿀 그림 오브젝트. 보통 자식 'Visual'")]
    [SerializeField] private Transform visual;

    [Tooltip("가장 높이 떴을 때 위로 늘어나는 정도. 0.08 = 8%")]
    [SerializeField, Range(0f, 0.3f)] private float stretch = 0.08f;

    [Tooltip("착지하는 순간 납작해지는 정도. 0.12 = 12%")]
    [SerializeField, Range(0f, 0.3f)] private float squash = 0.12f;

    [Tooltip("착지 후 원래 모양으로 돌아오는 데 걸리는 시간(초)")]
    [SerializeField, Min(0.01f)] private float recoverTime = 0.12f;

    private Vector3 visualStartScale;

    // 찌그러짐이 없는 원래 그림 크기 (보스처럼 Visual을 키운 유닛). 쓰러진 그림(UnitDeathGhost)이 같은 크기로 남게 읽는다
    public Transform Visual => visual;
    public Vector3 VisualRestScale => visualStartScale;
    private float squashTimeLeft;

    private void Awake()
    {
        if (visual != null)
            visualStartScale = visual.localScale;
    }

    private void OnEnable()
    {
        if (hop != null)
            hop.Landed += OnLanded;
    }

    private void OnDisable()
    {
        if (hop != null)
            hop.Landed -= OnLanded;

        squashTimeLeft = 0f;

        if (visual != null)
            visual.localScale = visualStartScale;
    }

    private void OnLanded()
    {
        squashTimeLeft = recoverTime;
    }

    private void LateUpdate()
    {
        if (hop == null || visual == null)
            return;

        // 공중에 뜬 만큼 위로 길쭉해진다
        float tall = hop.HeightRatio * stretch;

        // 착지 직후에는 납작했다가, 시간이 지나면서 원래 모양으로 돌아온다
        float flat = 0f;

        if (squashTimeLeft > 0f)
        {
            squashTimeLeft -= Time.deltaTime;
            flat = Mathf.Max(0f, squashTimeLeft / recoverTime) * squash;
        }

        // amount가 +면 위로 길쭉, -면 옆으로 납작
        float amount = tall - flat;

        visual.localScale = new Vector3(
            visualStartScale.x * (1f - amount),
            visualStartScale.y * (1f + amount),
            visualStartScale.z
        );
    }
}

using System;
using UnityEngine;

// 한 칸 이동할 때마다 정확히 한 번 깡총 뛴다.
// 이동 코드(PlayerController, EnemyController)가 진행률을 알려주면 그에 맞춰 Visual을 위로 띄운다.
// 그림자(UnitShadow)와 찌그러짐(UnitSquash)은 여기서 계산한 높이를 읽어서 쓴다.
public class UnitHop : MonoBehaviour
{
    [Tooltip("위로 띄울 그림 오브젝트. 보통 자식 'Visual'")]
    [SerializeField] private Transform visual;

    [Tooltip("가장 높이 떴을 때의 높이 (월드 단위, 1픽셀 = 0.03125)")]
    [SerializeField, Min(0f)] private float hopHeight = 0.1f;

    private Vector3 visualStartPosition;

    // 지금 얼마나 떠 있는지. 0 = 바닥, 1 = 가장 높은 곳
    public float HeightRatio { get; private set; }

    // 지금 깡총 높이까지 반영한 Visual의 위치(localPosition). 맞았을 때 밀림(UnitImpactFeedback)이 이 위에 더한다
    public Vector3 VisualPosition => visualStartPosition + Vector3.up * (HeightRatio * hopHeight);

    // 착지하는 순간 한 번 알려준다
    public event Action Landed;

    private void Awake()
    {
        if (visual != null)
            visualStartPosition = visual.localPosition;
    }

    // 한 칸 이동하는 동안 매 프레임 호출한다. progress: 0 = 출발, 1 = 도착
    public void SetStepProgress(float progress)
    {
        // 컴포넌트를 끄면 깡총 연출도 꺼진다
        if (!isActiveAndEnabled)
            return;

        // 0 → 1 → 0 으로 올라갔다 내려오는 곡선
        HeightRatio = Mathf.Sin(Mathf.Clamp01(progress) * Mathf.PI);
        ApplyHeight();
    }

    // 한 칸 이동이 끝나면 호출한다
    public void Land()
    {
        if (!isActiveAndEnabled)
            return;

        HeightRatio = 0f;
        ApplyHeight();
        Landed?.Invoke();
    }

    private void ApplyHeight()
    {
        if (visual == null)
            return;

        visual.localPosition = VisualPosition;
    }

    private void OnDisable()
    {
        // 공중에 뜬 채로 멈추지 않게 바닥으로 되돌린다
        HeightRatio = 0f;
        ApplyHeight();
    }
}

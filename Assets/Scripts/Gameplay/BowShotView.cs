using UnityEngine;

// 활 기본 공격 화살 한 발. 거리와 상관없이 같은 속도(flightSpeed)로 from → to로 날아간 뒤 스스로 사라진다.
//  - 피해, 판정, 턴은 처리하지 않는다. PlayerController가 Duration과 같은 시간을 기다린 뒤 원래대로 판정한다.
//  - 게임 시간(Time.deltaTime)으로 움직이므로 WaitForSeconds와 같은 시계를 쓴다.
//  - 그림의 기준점(pivot)이 화살촉이므로 이 오브젝트 위치가 곧 화살촉 위치다.
public sealed class BowShotView : MonoBehaviour
{
    [Tooltip("화살 그림. 원본 그림은 오른쪽을 향한다")]
    [SerializeField] private SpriteRenderer visual;

    [Tooltip("날아가는 동안 반복할 화살 프레임 (꼬리 모양만 조금씩 다르다)")]
    [SerializeField] private Sprite[] frames;

    [SerializeField, Min(1)] private float framesPerSecond = 20f;

    [Tooltip("쏘는 유닛 몸 중심에서 이만큼 앞에서 출발한다 (월드 단위)")]
    [SerializeField, Min(0f)] private float launchOffset = 0.25f;

    [Tooltip("목표 몸 중심보다 이만큼 앞에서 멈춘다 (월드 단위). 화살촉이 몸에 닿은 것처럼 보이게")]
    [SerializeField, Min(0f)] private float stopDistance = 0.125f;

    [Tooltip("화살이 날아가는 속도 (월드 단위/초). 거리와 상관없이 항상 이 속도로 날아간다")]
    [SerializeField, Min(0.1f)] private float flightSpeed = 24f;

    private Vector3 start;
    private Vector3 end;
    private float duration;
    private float elapsed;

    // from → to로 쏘면 날아가는 시간(초). 화살을 만들지 않아도 프리팹에서 바로 부를 수 있다
    public float Duration(Vector3 from, Vector3 to)
    {
        GetPath(from, to, out Vector3 pathStart, out Vector3 pathEnd, out _);
        return Vector3.Distance(pathStart, pathEnd) / Mathf.Max(0.1f, flightSpeed);
    }

    public void Launch(Vector3 from, Vector3 to)
    {
        LaunchInternal(from, to, false);
    }

    public float LaunchEnemy(Vector3 from, Vector3 to)
    {
        return LaunchInternal(from, to, true);
    }

    private float LaunchInternal(Vector3 from, Vector3 to, bool enemyShot)
    {
        GetPath(from, to, out start, out end, out Vector3 forward);
        duration = Duration(from, to);
        if (enemyShot)
        {
            duration = Mathf.Max(.25f, duration * 2f);
            if (visual != null) visual.sortingOrder = Mathf.Max(visual.sortingOrder, 30);
        }
        elapsed = 0f;

        transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(forward.y, forward.x) * Mathf.Rad2Deg);
        transform.position = start;

        if (visual != null && frames.Length > 0)
            visual.sprite = frames[0];

        if (duration <= 0f)
            Destroy(gameObject);
        return duration;
    }

    // 실제로 날아가는 구간. 출발은 몸 중심에서 launchOffset 앞, 도착은 목표 몸 중심에서 stopDistance 앞
    private void GetPath(Vector3 from, Vector3 to, out Vector3 pathStart, out Vector3 pathEnd, out Vector3 forward)
    {
        Vector3 direction = to - from;
        float distance = direction.magnitude;
        forward = distance > 0.0001f ? direction / distance : Vector3.right;

        // 아주 가까우면 출발점과 도착점이 뒤집히지 않게 줄인다
        float front = Mathf.Min(launchOffset, distance * 0.5f);
        float back = Mathf.Min(stopDistance, distance - front);

        pathStart = from + forward * front;
        pathEnd = to - forward * back;
    }

    // 날아간 비율(0~1). 시간이 다 되면 1
    public static float Progress(float elapsed, float duration) =>
        duration <= 0f ? 1f : Mathf.Clamp01(elapsed / duration);

    private void Update()
    {
        elapsed += Time.deltaTime;
        float t = Progress(elapsed, duration);
        transform.position = Vector3.Lerp(start, end, t);

        if (t >= 1f)
        {
            Destroy(gameObject);
            return;
        }

        if (visual != null && frames.Length > 1)
            visual.sprite = frames[Mathf.FloorToInt(elapsed * framesPerSecond) % frames.Length];
    }
}

using UnityEngine;

// 튜토리얼에서 "여기로 가세요"를 알려 주는 월드 화살표. 대상 위에서 위아래로 통통 튄다.
// 그림과 정렬 레이어는 이 오브젝트의 SpriteRenderer에서 고친다.
// 대상은 PrologueTutorial, TownTutorialGuide, NpcQuestMarker가 Point / Hide로 정한다.
// 움직이는 대상(NPC, 적)을 가리킬 때는 대상의 키에 맞춰 머리 바로 위에 뜬다:
//  - 체력바가 있는 적: 체력바(UnitHealthBar의 Height) 위
//  - 그 밖의 대상(NPC 등): 대상 그림에서 실제로 칠해진 가장 높은 곳 위
//  - 둘 다 못 찾으면 Height (예전과 같은 고정 높이)
[RequireComponent(typeof(SpriteRenderer))]
public sealed class TutorialMarker : MonoBehaviour
{
    // 체력바 그림의 절반 높이 (HealthBarFrame.png가 5픽셀, 1픽셀 = 0.03125)
    private const float HealthBarHalfHeight = 2.5f / 32f;

    [Tooltip("고정된 위치(포탈, 칸)를 가리킬 때, 그리고 대상의 키를 알 수 없을 때 띄우는 높이 (칸 단위)")]
    [SerializeField] private float height = 1.1f;
    [SerializeField] private float bobAmount = 0.18f;
    [SerializeField] private float bobSpeed = 5f;

    [Header("Fit to target height")]
    [Tooltip("대상 머리(또는 체력바) 꼭대기와 화살표 끝 사이 간격 (월드 단위, 1픽셀 = 0.03125)")]
    [SerializeField] private float headGap = 0.0625f;
    [Tooltip("화살표 기준점(가운데)에서 아래쪽 끝까지 거리 (월드 단위). 화살표 그림이나 크기를 바꾸면 같이 고친다")]
    [SerializeField] private float tipOffset = 0.2625f;

    private SpriteRenderer spriteRenderer;
    private Transform target;
    private bool followsTarget;
    private float followHeight;
    private Vector3 fixedPosition;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        spriteRenderer.enabled = false;
    }

    // 움직이는 대상(NPC, 적)을 따라간다. 같은 대상을 계속 가리키면 높이를 다시 재지 않는다
    public void Point(Transform followTarget)
    {
        if (!followsTarget || followTarget != target)
            followHeight = HeightAbove(followTarget);

        target = followTarget;
        followsTarget = true;
        spriteRenderer.enabled = followTarget != null;
        LateUpdate();
    }

    // 고정된 위치(포탈, 칸)를 가리킨다
    public void Point(Vector3 worldPosition)
    {
        target = null;
        followsTarget = false;
        fixedPosition = worldPosition;
        spriteRenderer.enabled = true;
        LateUpdate();
    }

    public void Hide()
    {
        target = null;
        followsTarget = false;
        spriteRenderer.enabled = false;
    }

    private void LateUpdate()
    {
        if (!spriteRenderer.enabled)
            return;

        // 따라가던 대상이 사라지면(적 처치 등) 화살표도 숨긴다
        if (followsTarget && target == null)
        {
            spriteRenderer.enabled = false;
            return;
        }

        Vector3 basePosition = followsTarget ? target.position : fixedPosition;
        float lift = followsTarget ? followHeight : height;
        float bob = Mathf.Abs(Mathf.Sin(Time.time * bobSpeed)) * bobAmount;
        transform.position = basePosition + Vector3.up * (lift + bob);
    }

    // 대상 위치에서 화살표 기준점까지 높이 (월드 단위)
    private float HeightAbove(Transform followTarget)
    {
        if (followTarget == null)
            return height;

        if (TryFindTop(followTarget, out float top))
            return top + headGap + tipOffset;

        return height;
    }

    // 대상 위치에서 머리(또는 체력바) 꼭대기까지 높이 (월드 단위)
    private static bool TryFindTop(Transform followTarget, out float top)
    {
        // 적: 체력바가 머리 위에 있으므로 체력바 위를 가리킨다
        UnitHealthBar bar = followTarget.GetComponent<UnitHealthBar>();
        if (bar != null)
        {
            top = followTarget.TransformPoint(new Vector3(0f, bar.Height + HealthBarHalfHeight, 0f)).y - followTarget.position.y;
            return true;
        }

        // NPC 등: 그림의 실제 윤곽(Sprite Mesh Type: Tight)에서 가장 높은 점
        top = float.MinValue;
        foreach (SpriteRenderer unitSprite in followTarget.GetComponentsInChildren<SpriteRenderer>())
        {
            if (!unitSprite.enabled || unitSprite.sprite == null)
                continue;
            // 대상 밑에 붙은 화살표나 글자 그림은 키에 넣지 않는다
            if (unitSprite.GetComponentInParent<TutorialMarker>() != null || unitSprite.GetComponentInParent<FloatingText>() != null)
                continue;

            float spriteTop = float.MinValue;
            foreach (Vector2 vertex in unitSprite.sprite.vertices)
                spriteTop = Mathf.Max(spriteTop, vertex.y);

            float worldTop = unitSprite.transform.TransformPoint(new Vector3(0f, spriteTop, 0f)).y;
            top = Mathf.Max(top, worldTop - followTarget.position.y);
        }

        return top > float.MinValue;
    }
}

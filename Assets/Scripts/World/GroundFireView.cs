using UnityEngine;

// 불의 존재와 남은 턴은 BattlefieldFire가 소유한다. 이 컴포넌트는 그림만 재생한다.
// 바닥 잔불은 BindOwner를 부르지 않으므로 항상 보인다.
// 머리 위 화상 불꽃은 BindOwner로 유닛을 연결해서, 쓰러졌거나 안개 속에 있는 적이면 숨긴다.
public sealed class GroundFireView : MonoBehaviour
{
    [SerializeField] private SpriteRenderer visual;
    [SerializeField] private Sprite[] frames;
    [SerializeField, Min(1)] private float framesPerSecond = 12;

    private UnitStats owner;
    private EnemyController enemy;  // 적이면 안개 판정에 쓴다. 플레이어는 null
    private FogOfWar fog;
    private bool bound;

    public void BindOwner(UnitStats unit)
    {
        owner = unit;
        enemy = unit != null ? unit.GetComponent<EnemyController>() : null;
        fog = enemy != null ? FindAnyObjectByType<FogOfWar>() : null;
        bound = true;
        // 생긴 첫 프레임에도 안개 속 적의 위치가 드러나지 않게 바로 정한다
        if (visual != null) visual.enabled = IsOwnerShown();
    }

    private void LateUpdate()
    {
        if (visual != null && bound)
            visual.enabled = IsOwnerShown();
        if (visual != null && frames.Length > 0)
            visual.sprite = frames[(int)(Time.time * framesPerSecond) % frames.Length];
    }

    // UnitStatusView와 같은 규칙: 플레이어는 살아 있으면 보이고, 적은 시야 안이거나 F8 전체 공개일 때만 보인다
    private bool IsOwnerShown()
    {
        if (owner == null || owner.IsDead)
            return false;
        if (enemy == null)
            return true;
        if (!enemy.isActiveAndEnabled)
            return false;
        bool revealAll = fog != null && fog.isActiveAndEnabled && fog.DebugRevealAll;
        return revealAll || enemy.IsVisibleToPlayer(fog);
    }
}

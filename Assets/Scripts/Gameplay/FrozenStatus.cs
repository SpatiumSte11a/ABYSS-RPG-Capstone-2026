using UnityEngine;

// 동결: 남은 자기 턴(TurnsLeft) 동안 이동·공격·스킬·아이템 등 모든 행동을 못 한다. 중첩하지 않는다.
// 다시 걸리면 남은 턴을 큰 값으로 맞춘다(더하지 않는다). 적은 TurnManager가 적 턴마다, 플레이어는 내 턴이 오기 직전에
// ConsumeTurn으로 한 턴씩 소비한다. Frost Field·Frost Storm 직격과 얼어붙은 바닥(FrostedGround)이 모두 이 상태를 쓴다.
public sealed class FrozenStatus : MonoBehaviour
{
    public const int DefaultTurns = 2;

    private GroundFireView visual;
    private UnitStats stats;
    public int TurnsLeft { get; private set; }
    public bool IsFrozen => TurnsLeft > 0;
    // 시각 피드백만 잠깐 유지한다. 행동 불가 턴은 IsFrozen/ConsumeTurn이 그대로 처리한다.
    private float iconUntil = float.NegativeInfinity;
    public bool ShowIcon => IsFrozen || Time.unscaledTime < iconUntil;

    public static bool IsFrozenUnit(Component unit) =>
        unit != null && unit.TryGetComponent(out FrozenStatus status) && status.IsFrozen;

    // 확률(settings.freezeChancePercent, 고정값)을 한 번 굴리고 성공하면 settings.freezeTurns만큼 얼린다. 얼렸으면 true
    public static bool TryFreeze(UnitStats target, FrostSettings settings)
    {
        if (target == null || target.IsDead || StatusImmunity.BlocksControl(target) || settings == null || !settings.RollFreeze()) return false;
        if (!target.TryGetComponent(out FrozenStatus status)) status = target.gameObject.AddComponent<FrozenStatus>();
        status.Apply(settings.frozenPrefab, settings.freezeTurns);
        return status.IsFrozen;
    }

    private void Awake()
    {
        stats = GetComponent<UnitStats>();
        if (stats != null) stats.Died += Clear;
    }

    public void Apply(GroundFireView prefab, int turns = DefaultTurns)
    {
        if (turns <= 0 || StatusImmunity.BlocksControl(this) || (stats != null && stats.IsDead)) return;
        iconUntil = Time.unscaledTime + 0.6f;
        TurnsLeft = Mathf.Max(TurnsLeft, turns);
        // 몬스터는 UnitStatusView의 머리 위 빙결 아이콘만 사용한다.
        if (GetComponent<EnemyController>() == null && visual == null && prefab != null)
            visual = Instantiate(prefab, transform.position, Quaternion.identity, transform);
    }

    // 얼어 있으면 이번 턴 하나를 쉬게 하고 true. 마지막 턴을 쓰면 얼음 연출을 지운다
    public bool ConsumeTurn()
    {
        if (!IsFrozen) return false;
        TurnsLeft--;
        if (TurnsLeft == 0) Clear();
        return true;
    }

    private void Clear()
    {
        TurnsLeft = 0;
        if (visual != null) Destroy(visual.gameObject);
        visual = null;
    }

    private void OnDestroy()
    {
        if (stats != null) stats.Died -= Clear;
        Clear();
    }
}

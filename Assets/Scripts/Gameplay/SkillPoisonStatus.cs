using UnityEngine;

// 플레이어 Poison Coating이 적에게 묻힌 독. 적 오브젝트에 실행 중에 붙는다.
// 적 AI 쪽 독(EnemyPoisonTracker, EnemyDirector 소속)과는 따로 둔다.
//  - 대상의 턴이 시작될 때(UnitTurnStarted)마다 Damage를 방어·회피 없이 주고(ApplyCalculatedDamage) TurnsLeft를 1 줄인다.
//  - 다시 걸리면 겹치지 않고 피해와 남은 턴을 새 값으로 바꾼다.
//  - 독으로 쓰러뜨리면 독을 건 플레이어(source)에게 경험치를 한 번 준다. source가 사라졌으면 주지 않는다.
public sealed class SkillPoisonStatus : MonoBehaviour
{
    private TurnManager turns;
    private UnitStats stats;
    private PlayerProgression source;
    private GameObject tickEffect;
    // 적이면 안개 속에서 틱 FX를 띄우지 않는다(UnitDamageText와 같은 규칙). 처음 붙을 때 한 번만 찾는다
    private EnemyController enemy;
    private FogOfWar fog;
    private bool viewBound;

    public int Damage { get; private set; }
    public int TurnsLeft { get; private set; }
    // 남은 독 피해 합계(Venom Strike가 읽는다)
    public int Remaining => Damage * TurnsLeft;

    public static bool IsPoisoned(UnitStats unit) =>
        unit != null && unit.TryGetComponent(out SkillPoisonStatus status) && status.TurnsLeft > 0;

    public static int RemainingDamage(UnitStats unit) =>
        unit != null && unit.TryGetComponent(out SkillPoisonStatus status) ? status.Remaining : 0;

    public static void Apply(UnitStats target, int damage, int turnCount, PlayerProgression source, GameObject tickEffect)
    {
        if (target == null || target.IsDead || damage <= 0 || turnCount <= 0) return;
        GameSfx.PlayFrom(SfxId.Debuff, target); // 상태이상이 걸리는 소리 (안개 속 적은 소리를 내지 않는다)
        if (!target.TryGetComponent(out SkillPoisonStatus status))
            status = target.gameObject.AddComponent<SkillPoisonStatus>();
        status.stats = target;
        status.Damage = damage;
        status.TurnsLeft = turnCount;
        status.source = source;
        status.tickEffect = tickEffect;
        status.BindView();
        status.Subscribe();
    }

    // 남은 독 피해의 percent%(반올림)를 돌려주고 독을 끝낸다. 중독이 아니면 0
    public static int Burst(UnitStats unit, int percent)
    {
        if (unit == null || !unit.TryGetComponent(out SkillPoisonStatus status) || status.TurnsLeft <= 0) return 0;
        long numerator = (long)status.Remaining * Mathf.Clamp(percent, 0, 100);
        int burst = numerator <= 0 ? 0 : (int)System.Math.Max(1L, (numerator + 50L) / 100L);
        status.Clear();
        return burst;
    }

    private void Clear()
    {
        Damage = 0;
        TurnsLeft = 0;
    }

    private void BindView()
    {
        if (viewBound) return;
        viewBound = true;
        enemy = GetComponent<EnemyController>();
        fog = enemy != null ? FindAnyObjectByType<FogOfWar>() : null;
    }

    // 피해와 경험치는 안개와 상관없이 적용되고, 틱 FX만 숨긴다
    private bool IsShown()
    {
        if (enemy == null) return true;
        if (!enemy.isActiveAndEnabled) return false;
        // F8 디버그 전체 공개 중에는 적 그림처럼 FX도 보여준다
        bool revealAll = fog != null && fog.isActiveAndEnabled && fog.DebugRevealAll;
        return revealAll || enemy.IsVisibleToPlayer(fog);
    }

    private void Subscribe()
    {
        TurnManager current = TurnManager.Instance;
        if (current == null || current == turns) return;
        if (turns != null) turns.UnitTurnStarted -= OnUnitTurnStarted;
        turns = current;
        turns.UnitTurnStarted += OnUnitTurnStarted;
    }

    private void OnDestroy()
    {
        if (turns != null) turns.UnitTurnStarted -= OnUnitTurnStarted;
    }

    private void OnUnitTurnStarted(UnitStats unit, Vector3Int cell)
    {
        if (unit == null || unit != stats || TurnsLeft <= 0) return;
        if (stats.IsDead) { Clear(); return; }

        int dealt = stats.ApplySourcedDamage(Damage, source, true);
        if (tickEffect != null && Application.isPlaying && IsShown())
            Instantiate(tickEffect, stats.transform.position, Quaternion.identity);
        TurnsLeft--;
        if (TurnsLeft <= 0) Clear();
        if (dealt > 0 && stats.IsDead) RewardKill();
    }

    private void RewardKill()
    {
        Clear();
        if (source != null && TryGetComponent(out EnemyExperienceReward reward))
            source.AddExperience(reward.Experience);
    }
}

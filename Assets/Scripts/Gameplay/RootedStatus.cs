using UnityEngine;

// Pinning Shot이 건 속박. 적 오브젝트에 실행 중에 붙는다.
// 대상의 다음 턴(TurnsLeft번) 동안 이동과 돌진만 막는다. 공격·주문·대기는 그대로 한다(EnemyController가 IsRooted를 읽는다).
// 대상의 턴이 시작되면(UnitTurnStarted, 동결로 쉬는 턴도 포함) 그 턴을 쓴 것으로 표시하고, 라운드가 끝날 때(RoundCompleted) 1을 줄인다.
// 그래서 대상이 공격만 하거나 얼어서 쉬어도 끝난다. 다시 걸리면 남은 턴을 큰 값으로 맞춘다(겹치지 않음).
public sealed class RootedStatus : MonoBehaviour
{
    private TurnManager turns;
    private UnitStats stats;
    private bool turnUsed;

    public int TurnsLeft { get; private set; }

    public static bool IsRooted(Component unit) =>
        unit != null && unit.TryGetComponent(out RootedStatus status) && status.TurnsLeft > 0;

    public static void Apply(UnitStats target, int turnCount)
    {
        if (target == null || target.IsDead || StatusImmunity.BlocksControl(target) || turnCount <= 0) return;
        GameSfx.PlayFrom(SfxId.Debuff, target); // 상태이상이 걸리는 소리 (안개 속 적은 소리를 내지 않는다)
        if (!target.TryGetComponent(out RootedStatus status))
            status = target.gameObject.AddComponent<RootedStatus>();
        status.stats = target;
        status.TurnsLeft = Mathf.Max(status.TurnsLeft, turnCount);
        status.Subscribe();
    }

    // Escape Artist clears current root; does not grant immunity.
    public void ClearForAthleticsEscape() { TurnsLeft = 0; turnUsed = false; }

    private void Subscribe()
    {
        TurnManager current = TurnManager.Instance;
        if (current == null || current == turns) return;
        Unsubscribe();
        turns = current;
        turns.UnitTurnStarted += OnUnitTurnStarted;
        turns.RoundCompleted += OnRoundCompleted;
    }

    private void Unsubscribe()
    {
        if (turns == null) return;
        turns.UnitTurnStarted -= OnUnitTurnStarted;
        turns.RoundCompleted -= OnRoundCompleted;
    }

    private void OnUnitTurnStarted(UnitStats unit, Vector3Int cell)
    {
        if (unit != null && unit == stats && TurnsLeft > 0) turnUsed = true;
    }

    private void OnRoundCompleted()
    {
        if (!turnUsed) return;
        turnUsed = false;
        if (TurnsLeft > 0) TurnsLeft--;
    }

    private void OnDestroy() => Unsubscribe();
}

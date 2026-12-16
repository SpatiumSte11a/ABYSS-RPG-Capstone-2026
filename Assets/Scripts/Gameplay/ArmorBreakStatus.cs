using UnityEngine;

// 전사 스킬(Armor Break)이 적에게 건 방어 파괴. 적의 실제 방어력을 Percent%만큼 잠시 낮춘다(0~100%, 0 아래로는 내려가지 않는다).
// 겹치지 않는다. 다시 걸리면 비율과 남은 횟수를 큰 값으로 맞춘다. 남은 횟수는 건 턴을 빼고 내 행동이 끝날 때마다 1씩 준다.
// CombatSystem.ResolveAttack(플레이어의 기본 공격·무기 스킬, 물리 공격만)이 ArmorMultiplier로 읽는다.
public sealed class ArmorBreakStatus : MonoBehaviour
{
    private TurnManager turns;
    private bool appliedThisTurn;

    public int Percent { get; private set; }
    public int TurnsLeft { get; private set; }
    public bool IsActive => Percent > 0 && TurnsLeft > 0;

    public static void Apply(UnitStats target, int percent, int turns)
    {
        percent = Mathf.Clamp(percent, 0, 100);
        if (target == null || target.IsDead || percent <= 0 || turns <= 0) return;
        GameSfx.PlayFrom(SfxId.Debuff, target); // 상태이상이 걸리는 소리 (안개 속 적은 소리를 내지 않는다)
        if (!target.TryGetComponent(out ArmorBreakStatus status))
            status = target.gameObject.AddComponent<ArmorBreakStatus>();
        status.Percent = Mathf.Max(status.IsActive ? status.Percent : 0, percent);
        status.TurnsLeft = Mathf.Max(status.TurnsLeft, turns);
        status.appliedThisTurn = true;
    }

    public static bool IsBroken(UnitStats unit) =>
        unit != null && unit.TryGetComponent(out ArmorBreakStatus status) && status.IsActive;

    // 방어력에 곱할 값(0.75 = 25% 감소). 걸려 있지 않으면 1
    public static float ArmorMultiplier(UnitStats unit) =>
        unit != null && unit.TryGetComponent(out ArmorBreakStatus status) && status.IsActive ? 1f - status.Percent / 100f : 1f;

    private void Awake()
    {
        turns = TurnManager.Instance;
        if (turns != null) turns.PlayerTurnEnded += CountDown;
    }

    private void OnDestroy()
    {
        if (turns != null) turns.PlayerTurnEnded -= CountDown;
    }

    private void CountDown()
    {
        if (appliedThisTurn) { appliedThisTurn = false; return; }
        if (TurnsLeft <= 0) return;
        TurnsLeft--;
        if (TurnsLeft == 0) Percent = 0;
    }
}

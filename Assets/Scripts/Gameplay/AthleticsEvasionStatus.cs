using UnityEngine;

// Athletics Evasion is delayed: casting does NOT protect the immediately following
// enemy phase. At the next player turn the buff becomes active for 3 enemy phases.
// Independent from Rogue Evasion; bonuses stack before the final 0..100 clamp.
[DisallowMultipleComponent]
public sealed class AthleticsEvasionStatus : MonoBehaviour
{
    public int PhasesLeft { get; private set; }
    public int DodgePercent { get; private set; }
    private bool preparing;
    // 쓴 직후 준비 중(다음 내 턴부터 회피 증가). HUD 상태 아이콘이 준비/적용을 구분해서 보여 준다
    public bool Preparing => preparing;
    private UnitStats owner;
    private TurnManager turns;

    public static int Bonus(Component unit)
    {
        if (unit == null || !unit.TryGetComponent(out AthleticsEvasionStatus status)) return 0;
        return status.isActiveAndEnabled && status.owner != null && !status.owner.IsDead &&
            !status.preparing && status.PhasesLeft > 0 ? status.DodgePercent : 0;
    }

    public static void Apply(UnitStats target, int percent, int phases)
    {
        if (target == null || target.IsDead || phases <= 0) return;
        AthleticsEvasionStatus status = target.GetComponent<AthleticsEvasionStatus>();
        if (status == null) status = target.gameObject.AddComponent<AthleticsEvasionStatus>();
        status.owner = target;
        status.DodgePercent = Mathf.Clamp(percent, 0, 100);
        status.PhasesLeft = phases;
        status.preparing = true;
        status.Subscribe();
    }

    private void Subscribe()
    {
        TurnManager current = TurnManager.Instance;
        if (turns == current) return;
        if (turns != null) turns.RoundCompleted -= OnRoundCompleted;
        turns = current;
        if (turns != null) turns.RoundCompleted += OnRoundCompleted;
    }

    private void OnRoundCompleted()
    {
        if (owner == null || owner.IsDead) { PhasesLeft = 0; DodgePercent = 0; return; }
        if (preparing) { preparing = false; return; }
        if (PhasesLeft > 0 && --PhasesLeft == 0) DodgePercent = 0;
    }

    private void OnDisable()
    {
        if (turns != null) turns.RoundCompleted -= OnRoundCompleted;
        turns = null;
        PhasesLeft = 0;
        DodgePercent = 0;
        preparing = false;
    }

    private void OnDestroy()
    {
        if (turns != null) turns.RoundCompleted -= OnRoundCompleted;
    }
}

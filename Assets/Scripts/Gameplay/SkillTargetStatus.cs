using UnityEngine;

// 궁수 Mark Target(표식)과 도적 Weak Point Slash(노출)가 적에게 거는 상태. 적 오브젝트에 실행 중에 붙는다.
// 남은 횟수는 ArmorBreakStatus와 같다: 건 행동은 세지 않고, 그 뒤 내 행동이 끝날 때(PlayerTurnEnded)마다 1씩 준다.
// 겹치지 않는다. 다시 걸리면 양과 남은 횟수를 큰 값으로 맞춘다.
//  - 표식: 주무기가 활일 때 이 적을 노리는 공격의 명중 +MarkAccuracy (CombatSystem이 읽는다)
//  - 노출: 주무기가 단검일 때 이 적의 방어력 -ExposedArmorPercent%(물리 공격만, 방어 파괴와 곱해진다), Shadow Execution 보너스 조건(명중하면 소모)
public sealed class SkillTargetStatus : MonoBehaviour
{
    private TurnManager turns;
    private bool markAppliedThisTurn, exposeAppliedThisTurn;

    public int MarkAccuracy { get; private set; }
    public int MarkTurns { get; private set; }
    public int ExposedArmorPercent { get; private set; }
    public int ExposedTurns { get; private set; }
    public bool IsMarked => MarkTurns > 0;
    public bool IsExposed => ExposedTurns > 0;

    public static void Mark(UnitStats target, int accuracy, int turns)
    {
        SkillTargetStatus status = For(target, turns);
        if (status == null) return;
        status.MarkAccuracy = Mathf.Max(status.IsMarked ? status.MarkAccuracy : 0, accuracy);
        status.MarkTurns = Mathf.Max(status.MarkTurns, turns);
        status.markAppliedThisTurn = true;
    }

    // percent: 방어력을 낮추는 비율(0~100%)
    public static void Expose(UnitStats target, int percent, int turns)
    {
        SkillTargetStatus status = For(target, turns);
        if (status == null) return;
        status.ExposedArmorPercent = Mathf.Max(status.IsExposed ? status.ExposedArmorPercent : 0, Mathf.Clamp(percent, 0, 100));
        status.ExposedTurns = Mathf.Max(status.ExposedTurns, turns);
        status.exposeAppliedThisTurn = true;
    }

    public static bool IsExposedUnit(UnitStats unit) =>
        unit != null && unit.TryGetComponent(out SkillTargetStatus status) && status.IsExposed;

    // Shadow Execution이 명중했을 때만 부른다
    public static void ClearExposed(UnitStats unit)
    {
        if (unit == null || !unit.TryGetComponent(out SkillTargetStatus status)) return;
        status.ExposedTurns = 0;
        status.ExposedArmorPercent = 0;
    }

    public static int MarkBonus(UnitStats unit) =>
        unit != null && unit.TryGetComponent(out SkillTargetStatus status) && status.IsMarked ? status.MarkAccuracy : 0;

    // 노출로 낮추는 방어력 비율(%). 노출이 아니면 0
    public static float ExposedPercent(UnitStats unit) =>
        unit != null && unit.TryGetComponent(out SkillTargetStatus status) && status.IsExposed ? status.ExposedArmorPercent : 0f;

    private static SkillTargetStatus For(UnitStats target, int turns)
    {
        if (target == null || target.IsDead || turns <= 0) return null;
        if (!target.TryGetComponent(out SkillTargetStatus status))
            status = target.gameObject.AddComponent<SkillTargetStatus>();
        status.Subscribe();
        return status;
    }

    // 처음 걸릴 때 한 번 구독한다(편집 모드 검사에서도 같은 경로)
    private void Subscribe()
    {
        TurnManager current = TurnManager.Instance;
        if (current == null || current == turns) return;
        if (turns != null) turns.PlayerTurnEnded -= CountDown;
        turns = current;
        turns.PlayerTurnEnded += CountDown;
    }

    private void OnDestroy()
    {
        if (turns != null) turns.PlayerTurnEnded -= CountDown;
    }

    private void CountDown()
    {
        if (markAppliedThisTurn) markAppliedThisTurn = false;
        else if (MarkTurns > 0 && --MarkTurns == 0) MarkAccuracy = 0;

        if (exposeAppliedThisTurn) exposeAppliedThisTurn = false;
        else if (ExposedTurns > 0 && --ExposedTurns == 0) ExposedArmorPercent = 0;
    }
}

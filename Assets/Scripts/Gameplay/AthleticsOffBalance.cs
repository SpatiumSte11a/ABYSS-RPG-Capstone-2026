using UnityEngine;

// Kick: subtract 15 percentage points from the target's next attack accuracy.
// Consumed once when an attack begins (not once for every hit in a multi-hit action).
[DisallowMultipleComponent]
public sealed class AthleticsOffBalance : MonoBehaviour
{
    private int penalty;
    // 다음 공격 명중 감소량(%p). 0이면 풀린 상태. HUD 상태 아이콘이 읽기만 한다
    public int Penalty => penalty;
    public static void Apply(UnitStats target, int percentagePoints)
    {
        if (target == null || target.IsDead) return;
        AthleticsOffBalance status = target.GetComponent<AthleticsOffBalance>();
        if (status == null) status = target.gameObject.AddComponent<AthleticsOffBalance>();
        status.penalty = Mathf.Max(status.penalty, Mathf.Max(0, percentagePoints));
    }

    public static int ConsumePenalty(Component attacker)
    {
        if (attacker == null || !attacker.TryGetComponent(out AthleticsOffBalance status)) return 0;
        int value = status.penalty;
        status.penalty = 0;
        return value;
    }
}

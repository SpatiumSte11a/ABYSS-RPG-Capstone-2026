using UnityEngine;

// Consumed by the turn manager, including hidden enemies. Reapplication refreshes, never adds.
public sealed class StunnedStatus : MonoBehaviour
{
    public int TurnsLeft { get; private set; }
    private float iconUntil = float.NegativeInfinity;
    public bool ShowIcon => TurnsLeft > 0 || Time.unscaledTime < iconUntil;
    public static void Apply(UnitStats target, int turns)
    {
        if (target == null || target.IsDead || StatusImmunity.BlocksControl(target) || turns <= 0) return;
        GameSfx.PlayFrom(SfxId.Debuff, target); // 상태이상이 걸리는 소리 (안개 속 적은 소리를 내지 않는다)
        if (!target.TryGetComponent(out StunnedStatus status)) status = target.gameObject.AddComponent<StunnedStatus>();
        status.TurnsLeft = Mathf.Max(status.TurnsLeft, turns);
        if (target.TryGetComponent(out EnemyController enemy)) EnemyTelegraph.Clear(enemy.Memory);
    }
    // Escape Artist clears current stun; does not grant immunity.
    public void ClearForAthleticsEscape() { TurnsLeft = 0; }

    public bool ConsumeTurn()
    {
        if (TurnsLeft <= 0) return false;
        TurnsLeft--;
        iconUntil = Time.unscaledTime + .6f;
        return true;
    }
}

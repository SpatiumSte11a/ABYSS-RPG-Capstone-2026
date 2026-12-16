using UnityEngine;

// A projectile must actually hurt a living target before it can apply its poison.
// Poison clouds and traps retain their independent existing exposure rules.
public static class AbyssEnemyVenomImpact
{
    public static bool CanApply(UnitStats target, CombatResult result, int applied, VenomSpitSettings settings)
        => target != null && !target.IsDead && result != null && result.hit && !result.dodged && applied > 0
           && settings != null && settings.PoisonDamagePerTurn > 0 && settings.PoisonTurns > 0;

    public static bool ApplyToTracker(EnemyPoisonTracker tracker, UnitStats target, CombatResult result,
        int applied, VenomSpitSettings settings)
    {
        if (tracker == null || !CanApply(target, result, applied, settings)) return false;
        tracker.Apply(target, settings.PoisonDamagePerTurn, settings.PoisonTurns, null);
        return true;
    }

    public static void ApplyAfterImpact(UnitStats target, CombatResult result, int applied, VenomSpitSettings settings)
    {
        if (!CanApply(target, result, applied, settings)) return;
        if (EnemyDirector.Instance == null) return;
        if (ApplyToTracker(EnemyPoisonTracker.Instance, target, result, applied, settings))
            Abyss.UI.AbyssHUD.Notify("Venom spit! (poisoned " + settings.PoisonTurns + " turns)");
    }
}

using UnityEngine;

// Explicit ability identity; never infer the active attack from cleared telegraph memory.
public enum AbyssEnemyAbility
{
    GenericMagic, ShamanCross, Lightning, Rockfall, FlameBreath, TailSweep,
    FireBarrage, Fireball, GolemRock, GolemLaser, GroundRift, WingDive,
    VenomSpit, LifeDrain, Charge, GolemCharge, HeavyPunch, SlimeSlam, SlimeDash,
    Thrust, CrushingBlow
}

public static class AbyssEnemyAbilityCombat
{
    public static bool Magic(AbyssEnemyAbility kind)
    {
        switch (kind)
        {
            case AbyssEnemyAbility.TailSweep:
            case AbyssEnemyAbility.GolemRock:
            case AbyssEnemyAbility.Rockfall:
            case AbyssEnemyAbility.GroundRift:
            case AbyssEnemyAbility.WingDive:
            case AbyssEnemyAbility.Charge:
            case AbyssEnemyAbility.GolemCharge:
            case AbyssEnemyAbility.HeavyPunch:
            case AbyssEnemyAbility.SlimeSlam:
            case AbyssEnemyAbility.SlimeDash:
            case AbyssEnemyAbility.Thrust:
            case AbyssEnemyAbility.CrushingBlow: return false;
            default: return true;
        }
    }
    public static bool IgnoreDodge(AbyssEnemyAbility kind)
    {
        switch (kind)
        {
            case AbyssEnemyAbility.ShamanCross:
            case AbyssEnemyAbility.Rockfall:
            case AbyssEnemyAbility.FlameBreath:
            case AbyssEnemyAbility.TailSweep:
            case AbyssEnemyAbility.LifeDrain:
            case AbyssEnemyAbility.GolemCharge:
            case AbyssEnemyAbility.HeavyPunch:
            case AbyssEnemyAbility.SlimeSlam:
            case AbyssEnemyAbility.SlimeDash: return true;
            default: return false;
        }
    }
    // Telegraph geometry and any pre-existing smoke/off-balance gate are handled by the caller.
    // A passed accuracy gate is NOT guaranteedHit: dodgeable abilities must still roll dodge.
    public static CombatResult Resolve(UnitStats attacker, UnitStats target, float raw, AbyssEnemyAbility kind)
        => ResolveWithRolls(attacker,target,raw,kind,Random.value,Random.value,Random.value,Random.value);

    public static CombatResult ResolveWithRolls(UnitStats attacker, UnitStats target, float raw, AbyssEnemyAbility kind,
        float accuracyRoll, float dodgeRoll, float critRoll, float blockRoll)
        => CombatSystem.ResolveEnemyAttackWithRolls(attacker,target,Mathf.Max(1f,raw),Magic(kind),100f,true,
            false,IgnoreDodge(kind),false,accuracyRoll,dodgeRoll,critRoll,blockRoll);
}

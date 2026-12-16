using UnityEngine;

// Optional per-enemy overrides. Negative accuracy/crit values preserve the stage defaults.
[DisallowMultipleComponent]
public sealed class AbyssEnemyCombatStats : MonoBehaviour
{
    [Range(-1f, 150f)] public float meleeAccuracy = -1f;
    [Range(-1f, 150f)] public float rangedAccuracy = -1f;
    [Range(0f, 70f)] public float dodge = 5f;
    [Range(-1f, 70f)] public float critChance = -1f;
    [Range(1f, 3f)] public float critMultiplier = 1.5f;
    [Range(0f, 75f)] public float armorPenetration;
    [Range(0f, 75f)] public float magicPenetration;
    [Range(0f, 75f)] public float magicResistance;
    // Boss controllers may set this only during an intentional guaranteed-evasion phase.
    public bool SpecialBossEvasion { get; set; }

    public static float FloorCrit(string scene)
    {
        switch (scene)
        {
            case "DungeonFloor01_Goblins": return 10f;
            case "DungeonTest": return 10f;
            case "DungeonFloor03_Golems": return 15f;
            case "DungeonFloor04_Desert": return 20f;
            case "SlimeForest": default: return 5f;
        }
    }
    public static float MeleeAccuracy(UnitStats unit)
    {
        var p = unit != null ? unit.GetComponent<AbyssEnemyCombatStats>() : null;
        return p != null && p.meleeAccuracy >= 0f ? p.meleeAccuracy : 100f;
    }
    public static float RangedAccuracy(UnitStats unit, float legacyBase)
    {
        var p = unit != null ? unit.GetComponent<AbyssEnemyCombatStats>() : null;
        return p != null && p.rangedAccuracy >= 0f ? p.rangedAccuracy : legacyBase;
    }
}

using System;
using UnityEngine;

// Shared rules for the actual skill entry points. Explicit free-mana effects are handled by PlayerSkills.
public static class AbyssSkillResourceMath
{
    public static int PercentageManaCost(int baseCost, float wis, float passive)
    {
        if (baseCost <= 0) return 0;
        double a = Mathf.Clamp(wis, 0f, AbyssCombatMath.MaxManaReduction) / 100.0;
        double b = Mathf.Clamp(passive, 0f, 100f) / 100.0;
        double remaining = Math.Max(1.0 - AbyssCombatMath.MaxManaReduction / 100.0, (1.0 - a) * (1.0 - b));
        return Math.Max(1, (int)Math.Floor(baseCost * remaining + 1e-9));
    }

    public static int ClampPaidManaCost(int baseCost, int candidate)
    {
        return baseCost <= 0 ? 0 : Math.Max(AbyssCombatMath.ManaCost(baseCost, AbyssCombatMath.MaxManaReduction), candidate);
    }

    public static int ClampCooldown(int baseTurns, int candidate)
    {
        return baseTurns <= 0 ? 0 : Math.Max(baseTurns - baseTurns / 2, candidate);
    }
}

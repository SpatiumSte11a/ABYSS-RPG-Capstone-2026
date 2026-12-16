using System;
using UnityEngine;

// Deterministic rules. Callers provide rolls; no scene state or random generator is changed here.
public static class AbyssCombatMath
{
    public const float MaxAccuracy = 150f;
    public const float MaxDodge = 70f;
    public const float MaxCritChance = 70f;
    public const float MaxCritMultiplier = 3f;
    public const float MaxArmorReduction = 75f;
    public const float MaxMagicResistance = 75f;
    public const float MaxPenetration = 75f;
    public const float MaxBlockChance = 40f;
    public const float MaxBlockReduction = 50f;
    public const float MaxManaReduction = 75f;
    public const float MaxCooldownReduction = 50f;
    public const float ArmorCoefficient = 40f;

    public enum HitOutcome { Miss, Dodge, Hit }

    public static float EffectiveDodge(float accuracy, float dodge)
    {
        return Mathf.Max(0f, Mathf.Clamp(dodge, 0f, MaxDodge) -
            Mathf.Max(0f, Mathf.Clamp(accuracy, 0f, MaxAccuracy) - 100f));
    }

    public static float HitProbability(float accuracy, float dodge, bool guaranteedHit = false,
        bool specialBossEvasion = false, bool ignoreDodge = false)
    {
        if (specialBossEvasion) return 0f;
        if (guaranteedHit) return 1f;
        float a = Mathf.Clamp(accuracy, 0f, 100f) / 100f;
        return a * (ignoreDodge ? 1f : 1f - EffectiveDodge(accuracy, dodge) / 100f);
    }

    // Rolls are normalized to [0,1]. Exact zero and full chances remain deterministic.
    public static bool PassRoll(float chancePercent, float roll)
    {
        if (chancePercent >= 100f) return true;
        if (!(chancePercent > 0f)) return false;

        // Normalize explicitly to Single before comparing. Mono may otherwise keep
        // the division at extended precision, making an exact threshold roll pass.
        float threshold = (float)((double)chancePercent / 100.0);
        return (double)(float)roll < (double)threshold;
    }

    public static HitOutcome ResolveHit(float accuracy, float dodge, float accuracyRoll, float dodgeRoll,
        bool guaranteedHit = false, bool specialBossEvasion = false, bool ignoreDodge = false)
    {
        if (specialBossEvasion) return HitOutcome.Dodge;
        if (guaranteedHit) return HitOutcome.Hit;
        if (!PassRoll(Mathf.Clamp(accuracy, 0f, 100f), accuracyRoll)) return HitOutcome.Miss;
        if (!ignoreDodge && PassRoll(EffectiveDodge(accuracy, dodge), dodgeRoll)) return HitOutcome.Dodge;
        return HitOutcome.Hit;
    }

    public static bool RollCritical(float chance, float roll, bool guaranteed = false, bool canCrit = true)
    {
        return canCrit && (guaranteed || PassRoll(Mathf.Clamp(chance, 0f, MaxCritChance), roll));
    }

    public static float CriticalDamage(float damage, float multiplier, bool critical)
    {
        return Mathf.Max(0f, damage) * (critical ? Mathf.Clamp(multiplier, 1f, MaxCritMultiplier) : 1f);
    }

    // Fixed skill penetration can exceed the ordinary cap; it does not add to ordinary penetration.
    public static float ResolvePenetration(float ordinary, float fixedSkill = 0f)
    {
        return Mathf.Max(Mathf.Clamp(ordinary, 0f, MaxPenetration), Mathf.Clamp(fixedSkill, 0f, 100f));
    }

    public static float ArmorReduction(float armor, float ordinaryPenetration = 0f, float fixedPenetration = 0f)
    {
        float effective = Mathf.Max(0f, armor) * (1f - ResolvePenetration(ordinaryPenetration, fixedPenetration) / 100f);
        return Mathf.Min(MaxArmorReduction, 100f * (effective / (ArmorCoefficient + effective)));
    }

    public static float MagicReduction(float resistance, float ordinaryPenetration = 0f, float fixedPenetration = 0f)
    {
        return Mathf.Clamp(resistance, 0f, MaxMagicResistance) *
            (1f - ResolvePenetration(ordinaryPenetration, fixedPenetration) / 100f);
    }

    public static float AfterArmor(float damage, float armor, float ordinaryPenetration = 0f, float fixedPenetration = 0f)
    {
        return Reduce(damage, ArmorReduction(armor, ordinaryPenetration, fixedPenetration));
    }

    public static float AfterMagic(float damage, float resistance, float ordinaryPenetration = 0f, float fixedPenetration = 0f)
    {
        return Reduce(damage, MagicReduction(resistance, ordinaryPenetration, fixedPenetration));
    }

    public static float Reduce(float damage, float reduction)
    {
        return Mathf.Max(0f, damage) * (1f - Mathf.Clamp(reduction, 0f, 100f) / 100f);
    }

    // Eligibility is explicit: direct physical attacks with a weapon, or a special monster ability.
    public static bool RollBlock(bool eligible, float chance, float roll, bool specialMonsterBlock = false)
    {
        return eligible && PassRoll(Mathf.Clamp(chance, 0f, specialMonsterBlock ? 100f : MaxBlockChance), roll);
    }

    public static float AfterBlock(float damage, bool blocked, float reduction, bool specialMonsterBlock = false)
    {
        return blocked ? Reduce(damage, Mathf.Clamp(reduction, 0f, specialMonsterBlock ? 100f : MaxBlockReduction)) : Mathf.Max(0f, damage);
    }

    public static int FinalDamage(float damage)
    {
        if (damage <= 0f) return 0;
        return Mathf.Max(1, Mathf.FloorToInt(damage + 0.5f));
    }

    // Percentage-only rule. Flat item modifiers and skill-specific exemptions are integrated later.
    public static int ManaCost(int baseCost, float reduction, bool free = false)
    {
        if (free || baseCost <= 0) return 0;
        double discount = Mathf.Clamp(reduction, 0f, MaxManaReduction) / 100.0;
        return Math.Max(1, (int)Math.Floor(baseCost * (1.0 - discount) + 1e-9));
    }

    public static int Cooldown(int baseTurns, float reduction)
    {
        if (baseTurns <= 0) return 0;
        double discount = Mathf.Clamp(reduction, 0f, MaxCooldownReduction) / 100.0;
        int saved = (int)Math.Floor(baseTurns * discount + 0.5 + 1e-9);
        return Math.Max(1, baseTurns - Math.Min(baseTurns / 2, saved));
    }
}

using UnityEngine;

// Shared affix caps and safe combat scaling, independent of the live roll generator
public static class EquipmentAffixCombatV2
{
    private static EquipmentAffixV2Settings settings;
    private static bool loaded;
    private static EquipmentAffixV2Settings.StatLimit[] defaults;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset()
    {
        settings = null;
        loaded = false;
        defaults = null;
    }

    public static int ApplyCap(AffixKind kind, int positive, int negative)
    {
        if (!loaded)
        {
            settings = Resources.Load<EquipmentAffixV2Settings>("EquipmentAffixV2Settings");
            loaded = true;
        }
        var limits = settings != null && settings.limits != null ? settings.limits :
            (defaults ??= EquipmentAffixV2Settings.DefaultLimits());
        foreach (var limit in limits)
        {
            if (limit == null || limit.kind != kind) continue;
            int cap = limit.totalPositiveCap;
            // A cap of zero means no cap, such as Armor
            if (cap > 0) positive = Mathf.Min(positive, cap);
            break;
        }
        // Negative affixes still count when positive affixes exceed the cap
        return positive + negative;
    }

    public static int AttributePoints(int effectiveAttribute) => Mathf.Max(0, effectiveAttribute) - 10;
    public static float DamageScale(float percent) => Mathf.Max(0f, 1f + percent / 100f);
    public static float CriticalMultiplier(float existing, float affixPercent) => Mathf.Max(1f, existing + affixPercent / 100f);
    public static int ClampLivingHP(int current, int maximum) => Mathf.Clamp(current, 1, Mathf.Max(1, maximum));
    public static int ClampMP(int current, int maximum) => Mathf.Clamp(current, 0, Mathf.Max(0, maximum));
}

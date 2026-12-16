using System;
using System.Text;
using UnityEngine;

// Runtime entry points for the final integration
// This class alone does not replace the legacy EquipmentAffixes.Roll/Ensure calls
public static class EquipmentAffixRuntimeV2
{
    private static EquipmentAffixV2Settings settings;
    private static bool loaded;
    private static System.Random random;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset()
    {
        settings = null;
        loaded = false;
        random = null;
    }

    public static EquipmentAffixV2Settings Settings
    {
        get
        {
            if (!loaded)
            {
                settings = Resources.Load<EquipmentAffixV2Settings>("EquipmentAffixV2Settings");
                if (!EquipmentAffixRulesV2.ValidateSettings(settings, out string error))
                {
                    Debug.LogError("[Affix V2] Invalid runtime settings: " + error);
                    settings = null;
                }
                loaded = true;
            }
            return settings;
        }
    }

    private static System.Random Random => random ??= new System.Random();

    public static bool CanRoll(EquipmentItemData item) => Settings != null &&
        EquipmentAffixRulesV2.TryClassify(item, out _, out _);

    public static EquipmentRolls Roll(EquipmentItemData item)
    {
        if (!CanRoll(item)) return null;
        return EquipmentAffixRulesV2.Roll(Settings, item, Random, out _);
    }

    public static EquipmentRolls Ensure(EquipmentItemData item, EquipmentRolls existing)
    {
        if (item == null) return null;
        if (!CanRoll(item)) return existing;
        EquipmentRolls normalized = EquipmentAffixMigrationV2.Normalize(Settings, item, existing, Random);
        if (normalized != null && !EquipmentAffixQualityV2.IsStored(normalized.qualityCode))
            normalized.qualityCode = EquipmentAffixQualityV2.Infer(Settings, item, normalized);
        return normalized;
    }

    public static bool TryCost(EquipmentItemData item, int price, out int cost)
    {
        cost = 0;
        if (Settings == null || !EquipmentAffixRulesV2.TryClassify(item, out var tier, out _)) return false;
        cost = EquipmentAffixRulesV2.Cost(Settings, tier, price);
        return true;
    }

    public static string ColoredLine(EquipmentItemData item, EquipmentAffix affix)
    {
        string color = affix.value < 0 ? "#F08080" : "#9FE3A0";
        if (affix.value > 0 && Settings != null && EquipmentAffixRulesV2.TryClassify(item, out var tier, out var profile) &&
            EquipmentAffixRulesV2.Allows(Settings, profile, affix.kind, false) &&
            affix.value == EquipmentAffixRulesV2.MaxValue(Settings, tier, profile, affix.kind, false))
            color = "#FFD77A";
        return "<color=" + color + ">" + affix.Describe() + "</color>";
    }

    public static string Lines(EquipmentItemData item, EquipmentRolls rolls)
    {
        if (rolls == null || rolls.affixes == null || rolls.affixes.Length == 0) return "";
        var text = new StringBuilder(EquipmentAffixQualityV2.Line(item, rolls));
        foreach (EquipmentAffix affix in rolls.affixes)
        {
            if (text.Length != 0) text.Append('\n');
            text.Append(ColoredLine(item, affix));
        }
        return text.ToString();
    }
}

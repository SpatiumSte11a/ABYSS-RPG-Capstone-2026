using System;

// Stage 03: material bonuses and signed shield-only affixes. All values are percentage points.
public static class AbyssShieldBalance
{
    private static readonly float[] BaseChance = { 10f, 12.5f, 15f, 17.5f, 20f, 22.5f, 25f };
    private static readonly int[] ChanceMax = { 2, 3, 4, 5, 6, 8, 10 };
    private static readonly int[] ReductionMax = { 3, 4, 5, 6, 8, 10, 15 };

    private static readonly float[] BaseReduction = { 10f, 14f, 18f, 22f, 26f, 30f, 35f };
    public static float Reduction(EquipmentItemData item, float fallback = 35f)
    {
        if (!IsShield(item)) return 0f;
        return EquipmentAffixRulesV2.TryClassify(item, out var tier, out var profile) && profile == AffixProfile.Shield
            ? BaseReduction[(int)tier] : fallback;
    }

    public static float Chance(AffixTier tier) => BaseChance[(int)tier];
    public static bool IsShield(EquipmentItemData item) => item != null && item.slot == EquipmentSlot.OffHand && item.isShield;
    public static bool IsShieldAffix(AffixKind kind) => kind == AffixKind.BlockChance || kind == AffixKind.BlockReduction;

    public static int Maximum(AffixTier tier, AffixKind kind)
    {
        int t = (int)tier;
        if (t < 0 || t >= 7) return 0;
        return kind == AffixKind.BlockChance ? ChanceMax[t] : kind == AffixKind.BlockReduction ? ReductionMax[t] : 0;
    }

    public static EquipmentAffixV2Settings.StatLimit Limit(AffixKind kind)
    {
        if (!IsShieldAffix(kind)) throw new ArgumentException("Not a shield affix", nameof(kind));
        int[] values = kind == AffixKind.BlockChance ? ChanceMax : ReductionMax;
        return new EquipmentAffixV2Settings.StatLimit
        {
            kind = kind, positive = (int[])values.Clone(), negative = (int[])values.Clone(),
            armorPercent = 100, totalPositiveCap = values[6]
        };
    }

    // Old unclassified test/monster shields keep their authored base chance and cannot roll these affixes.
    // Defensive caps here also protect direct SetRolls calls and malformed legacy saves.
    public static int SignedBonus(EquipmentItemData shield, EquipmentRolls rolls, AffixKind kind)
    {
        if (!IsShield(shield) || !IsShieldAffix(kind) || rolls == null || rolls.affixes == null ||
            !EquipmentAffixRulesV2.TryClassify(shield, out AffixTier tier, out AffixProfile profile) || profile != AffixProfile.Shield)
            return 0;
        int cap = Maximum(tier, kind);
        long positive = 0, negative = 0;
        foreach (EquipmentAffix a in rolls.affixes)
        {
            if (a.kind != kind) continue;
            if (a.value > 0) positive += a.value;
            else negative += a.value;
        }
        return (int)(Math.Min(positive, cap) + Math.Max(negative, -cap));
    }

    public static float EquippedChanceBonus(EquipmentManager equipment)
    {
        if (equipment == null || !IsShield(equipment.OffHand) || equipment.HasReserveWeapon) return 0f;
        return equipment.OffHand.blockChanceBonus + SignedBonus(equipment.OffHand,
            equipment.GetRolls(EquipmentSlot.OffHand), AffixKind.BlockChance);
    }

    public static int EquippedReductionBonus(EquipmentManager equipment)
    {
        if (equipment == null || !IsShield(equipment.OffHand) || equipment.HasReserveWeapon) return 0;
        return SignedBonus(equipment.OffHand, equipment.GetRolls(EquipmentSlot.OffHand), AffixKind.BlockReduction);
    }
}

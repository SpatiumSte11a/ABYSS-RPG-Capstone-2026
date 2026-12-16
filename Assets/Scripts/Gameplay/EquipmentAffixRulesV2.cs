using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

// V2 generator is deliberately isolated until the gameplay integration is installed
public static class EquipmentAffixRulesV2
{
    private static readonly string[] TierNames = { "Bronze", "Silver", "Gold", "Emerald", "Diamond", "Adamantite", "Arcanite" };
    private static readonly Regex CatalogColumn = new Regex(@"_R[0-6]C([0-6])$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly AttributeType[] Attributes = { AttributeType.STR, AttributeType.AGI, AttributeType.VIT, AttributeType.WIS, AttributeType.PER };

    public static bool TryClassify(EquipmentItemData item, out AffixTier tier, out AffixProfile profile)
    {
        tier = default;
        profile = default;
        if (item == null || item.slot == EquipmentSlot.Bag) return false;
        string key = item.name ?? "";
        string display = item.itemName ?? "";
        Match column = CatalogColumn.Match(key);
        int number = column.Success ? int.Parse(column.Groups[1].Value) : -1;
        if (number < 0)
        {
            for (int i = 0; i < TierNames.Length; i++)
                if (Has(key, TierNames[i]) || Has(display, TierNames[i])) { number = i; break; }
        }
        if (number < 0) return false;
        tier = (AffixTier)number;
        switch (item.slot)
        {
            case EquipmentSlot.Weapon:
                profile = item.attackType == AttackType.Magic || item.weaponFamily == WeaponFamily.Staff ? AffixProfile.MagicWeapon : AffixProfile.PhysicalWeapon;
                return true;
            case EquipmentSlot.Body:
            case EquipmentSlot.Helmet:
            case EquipmentSlot.Boots:
            case EquipmentSlot.Pants:
                profile = AffixProfile.Armor; return true;
            case EquipmentSlot.Ring:
            case EquipmentSlot.Ring2:
                profile = AffixProfile.Ring; return true;
            case EquipmentSlot.Necklace:
                profile = AffixProfile.Necklace; return true;
            case EquipmentSlot.OffHand:
                if (item.isShield) { profile = AffixProfile.Shield; return true; }
                // Grimoires are magical off-hand equipment and use the same pool as orbs.
                if (item.attackType == AttackType.Magic ||
                    Has(key, "Orb") || Has(display, "Orb") ||
                    Has(key, "Grimoire") || Has(display, "Grimoire"))
                { profile = AffixProfile.Orb; return true; }
                // Thumb rings occupy the archer off-hand slot, not an accessory ring slot.
                if (Has(key, "Glove") || Has(display, "Glove") ||
                    Has(key, "ThumbRing") || Has(display, "Thumb Ring") || Has(display, "활골무"))
                { profile = AffixProfile.Glove; return true; }
                if (Has(key, "Blade") || Has(display, "Blade") || Has(key, "Dagger") || Has(display, "Dagger"))
                { profile = AffixProfile.Blade; return true; }
                // Recognize the verified class-offhand attribute signatures even when
                // the asset uses a different name. Do not treat reserve weapons as offhands.
                if (item.attackType == AttackType.Melee && item.weaponFamily == WeaponFamily.Unspecified && item.baseDamage == 0)
                {
                    if (item.requiredAttribute == AttributeType.PER && item.requiredSecondaryAttribute == AttributeType.AGI)
                    { profile = AffixProfile.Glove; return true; }
                    if (item.requiredAttribute == AttributeType.AGI && item.requiredSecondaryAttribute == AttributeType.PER)
                    { profile = AffixProfile.Blade; return true; }
                }
                return false;
            default: return false;
        }
    }

    private static bool Has(string text, string part) => text.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0;

    public static int MaxValue(EquipmentAffixV2Settings s, AffixTier tier, AffixProfile profile, AffixKind kind, bool negative)
    {
        foreach (var rule in s.limits)
        {
            if (rule == null || rule.kind != kind) continue;
            int[] values = negative && rule.negative != null && rule.negative.Length == 7 ? rule.negative : rule.positive;
            int value = values[(int)tier];
            if (value <= 0) return 0;
            return profile == AffixProfile.Armor ? Mathf.Max(1, value * rule.armorPercent / 100) : value;
        }
        return 0;
    }

    public static int Cost(EquipmentAffixV2Settings s, AffixTier tier, int price)
    {
        long basis = price > 0 ? price : s.fallbackPrice;
        long step = s.reforgeRoundUp[(int)tier];
        long numerator = basis * s.reforgePercent[(int)tier];
        long rounded = ((numerator + 100 * step - 1) / (100 * step)) * step;
        return (int)Math.Min(int.MaxValue, Math.Max(s.minimumCost, rounded));
    }

    public static int TotalPositiveCap(EquipmentAffixV2Settings s, AffixKind kind)
    {
        foreach (var rule in s.limits)
            if (rule != null && rule.kind == kind) return rule.totalPositiveCap;
        return 0;
    }

    public static int Count(EquipmentAffixV2Settings s, AffixTier tier, AffixQuality quality) =>
        quality == AffixQuality.CursedPerfection ? 2 : s.counts[(int)tier];

    public static AffixQuality PickQuality(EquipmentAffixV2Settings s, AffixTier tier, System.Random rng)
    {
        int[] weights = s.Weights(tier);
        int n = rng.Next(100);
        for (int i = 0; i < weights.Length; i++)
        {
            n -= weights[i];
            if (n < 0) return (AffixQuality)i;
        }
        throw new InvalidOperationException("Affix quality weights must sum to 100");
    }

    public static bool Allows(EquipmentAffixV2Settings s, AffixProfile profile, AffixKind kind, bool negative)
    {
        if (AbyssShieldBalance.IsShieldAffix(kind) && profile != AffixProfile.Shield) return false;
        if (negative && profile == AffixProfile.Shield && (kind == AffixKind.Accuracy || kind == AffixKind.CritChance)) return true;
        if (negative && kind == AffixKind.Attribute) return true;
        foreach (var rule in s.profiles)
            if (rule != null && rule.profile == profile)
                return Array.IndexOf(rule.positiveKinds, kind) >= 0;
        return false;
    }

    private static List<EquipmentAffix> Pool(EquipmentAffixV2Settings s, AffixTier tier, AffixProfile profile, bool negative, List<EquipmentAffix> chosen)
    {
        var pool = new List<EquipmentAffix>();
        foreach (AffixKind kind in Enum.GetValues(typeof(AffixKind)))
        {
            if (!Allows(s, profile, kind, negative) || MaxValue(s, tier, profile, kind, negative) <= 0) continue;
            if (kind == AffixKind.Attribute)
            {
                foreach (AttributeType attribute in Attributes)
                {
                    // New beneficial shield rolls favor defensive attributes. Keep legacy penalties valid.
                    if (profile == AffixProfile.Shield && !negative && attribute != AttributeType.STR && attribute != AttributeType.VIT) continue;
                    AddCandidate(pool, chosen, new EquipmentAffix(kind, attribute, 0));
                }
            }
            else AddCandidate(pool, chosen, new EquipmentAffix(kind, AttributeType.STR, 0));
        }
        return pool;
    }

    private static void AddCandidate(List<EquipmentAffix> pool, List<EquipmentAffix> chosen, EquipmentAffix candidate)
    {
        foreach (var existing in chosen) if (existing.SameStat(candidate)) return;
        pool.Add(candidate);
    }

    // Every distinct eligible stat has equal weight, including each individual attribute
    private static void Append(EquipmentAffixV2Settings s, AffixTier tier, AffixProfile profile, bool negative, EquipmentAffixV2Settings.QualityRange strength, System.Random rng, List<EquipmentAffix> chosen)
    {
        var pool = Pool(s, tier, profile, negative, chosen);
        if (pool.Count == 0) throw new InvalidOperationException("No eligible affix for " + profile);
        EquipmentAffix a = pool[rng.Next(pool.Count)];
        int max = MaxValue(s, tier, profile, a.kind, negative);
        int minPercent = negative ? strength.negativeMin : strength.positiveMin;
        int maxPercent = negative ? strength.negativeMax : strength.positiveMax;
        int low = Mathf.Clamp((max * minPercent + 99) / 100, 1, max);
        int high = Mathf.Clamp(max * maxPercent / 100, 1, max);
        if (low > high) low = high;
        a.value = rng.Next(low, high + 1) * (negative ? -1 : 1);
        chosen.Add(a);
    }

    public static EquipmentRolls Roll(EquipmentAffixV2Settings s, EquipmentItemData item, System.Random rng, out AffixQuality quality)
    {
        if (!TryClassify(item, out var tier, out var profile)) throw new ArgumentException("Unclassified equipment: " + (item != null ? item.name : "null"));
        quality = PickQuality(s, tier, rng);
        return RollQuality(s, tier, profile, quality, rng);
    }

    public static EquipmentRolls RollQuality(EquipmentAffixV2Settings s, AffixTier tier, AffixProfile profile, AffixQuality quality, System.Random rng)
    {
        EquipmentAffixV2Settings.QualityRange strength = Array.Find(s.strengths, x => x != null && x.quality == quality);
        if (strength == null) throw new InvalidOperationException("Missing quality strength " + quality);
        var chosen = new List<EquipmentAffix>(2);
        int count = Count(s, tier, quality);
        bool mixed = quality == AffixQuality.CursedPerfection || quality == AffixQuality.Poor ||
                     (quality == AffixQuality.Common && count == 2 && rng.Next(100) < s.commonMixedChance);
        for (int i = 0; i < count; i++)
        {
            bool negative = quality == AffixQuality.FullyCursed || quality == AffixQuality.Terrible ||
                            (mixed && (i == 1 || count == 1));
            Append(s, tier, profile, negative, strength, rng, chosen);
        }
        return new EquipmentRolls(chosen.ToArray()) { qualityCode = EquipmentAffixQualityV2.Encode(quality) };
    }

    public static bool ValidateSettings(EquipmentAffixV2Settings s, out string error)
    {
        error = "";
        if (s == null) { error = "Missing settings"; return false; }
        if (s.counts == null || s.counts.Length != 7 || s.reforgePercent == null || s.reforgePercent.Length != 7 || s.reforgeRoundUp == null || s.reforgeRoundUp.Length != 7 || s.minimumCost < 1 || s.fallbackPrice < 1)
        { error = "Invalid tier arrays or price settings"; return false; }
        for (int i = 0; i < 7; i++) if (s.counts[i] < 1 || s.counts[i] > 2 || s.reforgePercent[i] < 0 || s.reforgePercent[i] > 100 || s.reforgeRoundUp[i] < 1)
            { error = "Invalid tier count or price at " + i; return false; }
        foreach (int[] weights in new[] { s.bronzeWeights, s.silverWeights, s.upperWeights })
        {
            if (weights == null || weights.Length != 8) { error = "Invalid quality weight array"; return false; }
            int total = 0;
            foreach (int w in weights) { if (w < 0 || w > 100) { error = "Invalid quality weight"; return false; } total += w; }
            if (total != 100) { error = "Quality weights do not sum to 100"; return false; }
        }
        if (s.limits == null || s.profiles == null || s.strengths == null) { error = "Missing rule arrays"; return false; }
        var seenKinds = new HashSet<AffixKind>();
        foreach (var l in s.limits)
        {
            if (l == null || !Enum.IsDefined(typeof(AffixKind), l.kind) || !seenKinds.Add(l.kind) || l.positive == null || l.positive.Length != 7 || l.negative == null || (l.negative.Length != 0 && l.negative.Length != 7) || l.armorPercent < 1 || l.armorPercent > 100 || l.totalPositiveCap < 0)
            { error = "Invalid stat limit"; return false; }
            foreach (int v in l.positive) if (v < 1 || v > 10000) { error = "Invalid positive limit"; return false; }
            foreach (int v in l.negative) if (v < 1 || v > 10000) { error = "Invalid negative limit"; return false; }
        }
        if (seenKinds.Count != Enum.GetValues(typeof(AffixKind)).Length) { error = "Missing stat limits"; return false; }
        var seenProfiles = new HashSet<AffixProfile>();
        foreach (var p in s.profiles)
        {
            if (p == null || !Enum.IsDefined(typeof(AffixProfile), p.profile) || !seenProfiles.Add(p.profile) || p.positiveKinds == null || p.positiveKinds.Length < 2)
            { error = "Invalid profile"; return false; }
            var seen = new HashSet<AffixKind>();
            foreach (var k in p.positiveKinds) if (!seenKinds.Contains(k) || !seen.Add(k)) { error = "Invalid or duplicate profile kind"; return false; }
        }
        if (seenProfiles.Count != Enum.GetValues(typeof(AffixProfile)).Length) { error = "Missing profiles"; return false; }
        var seenQuality = new HashSet<AffixQuality>();
        foreach (var q in s.strengths)
        {
            if (q == null || !Enum.IsDefined(typeof(AffixQuality), q.quality) || !seenQuality.Add(q.quality) || q.positiveMin < 0 || q.positiveMax > 100 || q.positiveMin > q.positiveMax || q.negativeMin < 0 || q.negativeMax > 100 || q.negativeMin > q.negativeMax)
            { error = "Invalid quality range"; return false; }
        }
        if (seenQuality.Count != 8 || s.commonMixedChance < 0 || s.commonMixedChance > 100) { error = "Missing quality or invalid mix chance"; return false; }
        return true;
    }
}

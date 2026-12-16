using System;
using System.Collections.Generic;
using UnityEngine;

// Normalize only equipment that belongs to the seven-tier catalog
// Valid rolls are preserved, including the special two-line cursed low-tier roll
public static class EquipmentAffixMigrationV2
{
    public static EquipmentRolls Normalize(EquipmentAffixV2Settings settings, EquipmentItemData item,
        EquipmentRolls existing, System.Random rng)
    {
        if (item == null) return null;
        if (!EquipmentAffixRulesV2.TryClassify(item, out var tier, out var profile)) return existing;
        if (settings == null) throw new ArgumentNullException(nameof(settings));
        if (rng == null) throw new ArgumentNullException(nameof(rng));
        if (existing == null || existing.affixes == null || existing.affixes.Length == 0)
            return EquipmentAffixRulesV2.Roll(settings, item, rng, out _);

        var kept = new List<EquipmentAffix>(2);
        foreach (EquipmentAffix original in existing.affixes)
        {
            if (original.value == 0 || !Enum.IsDefined(typeof(AffixKind), original.kind)) continue;
            if (original.kind == AffixKind.Attribute && !Enum.IsDefined(typeof(AttributeType), original.attribute)) continue;
            bool negative = original.value < 0;
            if (!EquipmentAffixRulesV2.Allows(settings, profile, original.kind, negative)) continue;
            int maximum = EquipmentAffixRulesV2.MaxValue(settings, tier, profile, original.kind, negative);
            if (maximum <= 0) continue;
            EquipmentAffix candidate = original;
            candidate.value = negative ? Mathf.Max(original.value, -maximum) : Mathf.Min(original.value, maximum);
            if (candidate.kind != AffixKind.Attribute) candidate.attribute = AttributeType.STR;
            if (!Contains(kept, candidate)) kept.Add(candidate);
        }
        if (kept.Count == 0) return EquipmentAffixRulesV2.Roll(settings, item, rng, out _);

        int count = settings.counts[(int)tier];
        // Low-tier mixed rolls are reserved for Cursed Perfection in the live generator
        // Preserve both lines after later balance edits rather than guessing their old maxima
        if (count == 1 && kept.Count == 2 && existing.affixes.Length == 2 &&
            (kept[0].value < 0) != (kept[1].value < 0)) count = 2;
        if (kept.Count > count) kept.RemoveRange(count, kept.Count - count);

        // Complete partially valid old items without replacing the valid properties
        while (kept.Count < count)
        {
            var options = new List<EquipmentAffix>();
            // A migration replacement is a small positive bonus, not a free perfect reroll
            foreach (AffixKind kind in Enum.GetValues(typeof(AffixKind)))
            {
                if (!EquipmentAffixRulesV2.Allows(settings, profile, kind, false)) continue;
                int max = EquipmentAffixRulesV2.MaxValue(settings, tier, profile, kind, false);
                if (max <= 0) continue;
                int value = Mathf.Max(1, max / 4);
                if (kind == AffixKind.Attribute)
                {
                    foreach (AttributeType attr in Enum.GetValues(typeof(AttributeType)))
                    {
                        var a = new EquipmentAffix(kind, attr, value);
                        if (!Contains(kept, a)) options.Add(a);
                    }
                }
                else
                {
                    var a = new EquipmentAffix(kind, AttributeType.STR, value);
                    if (!Contains(kept, a)) options.Add(a);
                }
            }
            if (options.Count == 0) throw new InvalidOperationException("No distinct migration affix for " + item.name);
            kept.Add(options[rng.Next(options.Count)]);
        }

        if (Same(existing.affixes, kept)) return existing;
        // Keep the original rolled quality when a shield's existing signed values only need clamping.
        bool sameShape = profile == AffixProfile.Shield && existing.affixes.Length == kept.Count;
        for (int i = 0; sameShape && i < kept.Count; i++)
            sameShape = existing.affixes[i].SameStat(kept[i]) && (existing.affixes[i].value < 0) == (kept[i].value < 0);
        return new EquipmentRolls(kept.ToArray()) { qualityCode = sameShape ? existing.qualityCode : 0 };
    }

    private static bool Contains(List<EquipmentAffix> list, EquipmentAffix candidate)
    {
        foreach (EquipmentAffix a in list) if (a.SameStat(candidate)) return true;
        return false;
    }

    private static bool Same(EquipmentAffix[] source, List<EquipmentAffix> target)
    {
        if (source.Length != target.Count) return false;
        for (int i = 0; i < source.Length; i++)
            if (source[i].kind != target[i].kind || source[i].attribute != target[i].attribute || source[i].value != target[i].value) return false;
        return true;
    }
}

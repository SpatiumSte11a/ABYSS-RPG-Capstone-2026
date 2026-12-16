using System;
using UnityEngine;

// Quality is separate from the equipment material and never affects stat calculations
public static class EquipmentAffixQualityV2
{
    // Zero is reserved for old saves with no metadata. 1..8 are the existing quality enum + 1
    public const int Unrated = 9;
    public static bool IsStored(int code) => code >= 1 && code <= Unrated;
    public static int Encode(AffixQuality quality) => (int)quality + 1;

    private static readonly string[] English = { "Fully Cursed", "Terrible", "Poor", "Common", "Good", "Excellent", "Cursed Perfection", "Perfect", "Unrated" };
    private static readonly string[] Korean = { "완전한 저주", "최악", "나쁨", "일반", "좋음", "우수", "저주받은 완벽함", "완벽", "미분류" };
    private static readonly string[] Russian = { "Полностью проклятое", "Ужасное", "Плохое", "Обычное", "Хорошее", "Превосходное", "Проклятое совершенство", "Идеальное", "Не определено" };
    private static readonly string[] Colors = { "#B64D52", "#E57373", "#C28C62", "#A5A5AE", "#65BA79", "#689DEB", "#B184E8", "#FFD77A", "#A5A5AE" };

    // The existing UI localizer translates these exact English keys, including rich text wrappers
    public static bool TryTranslate(string key, Abyss.GameLanguage language, out string translated)
    {
        translated = key;
        // Multi-line text (e.g. the stats window column) must be translated line by line by the caller
        if (key.IndexOf('\n') >= 0) return false;
        foreach (string label in new[] { "Block chance", "Block reduction" })
        {
            if (!key.StartsWith(label + "  ", StringComparison.Ordinal)) continue;
            string localized = label;
            if (language == Abyss.GameLanguage.Korean) localized = label == "Block chance" ? "막기 확률" : "막기 피해 감소";
            else if (language == Abyss.GameLanguage.Russian) localized = label == "Block chance" ? "Шанс блока" : "Поглощение блока";
            translated = localized + key.Substring(label.Length);
            return true;
        }
        for (int i = 0; i < English.Length; i++)
        {
            if (!string.Equals(key, "Quality: " + English[i], StringComparison.Ordinal)) continue;
            if (language == Abyss.GameLanguage.Korean) translated = "품질: " + Korean[i];
            else if (language == Abyss.GameLanguage.Russian) translated = "Качество: " + Russian[i];
            return true;
        }
        return false;
    }

    public static string Line(EquipmentItemData item, EquipmentRolls rolls)
    {
        if (rolls == null || rolls.affixes == null || rolls.affixes.Length == 0 ||
            !EquipmentAffixRuntimeV2.CanRoll(item)) return "";
        int code = IsStored(rolls.qualityCode) ? rolls.qualityCode : Infer(EquipmentAffixRuntimeV2.Settings, item, rolls);
        int index = (IsStored(code) ? code : Unrated) - 1;
        return "<color=" + Colors[index] + "><b>Quality: " + English[index] + "</b></color>";
    }

    // Old items receive a label only if exactly one generator category can explain all their properties
    // This mirrors the existing rounded integer bounds and sign/count rules without consuming RNG
    public static int Infer(EquipmentAffixV2Settings s, EquipmentItemData item, EquipmentRolls rolls)
    {
        if (s == null || rolls == null || rolls.affixes == null || rolls.affixes.Length == 0 ||
            !EquipmentAffixRulesV2.TryClassify(item, out var tier, out var profile)) return 0;
        EquipmentAffix[] affixes = rolls.affixes;
        int negatives = 0;
        for (int i = 0; i < affixes.Length; i++)
        {
            EquipmentAffix a = affixes[i];
            if (a.value == 0 || !Enum.IsDefined(typeof(AffixKind), a.kind) ||
                (a.kind == AffixKind.Attribute && !Enum.IsDefined(typeof(AttributeType), a.attribute))) return Unrated;
            if (a.value < 0) negatives++;
            for (int j = 0; j < i; j++) if (a.SameStat(affixes[j])) return Unrated;
        }
        int match = 0;
        foreach (AffixQuality q in Enum.GetValues(typeof(AffixQuality)))
        {
            if (s.Weights(tier)[(int)q] <= 0 || EquipmentAffixRulesV2.Count(s, tier, q) != affixes.Length) continue;
            if (!MatchesSigns(s, q, affixes.Length, negatives)) continue;
            var strength = Array.Find(s.strengths, x => x != null && x.quality == q);
            if (strength == null) continue;
            bool fits = true;
            foreach (EquipmentAffix a in affixes)
            {
                bool negative = a.value < 0;
                if (!EquipmentAffixRulesV2.Allows(s, profile, a.kind, negative)) { fits = false; break; }
                int max = EquipmentAffixRulesV2.MaxValue(s, tier, profile, a.kind, negative);
                if (max <= 0) { fits = false; break; }
                int minPercent = negative ? strength.negativeMin : strength.positiveMin;
                int maxPercent = negative ? strength.negativeMax : strength.positiveMax;
                int low = Mathf.Clamp((max * minPercent + 99) / 100, 1, max);
                int high = Mathf.Clamp(max * maxPercent / 100, 1, max);
                if (low > high) low = high;
                long magnitude = Math.Abs((long)a.value);
                if (magnitude < low || magnitude > high) { fits = false; break; }
            }
            if (!fits) continue;
            if (match != 0) return Unrated;
            match = Encode(q);
        }
        return match == 0 ? Unrated : match;
    }

    private static bool MatchesSigns(EquipmentAffixV2Settings s, AffixQuality q, int count, int negatives)
    {
        switch (q)
        {
            case AffixQuality.FullyCursed:
            case AffixQuality.Terrible: return negatives == count;
            case AffixQuality.Poor:
            case AffixQuality.CursedPerfection: return negatives == 1;
            case AffixQuality.Common:
                if (count != 2) return negatives == 0;
                return (negatives == 0 && s.commonMixedChance < 100) || (negatives == 1 && s.commonMixedChance > 0);
            default: return negatives == 0;
        }
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;

// Keep existing serialized enum values unchanged
public enum AffixKind
{
    Attribute = 0,
    Accuracy = 1,
    CritChance = 2,
    Dodge = 3,
    Armor = 4,
    ArmorPenetration = 5,
    MagicPower = 6,
    CritDamage = 7,
    PhysicalDamage = 8,
    BlockChance = 9,
    MaxHP = 10,
    MaxMP = 11,
    BlockReduction = 12
}

[Serializable]
public struct EquipmentAffix
{
    public AffixKind kind;
    public AttributeType attribute;
    public int value;

    public EquipmentAffix(AffixKind kind, AttributeType attribute, int value)
    {
        this.kind = kind;
        this.attribute = attribute;
        this.value = value;
    }

    public bool SameStat(EquipmentAffix other) =>
        kind == other.kind && (kind != AffixKind.Attribute || attribute == other.attribute);

    public string Describe() => kind switch
    {
        AffixKind.Attribute => attribute + "  " + Signed(value),
        AffixKind.Accuracy => "Accuracy  " + Signed(value) + "%",
        AffixKind.CritChance => "Critical chance  " + Signed(value) + "%",
        AffixKind.Dodge => "Dodge  " + Signed(value) + "%",
        AffixKind.Armor => "Armor  " + Signed(value),
        AffixKind.ArmorPenetration => "Armor penetration  " + Signed(value) + "%",
        AffixKind.MagicPower => "Magic Power  " + Signed(value) + "%",
        AffixKind.CritDamage => "Critical damage  " + Signed(value) + "%",
        AffixKind.PhysicalDamage => "Physical damage  " + Signed(value) + "%",
        AffixKind.BlockChance => "Block chance  " + Signed(value) + "%",
        AffixKind.BlockReduction => "Block reduction  " + Signed(value) + "%",
        AffixKind.MaxHP => "Max HP  " + Signed(value),
        AffixKind.MaxMP => "Max MP  " + Signed(value),
        _ => ""
    };

    private static string Signed(int number) => number >= 0 ? "+" + number : number.ToString();
}

[Serializable]
public sealed class EquipmentRolls
{
    public EquipmentAffix[] affixes = Array.Empty<EquipmentAffix>();
    public EquipmentRolls(EquipmentAffix[] affixes) => this.affixes = affixes ?? Array.Empty<EquipmentAffix>();
    // Missing metadata in older saves defaults to zero, not Fully Cursed
    public int qualityCode;
    public EquipmentRolls Clone() => new EquipmentRolls((EquipmentAffix[])(affixes ?? Array.Empty<EquipmentAffix>()).Clone()) { qualityCode = this.qualityCode };

    public int Sum(AffixKind kind, AttributeType attribute = AttributeType.STR)
    {
        int total = 0;
        foreach (EquipmentAffix affix in affixes ?? Array.Empty<EquipmentAffix>())
            if (affix.kind == kind && (kind != AffixKind.Attribute || affix.attribute == attribute)) total += affix.value;
        return total;
    }
}

public static class EquipmentAffixes
{
    // Single live gateway for item acquisition, equip, restore and reforge
    public static EquipmentRolls Roll(EquipmentItemData equipment) =>
        EquipmentAffixRuntimeV2.Roll(equipment);

    public static EquipmentRolls Ensure(EquipmentItemData equipment, EquipmentRolls rolls) =>
        EquipmentAffixRuntimeV2.Ensure(equipment, rolls);

    public static EquipmentRolls Ensure(ItemData item, EquipmentRolls rolls) =>
        item != null && item.category == ItemCategory.Equipment && item.equipment != null
            ? Ensure(item.equipment, rolls) : null;

    // Item-aware colors preserve the existing leading newline convention in tooltips
    public static string Describe(EquipmentItemData equipment, EquipmentRolls rolls)
    {
        string lines = EquipmentAffixRuntimeV2.Lines(equipment, rolls);
        return string.IsNullOrEmpty(lines) ? "" : "\n" + lines + "\n";
    }

    public static string Describe(EquipmentRolls rolls)
    {
        if (rolls == null || rolls.affixes == null || rolls.affixes.Length == 0) return "";
        var text = new System.Text.StringBuilder("\n");
        foreach (EquipmentAffix affix in rolls.affixes)
            text.Append(affix.value < 0 ? "<color=#F08080>" : "<color=#9FE3A0>")
                .Append(affix.Describe()).Append("</color>\n");
        return text.ToString();
    }
}

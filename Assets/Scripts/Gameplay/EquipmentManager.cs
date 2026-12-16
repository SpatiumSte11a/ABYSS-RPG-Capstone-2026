using System;
using UnityEngine;

public class EquipmentManager : MonoBehaviour
{
    [Header("Equipped Items")]
    [SerializeField] private EquipmentItemData weapon;
    [SerializeField] private EquipmentItemData offHand;
    [SerializeField] private EquipmentItemData body;
    [SerializeField] private EquipmentItemData ring;
    [SerializeField] private EquipmentItemData helmet;
    [SerializeField] private EquipmentItemData boots;
    [SerializeField] private EquipmentItemData pants;
    [SerializeField] private EquipmentItemData ring2;
    [SerializeField] private EquipmentItemData necklace;
    [SerializeField] private EquipmentItemData bag;
    private static readonly EquipmentSlot[] Slots = (EquipmentSlot[])Enum.GetValues(typeof(EquipmentSlot));
    // Random affixes follow the item between inventory and equipment slots
    private EquipmentRolls[] rolls = new EquipmentRolls[Enum.GetValues(typeof(EquipmentSlot)).Length];

    public EquipmentRolls GetRolls(EquipmentSlot slot)
    {
        int index = (int)slot;
        return index >= 0 && index < rolls.Length ? rolls[index] : null;
    }

    public bool SetRolls(EquipmentSlot slot, EquipmentRolls value)
    {
        if (GetItem(slot) == null) return false;
        rolls[(int)slot] = value;
        EquipmentChanged?.Invoke();
        return true;
    }

    // Enemies do not receive player random affixes
    private bool RollsAffixes => TryGetComponent<PlayerController>(out _);

    private EquipmentRolls RollFor(EquipmentItemData item, EquipmentRolls given) =>
        RollsAffixes ? EquipmentAffixes.Ensure(item, given) : null;

    private void Start()
    {
        if (!RollsAffixes) return;
        bool changed = false;
        foreach (EquipmentSlot slot in Slots)
        {
            if (GetItem(slot) == null || rolls[(int)slot] != null) continue;
            rolls[(int)slot] = EquipmentAffixes.Roll(GetItem(slot));
            changed = true;
        }
        if (changed) EquipmentChanged?.Invoke();
    }

    public EquipmentItemData Weapon => weapon;
    public EquipmentItemData OffHand => offHand;
    public EquipmentItemData Body => body;
    public EquipmentItemData Ring => ring;
    public EquipmentItemData Helmet => helmet;
    public EquipmentItemData Boots => boots;
    public bool HasReserveWeapon => offHand != null && offHand.slot == EquipmentSlot.Weapon;

    public EquipmentItemData GetItem(EquipmentSlot slot) => slot switch
    {
        EquipmentSlot.Weapon => weapon,
        EquipmentSlot.OffHand => offHand,
        EquipmentSlot.Body => body,
        EquipmentSlot.Ring => ring,
        EquipmentSlot.Helmet => helmet,
        EquipmentSlot.Boots => boots,
        EquipmentSlot.Pants => pants,
        EquipmentSlot.Ring2 => ring2,
        EquipmentSlot.Necklace => necklace,
        EquipmentSlot.Bag => bag,
        _ => null
    };

    public event Action EquipmentChanged;

    public static bool Fits(EquipmentItemData item, EquipmentSlot slot) => item != null &&
        (item.slot == slot || (IsRing(item.slot) && IsRing(slot)) ||
         (item.slot == EquipmentSlot.Weapon && slot == EquipmentSlot.OffHand));
    private static bool IsRing(EquipmentSlot slot) => slot == EquipmentSlot.Ring || slot == EquipmentSlot.Ring2;

    public EquipmentSlot PreferredSlot(EquipmentItemData item) => item != null && IsRing(item.slot)
        ? (ring == null || ring2 != null ? EquipmentSlot.Ring : EquipmentSlot.Ring2)
        : (item != null ? item.slot : EquipmentSlot.Weapon);

    public bool Equip(EquipmentItemData item) => item != null && Equip(item, PreferredSlot(item));

    // Requirements use base attributes, not equipment or book bonuses
    public bool MeetsRequirements(EquipmentItemData item)
    {
        if (item == null) return false;
        PlayerProgression progression = GetComponent<PlayerProgression>();
        int level = progression != null ? progression.Level : 0;
        CharacterAttributes attributes = GetComponent<CharacterAttributes>();
        if (attributes == null && !item.UsesLevelOrBaseRequirement &&
            (item.requiredBaseAttribute > 0 || item.requiredSecondaryBaseAttribute > 0)) return false;
        int primary = attributes != null ? attributes.GetAttribute(item.requiredAttribute) : 0;
        int secondary = attributes != null ? attributes.GetAttribute(item.requiredSecondaryAttribute) : 0;
        return item.MeetsRequirementValues(level, primary, secondary);
    }

    public bool Equip(EquipmentItemData item, EquipmentSlot slot) => Equip(item, slot, null);

    public bool Equip(EquipmentItemData item, EquipmentSlot slot, EquipmentRolls itemRolls)
    {
        if (!Fits(item, slot) || !MeetsRequirements(item))
            return false;
        rolls[(int)slot] = RollFor(item, itemRolls);

        switch (slot)
        {
            case EquipmentSlot.Weapon:
                weapon = item;
                break;
            case EquipmentSlot.OffHand:
                offHand = item;
                break;
            case EquipmentSlot.Body:
                body = item;
                break;
            case EquipmentSlot.Ring:
                ring = item;
                break;
            case EquipmentSlot.Helmet:
                helmet = item;
                break;
            case EquipmentSlot.Boots:
                boots = item;
                break;
            case EquipmentSlot.Pants:
                pants = item;
                break;
            case EquipmentSlot.Ring2:
                ring2 = item;
                break;
            case EquipmentSlot.Necklace:
                necklace = item;
                break;
            case EquipmentSlot.Bag:
                bag = item;
                break;
            default:
                return false;
        }
        EquipmentChanged?.Invoke();
        return true;
    }

    public void Unequip(EquipmentSlot slot)
    {
        if ((int)slot >= 0 && (int)slot < rolls.Length) rolls[(int)slot] = null;
        switch (slot)
        {
            case EquipmentSlot.Weapon:
                weapon = null;
                break;
            case EquipmentSlot.OffHand:
                offHand = null;
                break;
            case EquipmentSlot.Body:
                body = null;
                break;
            case EquipmentSlot.Ring:
                ring = null;
                break;
            case EquipmentSlot.Helmet:
                helmet = null;
                break;
            case EquipmentSlot.Boots:
                boots = null;
                break;
            case EquipmentSlot.Pants:
                pants = null;
                break;
            case EquipmentSlot.Ring2:
                ring2 = null;
                break;
            case EquipmentSlot.Necklace:
                necklace = null;
                break;
            case EquipmentSlot.Bag:
                bag = null;
                break;
        }
        EquipmentChanged?.Invoke();
    }

    public bool SwapWeapons()
    {
        if (!HasReserveWeapon || !MeetsRequirements(offHand)) return false;
        (weapon, offHand) = (offHand, weapon);
        int w = (int)EquipmentSlot.Weapon, o = (int)EquipmentSlot.OffHand;
        (rolls[w], rolls[o]) = (rolls[o], rolls[w]);
        EquipmentChanged?.Invoke();
        return true;
    }

    public void RestoreAll(EquipmentItemData[] items) => RestoreAll(items, null);

    public void RestoreAll(EquipmentItemData[] items, EquipmentRolls[] savedRolls)
    {
        rolls = new EquipmentRolls[Slots.Length];
        weapon = SavedItem(items, EquipmentSlot.Weapon);
        offHand = SavedItem(items, EquipmentSlot.OffHand);
        body = SavedItem(items, EquipmentSlot.Body);
        ring = SavedItem(items, EquipmentSlot.Ring);
        helmet = SavedItem(items, EquipmentSlot.Helmet);
        boots = SavedItem(items, EquipmentSlot.Boots);
        pants = SavedItem(items, EquipmentSlot.Pants);
        ring2 = SavedItem(items, EquipmentSlot.Ring2);
        necklace = SavedItem(items, EquipmentSlot.Necklace);
        bag = SavedItem(items, EquipmentSlot.Bag);
        foreach (EquipmentSlot slot in Slots)
        {
            int index = (int)slot;
            EquipmentRolls saved = savedRolls != null && index < savedRolls.Length ? savedRolls[index]?.Clone() : null;
            rolls[index] = GetItem(slot) == null ? null : RollFor(GetItem(slot), saved);
        }
        EquipmentChanged?.Invoke();
    }

    public EquipmentRolls[] CaptureRolls()
    {
        var copy = new EquipmentRolls[rolls.Length];
        for (int i = 0; i < rolls.Length; i++) copy[i] = rolls[i]?.Clone();
        return copy;
    }

    private static EquipmentItemData SavedItem(EquipmentItemData[] items, EquipmentSlot slot)
    {
        int index = (int)slot;
        EquipmentItemData item = items != null && index < items.Length ? items[index] : null;
        return Fits(item, slot) ? item : null;
    }

    public int GetAttributeBonus(AttributeType type) =>
        (int)Sum(item => item.bonusAttribute == type ? item.attributeBonus : 0) + SumRolls(AffixKind.Attribute, type) +
        (TryGetComponent(out CharacterAttributes owner) ? owner.GetBookBonus(type) : 0);

    public float GetMagicPowerBonusPercent() => Sum(item => item.magicPowerBonusPercent) + SumRolls(AffixKind.MagicPower);
    public int GetMageAttackManaCostModifier() => Mathf.RoundToInt(Sum(item => item.mageAttackManaCostModifier));
    public int GetMageAttackCooldownModifier() => Mathf.RoundToInt(Sum(item => item.mageAttackCooldownModifier));

    public float GetTotalArmor() => Sum(item => item.armor) + SumRolls(AffixKind.Armor);
    public float GetBlockChanceBonus() => AbyssShieldBalance.EquippedChanceBonus(this);
    public float GetAccuracyBonus() => Sum(item => item.accuracyBonus) + SumRolls(AffixKind.Accuracy);
    public float GetCritChanceBonus() => Sum(item => item.critChanceBonus) + SumRolls(AffixKind.CritChance);
    public float GetDodgeBonus() => Sum(item => item.dodgeBonus) + SumRolls(AffixKind.Dodge);
    public float GetArmorPenetrationBonus() => Sum(item => item.armorPenetrationBonus) + SumRolls(AffixKind.ArmorPenetration);

    // New V2 values are affix-only; base equipment and books are not capped
    public float GetCritDamageAffixPercent() => SumRolls(AffixKind.CritDamage);
    public float GetPhysicalDamageAffixPercent() => SumRolls(AffixKind.PhysicalDamage);
    public float GetMagicPowerAffixPercent() => SumRolls(AffixKind.MagicPower);
    public int GetMaxHPAffix() => SumRolls(AffixKind.MaxHP);
    public int GetMaxMPAffix() => SumRolls(AffixKind.MaxMP);

    private int SumRolls(AffixKind kind, AttributeType attribute = AttributeType.STR)
    {
        int positive = 0, negative = 0;
        foreach (EquipmentSlot slot in Slots)
        {
            EquipmentRolls slotRolls = GetRolls(slot);
            if (slotRolls == null || slotRolls.affixes == null || GetItem(slot) == null ||
                (slot == EquipmentSlot.OffHand && HasReserveWeapon)) continue;
            // Ignore bag affixes only after the V2 generator is enabled in the next stage
            foreach (EquipmentAffix a in slotRolls.affixes)
            {
                if (a.kind != kind || (kind == AffixKind.Attribute && a.attribute != attribute)) continue;
                if (a.value > 0) positive += a.value;
                else negative += a.value;
            }
        }
        return EquipmentAffixCombatV2.ApplyCap(kind, positive, negative);
    }

    private float Sum(Func<EquipmentItemData, float> value)
    {
        float total = 0;
        foreach (EquipmentSlot slot in Slots)
        {
            EquipmentItemData item = GetItem(slot);
            if (item != null && !(slot == EquipmentSlot.OffHand && HasReserveWeapon)) total += value(item);
        }
        return total;
    }

    public bool CanBlock()
    {
        return weapon != null || (HasShield() && TryGetComponent(out EnemyController enemy) && enemy.Memory.IsGuarding);
    }

    public bool HasShield()
    {
        return !HasReserveWeapon && AbyssShieldBalance.IsShield(offHand);
    }
}

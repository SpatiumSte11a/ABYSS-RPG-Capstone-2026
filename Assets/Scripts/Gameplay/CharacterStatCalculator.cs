using UnityEngine;

// Result of calculating character statistics.
public sealed class CalculatedStats
{
    public int MaxHealth { get; set; }
    public int MaxMana { get; set; }
    public float PhysicalDamageBonusPercent { get; set; }
    public float AccuracyPercent { get; set; }
    public float DodgeChancePercent { get; set; }
    public float CritChancePercent { get; set; }
    public float CritMultiplier { get; set; }
    public float BlockChanceBonusPercent { get; set; }
    public float BlockReductionPercent { get; set; }
    public float MagicResistancePercent { get; set; }
    public float MagicPowerBonusPercent { get; set; }
    public float ManaCostReductionPercent { get; set; }
    public float CooldownReductionPercent { get; set; }
    public float ArmorPenetrationPercent { get; set; }
    public float MagicPenetrationPercent { get; set; }

    // Raw totals allow the next combat stage to apply situational modifiers before the final cap.
    public float RawAccuracyPercent { get; set; }
    public float RawDodgeChancePercent { get; set; }
    public float RawCritChancePercent { get; set; }
    public float RawManaCostReductionPercent { get; set; }
    public float RawCooldownReductionPercent { get; set; }

    public float CounterattackBonusPercent { get; set; }
    public int VisionBonusTiles { get; set; }
    public int WeaponRangeBonusTiles { get; set; }
    public int TrapDetectionBonus { get; set; }
    public float Armor { get; set; }
    public int WeaponBaseDamage { get; set; }
    public int AttackRange { get; set; }
    public AttackType WeaponAttackType { get; set; }
    public bool CanBlock { get; set; }
    public bool HasShield { get; set; }
    public float BlockChancePercent { get; set; }
}

public static class CharacterStatCalculator
{
    private static int Effective(CharacterAttributes attributes, EquipmentManager equipment, AttributeType type)
    {
        return attributes.GetAttribute(type) + (equipment != null ? equipment.GetAttributeBonus(type) : attributes.GetBookBonus(type));
    }

    public static CalculatedStats Calculate(CharacterAttributes attributes)
    {
        if (attributes == null || attributes.Balance == null)
            return new CalculatedStats { MaxHealth = 100, MaxMana = 100 };

        AttributeBalance b = attributes.Balance;
        EquipmentManager equipment = attributes.GetComponent<EquipmentManager>();
        int basePer = attributes.GetAttribute(AttributeType.PER);
        int strPoints = EquipmentAffixCombatV2.AttributePoints(Effective(attributes, equipment, AttributeType.STR));
        int agiPoints = EquipmentAffixCombatV2.AttributePoints(Effective(attributes, equipment, AttributeType.AGI));
        int vitPoints = EquipmentAffixCombatV2.AttributePoints(Effective(attributes, equipment, AttributeType.VIT));
        int wisPoints = EquipmentAffixCombatV2.AttributePoints(Effective(attributes, equipment, AttributeType.WIS));
        int perPoints = EquipmentAffixCombatV2.AttributePoints(Effective(attributes, equipment, AttributeType.PER));

        int strMilestones = attributes.GetMilestoneCount(AttributeType.STR);
        int agiMilestones = attributes.GetMilestoneCount(AttributeType.AGI);
        int vitMilestones = attributes.GetMilestoneCount(AttributeType.VIT);
        int wisMilestones = attributes.GetMilestoneCount(AttributeType.WIS);
        int perMilestones = attributes.GetMilestoneCount(AttributeType.PER);

        var s = new CalculatedStats();
        s.PhysicalDamageBonusPercent = strPoints * b.physicalDamage + strMilestones * b.strMilestoneDamage;
        s.BlockChanceBonusPercent = strPoints * b.blockChance;
        s.CritMultiplier = b.baseCritMultiplier + strMilestones * b.strMilestoneCritMultiplier;
        s.DodgeChancePercent = b.baseDodge + agiPoints * b.dodge + agiMilestones * b.agiMilestoneDodge;
        s.CritChancePercent = b.baseCritChance + agiPoints * b.critChance + agiMilestones * b.agiMilestoneCrit;

        // Both resource pools follow VIT. Books and equipment change points, not milestones.
        s.MaxHealth = b.baseHP + vitPoints * b.maxHP + vitMilestones * b.vitMilestoneHP;
        s.MaxMana = b.baseMP + vitPoints * b.maxMP + vitMilestones * b.vitMilestoneMP;
        s.MagicResistancePercent = vitPoints * b.magicResistance + vitMilestones * b.vitMilestoneMagicResistance;
        s.MagicPowerBonusPercent = wisPoints * b.magicPower + wisMilestones * b.wisMilestoneMagicPower;
        s.RawManaCostReductionPercent = wisPoints * b.manaCostReduction + wisMilestones * b.wisMilestoneManaCostReduction;
        s.RawCooldownReductionPercent = wisPoints * b.cooldownReduction + wisMilestones * b.wisMilestoneCooldownReduction;
        s.MagicPenetrationPercent = wisPoints * b.magicPenetration + wisMilestones * b.wisMilestoneMagicPenetration;

        s.AccuracyPercent = b.baseAccuracy + perPoints * b.accuracy;
        s.ArmorPenetrationPercent = perPoints * b.armorPenetration + perMilestones * b.perMilestoneArmorPenetration;
        if (basePer >= 15) s.VisionBonusTiles += b.per15Vision;
        if (basePer >= 20) s.WeaponRangeBonusTiles += b.per20WeaponRange;
        if (basePer >= 25) s.VisionBonusTiles += b.per25Vision;
        if (basePer >= 30) s.WeaponRangeBonusTiles += b.per30WeaponRange;

        s.AttackRange = 1;
        s.WeaponAttackType = AttackType.Melee;
        if (equipment != null)
        {
            EquipmentItemData weapon = equipment.Weapon;
            if (weapon != null)
            {
                s.WeaponBaseDamage = weapon.baseDamage;
                s.AttackRange = Mathf.Max(1, weapon.attackRange);
                s.WeaponAttackType = weapon.attackType;
            }
            s.Armor = Mathf.Max(0f, equipment.GetTotalArmor());
            s.MagicPowerBonusPercent += equipment.GetMagicPowerBonusPercent();
            s.PhysicalDamageBonusPercent += equipment.GetPhysicalDamageAffixPercent();
            s.CritMultiplier += equipment.GetCritDamageAffixPercent() / 100f;
            s.MaxHealth += equipment.GetMaxHPAffix();
            s.MaxMana += equipment.GetMaxMPAffix();
            s.AccuracyPercent += equipment.GetAccuracyBonus();
            s.CritChancePercent += equipment.GetCritChanceBonus();
            s.DodgeChancePercent += equipment.GetDodgeBonus();
            s.ArmorPenetrationPercent += equipment.GetArmorPenetrationBonus();

            // Ordinary blocking requires an active weapon. Only the real off-hand shield contributes block affixes.
            s.CanBlock = weapon != null;
            s.HasShield = AbyssShieldBalance.IsShield(equipment.OffHand) && !equipment.HasReserveWeapon;
            if (s.CanBlock)
            {
                s.BlockChancePercent = s.BlockChanceBonusPercent + AbyssShieldBalance.EquippedChanceBonus(equipment);
                s.BlockReductionPercent = s.HasShield
                    ? AbyssShieldBalance.Reduction(equipment.OffHand, b.shieldBlockReduction) + AbyssShieldBalance.EquippedReductionBonus(equipment)
                    : b.baseBlockReduction;
            }
        }

        // Preserve weapon passives and potion effects, then clamp the final totals once.
        SkillCombatEffects passives = attributes.GetComponent<SkillCombatEffects>();
        if (passives != null)
        {
            s.AccuracyPercent += passives.WeaponPassiveBonus(Abyss.UI.SkillPassive.WeaponAccuracy);
            s.CritChancePercent += passives.WeaponPassiveBonus(Abyss.UI.SkillPassive.WeaponCrit);
            s.DodgeChancePercent += passives.WeaponPassiveBonus(Abyss.UI.SkillPassive.WeaponDodge);
            s.WeaponRangeBonusTiles += passives.WeaponPassiveBonus(Abyss.UI.SkillPassive.WeaponRange);
        }
        s.AccuracyPercent += PlayerTimedBuffStatus.AccuracyBonus(attributes)
            + PlayerTimedBuffStatus.PotionBonus(attributes, PotionBuff.Accuracy);
        s.CritChancePercent += PlayerTimedBuffStatus.PotionBonus(attributes, PotionBuff.Critical);
        s.DodgeChancePercent += PlayerTimedBuffStatus.PotionBonus(attributes, PotionBuff.Evasion);
        s.Armor = Mathf.Max(0f, s.Armor * PlayerTimedBuffStatus.PotionScale(attributes, PotionBuff.Defense));

        s.RawAccuracyPercent = s.AccuracyPercent;
        s.RawDodgeChancePercent = s.DodgeChancePercent;
        s.RawCritChancePercent = s.CritChancePercent;
        s.AccuracyPercent = Mathf.Clamp(s.AccuracyPercent, 0f, Mathf.Clamp(b.maxAccuracy, 0f, AbyssCombatMath.MaxAccuracy));
        s.DodgeChancePercent = Mathf.Clamp(s.DodgeChancePercent, 0f, AbyssCombatMath.MaxDodge);
        s.CritChancePercent = Mathf.Clamp(s.CritChancePercent, 0f, AbyssCombatMath.MaxCritChance);
        s.CritMultiplier = Mathf.Clamp(s.CritMultiplier, 1f, AbyssCombatMath.MaxCritMultiplier);
        s.MagicResistancePercent = Mathf.Clamp(s.MagicResistancePercent, 0f, AbyssCombatMath.MaxMagicResistance);
        s.ArmorPenetrationPercent = Mathf.Clamp(s.ArmorPenetrationPercent, 0f, AbyssCombatMath.MaxPenetration);
        s.MagicPenetrationPercent = Mathf.Clamp(s.MagicPenetrationPercent, 0f, AbyssCombatMath.MaxPenetration);
        s.ManaCostReductionPercent = Mathf.Clamp(s.RawManaCostReductionPercent, 0f, AbyssCombatMath.MaxManaReduction);
        s.CooldownReductionPercent = Mathf.Clamp(s.RawCooldownReductionPercent, 0f, AbyssCombatMath.MaxCooldownReduction);
        s.BlockChancePercent = Mathf.Clamp(s.BlockChancePercent, 0f, AbyssCombatMath.MaxBlockChance);
        s.BlockReductionPercent = Mathf.Clamp(s.BlockReductionPercent, 0f, AbyssCombatMath.MaxBlockReduction);
        s.PhysicalDamageBonusPercent = Mathf.Max(-100f, s.PhysicalDamageBonusPercent);
        s.MagicPowerBonusPercent = Mathf.Max(-100f, s.MagicPowerBonusPercent);
        s.MaxHealth = Mathf.Max(1, s.MaxHealth);
        s.MaxMana = Mathf.Max(0, s.MaxMana);
        if (AldricInnateTalents.IsAldric(attributes))
            s.MaxHealth = Mathf.Max(1, Mathf.RoundToInt(s.MaxHealth * 1.10f));
        return s;
    }
}

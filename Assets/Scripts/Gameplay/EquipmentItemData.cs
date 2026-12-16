using UnityEngine;

public enum EquipmentSlot
{
    Weapon = 0,
    OffHand = 1,
    Body = 2, // 기존 에셋의 저장 값을 유지한다.
    Ring = 3,
    Helmet = 4,
    Boots = 5,
    Pants = 6,
    Ring2 = 7,
    Necklace = 8,
    Bag = 9
}

public enum AttackType
{
    Melee,
    Ranged,
    Magic
}

// 클래스 스킬에 맞는 무기 종류(SkillWeaponRules). 저장 값이 바뀌지 않게 번호를 고정한다.
// 무기가 아닌 장비와 아직 분류하지 않은 무기는 Unspecified로 두며, 어떤 클래스 스킬에도 맞지 않는다.
public enum WeaponFamily
{
    Unspecified = 0,
    Sword = 1,
    Dagger = 2,
    Bow = 3,
    Staff = 4,
    Spear = 5,
    Axe = 6,
    Club = 7
}

[CreateAssetMenu(
    fileName = "NewEquipment",
    menuName = "AbyssRPG/Equipment Item"
)]
public class EquipmentItemData : ScriptableObject
{
    [Header("Item")]
    public string itemName;
    public EquipmentSlot slot;

    [Header("Attribute Bonus")]
    public AttributeType bonusAttribute;
    [Min(0)] public int attributeBonus;

    [Header("Requirements - Base Attributes Only")]
    [Tooltip("Minimum unmodified primary attribute; 0 = no requirement. Equipment bonuses never count.")]
    public AttributeType requiredAttribute = AttributeType.STR;
    [Min(0)] public int requiredBaseAttribute = 0;
    [Tooltip("Optional second unmodified attribute; ignored when secondary minimum is 0.")]
    public AttributeType requiredSecondaryAttribute = AttributeType.STR;
    [Min(0)] public int requiredSecondaryBaseAttribute = 0;
    [Min(0)] public int requiredLevel = 0;
    public bool requiresEitherBaseAttribute = false;
    // Explicit policy flag; existing non-migrated assets retain their legacy rules.
    public bool requiresLevelOrBaseAttribute = false;
    public bool UsesLevelOrBaseRequirement => requiresLevelOrBaseAttribute && requiredLevel > 0 &&
        requiredBaseAttribute > 0 && requiredSecondaryBaseAttribute <= 0;

    public string LevelOrBaseRequirementText() =>
        "Requires BASE " + requiredAttribute + " " + requiredBaseAttribute + " OR Level " + requiredLevel;

    public bool MeetsRequirementValues(int level, int primary, int secondary)
    {
        if (UsesLevelOrBaseRequirement)
            return level >= requiredLevel || primary >= requiredBaseAttribute;
        if (requiredLevel > 0 && level < requiredLevel) return false;
        bool first = requiredBaseAttribute > 0;
        bool second = requiredSecondaryBaseAttribute > 0;
        if (requiresEitherBaseAttribute && first && second)
            return primary >= requiredBaseAttribute || secondary >= requiredSecondaryBaseAttribute;
        return (!first || primary >= requiredBaseAttribute) &&
               (!second || secondary >= requiredSecondaryBaseAttribute);
    }

    [Header("Weapon")]
    public AttackType attackType = AttackType.Melee;
    [Tooltip("주무기 종류. 전사 검/창, 도적 단검, 궁수 활, 마법사 지팡이일 때만 해당 클래스 스킬을 쓸 수 있다")]
    public WeaponFamily weaponFamily = WeaponFamily.Unspecified;
    [Min(0)] public int baseDamage = 0;
    [Min(1)] public int attackRange = 1;

    [Header("Combat Bonuses")]
    public float accuracyBonus = 0f;
    public float critChanceBonus = 0f;
    public float dodgeBonus = 0f;
    public float armorPenetrationBonus = 0f;

    [Header("Magic Equipment - Spell Power and Mana Cost")]
    [Tooltip("Percent increase to magic weapon basic attack and direct spell damage. Not WIS points.")]
    public float magicPowerBonusPercent = 0f;
    [Tooltip("Flat MP modifier for Mage attack skills: positive costs more, negative costs less. Other skills unaffected.")]
    public int mageAttackManaCostModifier = 0;
    [Tooltip("Whole-turn cooldown modifier for Mage attack skills with an existing cooldown (base 2+).")]
    public int mageAttackCooldownModifier = 0;

    [Header("Defense")]
    [Min(0)] public float armor = 0f;
    public bool canBlock = false;
    public bool isShield = false;
    public float blockChanceBonus = 0f;
}

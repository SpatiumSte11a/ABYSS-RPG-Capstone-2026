using UnityEngine;

[CreateAssetMenu(
    fileName = "AttributeBalance",
    menuName = "AbyssRPG/Attribute Balance"
)]
public class AttributeBalance : ScriptableObject
{
    [Header("Base Resources")]
    public int baseHP = 100;
    public int baseMP = 100;

    [Header("Base Combat Stats")]
    public float baseAccuracy = 80f;
    public float baseDodge = 5f;
    public float baseCritChance = 5f;
    public float baseCritMultiplier = 1.5f;
    public float maxAccuracy = AbyssCombatMath.MaxAccuracy;
    public float baseBlockReduction = 5f;
    public float shieldBlockReduction = 35f;

    [Header("STR - Per Point Above 10")]
    public float physicalDamage = 1.5f;
    public float blockChance = 0.5f;
    [Header("STR - Each Threshold 15/20/25/30")]
    public float strMilestoneDamage = 2.5f;
    public float strMilestoneCritMultiplier = 0.10f;

    [Header("AGI - Per Point Above 10")]
    public float dodge = 0.6f;
    public float critChance = 0.25f;
    // Retained for serialized and source compatibility; no longer contributes.
    [HideInInspector] public float critMultiplierPerPoint = 0f;
    [Header("AGI - Each Threshold 15/20/25/30")]
    public float agiMilestoneDodge = 1.25f;
    public float agiMilestoneCrit = 2.5f;

    [Header("VIT - Per Point Above 10")]
    public int maxHP = 2;
    public int maxMP = 2;
    public float magicResistance = 0.75f;
    [Header("VIT - Each Threshold 15/20/25/30")]
    public int vitMilestoneHP = 10;
    public int vitMilestoneMP = 10;
    public float vitMilestoneMagicResistance = 1.25f;

    [Header("WIS - Per Point Above 10")]
    public float magicPower = 1.5f;
    public float manaCostReduction = 1.25f;
    public float cooldownReduction = 1.25f;
    public float magicPenetration = 0.75f;
    [Header("WIS - Each Threshold 15/20/25/30")]
    public float wisMilestoneMagicPower = 2.5f;
    public float wisMilestoneManaCostReduction = 5f;
    public float wisMilestoneCooldownReduction = 5f;
    public float wisMilestoneMagicPenetration = 1.25f;

    [Header("PER - Per Point Above 10")]
    public float accuracy = 1.5f;
    public float armorPenetration = 0.75f;
    [Header("PER - Each Threshold 15/20/25/30")]
    public float perMilestoneArmorPenetration = 1.25f;
    [Header("PER - Base Attribute Threshold Utilities")]
    public int per15Vision = 1;
    public int per20WeaponRange = 1;
    public int per25Vision = 1;
    public int per30WeaponRange = 1;
    // Legacy fields retained, explicitly retired by the Stage 01 asset migration.
    [HideInInspector] public int per20TrapDetection = 0;
    [HideInInspector] public int per25WeaponRange = 0;
    [HideInInspector] public int per30Vision = 0;
}

using System;
using UnityEngine;

public enum AffixQuality { FullyCursed, Terrible, Poor, Common, Good, Excellent, CursedPerfection, Perfect }
public enum AffixTier { Bronze, Silver, Gold, Emerald, Diamond, Adamantite, Arcanite }
public enum AffixProfile { PhysicalWeapon, MagicWeapon, Armor, Shield, Orb, Glove, Blade, Ring, Necklace }

[CreateAssetMenu(menuName = "AbyssRPG/Items/Affix V2 Settings", fileName = "EquipmentAffixV2Settings")]
public sealed class EquipmentAffixV2Settings : ScriptableObject
{
    [Serializable]
    public sealed class StatLimit
    {
        public AffixKind kind;
        public int[] positive = new int[7];
        // Empty negative array means use the positive limits
        public int[] negative = Array.Empty<int>();
        [Range(0, 100)] public int armorPercent = 100;
        [Min(0)] public int totalPositiveCap;
    }

    [Serializable]
    public sealed class QualityRange
    {
        public AffixQuality quality;
        [Range(0, 100)] public int positiveMin, positiveMax, negativeMin, negativeMax;
    }

    [Serializable]
    public sealed class ProfileRule
    {
        public AffixProfile profile;
        public AffixKind[] positiveKinds;
    }

    public int[] counts = { 1, 1, 2, 2, 2, 2, 2 };
    public int[] reforgePercent = { 5, 8, 10, 12, 15, 20, 25 };
    public int[] reforgeRoundUp = { 1, 1, 10, 10, 10, 50, 50 };
    [Min(1)] public int minimumCost = 5;
    [Min(1)] public int fallbackPrice = 100;
    [Tooltip("Quality order follows AffixQuality")]
    public int[] bronzeWeights = { 2, 5, 15, 25, 25, 18, 5, 5 };
    public int[] silverWeights = { 2, 5, 15, 25, 25, 18, 5, 5 };
    public int[] upperWeights = { 2, 5, 15, 25, 25, 18, 5, 5 };
    [Range(0, 100)] public int commonMixedChance = 50;

    public StatLimit[] limits = DefaultLimits();
    public QualityRange[] strengths = DefaultStrengths();
    public ProfileRule[] profiles = DefaultProfiles();

    public static StatLimit[] DefaultLimits() => new[]
    {
        L(AffixKind.Attribute, new[]{1,1,1,2,2,2,3}, 5, 100, new[]{1,2,2,3,4,5,5}),
        L(AffixKind.Accuracy, new[]{2,4,5,6,8,10,15},30,60),
        L(AffixKind.CritChance, new[]{2,3,4,5,7,9,12},25,50),
        L(AffixKind.CritDamage, new[]{6,9,12,15,20,24,30},60),
        L(AffixKind.Dodge, new[]{2,3,4,5,7,9,12},25,60),
        L(AffixKind.Armor, new[]{1,2,3,4,5,6,7},0),
        L(AffixKind.ArmorPenetration, new[]{3,4,6,8,10,12,15},30),
        L(AffixKind.PhysicalDamage, new[]{4,6,8,10,13,16,20},40),
        L(AffixKind.MagicPower, new[]{4,6,8,10,13,16,20},40,50),
        AbyssShieldBalance.Limit(AffixKind.BlockChance),
        L(AffixKind.MaxHP, new[]{4,6,8,10,14,18,24},30),
        L(AffixKind.MaxMP, new[]{4,6,8,10,14,18,24},30),
        AbyssShieldBalance.Limit(AffixKind.BlockReduction)
    };

    private static StatLimit L(AffixKind kind, int[] positive, int cap, int armor = 100, int[] negative = null) => new StatLimit
    { kind = kind, positive = positive, negative = negative ?? Array.Empty<int>(), armorPercent = armor, totalPositiveCap = cap };

    public static QualityRange[] DefaultStrengths() => new[]
    {
        Q(AffixQuality.FullyCursed,0,0,100,100),Q(AffixQuality.Terrible,0,0,40,80),
        Q(AffixQuality.Poor,10,30,50,80),Q(AffixQuality.Common,20,50,10,30),
        Q(AffixQuality.Good,50,75,0,0),Q(AffixQuality.Excellent,80,95,0,0),
        Q(AffixQuality.CursedPerfection,100,100,100,100),Q(AffixQuality.Perfect,100,100,0,0)
    };
    private static QualityRange Q(AffixQuality q, int p0, int p1, int n0, int n1) => new QualityRange
    { quality = q, positiveMin = p0, positiveMax = p1, negativeMin = n0, negativeMax = n1 };

    public static ProfileRule[] DefaultProfiles() => new[]
    {
        P(AffixProfile.PhysicalWeapon,AffixKind.Accuracy,AffixKind.CritChance,AffixKind.CritDamage,AffixKind.PhysicalDamage,AffixKind.ArmorPenetration),
        P(AffixProfile.MagicWeapon,AffixKind.Accuracy,AffixKind.CritChance,AffixKind.CritDamage,AffixKind.MagicPower),
        P(AffixProfile.Armor,AffixKind.Armor,AffixKind.Dodge,AffixKind.Accuracy,AffixKind.CritChance,AffixKind.MagicPower),
        P(AffixProfile.Shield,AffixKind.Armor,AffixKind.BlockChance,AffixKind.BlockReduction,AffixKind.Attribute,AffixKind.Dodge),
        P(AffixProfile.Orb,AffixKind.MagicPower,AffixKind.CritChance,AffixKind.CritDamage),
        P(AffixProfile.Glove,AffixKind.Accuracy,AffixKind.PhysicalDamage,AffixKind.CritChance,AffixKind.ArmorPenetration),
        P(AffixProfile.Blade,AffixKind.PhysicalDamage,AffixKind.CritChance,AffixKind.CritDamage,AffixKind.ArmorPenetration),
        P(AffixProfile.Ring,AffixKind.Attribute,AffixKind.CritChance,AffixKind.CritDamage,AffixKind.PhysicalDamage,AffixKind.MagicPower),
        P(AffixProfile.Necklace,AffixKind.Attribute,AffixKind.MaxHP,AffixKind.MaxMP,AffixKind.Accuracy,AffixKind.Dodge)
    };
    private static ProfileRule P(AffixProfile p, params AffixKind[] kinds) => new ProfileRule { profile = p, positiveKinds = kinds };

    public int[] Weights(AffixTier tier) => tier == AffixTier.Bronze ? bronzeWeights : tier == AffixTier.Silver ? silverWeights : upperWeights;
}

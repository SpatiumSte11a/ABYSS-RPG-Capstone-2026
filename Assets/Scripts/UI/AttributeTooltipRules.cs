using System.Globalization;

namespace Abyss.UI
{
    // Presentation only: values follow the current AttributeBalance and CharacterStatCalculator
    public static class AttributeTooltipRules
    {
        public static readonly int[] MilestoneThresholds = { 15, 20, 25, 30 };
        public const int PointsStartAbove = 10;
        public sealed class Effect
        {
            public string text;
            public bool connected;
        }
        public sealed class Rule
        {
            public string title;
            public string summary;
            public Effect[] perPoint;
            public Effect[][] milestones;
        }

        public static Rule For(AttributeType type, AttributeBalance b)
        {
            switch (type)
            {
                case AttributeType.STR:
                    return new Rule
                    {
                        title = "STRENGTH",
                        summary = "Physical attack power, blocking and critical damage.",
                        perPoint = new[]
                        {
                            Line("+{0}% basic attack damage (non-magic weapons)", b.physicalDamage),
                            Line("+{0}% block chance (with an active weapon)", b.blockChance)
                        },
                        milestones = Every(
                            Line("+{0}% basic attack damage (non-magic weapons)", b.strMilestoneDamage),
                            Line("+{0}% critical damage", b.strMilestoneCritMultiplier * 100f))
                    };
                case AttributeType.AGI:
                    return new Rule
                    {
                        title = "AGILITY",
                        summary = "Evasion and critical hits.",
                        perPoint = new[]
                        {
                            Line("+{0}% dodge", b.dodge),
                            Line("+{0}% critical chance", b.critChance)
                        },
                        milestones = Every(
                            Line("+{0}% dodge", b.agiMilestoneDodge),
                            Line("+{0}% critical chance", b.agiMilestoneCrit))
                    };
                case AttributeType.VIT:
                    return new Rule
                    {
                        title = "VITALITY",
                        summary = "Health, mana and magic resistance.",
                        perPoint = new[]
                        {
                            Line("+{0} max HP", b.maxHP),
                            Line("+{0} max MP", b.maxMP),
                            Line("+{0}% magic resistance", b.magicResistance)
                        },
                        milestones = Every(
                            Line("+{0} max HP", b.vitMilestoneHP),
                            Line("+{0} max MP", b.vitMilestoneMP),
                            Line("+{0}% magic resistance", b.vitMilestoneMagicResistance))
                    };
                case AttributeType.WIS:
                    return new Rule
                    {
                        title = "WISDOM",
                        summary = "Magic power, magic penetration and skill costs.",
                        perPoint = new[]
                        {
                            Line("+{0}% magic power (magic weapon attacks)", b.magicPower),
                            Line("+{0}% magic penetration", b.magicPenetration),
                            Line("-{0}% skill MP cost", b.manaCostReduction),
                            Line("-{0}% skill cooldown", b.cooldownReduction)
                        },
                        milestones = Every(
                            Line("+{0}% magic power (magic weapon attacks)", b.wisMilestoneMagicPower),
                            Line("+{0}% magic penetration", b.wisMilestoneMagicPenetration),
                            Line("-{0}% skill MP cost", b.wisMilestoneManaCostReduction),
                            Line("-{0}% skill cooldown", b.wisMilestoneCooldownReduction))
                    };
                default:
                    Effect pen = Line("+{0}% armor penetration (non-magic attacks)", b.perMilestoneArmorPenetration);
                    return new Rule
                    {
                        title = "PERCEPTION",
                        summary = "Accuracy, armor penetration and awareness.",
                        perPoint = new[]
                        {
                            Line("+{0}% accuracy (over 100% lowers enemy dodge)", b.accuracy),
                            Line("+{0}% armor penetration (non-magic attacks)", b.armorPenetration)
                        },
                        milestones = new[]
                        {
                            new[] { pen, Line("+{0} vision range", b.per15Vision) },
                            new[] { pen, Line("+{0} basic attack range (ranged and magic weapons)", b.per20WeaponRange) },
                            new[] { pen, Line("+{0} vision range", b.per25Vision) },
                            new[] { pen, Line("+{0} basic attack range (ranged and magic weapons)", b.per30WeaponRange) }
                        }
                    };
            }
        }

        public static string Number(float value) => value.ToString("0.####", CultureInfo.InvariantCulture);
        private static Effect Line(string format, float amount) => new Effect { text = string.Format(format, Number(amount)), connected = true };
        private static Effect[][] Every(params Effect[] effects)
        {
            var result = new Effect[MilestoneThresholds.Length][];
            for (int i = 0; i < result.Length; i++) result[i] = effects;
            return result;
        }
    }
}

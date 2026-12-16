using System.Text;
using UnityEngine;

namespace Abyss.UI
{
    // 표시용 문구만 만든다. 수치 계산이나 장비 상태는 변경하지 않는다.
    public static class ItemTooltipText
    {
        // worn을 넘기면 같은 칸에 지금 장착한 장비와 비교한 증감을 덧붙인다(가방 속 장비 툴팁).
        // 장착한 장비 자체의 툴팁은 worn 없이 불러서 자기 자신과 비교하지 않는다.
        // rolls: 이 장비 한 개의 랜덤 추가 능력치. 장비인데 null이면(상점 진열품 등) "얻을 때 2개 붙는다" 안내를 넣는다
        public static string Build(ItemData item, EquipmentItemData equipment, EquipmentManager worn = null, EquipmentRolls rolls = null) =>
            BuildInfo(item, equipment, worn, rolls) + BuildComparison(equipment, worn);

        // 아이템 자체 정보와 착용 조건을 표시한다.
        // 상점은 이 글을 상세칸에 넣고, 비교는 BuildComparison으로 옆 비교창에 따로 보여준다.
        public static string BuildInfo(ItemData item, EquipmentItemData equipment, EquipmentManager worn = null, EquipmentRolls rolls = null)
        {
            string name = item != null ? item.DisplayName : equipment.itemName;
            var text = new StringBuilder("<size=20><color=#DFD6FF>");
            text.Append(name).Append("</color></size>\n");
            text.Append("<size=12><color=#A69AC7>");
            text.Append(equipment != null ? SlotName(equipment.slot) : item.category.ToString());
            text.Append("</color></size>\n\n");
            if (equipment != null)
            {
                if (equipment.slot == EquipmentSlot.Weapon)
                {
                    text.Append("Damage  ").Append(equipment.baseDamage).Append('\n');
                    text.Append("Range  ").Append(equipment.attackRange).Append('\n');
                }
                if (equipment.attributeBonus > 0)
                    text.Append(equipment.bonusAttribute).Append("  +").Append(equipment.attributeBonus).Append('\n');
                CharacterAttributes attributes = worn != null ? worn.GetComponent<CharacterAttributes>() : null;
                if (equipment.UsesLevelOrBaseRequirement)
                {
                    bool met = worn == null || worn.MeetsRequirements(equipment);
                    if (!met) text.Append("<color=#FF7A7A>");
                    text.Append(equipment.LevelOrBaseRequirementText());
                    if (!met) text.Append("</color>");
                    text.Append('\n');
                }
                else
                {
                if (equipment.requiredLevel > 0)
                    text.Append("Requires Level " ).Append(equipment.requiredLevel).Append('\n');
                if (equipment.requiresEitherBaseAttribute && equipment.requiredBaseAttribute > 0 && equipment.requiredSecondaryBaseAttribute > 0)
                {
                    text.Append("Requires BASE " ).Append(equipment.requiredAttribute).Append(' ').Append(equipment.requiredBaseAttribute)
                        .Append(" OR " ).Append(equipment.requiredSecondaryAttribute).Append(' ').Append(equipment.requiredSecondaryBaseAttribute).Append('\n');
                }
                else
                {
                    if (equipment.requiredBaseAttribute > 0)
                        AppendRequirement(text, "Requires BASE", equipment.requiredAttribute, equipment.requiredBaseAttribute, attributes);
                    if (equipment.requiredSecondaryBaseAttribute > 0)
                        AppendRequirement(text, equipment.requiredBaseAttribute > 0 ? "AND BASE" : "Requires BASE", equipment.requiredSecondaryAttribute, equipment.requiredSecondaryBaseAttribute, attributes);
                }
                } // Legacy requirements
                // 조건이 안 맞으면 사거나 끼기 전에 알아볼 수 있게 한 줄로 분명히 알려 준다
                if (worn != null && !worn.MeetsRequirements(equipment))
                    text.Append("<color=#FF7A7A>You can't equip this yet.</color>\n");
                Stat(text, "Armor", equipment.armor);
                Stat(text, "Accuracy", equipment.accuracyBonus, "%");
                Stat(text, "Critical chance", equipment.critChanceBonus, "%");
                Stat(text, "Dodge", equipment.dodgeBonus, "%");
                Stat(text, "Armor penetration", equipment.armorPenetrationBonus, "%");
                Stat(text, "Block chance", equipment.blockChanceBonus, "%");
                if (AbyssShieldBalance.IsShield(equipment)) Stat(text, "Block reduction", AbyssShieldBalance.Reduction(equipment), "%");
                StatSigned(text, "Magic Power", equipment.magicPowerBonusPercent, "%");
                StatSigned(text, "Mage attack MP cost", equipment.mageAttackManaCostModifier);
                StatSigned(text, "Mage attack cooldown", equipment.mageAttackCooldownModifier, " turn(s)");
                if (equipment.slot == EquipmentSlot.OffHand && worn != null && worn.HasReserveWeapon)
                    text.Append("\n<size=12><color=#A69AC7>Replaces reserve weapon</color></size>\n");
                // 이 장비 한 개에 붙은 랜덤 추가 능력치
                if (rolls != null) text.Append(EquipmentAffixes.Describe(equipment, rolls));
                else if (EquipmentAffixRuntimeV2.CanRoll(equipment) &&
                         EquipmentAffixRulesV2.TryClassify(equipment, out var tier, out _))
                {
                    int count = EquipmentAffixRuntimeV2.Settings.counts[(int)tier];
                    text.Append("\n<color=#9FE3A0>Random bonus stats x").Append(count).Append(" when obtained</color>\n");
                    if (count == 1) text.Append("<size=12><color=#A69AC7>Cursed Perfection: 2 properties</color></size>\n");
                }

            }
            else if (item != null)
            {
                Stat(text, "Restore HP", item.healAmount);
                Stat(text, "Restore MP", item.manaAmount);
                if (item.RecoversOverTurns)
                {
                    Recovery(text, item.recoveryTotalHp, "HP", item.recoveryTurns);
                    Recovery(text, item.recoveryTotalMp, "MP", item.recoveryTurns);
                }
            }
            if (item != null && !string.IsNullOrWhiteSpace(item.description))
                text.Append("\n<size=13><color=#B9B1CA>").Append(item.description).Append("</color></size>\n");
            return text.ToString();
        }

        // 지금 장착한 장비와 비교한 증감(초록 +, 빨강 -)만 만든다. 장비가 아니거나 비교할 대상이 없으면 빈 글.
        public static string BuildComparison(EquipmentItemData equipment, EquipmentManager worn)
        {
            if (equipment == null || worn == null) return "";
            var text = new StringBuilder();
            // 반지는 두 칸을 각각 비교한다. 같은 반지를 두 칸에 껴도 칸마다 따로 보여준다.
            if (IsRing(equipment.slot))
            {
                Compare(text, equipment, worn.GetItem(EquipmentSlot.Ring), "Ring1 ");
                Compare(text, equipment, worn.GetItem(EquipmentSlot.Ring2), "Ring2 ");
            }
            // 예비 무기의 보너스는 적용 중이 아니므로 방패와 수치를 비교하지 않는다
            else if (equipment.slot != EquipmentSlot.OffHand || !worn.HasReserveWeapon)
                Compare(text, equipment, worn.GetItem(equipment.slot), "");
            return text.ToString();
        }

        private static void AppendRequirement(StringBuilder text, string prefix, AttributeType type, int minimum,
            CharacterAttributes attributes)
        {
            text.Append(prefix).Append(' ').Append(type).Append("  ").Append(minimum);
            if (attributes != null && attributes.GetAttribute(type) < minimum)
                text.Append("  <color=#FF7A7A>(Not met)</color>");
            text.Append('\n');
        }

        private static void Recovery(StringBuilder text, int total, string resource, int turns)
        {
            if (total <= 0) return;
            text.Append("Recovers ").Append(total).Append(' ').Append(resource).Append(" total over ")
                .Append(turns).Append(turns == 1 ? " turn\n" : " turns\n");
        }

        private static bool IsRing(EquipmentSlot slot) => slot == EquipmentSlot.Ring || slot == EquipmentSlot.Ring2;

        // 장비에 적힌 수치끼리의 차이만 보여준다. 최종 전투 수치는 다시 계산하지 않는다.
        private static void Compare(StringBuilder text, EquipmentItemData next, EquipmentItemData current, string label)
        {
            if (current == null) return;
            text.Append("\n<size=12><color=#A69AC7>").Append(label).Append("vs ")
                .Append(current.itemName).Append("</color></size>\n");

            int rows = 0;
            if (next.slot == EquipmentSlot.Weapon && current.slot == EquipmentSlot.Weapon)
            {
                rows += Delta(text, "Damage", next.baseDamage - current.baseDamage);
                rows += Delta(text, "Range", next.attackRange - current.attackRange);
            }
            // 능력치는 종류별로 따로 비교한다. 종류가 다르면 이전 능력치는 감소, 새 능력치는 증가로 나온다.
            foreach (AttributeType type in System.Enum.GetValues(typeof(AttributeType)))
                rows += Delta(text, type.ToString(), AttributeOf(next, type) - AttributeOf(current, type));
            rows += Delta(text, "Armor", next.armor - current.armor);
            rows += Delta(text, "Accuracy", next.accuracyBonus - current.accuracyBonus, "%");
            rows += Delta(text, "Critical chance", next.critChanceBonus - current.critChanceBonus, "%");
            rows += Delta(text, "Dodge", next.dodgeBonus - current.dodgeBonus, "%");
            rows += Delta(text, "Armor penetration", next.armorPenetrationBonus - current.armorPenetrationBonus, "%");
            rows += Delta(text, "Block chance", next.blockChanceBonus - current.blockChanceBonus, "%");
            rows += Delta(text, "Block reduction", AbyssShieldBalance.Reduction(next) - AbyssShieldBalance.Reduction(current), "%");
            rows += Delta(text, "Magic Power", next.magicPowerBonusPercent - current.magicPowerBonusPercent, "%");
            rows += DeltaCost(text, "Mage attack MP cost", next.mageAttackManaCostModifier - current.mageAttackManaCostModifier);
            rows += DeltaCost(text, "Mage attack cooldown", next.mageAttackCooldownModifier - current.mageAttackCooldownModifier);
            if (rows == 0)
                text.Append("<size=12><color=#A69AC7>No stat change</color></size>\n");
        }

        private static int AttributeOf(EquipmentItemData item, AttributeType type) =>
            item.bonusAttribute == type ? item.attributeBonus : 0;

        // 증가는 초록 +, 감소는 빨강 -. 표시했을 때 0이 되는 작은 차이는 적지 않는다.
        // 크기 태그를 붙이지 않는다: 위의 능력치 줄과 같은 크기(글자 칸의 기본 크기)로 보인다.
        private static int Delta(StringBuilder text, string name, float value, string suffix = "")
        {
            string number = Mathf.Abs(value).ToString("0.##");
            if (number == "0") return 0;
            text.Append("<color=").Append(value > 0 ? "#7FE08A" : "#FF7A7A").Append('>')
                .Append(name).Append("  ").Append(value > 0 ? '+' : '-').Append(number).Append(suffix)
                .Append("</color>\n");
            return 1;
        }

        public static string SlotName(EquipmentSlot slot) => slot switch
        {
            EquipmentSlot.OffHand => "Off-hand",
            EquipmentSlot.Body => "Armor",
            EquipmentSlot.Ring2 => "Ring",
            _ => slot.ToString()
        };

        private static int DeltaCost(StringBuilder text, string name, float costDifference)
        {
            if (Mathf.Approximately(costDifference, 0f)) return 0;
            string color = costDifference > 0f ? "#FF7A7A" : "#7FE08A";
            text.Append("<color=").Append(color).Append('>')
                .Append(name).Append("  ").Append(costDifference > 0f ? "+" : "")
                .Append(costDifference.ToString("0.##"))
                .Append("</color>\n");
            return 1;
        }

        private static void StatSigned(StringBuilder text, string name, float value, string suffix = "")
        {
            if (Mathf.Approximately(value, 0f)) return;
            string color = (name == "Mage attack MP cost" || name == "Mage attack cooldown")
                ? (value > 0f ? "#FF7A7A" : "#7FE08A")
                : (value > 0f ? "#7FE08A" : "#FF7A7A");
            text.Append("<color=").Append(color).Append('>')
                .Append(name).Append("  ").Append(value > 0f ? "+" : "")
                .Append(value.ToString("0.##")).Append(suffix)
                .Append("</color>\n");
        }

        private static void Stat(StringBuilder text, string name, float value, string suffix = "")
        {
            if (value == 0) return;
            if (value < 0f) text.Append("<color=#FF7A7A>");
            text.Append(name).Append("  ").Append(value.ToString("0.##")).Append(suffix);
            if (value < 0f) text.Append("</color>");
            text.Append('\n');
        }
    }
}

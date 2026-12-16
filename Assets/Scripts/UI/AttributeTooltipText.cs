using System.Text;
using UnityEngine;

namespace Abyss.UI
{
    // 능력치 툴팁 문구만 만든다 (SkillTooltipText, ItemTooltipText와 같은 모양).
    // 순서: 이름 → 한 줄 설명 → 기본/장비/임시 값 → 10을 넘는 포인트당 효과 → 마일스톤 15/20/25/30.
    //  - 마일스톤은 확정된 기본 능력치로만 판단한다 (CharacterAttributes.GetMilestoneCount와 같다). 장비 보너스는 세지 않는다.
    //  - + 로 임시로 올린 값은 "PENDING (APPLY 필요)"로만 보여준다.
    // 번역(UITextLocalizer)은 한 줄씩 하므로 색 태그는 줄 전체를 감싸고, 들여쓰기는 태그 바깥 앞에 둔다.
    public static class AttributeTooltipText
    {
        private const string Indent = "      ";

        [System.Serializable]
        public struct Colors
        {
            public Color earned;
            public Color pending;
            public Color next;
            public Color locked;
            public Color notConnected;

            public static Colors Default => new Colors
            {
                earned = new Color(0.89f, 0.77f, 0.47f),
                pending = new Color(0.55f, 1f, 0.55f),
                next = new Color(0.87f, 0.84f, 1f),
                locked = new Color(0.49f, 0.47f, 0.56f),
                notConnected = new Color(0.79f, 0.54f, 0.42f)
            };
        }

        // baseValue: 확정된 기본 능력치, gearBonus: 장비 보너스, pending: 이번에 + 로 임시로 올린 포인트.
        // balance가 없으면 null (툴팁을 띄우지 않는다)
        public static string Build(AttributeType type, AttributeBalance balance, int baseValue, int gearBonus, int pending, Colors colors)
        {
            if (balance == null)
                return null;

            AttributeTooltipRules.Rule rule = AttributeTooltipRules.For(type, balance);
            var text = new StringBuilder();

            text.Append("<size=20><color=#DFD6FF>").Append(rule.title).Append(" (").Append(type).Append(")</color></size>\n");
            text.Append("<size=13><color=#B9B1CA>").Append(rule.summary).Append("</color></size>\n");
            text.Append("Base ").Append(baseValue)
                .Append("  |  Gear ").Append(gearBonus.ToString("+0;-0"))
                .Append("  |  Pending +").Append(pending).Append('\n');

            // 포인트당 효과: CharacterStatCalculator처럼 기본 + 장비 값에서 10을 넘는 만큼 센다
            int counted = Mathf.Max(0, baseValue + gearBonus - AttributeTooltipRules.PointsStartAbove);
            text.Append('\n').Append(Heading("EVERY POINT ABOVE 10")).Append('\n');
            text.Append("Counted now: ").Append(counted).Append(" (base + gear)\n");
            if (pending > 0)
                text.Append("After APPLY: ").Append(Mathf.Max(0, baseValue + gearBonus + pending - AttributeTooltipRules.PointsStartAbove)).Append('\n');
            foreach (AttributeTooltipRules.Effect effect in rule.perPoint)
                AppendEffect(text, effect, null, colors);

            // 마일스톤: 기본 능력치만
            text.Append('\n').Append(Heading("MILESTONES (BASE ONLY)")).Append('\n');
            if (gearBonus > 0)
                text.Append("Gear bonuses never unlock milestones.\n");

            bool nextMarked = false;
            int[] thresholds = AttributeTooltipRules.MilestoneThresholds;
            for (int i = 0; i < thresholds.Length; i++)
            {
                int threshold = thresholds[i];
                string header;
                Color color;

                if (baseValue >= threshold)
                {
                    header = "EARNED  " + threshold;
                    color = colors.earned;
                }
                else if (baseValue + pending >= threshold)
                {
                    header = "PENDING  " + threshold + "  (press APPLY)";
                    color = colors.pending;
                }
                else if (!nextMarked)
                {
                    nextMarked = true;
                    header = "NEXT  " + threshold + "  (base needs " + (threshold - baseValue) + " more)";
                    color = colors.next;
                }
                else
                {
                    header = "LOCKED  " + threshold;
                    color = colors.locked;
                }

                text.Append(Colored(header, color)).Append('\n');
                foreach (AttributeTooltipRules.Effect effect in rule.milestones[i])
                    AppendEffect(text, effect, color, colors);
            }

            return text.ToString().TrimEnd('\n');
        }

        private static void AppendEffect(StringBuilder text, AttributeTooltipRules.Effect effect, Color? color, Colors colors)
        {
            text.Append(Indent);

            if (!effect.connected)
                text.Append(Colored(effect.text + ": effect is not connected yet.", colors.notConnected));
            else if (color.HasValue)
                text.Append(Colored(effect.text, color.Value));
            else
                text.Append(effect.text);

            text.Append('\n');
        }

        private static string Heading(string line)
        {
            return "<color=#DFD6FF>" + line + "</color>";
        }

        private static string Colored(string line, Color color)
        {
            return "<color=#" + ColorUtility.ToHtmlStringRGB(color) + ">" + line + "</color>";
        }
    }
}

using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

namespace Abyss.UI
{
    // Read-only combat presentation and the existing attribute allocation workflow
    public sealed class StatsWindow : MonoBehaviour
    {
        private const int MaxAttribute = 30;
        [Serializable]
        public sealed class AttributeRow
        {
            public AttributeType attribute;
            public Text label;
            public Text value;
            public Button minus;
            public Button plus;
        }

        [Header("Attributes (+ / - / APPLY)")]
        [SerializeField] private AttributeRow[] rows = Array.Empty<AttributeRow>();
        [Tooltip("남은 능력치 포인트. 임시로 배분한 만큼 빼고 보여준다")]
        [SerializeField] private Text pointsValue;
        [SerializeField] private Button applyButton;
        [Tooltip("임시로 올린 능력치 숫자의 색")]
        [SerializeField] private Color pendingColor = new Color(0.55f, 1f, 0.55f);
        [Tooltip("장비로 얻은 능력치 보너스의 색")]
        [SerializeField] private Color equipmentBonusColor = new Color(0.89f, 0.77f, 0.47f);
        [Header("Level and XP")]
        [SerializeField] private Text levelText;
        [SerializeField] private Image xpFill;
        [SerializeField] private Text xpText;
        [SerializeField] private Text skillPointsText;
        [Header("Calculated stats and equipment")]
        [SerializeField] private Text detailsLeft;
        [SerializeField] private Text detailsRight;

        private UnitStats stats;
        private CharacterAttributes attributes;
        private EquipmentManager equipment;
        private PlayerProgression progression;
        private PlayerController player;
        private int[] pending = Array.Empty<int>();
        private Color valueColor = Color.white;
        private string leftSource, rightSource;
        private float nextDetailsRefresh;
        private static readonly EquipmentSlot[] AllSlots = (EquipmentSlot[])Enum.GetValues(typeof(EquipmentSlot));
        public event Action Refreshed;
        public bool IsBound => attributes != null;
        public AttributeBalance Balance => attributes != null ? attributes.Balance : null;
        public int BaseAttribute(AttributeType type) => attributes != null ? attributes.GetAttribute(type) : 0;
        public int EquipmentBonus(AttributeType type) => equipment != null ? equipment.GetAttributeBonus(type) : 0;
        public int PendingPoints(AttributeType type)
        {
            for (int i = 0; i < rows.Length && i < pending.Length; i++)
                if (rows[i].attribute == type) return pending[i];
            return 0;
        }

        private void Awake()
        {
            pending = new int[rows.Length];
            if (rows.Length > 0 && rows[0].value != null) valueColor = rows[0].value.color;
            for (int i = 0; i < rows.Length; i++)
            {
                int index = i;
                if (rows[i].plus != null) rows[i].plus.onClick.AddListener(() => AddPending(index));
                if (rows[i].minus != null) rows[i].minus.onClick.AddListener(() => RemovePending(index));
            }
            if (applyButton != null) applyButton.onClick.AddListener(Apply);
            ConfigureDetails(detailsLeft);
            ConfigureDetails(detailsRight);
        }

        private static void ConfigureDetails(Text target)
        {
            if (target == null) return;
            int max = Mathf.Max(1, target.fontSize);
            target.resizeTextForBestFit = true;
            target.resizeTextMaxSize = max;
            target.resizeTextMinSize = Mathf.Min(max, 10);
            target.horizontalOverflow = HorizontalWrapMode.Wrap;
            target.verticalOverflow = VerticalWrapMode.Truncate;
        }

        private void OnEnable()
        {
            leftSource = rightSource = null;
            nextDetailsRefresh = 0f;
            Refresh();
        }
        private void OnDisable() => ClearPending();
        private void LateUpdate()
        {
            // Timed potion effects can change without an attribute or equipment event
            if (Time.unscaledTime < nextDetailsRefresh) return;
            nextDetailsRefresh = Time.unscaledTime + 0.25f;
            RefreshDetails();
        }

        public void Bind(UnitStats unitStats, CharacterAttributes characterAttributes,
            EquipmentManager equipmentManager, PlayerProgression playerProgression)
        {
            stats = unitStats;
            attributes = characterAttributes;
            equipment = equipmentManager;
            progression = playerProgression;
            player = unitStats != null ? unitStats.GetComponent<PlayerController>() : null;
            ClearPending();
            Refresh();
        }

        public void Refresh()
        {
            if (!isActiveAndEnabled) return;
            ClampPending();
            RefreshAttributes();
            RefreshProgress();
            RefreshDetails();
            Refreshed?.Invoke();
        }

        public void Apply()
        {
            if (attributes == null) return;
            ClampPending();
            int pointsBefore = attributes.AttributePoints;
            for (int i = 0; i < rows.Length; i++)
            {
                while (pending[i] > 0)
                {
                    pending[i]--;
                    if (!attributes.TrySpendPoint(rows[i].attribute)) pending[i] = 0;
                }
            }
            if (attributes.AttributePoints < pointsBefore) GameSfx.PlayUi(SfxId.StatUp);
            Refresh();
        }

        private void AddPending(int index)
        {
            if (attributes == null || PendingTotal() >= attributes.AttributePoints || PreviewValue(index) >= MaxAttribute) return;
            pending[index]++;
            Refresh();
        }
        private void RemovePending(int index)
        {
            if (pending[index] <= 0) return;
            pending[index]--;
            Refresh();
        }
        private void ClearPending()
        {
            for (int i = 0; i < pending.Length; i++) pending[i] = 0;
        }
        private void ClampPending()
        {
            if (attributes == null) { ClearPending(); return; }
            int available = attributes.AttributePoints;
            for (int i = 0; i < rows.Length; i++)
            {
                int room = MaxAttribute - attributes.GetAttribute(rows[i].attribute);
                pending[i] = Mathf.Clamp(pending[i], 0, Mathf.Max(0, Mathf.Min(room, available)));
                available -= pending[i];
            }
        }
        private int PendingTotal()
        {
            int total = 0;
            for (int i = 0; i < pending.Length; i++) total += pending[i];
            return total;
        }
        private int PreviewValue(int index) => attributes.GetAttribute(rows[index].attribute) + pending[index];

        private void RefreshAttributes()
        {
            int pointsLeft = attributes != null ? attributes.AttributePoints - PendingTotal() : 0;
            for (int i = 0; i < rows.Length; i++)
            {
                AttributeRow row = rows[i];
                if (row.label != null) row.label.text = row.attribute.ToString();
                if (row.value != null)
                {
                    int bonus = equipment != null ? equipment.GetAttributeBonus(row.attribute) : 0;
                    row.value.text = attributes != null ? PreviewValue(i).ToString() : "—";
                    if (attributes != null && bonus > 0)
                        row.value.text += $" <color=#{ColorUtility.ToHtmlStringRGB(equipmentBonusColor)}>+{bonus}</color>";
                    row.value.color = pending[i] > 0 ? pendingColor : valueColor;
                }
                if (row.plus != null) row.plus.interactable = attributes != null && pointsLeft > 0 && PreviewValue(i) < MaxAttribute;
                if (row.minus != null) row.minus.interactable = pending[i] > 0;
            }
            if (pointsValue != null) pointsValue.text = attributes != null ? pointsLeft.ToString() : "—";
            if (applyButton != null) applyButton.interactable = PendingTotal() > 0;
        }

        private void RefreshProgress()
        {
            if (progression == null)
            {
                SetText(levelText, "Lv. —");
                SetText(xpText, "XP  -- / --");
                SetText(skillPointsText, "Skill Point: —");
                if (xpFill != null) xpFill.fillAmount = 0f;
                return;
            }
            SetText(levelText, "Lv. " + progression.Level);
            SetText(skillPointsText, "Skill Point: " + progression.SkillPoints);
            int required = progression.RequiredXP;
            float fill;
            if (required <= 0)
            {
                fill = 1f;
                SetText(xpText, "XP  MAX");
            }
            else
            {
                fill = Mathf.Clamp01((float)progression.CurrentXP / required);
                SetText(xpText, "XP  " + progression.CurrentXP + " / " + required);
            }
            if (xpFill != null) xpFill.fillAmount = fill;
        }

        private void RefreshDetails()
        {
            if (attributes == null || stats == null || attributes.Balance == null)
            {
                SetDetails("—", "");
                return;
            }
            CalculatedStats s = CharacterStatCalculator.Calculate(attributes);
            EquipmentItemData main = equipment != null ? equipment.Weapon : null;
            EquipmentItemData reserve = equipment != null && equipment.HasReserveWeapon ? equipment.OffHand : null;
            string physical = "—", magic = "—";
            // A value is the target-independent basic attack, before crit, dodge, armor and block
            if (main == null || main.attackType != AttackType.Magic)
                physical = AttackValue(main != null ? main.baseDamage : stats.Attack, s.PhysicalDamageBonusPercent);
            else
                magic = AttackValue(main.baseDamage, s.MagicPowerBonusPercent);

            // Preview an opposite-type reserve using the bonuses that would be active after swapping
            // Do not call SwapWeapons or any combat resolver merely to render the UI
            if (reserve != null)
            {
                bool reserveMagic = reserve.attackType == AttackType.Magic;
                if (reserveMagic && magic == "—") magic = AttackValue(reserve.baseDamage, ReserveDamageBonus(true));
                if (!reserveMagic && physical == "—") physical = AttackValue(reserve.baseDamage, ReserveDamageBonus(false));
            }

            string range = player != null ? player.GetAttackRange().ToString(CultureInfo.InvariantCulture) : "—";
            SetDetails(
                Row("Physical attack", physical) + "\n" +
                Row("Magic attack", magic) + "\n" +
                Row("Magic power", SignedPercent(s.MagicPowerBonusPercent)) + "\n" +
                Row("Accuracy", Percent(s.AccuracyPercent)) + "\n" +
                Row("Evasion", Percent(s.DodgeChancePercent)) + "\n" +
                Row("Critical chance", Percent(s.CritChancePercent)) + "\n" +
                Row("Critical damage", Percent(s.CritMultiplier * 100f)) + "\n" +
                Row("Armor", Number(s.Armor)),
                Row("Block chance", s.CanBlock ? Percent(s.BlockChancePercent) : "—") + "\n" +
                Row("Block absorption", s.CanBlock ? Percent(s.BlockReductionPercent) : "—") + "\n" +
                Row("Magic resistance", Percent(s.MagicResistancePercent)) + "\n" +
                Row("Armor penetration", Percent(s.ArmorPenetrationPercent)) + "\n" +
                Row("Magic penetration", Percent(s.MagicPenetrationPercent)) + "\n" +
                Row("Attack range", range) + "\n" +
                Row("MP cost reduction", Percent(s.ManaCostReductionPercent)) + "\n" +
                Row("Cooldown reduction", Percent(s.CooldownReductionPercent)));
        }

        private string AttackValue(int baseDamage, float bonusPercent)
        {
            float raw = baseDamage * Mathf.Max(0f, 1f + bonusPercent / 100f);
            raw *= PlayerTimedBuffStatus.PotionScale(stats, PotionBuff.Damage);
            return AbyssCombatMath.FinalDamage(raw).ToString(CultureInfo.InvariantCulture);
        }

        private float ReserveDamageBonus(bool magic)
        {
            AttributeType type = magic ? AttributeType.WIS : AttributeType.STR;
            AttributeBalance b = attributes.Balance;
            int effective = attributes.GetAttribute(type) + attributes.GetBookBonus(type);
            float fixedMagic = 0f;
            // The reserve becomes active; the old main becomes inactive. Other slots are unchanged
            foreach (EquipmentSlot slot in AllSlots)
            {
                if (slot == EquipmentSlot.Weapon) continue;
                EquipmentItemData item = equipment.GetItem(slot);
                if (item == null) continue;
                if (item.bonusAttribute == type) effective += item.attributeBonus;
                fixedMagic += item.magicPowerBonusPercent;
            }
            effective += ReserveAffixTotal(AffixKind.Attribute, type);
            int points = EquipmentAffixCombatV2.AttributePoints(effective);
            int milestones = attributes.GetMilestoneCount(type);
            float bonus = magic
                ? points * b.magicPower + milestones * b.wisMilestoneMagicPower + fixedMagic + ReserveAffixTotal(AffixKind.MagicPower)
                : points * b.physicalDamage + milestones * b.strMilestoneDamage + ReserveAffixTotal(AffixKind.PhysicalDamage);
            return Mathf.Max(-100f, bonus);
        }

        private int ReserveAffixTotal(AffixKind kind, AttributeType type = AttributeType.STR)
        {
            int positive = 0, negative = 0;
            foreach (EquipmentSlot slot in AllSlots)
            {
                if (slot == EquipmentSlot.Weapon || equipment.GetItem(slot) == null) continue;
                EquipmentRolls rolls = equipment.GetRolls(slot);
                if (rolls == null || rolls.affixes == null) continue;
                foreach (EquipmentAffix affix in rolls.affixes)
                {
                    if (affix.kind != kind || (kind == AffixKind.Attribute && affix.attribute != type)) continue;
                    if (affix.value > 0) positive += affix.value;
                    else negative += affix.value;
                }
            }
            return EquipmentAffixCombatV2.ApplyCap(kind, positive, negative);
        }

        private void SetDetails(string left, string right)
        {
            // Do not continually overwrite translated text if the underlying value is unchanged
            if (left != leftSource) { leftSource = left; SetText(detailsLeft, left); }
            if (right != rightSource) { rightSource = right; SetText(detailsRight, right); }
        }
        private static string Row(string label, string value) => label + "  " + value;
        private static string Number(float value) => value.ToString("0.#", CultureInfo.InvariantCulture);
        private static string Percent(float value) => Number(value) + "%";
        private static string SignedPercent(float value) => (value > 0f ? "+" : "") + Percent(value);
        private static void SetText(Text target, string value) { if (target != null) target.text = value; }
    }
}

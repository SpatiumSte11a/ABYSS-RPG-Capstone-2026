
using System;
using UnityEngine;

public enum AttributeType
{
    STR,
    AGI,
    VIT,
    WIS,
    PER
}

public class CharacterAttributes : MonoBehaviour
{
    public const int MinValue = 10;
    public const int MaxValue = 30;
    public const int MaxBookBonus = 30;

    [Header("Balance")]
    [SerializeField] private AttributeBalance balance;

    [Header("Attributes")]
    [SerializeField, Range(10, 30)] private int strength = 11;
    [SerializeField, Range(10, 30)] private int agility = 11;
    [SerializeField, Range(10, 30)] private int vitality = 11;
    [SerializeField, Range(10, 30)] private int wisdom = 10;
    [SerializeField, Range(10, 30)] private int perception = 10;

    [Header("Available Points")]
    [SerializeField, Min(0)] private int attributePoints = 0;

    // 능력치 책으로 얻은 추가 능력치(AttributeType 순서). 장비 보너스처럼 '추가'로만 더해진다:
    // 장비 착용 조건·능력치 포인트·마일스톤(5단위)에는 세지 않고, 화면의 장비 추가 수치(+N)에 함께 보인다(EquipmentManager.GetAttributeBonus)
    private readonly int[] bookBonus = new int[5];

    public event Action AttributesChanged;

    public int AttributePoints => attributePoints;
    public AttributeBalance Balance => balance;

    public int GetAttribute(AttributeType type)
    {
        switch (type)
        {
            case AttributeType.STR: return strength;
            case AttributeType.AGI: return agility;
            case AttributeType.VIT: return vitality;
            case AttributeType.WIS: return wisdom;
            case AttributeType.PER: return perception;
            default: return 10;
        }
    }

    public int GetMilestoneCount(AttributeType type)
    {
        int value = GetAttribute(type);
        return Mathf.Clamp((value - 10) / 5, 0, 4);
    }

    public void GrantAttributePoints(int amount)
    {
        if (amount <= 0) return;

        attributePoints += amount;
        AttributesChanged?.Invoke();
    }

    // 새 게임에서 고른 클래스의 시작 기본값 (장비 보너스는 따로 더해진다). 남은 포인트는 0에서 시작한다.
    public void SetStartingAttributes(int str, int agi, int vit, int wis, int per)
    {
        strength = Mathf.Clamp(str, 10, 30);
        agility = Mathf.Clamp(agi, 10, 30);
        vitality = Mathf.Clamp(vit, 10, 30);
        wisdom = Mathf.Clamp(wis, 10, 30);
        perception = Mathf.Clamp(per, 10, 30);
        attributePoints = 0;
        AttributesChanged?.Invoke();
    }

    // 저장·씬 이동 데이터의 기본 능력치(AttributeType 순서)와 남은 포인트를 그대로 넣는다. 장비 보너스는 따로 더해진다.
    public void Restore(int[] values, int points)
    {
        strength = Mathf.Clamp(values[(int)AttributeType.STR], MinValue, MaxValue);
        agility = Mathf.Clamp(values[(int)AttributeType.AGI], MinValue, MaxValue);
        vitality = Mathf.Clamp(values[(int)AttributeType.VIT], MinValue, MaxValue);
        wisdom = Mathf.Clamp(values[(int)AttributeType.WIS], MinValue, MaxValue);
        perception = Mathf.Clamp(values[(int)AttributeType.PER], MinValue, MaxValue);
        attributePoints = Mathf.Max(0, points);
        AttributesChanged?.Invoke();
    }

    public bool TrySpendPoint(AttributeType type)
    {
        if (attributePoints <= 0) return false;
        if (GetAttribute(type) >= 30) return false;

        switch (type)
        {
            case AttributeType.STR: strength++; break;
            case AttributeType.AGI: agility++; break;
            case AttributeType.VIT: vitality++; break;
            case AttributeType.WIS: wisdom++; break;
            case AttributeType.PER: perception++; break;
            default: return false;
        }

        attributePoints--;
        AttributesChanged?.Invoke();
        return true;
    }


    public int GetBookBonus(AttributeType type)
    {
        int i = (int)type;
        return i >= 0 && i < bookBonus.Length ? bookBonus[i] : 0;
    }

    // Books grant additional attributes only, capped at +30 per attribute.
    public void AddBookBonus(AttributeType type, int amount)
    {
        int i = (int)type;
        if (amount <= 0 || i < 0 || i >= bookBonus.Length) return;
        bookBonus[i] += Mathf.Min(amount, Mathf.Max(0, MaxBookBonus - bookBonus[i]));
        AttributesChanged?.Invoke();
    }

    // 저장·씬 이동 데이터에서 되돌린다. null이면(예전 저장) 모두 0
    public void RestoreBookBonuses(int[] values)
    {
        for (int i = 0; i < bookBonus.Length; i++)
            bookBonus[i] = values != null && i < values.Length ? Mathf.Clamp(values[i], 0, MaxBookBonus) : 0;
        AttributesChanged?.Invoke();
    }

    public int PreviewMaxHP =>
        CharacterStatCalculator.Calculate(this).MaxHealth;

    public int PreviewMaxMP =>
        CharacterStatCalculator.Calculate(this).MaxMana;



    [ContextMenu("Print Attribute Preview")]
    private void PrintPreview()
    {
        CalculatedStats s =
            CharacterStatCalculator.Calculate(this);

        Debug.Log(
            $"ATTRIBUTES\n" +
            $"STR: {strength}, AGI: {agility}, " +
            $"VIT: {vitality}, WIS: {wisdom}, " +
            $"PER: {perception}\n\n" +

            $"RESOURCES\n" +
            $"HP: {s.MaxHealth}\n" +
            $"MP: {s.MaxMana}\n\n" +

            $"COMBAT\n" +
            $"Physical Damage Bonus: {s.PhysicalDamageBonusPercent}%\n" +
            $"Accuracy: {s.AccuracyPercent}%\n" +
            $"Dodge: {s.DodgeChancePercent}%\n" +
            $"Crit Chance: {s.CritChancePercent}%\n" +
            $"Crit Multiplier: x{s.CritMultiplier}\n" +
            $"STR Block Chance Bonus: {s.BlockChanceBonusPercent}%\n" +
            $"Block Reduction: {s.BlockReductionPercent}%\n" +
            $"Armor Penetration: {s.ArmorPenetrationPercent}%\n\n" +

            $"MAGIC\n" +
            $"Magic Resistance: {s.MagicResistancePercent}%\n" +
            $"Magic Power Bonus: {s.MagicPowerBonusPercent}%\n" +
            $"Mana Cost Reduction: {s.ManaCostReductionPercent}%\n\n" +

            $"FUTURE MECHANICS\n" +
            $"Counterattack Bonus: {s.CounterattackBonusPercent}%\n" +
            $"Vision Bonus: {s.VisionBonusTiles}\n" +
            $"Weapon Range Bonus: {s.WeaponRangeBonusTiles}\n" +
            $"Trap Detection Bonus: {s.TrapDetectionBonus}"
        );

        Debug.Log(
            $"EQUIPMENT STATS\n" +
            $"Weapon Damage: {s.WeaponBaseDamage}\n" +
            $"Attack Range: {s.AttackRange}\n" +
            $"Armor: {s.Armor}\n" +
            $"Accuracy: {s.AccuracyPercent}%\n" +
            $"Can Block: {s.CanBlock}\n" +
            $"Has Shield: {s.HasShield}\n" +
            $"Block Chance: {s.BlockChancePercent}%\n" +
            $"Block Reduction: {s.BlockReductionPercent}%"
        );

    }


    private void OnValidate()
    {
        strength = Mathf.Clamp(strength, 10, 30);
        agility = Mathf.Clamp(agility, 10, 30);
        vitality = Mathf.Clamp(vitality, 10, 30);
        wisdom = Mathf.Clamp(wisdom, 10, 30);
        perception = Mathf.Clamp(perception, 10, 30);
        attributePoints = Mathf.Max(0, attributePoints);
    }
}

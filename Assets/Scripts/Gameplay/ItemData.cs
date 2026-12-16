using UnityEngine;

public enum ItemCategory { Consumable, Equipment, Quest, Material }
public enum PotionBuff { None, Critical, Accuracy, Evasion, Damage, Defense }

// 표시 정보와 소비 효과량. 장비의 전투 수치는 기존 EquipmentItemData를 참조한다.
[CreateAssetMenu(menuName = "AbyssRPG/Inventory Item", fileName = "NewItem")]
public sealed class ItemData : ScriptableObject
{
    // 음식 회복 값의 한도. 저장 파일을 검사할 때도 같은 값을 쓴다
    public const int MaxRecoveryAmount = 9999;
    public const int MaxRecoveryTurns = 99;

    public string displayName = "New Item";
    public Sprite icon;
    [TextArea] public string description;
    public ItemCategory category;
    [Min(1)] public int maxStack = 9;
    public EquipmentItemData equipment;
    [Min(0)] public int materialSalePrice;
    [Min(0)] public int healAmount;
    [Min(0)] public int manaAmount;

    [Header("Potion buff")]
    public PotionBuff potionBuff;
    [Min(0)] public int potionBuffPercent;
    [Min(1)] public int potionBuffTurns = 10;
    public bool IsBuffPotion => category == ItemCategory.Consumable && potionBuff != PotionBuff.None && potionBuffPercent > 0 && potionBuffTurns > 0;

    [Header("Food (gradual recovery)")]
    [Tooltip("Recovery Turns에 걸쳐 회복할 HP 총량 (턴당 회복량이 아니다). 사용 즉시 회복하지 않는다")]
    [Range(0, MaxRecoveryAmount)] public int recoveryTotalHp;
    [Tooltip("Recovery Turns에 걸쳐 회복할 MP 총량 (턴당 회복량이 아니다). 사용 즉시 회복하지 않는다")]
    [Range(0, MaxRecoveryAmount)] public int recoveryTotalMp;
    [Tooltip("총량을 나눠 받을 플레이어 턴 수. 먹은 턴은 세지 않고, 그다음 행동이 끝난 턴부터 센다")]
    [Range(0, MaxRecoveryTurns)] public int recoveryTurns;

    [Header("Book (consumable, permanent growth)")]
    [Tooltip("켜면 읽을 때 Book Attribute의 추가 능력치(장비 보너스처럼, 착용 조건에는 안 셈)를 Book Attribute Amount만큼 올린다")]
    public bool raisesAttribute;
    public AttributeType bookAttribute;
    [Min(1)] public int bookAttributeAmount = 1;
    [Tooltip("읽으면 받는 Skill Point")]
    [Min(0)] public int bookSkillPoints;
    [Tooltip("켜면 읽을 때 시작 스킬을 뺀 배운 스킬을 모두 잊고, 쓴 Skill Point를 돌려받는다")]
    public bool resetsSkills;

    public string DisplayName => equipment != null ? equipment.itemName : displayName;
    public bool IsBook => category == ItemCategory.Consumable && (raisesAttribute || bookSkillPoints > 0 || resetsSkills);
    public int StackLimit => category == ItemCategory.Equipment ? 1 : Mathf.Max(1, maxStack);
    public bool RecoversOverTurns => category == ItemCategory.Consumable && recoveryTurns > 0 && (recoveryTotalHp > 0 || recoveryTotalMp > 0);
    public bool CanUse => category == ItemCategory.Consumable && (healAmount > 0 || manaAmount > 0 || RecoversOverTurns || IsBook || IsBuffPotion);
}

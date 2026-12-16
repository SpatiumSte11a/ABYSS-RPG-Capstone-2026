using Abyss.UI;
using UnityEngine;

// 새 게임에서 고르는 시작 클래스 하나 (전사·궁수·마법사·도적).
// 클래스 선택 화면(ClassSelectionWindow)이 보여 주고, 고른 클래스는 PlayerClassSetup이 새 플레이어에 한 번 적용한다.
// 시작 값일 뿐이다. 무기를 바꾸거나 다른 클래스 스킬을 배우는 것은 막지 않는다.
[CreateAssetMenu(
    fileName = "NewPlayerClass",
    menuName = "AbyssRPG/Player Class Definition"
)]
public class PlayerClassDefinition : ScriptableObject
{
    [Header("Identity")]
    [Tooltip("스킬 데이터와 같은 클래스 구분값")]
    public SkillClass classId;
    public string displayName;
    [Tooltip("이름 아래 짧은 역할 설명 (예: FRONTLINE FIGHTER)")]
    public string role;
    [TextArea] public string description;
    [TextArea] public string playstyle;

    [Header("Art")]
    public Sprite portrait;
    [Tooltip("선택 화면 미리보기용 대기 동작 프레임 (시작 무기를 든 월드 스프라이트)")]
    public Sprite[] previewFrames;
    [Tooltip("이 클래스로 시작할 때 PlayerAppearance에 넘길 출신 외형")]
    public CharacterAppearanceProfile appearance;

    [Header("Start")]
    [Tooltip("시작할 때 무기 칸에 장착할 아이템 (GameData/Items/Weapons)")]
    public ItemData startingWeapon;
    [Tooltip("선택 화면에서 강조할 주 능력치")]
    public AttributeType mainAttribute;
    [Range(10, 30)] public int strength = 10;
    [Range(10, 30)] public int agility = 10;
    [Range(10, 30)] public int vitality = 10;
    [Range(10, 30)] public int wisdom = 10;
    [Range(10, 30)] public int perception = 10;

    [Header("Signature skills (display only)")]
    [Tooltip("선택 화면에 보여 줄 대표 액티브 스킬 3개. 자동으로 배우거나 핫바에 넣지 않는다")]
    public UISkillData[] signatureSkills = new UISkillData[3];

    public EquipmentItemData StartingEquipment => startingWeapon != null ? startingWeapon.equipment : null;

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

    // 플레이어에 적용할 수 있을 만큼 연결됐는지 (외형 + 무기 칸 아이템). 아니면 선택 화면이 시작 버튼을 막는다
    public bool IsComplete =>
        appearance != null && StartingEquipment != null && StartingEquipment.slot == EquipmentSlot.Weapon;
}

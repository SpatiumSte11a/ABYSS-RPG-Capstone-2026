using System;
using System.Collections.Generic;
using Abyss.UI;

// 플레이어 데이터 한 벌의 사본. 씬 이동, 저장/불러오기, 게임 오버 RETRY가 같이 쓴다.
// 에셋은 직접 가리키고, 살아 있는 상태(가방 묶음, 퀘스트 진행도)와 객체를 공유하지 않는다.
// 맵·적·바닥 효과·위치는 담지 않는다 (씬마다 새로 만들어진다).
public sealed class PlayerSnapshot
{
    public const int HotbarSize = 9;
    public const int HotbarPresetCount = 3;
    public static readonly int AttributeCount = Enum.GetValues(typeof(AttributeType)).Length;
    public static readonly int EquipmentSlotCount = Enum.GetValues(typeof(EquipmentSlot)).Length;

    public PlayerClassDefinition PlayerClass;
    public CharacterAppearanceProfile Appearance;
    public int Gold;

    // AttributeType 번호 순서 (STR, AGI, VIT, WIS, PER)
    public int[] Attributes = new int[AttributeCount];
    // 능력치 책으로 얻은 추가 능력치 (같은 순서). 장비 보너스처럼 추가로만 더해진다
    public int[] BookBonuses = new int[AttributeCount];
    public int AttributePoints;
    public int Level = 1;
    public int Experience;
    public int SkillPoints;
    public int Health;
    public int Mana;
    // 음식의 남은 회복량과 남은 턴 (PlayerFoodRecovery). HP와 MP를 따로 세고, 회복이 없으면 둘 다 0
    public int FoodHealthAmount;
    public int FoodHealthTurns;
    public int FoodManaAmount;
    public int FoodManaTurns;
    // Athletics state: optional in old saves, default values are safe.
    public bool AthleticsFromDungeon;
    public bool AthleticsSecondWindUsed;
    public int AthleticsEscapeCooldown;
    public int AthleticsLastPushCooldown;
    public int AthleticsSprintTurns;
    public int AthleticsPainTurns;
    public int AthleticsPainRecoveredMana;
    public int[] FamilyKills = new int[6];
    public int ManaEconomyCount;


    // 가방 칸 순서 그대로. null은 빈 칸
    public ItemStack[] Inventory = Array.Empty<ItemStack>();
    // EquipmentSlot 번호 순서. null은 빈 칸
    public EquipmentItemData[] Equipment = new EquipmentItemData[EquipmentSlotCount];
    // 장착한 장비의 랜덤 추가 능력치 (같은 순서). null이면 불러올 때 새로 굴린다. 가방 장비의 것은 ItemStack.Rolls에 있다
    public EquipmentRolls[] EquipmentRolls = new EquipmentRolls[EquipmentSlotCount];

    public List<UISkillData> LearnedSkills = new();
    // 남은 재사용 대기 턴 (0인 스킬은 넣지 않는다)
    public List<SkillCooldown> Cooldowns = new();
    // 핫바 프리셋 3개와 지금 고른 프리셋 번호(0~2)
    public HotbarPreset[] HotbarPresets = { new HotbarPreset(), new HotbarPreset(), new HotbarPreset() };
    public int ActiveHotbarPreset;

    public List<QuestState> Quests = new();
    public List<TownChestSnapshot> TownChests = new();

    // 이번 플레이 기록 (PlayStats). 저장 파일에서 읽은 사본일 때만 FromSaveFile이 true이고, 그때만 되돌린다.
    // 씬 이동·RETRY 사본으로는 되돌리지 않는다 (쓰러진 횟수·플레이 시간이 줄지 않게)
    public PlayStats.Data Stats = new();
    public bool FromSaveFile;

    // 저장 파일에만 쓰는 정보
    public string SceneName;
    public string EntrySpawnId;
    public DateTime SavedAtUtc;
}

// 프리셋 하나의 9칸. 한 칸에는 스킬이나 아이템 중 하나만 있다 (빈 칸은 null)
public sealed class HotbarPreset
{
    public UISkillData[] Skills = new UISkillData[PlayerSnapshot.HotbarSize];
    public ItemData[] Items = new ItemData[PlayerSnapshot.HotbarSize];
}

public struct SkillCooldown
{
    public UISkillData Skill;
    public int Turns;

    public SkillCooldown(UISkillData skill, int turns)
    {
        Skill = skill;
        Turns = turns;
    }
}

// Pure data: no tilemap, camera, grid, or other scene object is retained.
public sealed class TownChestSnapshot
{
    public string Key;
    public ItemStack[] Items = Array.Empty<ItemStack>();
}

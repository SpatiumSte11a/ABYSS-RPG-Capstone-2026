using System;

// 저장 파일(JSON)에 그대로 쓰는 모양. 에셋은 PlayerSaveCatalog의 ID 문자열로만 적는다.
// 필드 이름을 바꾸면 예전 파일을 읽지 못하므로, 모양이 바뀌면 PlayerSaveFile.CurrentVersion을 올린다.
// 위치(좌표)는 저장하지 않는다. 불러오면 저장한 씬의 안전한 시작 지점에 나타난다.
[Serializable]
public sealed class PlayerSaveData
{
    public string format;
    public int version;
    public string savedAtUtc;

    // 장소
    public string sceneName;
    // 그 씬에 들어올 때 쓴 SceneSpawnPoint ID. 생성형 던전처럼 없으면 빈 문자열
    public string entrySpawnId;

    // 캐릭터
    public string classId;
    public string appearanceId;
    public int gold;
    public int strength;
    public int agility;
    public int vitality;
    public int wisdom;
    public int perception;
    public int attributePoints;
    // 능력치 책 추가 능력치 (STR, AGI, VIT, WIS, PER). 예전 저장에는 없다(없으면 0)
    public int[] bookBonuses;
    public int level;
    public int experience;
    public int skillPoints;
    public int health;
    public int mana;
    // 음식의 남은 회복. 이 필드가 없는 예전 파일은 0(회복 없음)으로 읽으므로 버전을 올리지 않는다
    public int foodHealthAmount;
    public int foodHealthTurns;
    public int foodManaAmount;
    public int foodManaTurns;
    public bool athleticsFromDungeon;
    public bool athleticsSecondWindUsed;
    public int athleticsEscapeCooldown;
    public int athleticsLastPushCooldown;
    public int athleticsSprintTurns;
    public int athleticsPainTurns;
    // 플레이 기록 (PlayStats). 예전 파일에는 없다(없으면 0부터). 그래서 버전을 올리지 않는다
    public float playSeconds;
    public int statKills;
    public int statBossKills;
    public int statDeaths;
    public int statGoldEarned;
    public int statQuestsCompleted;
    public int athleticsPainRecoveredMana;
    public int[] familyKills;
    public int manaEconomyCount;

    // 아이템
    // 가방 칸 순서 그대로 (빈 칸은 itemId가 빈 문자열, count 0)
    public InventorySlotSave[] inventory;
    // Optional: old saves have no town storage. Dungeon loot is not persisted.
    public TownChestSave[] townChests;
    // EquipmentSlot 번호 순서 (빈 칸은 빈 문자열)
    public string[] equipment;
    // 장착한 장비의 랜덤 추가 능력치 (같은 순서). 예전 파일에는 없고, 없으면 불러올 때 새로 굴린다
    public AffixListSave[] equipmentAffixes;

    // 스킬과 핫바
    public string[] learnedSkills;
    public SkillCooldownSave[] cooldowns;
    // 예전 파일의 핫바 1벌. 불러올 때 프리셋 1로 옮긴다. 새 파일은 hotbarPresets만 쓰고 이 둘은 비워 둔다
    public string[] hotbarSkills;
    public string[] hotbarItems;
    // 핫바 프리셋 3개와 고른 번호(0~2). 이 필드가 없는 예전 파일도 읽을 수 있으므로 버전을 올리지 않는다
    public HotbarPresetSave[] hotbarPresets;
    public int activeHotbarPreset;

    // 퀘스트
    public QuestSave[] quests;
}

[Serializable]
public sealed class InventorySlotSave
{
    public string itemId;
    public int count;
    // 장비의 랜덤 추가 능력치 (장비가 아니거나 예전 파일이면 비어 있다)
    public AffixSave[] affixes;
}

[Serializable]
public sealed class AffixListSave
{
    public AffixSave[] affixes;
}

[Serializable]
public sealed class AffixSave
{
    public int kind;        // AffixKind 번호
    public int attribute;   // AttributeType 번호 (kind가 Attribute일 때만)
    public int value;
    // Optional additive field; repeated per affix to keep existing save containers unchanged
    public int qualityCode;

    public static AffixSave[] From(EquipmentRolls rolls)
    {
        if (rolls == null || rolls.affixes == null) return null;
        var result = new AffixSave[rolls.affixes.Length];
        for (int i = 0; i < result.Length; i++)
            result[i] = new AffixSave { kind = (int)rolls.affixes[i].kind, attribute = (int)rolls.affixes[i].attribute, value = rolls.affixes[i].value, qualityCode = EquipmentAffixQualityV2.IsStored(rolls.qualityCode) ? rolls.qualityCode : 0 };
        return result;
    }

    // V2 supports signed values without changing the JSON format
    // Keep valid entries if a legacy or damaged entry cannot be decoded
    public static EquipmentRolls ToRolls(AffixSave[] saved)
    {
        if (saved == null || saved.Length == 0) return null;
        var affixes = new System.Collections.Generic.List<EquipmentAffix>();
        int qualityCode = saved[0] != null ? saved[0].qualityCode : 0;
        bool consistent = EquipmentAffixQualityV2.IsStored(qualityCode);
        foreach (AffixSave s in saved)
        {
            if (s == null || !Enum.IsDefined(typeof(AffixKind), s.kind) ||
                !Enum.IsDefined(typeof(AttributeType), s.attribute) ||
                s.value == 0 || s.value < -10000 || s.value > 10000)
            {
                consistent = false;
                continue;
            }
            if (s.qualityCode != qualityCode) consistent = false;
            affixes.Add(new EquipmentAffix((AffixKind)s.kind, (AttributeType)s.attribute, s.value));
        }
        return affixes.Count == 0 ? null : new EquipmentRolls(affixes.ToArray()) { qualityCode = consistent ? qualityCode : 0 };
    }
}

[Serializable]
public sealed class SkillCooldownSave
{
    public string skillId;
    public int turns;
}

// 핫바 1~9칸. 한 칸에는 스킬이나 아이템 중 하나만 있다 (빈 칸은 빈 문자열)
[Serializable]
public sealed class HotbarPresetSave
{
    public string[] skills;
    public string[] items;
}

[Serializable]
public sealed class QuestSave
{
    public string questId;
    public int[] amounts;
    public bool completed;
    public bool rewardClaimed;
}

[Serializable]
public sealed class TownChestSave
{
    public string key;
    public InventorySlotSave[] items;
}

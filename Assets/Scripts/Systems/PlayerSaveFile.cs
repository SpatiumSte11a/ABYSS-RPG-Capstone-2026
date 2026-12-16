using System;
using System.Collections.Generic;
using System.Globalization;
using Abyss;
using Abyss.UI;
using UnityEngine;

// 플레이어 데이터(PlayerSnapshot)와 저장 파일(PlayerSaveData JSON) 사이의 변환과 검사.
// 불러오기는 파일 전체를 먼저 검사하고, 문제가 하나라도 있으면 아무것도 바꾸지 않고 이유만 돌려준다.
// 지금 세션·씬·플레이어는 검사가 모두 끝난 뒤 호출한 쪽(메뉴)이 PlayerSession.BeginLoad로 바꾼다.
public static class PlayerSaveFile
{
    public const string Format = "AbyssRPG.PlayerSave";
    public const int CurrentVersion = 1;

    // ---------- 저장 ----------

    public static bool TryWrite(string path, PlayerSnapshot snapshot, PlayerSaveCatalog catalog, out string error)
    {
        if (!TryCreateData(snapshot, catalog, DateTime.UtcNow, out PlayerSaveData data, out error))
            return false;
        return SaveSlots.TryWriteFile(path, ToJson(data), out error);
    }

    // 목록에 없는 에셋이 하나라도 있으면 저장하지 않는다 (불러올 때 아이템이 사라지지 않게)
    public static bool TryCreateData(PlayerSnapshot snapshot, PlayerSaveCatalog catalog, DateTime savedAtUtc,
        out PlayerSaveData data, out string error)
    {
        data = null;
        error = null;
        if (catalog == null) { error = "Save catalog is missing."; return false; }
        if (snapshot == null || string.IsNullOrEmpty(snapshot.SceneName)) { error = "There is no player data to save."; return false; }
        if (!ValidHotbarShape(snapshot)) { error = "The hotbar presets are malformed."; return false; }

        var result = new PlayerSaveData
        {
            format = Format,
            version = CurrentVersion,
            savedAtUtc = savedAtUtc.ToString("o", CultureInfo.InvariantCulture),
            sceneName = snapshot.SceneName,
            entrySpawnId = snapshot.EntrySpawnId ?? "",
            gold = snapshot.Gold,
            strength = snapshot.Attributes[(int)AttributeType.STR],
            agility = snapshot.Attributes[(int)AttributeType.AGI],
            vitality = snapshot.Attributes[(int)AttributeType.VIT],
            wisdom = snapshot.Attributes[(int)AttributeType.WIS],
            perception = snapshot.Attributes[(int)AttributeType.PER],
            attributePoints = snapshot.AttributePoints,
            bookBonuses = snapshot.BookBonuses != null ? (int[])snapshot.BookBonuses.Clone() : new int[PlayerSnapshot.AttributeCount],
            level = snapshot.Level,
            experience = snapshot.Experience,
            skillPoints = snapshot.SkillPoints,
            health = snapshot.Health,
            mana = snapshot.Mana,
            foodHealthAmount = snapshot.FoodHealthAmount,
            foodHealthTurns = snapshot.FoodHealthTurns,
            foodManaAmount = snapshot.FoodManaAmount,
            foodManaTurns = snapshot.FoodManaTurns,
            athleticsFromDungeon = snapshot.AthleticsFromDungeon,
            athleticsSecondWindUsed = snapshot.AthleticsSecondWindUsed,
            athleticsEscapeCooldown = snapshot.AthleticsEscapeCooldown,
            athleticsLastPushCooldown = snapshot.AthleticsLastPushCooldown,
            athleticsSprintTurns = snapshot.AthleticsSprintTurns,
            athleticsPainTurns = snapshot.AthleticsPainTurns,
            playSeconds = snapshot.Stats != null ? snapshot.Stats.playSeconds : 0f,
            statKills = snapshot.Stats != null ? snapshot.Stats.kills : 0,
            statBossKills = snapshot.Stats != null ? snapshot.Stats.bossKills : 0,
            statDeaths = snapshot.Stats != null ? snapshot.Stats.deaths : 0,
            statGoldEarned = snapshot.Stats != null ? snapshot.Stats.goldEarned : 0,
            statQuestsCompleted = snapshot.Stats != null ? snapshot.Stats.questsCompleted : 0,
            athleticsPainRecoveredMana = snapshot.AthleticsPainRecoveredMana,
            familyKills = ClassBalanceTalents.NormalizeKills(snapshot.FamilyKills),
            manaEconomyCount = Mathf.Clamp(snapshot.ManaEconomyCount, 0, 2),
            inventory = new InventorySlotSave[snapshot.Inventory.Length],
            equipment = new string[snapshot.Equipment.Length],
            learnedSkills = new string[snapshot.LearnedSkills.Count],
            cooldowns = new SkillCooldownSave[snapshot.Cooldowns.Count],
            hotbarPresets = new HotbarPresetSave[PlayerSnapshot.HotbarPresetCount],
            activeHotbarPreset = snapshot.ActiveHotbarPreset,
            quests = new QuestSave[snapshot.Quests.Count]
        };

        if (!TryGetId(catalog, snapshot.PlayerClass, out result.classId, out error)) return false;
        if (!TryGetId(catalog, snapshot.Appearance, out result.appearanceId, out error)) return false;

        for (int i = 0; i < snapshot.Inventory.Length; i++)
        {
            ItemStack stack = snapshot.Inventory[i];
            result.inventory[i] = new InventorySlotSave { itemId = "", count = 0 };
            if (stack == null) continue;
            if (!TryGetId(catalog, stack.Item, out result.inventory[i].itemId, out error)) return false;
            result.inventory[i].count = stack.Count;
            result.inventory[i].affixes = AffixSave.From(stack.Rolls);
        }

        for (int i = 0; i < snapshot.Equipment.Length; i++)
        {
            if (!TryGetId(catalog, snapshot.Equipment[i], out result.equipment[i], out error)) return false;
        }
        result.equipmentAffixes = new AffixListSave[snapshot.Equipment.Length];
        for (int i = 0; i < snapshot.Equipment.Length; i++)
        {
            EquipmentRolls rolls = snapshot.EquipmentRolls != null && i < snapshot.EquipmentRolls.Length ? snapshot.EquipmentRolls[i] : null;
            result.equipmentAffixes[i] = new AffixListSave { affixes = AffixSave.From(rolls) };
        }

        for (int i = 0; i < snapshot.LearnedSkills.Count; i++)
        {
            if (!TryGetId(catalog, snapshot.LearnedSkills[i], out result.learnedSkills[i], out error)) return false;
        }

        for (int i = 0; i < snapshot.Cooldowns.Count; i++)
        {
            result.cooldowns[i] = new SkillCooldownSave { turns = snapshot.Cooldowns[i].Turns };
            if (!TryGetId(catalog, snapshot.Cooldowns[i].Skill, out result.cooldowns[i].skillId, out error)) return false;
        }

        for (int p = 0; p < PlayerSnapshot.HotbarPresetCount; p++)
        {
            var saved = new HotbarPresetSave { skills = new string[PlayerSnapshot.HotbarSize], items = new string[PlayerSnapshot.HotbarSize] };
            for (int i = 0; i < PlayerSnapshot.HotbarSize; i++)
            {
                if (!TryGetId(catalog, snapshot.HotbarPresets[p].Skills[i], out saved.skills[i], out error)) return false;
                if (!TryGetId(catalog, snapshot.HotbarPresets[p].Items[i], out saved.items[i], out error)) return false;
            }
            result.hotbarPresets[p] = saved;
        }

        for (int i = 0; i < snapshot.Quests.Count; i++)
        {
            QuestState quest = snapshot.Quests[i];
            result.quests[i] = new QuestSave
            {
                amounts = (int[])quest.Amounts.Clone(),
                completed = quest.Completed,
                rewardClaimed = quest.RewardClaimed
            };
            if (!TryGetId(catalog, quest.Quest, out result.quests[i].questId, out error)) return false;
        }

        result.townChests = new TownChestSave[snapshot.TownChests.Count];
        for (int c = 0; c < snapshot.TownChests.Count; c++)
        {
            TownChestSnapshot chest = snapshot.TownChests[c];
            var stored = new TownChestSave { key = chest.Key, items = new InventorySlotSave[chest.Items.Length] };
            for (int i = 0; i < chest.Items.Length; i++)
            {
                ItemStack stack = chest.Items[i];
                if (!TryGetId(catalog, stack.Item, out string itemId, out error)) return false;
                stored.items[i] = new InventorySlotSave { itemId = itemId, count = stack.Count, affixes = AffixSave.From(stack.Rolls) };
            }
            result.townChests[c] = stored;
        }

        data = result;
        return true;
    }

    // 불러오기에서 거절될 모양의 파일을 쓰지 않는다
    private static bool ValidHotbarShape(PlayerSnapshot snapshot)
    {
        if (snapshot.HotbarPresets == null || snapshot.HotbarPresets.Length != PlayerSnapshot.HotbarPresetCount ||
            snapshot.ActiveHotbarPreset < 0 || snapshot.ActiveHotbarPreset >= PlayerSnapshot.HotbarPresetCount)
            return false;
        foreach (HotbarPreset preset in snapshot.HotbarPresets)
        {
            if (preset == null || preset.Skills == null || preset.Items == null ||
                preset.Skills.Length != PlayerSnapshot.HotbarSize || preset.Items.Length != PlayerSnapshot.HotbarSize)
                return false;
        }
        return true;
    }

    // ---------- 불러오기 ----------

    // 메인 메뉴·게임 오버의 LOAD GAME. 파일 검사에 더해 저장된 씬이 빌드에 있는지도 확인한다
    public static bool TryLoadSlot(int slot, PlayerSaveCatalog catalog, out PlayerSnapshot snapshot, out string error)
    {
        snapshot = null;
        if (!SaveSlots.IsValidSlot(slot)) { error = "Invalid save slot."; return false; }
        if (!TryRead(SaveSlots.GetPath(slot), catalog, out PlayerSnapshot loaded, out error)) return false;
        if (!Application.CanStreamedLevelBeLoaded(loaded.SceneName))
        {
            error = "Saved scene '" + loaded.SceneName + "' is not in the build.";
            return false;
        }
        snapshot = loaded;
        return true;
    }

    public static bool TryRead(string path, PlayerSaveCatalog catalog, out PlayerSnapshot snapshot, out string error)
    {
        snapshot = null;
        if (!SaveSlots.TryReadFile(path, out string json, out error)) return false;
        if (!TryParse(json, out PlayerSaveData data, out error)) return false;
        return TryRestore(data, catalog, out snapshot, out error);
    }

    // 파일 내용을 모두 검사한 뒤에만 사본을 만든다. 실패하면 snapshot은 null이고 이유를 error에 담는다
    public static bool TryRestore(PlayerSaveData data, PlayerSaveCatalog catalog, out PlayerSnapshot snapshot, out string error)
    {
        error = Build(data, catalog, out snapshot);
        if (error == null) return true;
        snapshot = null;
        return false;
    }

    // 저장 슬롯 버튼(SaveSlotView)에 보여 줄 정보. 파일 전체 검사는 하지 않고 표시에 필요한 값만 읽는다
    public struct SlotSummary
    {
        public string SceneName;
        public DateTime SavedAtLocal;
        public string ClassName;
        public int Level;
        public int Gold;
    }

    // 읽을 수 없는 파일이면 false
    public static bool TryReadSummary(string path, PlayerSaveCatalog catalog, out SlotSummary summary)
    {
        summary = default;
        if (!SaveSlots.TryReadFile(path, out string json, out _) || !TryParse(json, out PlayerSaveData data, out _) ||
            data.format != Format || data.version != CurrentVersion)
            return false;

        DateTime.TryParse(data.savedAtUtc, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTime saved);
        string className = catalog != null && catalog.TryGet(data.classId, out PlayerClassDefinition definition) &&
            !string.IsNullOrEmpty(definition.displayName) ? definition.displayName.ToUpperInvariant() : "";

        summary = new SlotSummary
        {
            SceneName = data.sceneName,
            SavedAtLocal = saved.ToLocalTime(),
            ClassName = className,
            Level = data.level,
            Gold = data.gold
        };
        return true;
    }

    // 짧은 두 줄 설명 (저장 시각 / 클래스와 레벨). 예전 슬롯 글자용
    public static bool TryDescribe(string path, PlayerSaveCatalog catalog, out string summary)
    {
        summary = null;
        if (!TryReadSummary(path, catalog, out SlotSummary slot))
            return false;

        string className = string.IsNullOrEmpty(slot.ClassName) ? "" : slot.ClassName + " ";
        summary = slot.SavedAtLocal.ToString("yyyy-MM-dd  HH:mm", CultureInfo.InvariantCulture) + "\n" + className + "LV " + slot.Level;
        return true;
    }

    // ---------- JSON (Unity JsonUtility) ----------

    private static string ToJson(PlayerSaveData data) => JsonUtility.ToJson(data, true);

    private static bool TryParse(string json, out PlayerSaveData data, out string error)
    {
        data = null;
        error = null;
        try
        {
            data = JsonUtility.FromJson<PlayerSaveData>(json);
        }
        catch (Exception)
        {
            data = null;
        }

        if (data != null) return true;
        error = "The save file is damaged.";
        return false;
    }

    // ---------- 검사 ----------

    // 문제가 없으면 null을 돌려주고 result에 사본을 만든다
    private static string Build(PlayerSaveData data, PlayerSaveCatalog catalog, out PlayerSnapshot result)
    {
        result = null;
        if (catalog == null) return "Save catalog is missing.";
        if (data == null || data.format != Format) return "This is not an AbyssRPG save file.";
        if (data.version != CurrentVersion) return "Unsupported save version " + data.version + " (expected " + CurrentVersion + ").";
        if (string.IsNullOrEmpty(data.sceneName)) return "The save file has no scene.";

        var snapshot = new PlayerSnapshot
        {
            SceneName = data.sceneName,
            EntrySpawnId = data.entrySpawnId ?? "",
            Gold = data.gold,
            Attributes = new[] { data.strength, data.agility, data.vitality, data.wisdom, data.perception },
            AttributePoints = data.attributePoints,
            BookBonuses = BookBonusesOf(data),
            Level = data.level,
            Experience = data.experience,
            SkillPoints = data.skillPoints,
            Health = data.health,
            Mana = data.mana,
            FoodHealthAmount = data.foodHealthAmount,
            FoodHealthTurns = data.foodHealthTurns,
            FoodManaAmount = data.foodManaAmount,
            FoodManaTurns = data.foodManaTurns,
            AthleticsFromDungeon = data.athleticsFromDungeon,
            AthleticsSecondWindUsed = data.athleticsSecondWindUsed,
            AthleticsEscapeCooldown = Mathf.Max(0, data.athleticsEscapeCooldown),
            AthleticsLastPushCooldown = Mathf.Max(0, data.athleticsLastPushCooldown),
            AthleticsSprintTurns = Mathf.Max(0, data.athleticsSprintTurns),
            AthleticsPainTurns = Mathf.Max(0, data.athleticsPainTurns),
            AthleticsPainRecoveredMana = Mathf.Clamp(data.athleticsPainRecoveredMana, 0, 30),
            FamilyKills = ClassBalanceTalents.NormalizeKills(data.familyKills),
            ManaEconomyCount = Mathf.Clamp(data.manaEconomyCount, 0, 2),
            Stats = new PlayStats.Data
            {
                playSeconds = Mathf.Max(0f, data.playSeconds),
                kills = Mathf.Max(0, data.statKills),
                bossKills = Mathf.Max(0, data.statBossKills),
                deaths = Mathf.Max(0, data.statDeaths),
                goldEarned = Mathf.Max(0, data.statGoldEarned),
                questsCompleted = Mathf.Max(0, data.statQuestsCompleted)
            },
            FromSaveFile = true
        };
        DateTime.TryParse(data.savedAtUtc, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out snapshot.SavedAtUtc);

        if (!TryGetOptional(catalog, data.classId, out snapshot.PlayerClass)) return Missing("class", data.classId);
        if (!TryGetOptional(catalog, data.appearanceId, out snapshot.Appearance)) return Missing("appearance", data.appearanceId);

        string problem = CheckCharacter(snapshot)
            ?? ReadInventory(data, catalog, snapshot)
            ?? ReadTownChests(data, catalog, snapshot)
            ?? ReadEquipment(data, catalog, snapshot)
            ?? ReadSkills(data, catalog, snapshot)
            ?? ReadHotbar(data, catalog, snapshot)
            ?? ReadQuests(data, catalog, snapshot);
        if (problem != null) return problem;

        result = snapshot;
        return null;
    }

    // 예전 저장(책 보너스 없음)이나 길이가 다른 배열도 능력치 수만큼 0으로 맞춘다
    private static int[] BookBonusesOf(PlayerSaveData data)
    {
        var result = new int[PlayerSnapshot.AttributeCount];
        if (data.bookBonuses != null)
            for (int i = 0; i < result.Length && i < data.bookBonuses.Length; i++) result[i] = data.bookBonuses[i];
        return result;
    }

    private static string CheckCharacter(PlayerSnapshot snapshot)
    {
        if (snapshot.Gold < 0) return "Gold cannot be negative.";
        foreach (int value in snapshot.Attributes)
        {
            if (value < CharacterAttributes.MinValue || value > CharacterAttributes.MaxValue)
                return "Attributes must be " + CharacterAttributes.MinValue + "-" + CharacterAttributes.MaxValue + ".";
        }
        if (snapshot.AttributePoints < 0 || snapshot.SkillPoints < 0) return "Unspent points cannot be negative.";
        if (snapshot.BookBonuses != null)
            foreach (int bonus in snapshot.BookBonuses)
                if (bonus < 0 || bonus > 999) return "Book attribute bonuses must be 0-999.";
        if (snapshot.Level < 1 || snapshot.Level > PlayerProgression.MaxLevel) return "Level must be 1-" + PlayerProgression.MaxLevel + ".";

        bool maxLevel = snapshot.Level >= PlayerProgression.MaxLevel;
        if (snapshot.Experience < 0 || (maxLevel ? snapshot.Experience != 0 : snapshot.Experience >= PlayerProgression.RequiredXPFor(snapshot.Level)))
            return "Experience does not match the level.";

        // 최대 HP·MP는 능력치와 장비로 다시 계산하므로 여기서는 범위만 본다 (적용할 때 최대값 안으로 맞춘다)
        if (snapshot.Health < 1) return "Saved HP must be above 0.";
        if (snapshot.Mana < 0) return "Saved MP cannot be negative.";

        if (!ValidFoodRecovery(snapshot.FoodHealthAmount, snapshot.FoodHealthTurns) ||
            !ValidFoodRecovery(snapshot.FoodManaAmount, snapshot.FoodManaTurns))
            return "Saved food recovery is out of range.";
        return null;
    }

    // 음식 회복은 회복량과 턴이 함께 있거나 함께 없어야 한다 (예전 파일은 둘 다 0)
    private static bool ValidFoodRecovery(int amount, int turns) =>
        amount >= 0 && amount <= ItemData.MaxRecoveryAmount &&
        turns >= 0 && turns <= ItemData.MaxRecoveryTurns &&
        (amount == 0) == (turns == 0);

    private static string ReadInventory(PlayerSaveData data, PlayerSaveCatalog catalog, PlayerSnapshot snapshot)
    {
        int slotCount = catalog.InventorySlotCount;
        if (slotCount <= 0) return "Save catalog has no Player Inventory reference.";
        if (data.inventory == null || data.inventory.Length != slotCount) return "Inventory must have " + slotCount + " slots.";

        snapshot.Inventory = new ItemStack[slotCount];
        for (int i = 0; i < slotCount; i++)
        {
            InventorySlotSave slot = data.inventory[i];
            if (slot == null || string.IsNullOrEmpty(slot.itemId))
            {
                if (slot != null && slot.count != 0) return "Inventory slot " + (i + 1) + " is empty but has a count.";
                continue;
            }
            if (!catalog.TryGet(slot.itemId, out ItemData item)) return Missing("item", slot.itemId);
            if (slot.count < 1 || slot.count > item.StackLimit)
                return "Inventory slot " + (i + 1) + ": " + item.DisplayName + " x" + slot.count + " is outside 1-" + item.StackLimit + ".";
            snapshot.Inventory[i] = new ItemStack(item, slot.count, AffixSave.ToRolls(slot.affixes));
        }
        return null;
    }

    private static string ReadTownChests(PlayerSaveData data, PlayerSaveCatalog catalog, PlayerSnapshot snapshot)
    {
        if (data.townChests == null) return null;
        var keys = new HashSet<string>();
        foreach (TownChestSave chest in data.townChests)
        {
            if (chest == null || string.IsNullOrEmpty(chest.key) || !chest.key.StartsWith("Town/") ||
                !keys.Add(chest.key) || chest.items == null) return "Invalid town chest data.";
            var items = new ItemStack[chest.items.Length];
            for (int i = 0; i < items.Length; i++)
            {
                InventorySlotSave slot = chest.items[i];
                if (slot == null || !catalog.TryGet(slot.itemId, out ItemData item)) return "Missing town chest item.";
                if (slot.count < 1 || slot.count > item.StackLimit) return "Invalid town chest item count.";
                items[i] = new ItemStack(item, slot.count, AffixSave.ToRolls(slot.affixes));
            }
            snapshot.TownChests.Add(new TownChestSnapshot { Key = chest.key, Items = items });
        }
        return null;
    }

    private static string ReadEquipment(PlayerSaveData data, PlayerSaveCatalog catalog, PlayerSnapshot snapshot)
    {
        if (data.equipment == null || data.equipment.Length != PlayerSnapshot.EquipmentSlotCount)
            return "Equipment must have " + PlayerSnapshot.EquipmentSlotCount + " slots.";

        snapshot.Equipment = new EquipmentItemData[PlayerSnapshot.EquipmentSlotCount];
        for (int i = 0; i < data.equipment.Length; i++)
        {
            if (string.IsNullOrEmpty(data.equipment[i])) continue;
            if (!catalog.TryGet(data.equipment[i], out EquipmentItemData item)) return Missing("equipment", data.equipment[i]);
            var slot = (EquipmentSlot)i;
            if (!EquipmentManager.Fits(item, slot)) return item.itemName + " cannot be equipped in the " + slot + " slot.";
            snapshot.Equipment[i] = item;
        }
        // 예전 파일에는 없다. 없거나 잘못된 칸은 불러올 때 새로 굴린다
        snapshot.EquipmentRolls = new EquipmentRolls[PlayerSnapshot.EquipmentSlotCount];
        for (int i = 0; data.equipmentAffixes != null && i < data.equipmentAffixes.Length && i < snapshot.EquipmentRolls.Length; i++)
            snapshot.EquipmentRolls[i] = AffixSave.ToRolls(data.equipmentAffixes[i]?.affixes);
        return null;
    }

    private static string ReadSkills(PlayerSaveData data, PlayerSaveCatalog catalog, PlayerSnapshot snapshot)
    {
        if (data.learnedSkills == null || data.cooldowns == null) return "The skill list is missing.";

        foreach (string id in data.learnedSkills)
        {
            if (!catalog.TryGet(id, out UISkillData skill)) return Missing("skill", id);
            if (snapshot.LearnedSkills.Contains(skill)) return skill.displayName + " is listed twice.";
            snapshot.LearnedSkills.Add(skill);
        }

        foreach (SkillCooldownSave cooldown in data.cooldowns)
        {
            if (cooldown == null) return "A skill cooldown entry is empty.";
            if (!catalog.TryGet(cooldown.skillId, out UISkillData skill)) return Missing("skill", cooldown.skillId);
            if (!snapshot.LearnedSkills.Contains(skill) || !skill.IsActive) return skill.displayName + " has a cooldown but is not a learned active skill.";
            if (cooldown.turns < 0) return skill.displayName + " has a negative cooldown.";
            if (snapshot.Cooldowns.Exists(entry => entry.Skill == skill)) return skill.displayName + " has two cooldowns.";
            // 스킬 데이터의 대기 턴이 줄었으면 지금 값까지만 남긴다
            int turns = Mathf.Min(cooldown.turns, skill.cooldownTurns);
            if (turns > 0) snapshot.Cooldowns.Add(new SkillCooldown(skill, turns));
        }
        return null;
    }

    private static string ReadHotbar(PlayerSaveData data, PlayerSaveCatalog catalog, PlayerSnapshot snapshot)
    {
        // JsonUtility는 없는 배열을 null로 두고, 비어 있는 배열은 []로 쓴다. 둘 다 '값 없음'으로 본다
        bool hasPresets = data.hotbarPresets != null && data.hotbarPresets.Length > 0;
        bool hasOldHotbar = (data.hotbarSkills != null && data.hotbarSkills.Length > 0) || (data.hotbarItems != null && data.hotbarItems.Length > 0);

        // 예전 파일: 핫바 1벌을 프리셋 1로 옮긴다. 프리셋 2·3은 빈 칸으로 시작한다
        if (!hasPresets)
        {
            if (data.activeHotbarPreset != 0) return "The active hotbar preset does not exist in this save.";
            return ReadHotbarPreset(data.hotbarSkills, data.hotbarItems, snapshot.HotbarPresets[0], 1, catalog, snapshot);
        }

        if (hasOldHotbar) return "The save file has both the old hotbar and hotbar presets.";
        if (data.hotbarPresets.Length != PlayerSnapshot.HotbarPresetCount) return "The hotbar must have " + PlayerSnapshot.HotbarPresetCount + " presets.";
        if (data.activeHotbarPreset < 0 || data.activeHotbarPreset >= PlayerSnapshot.HotbarPresetCount) return "The active hotbar preset is out of range.";
        snapshot.ActiveHotbarPreset = data.activeHotbarPreset;

        for (int p = 0; p < PlayerSnapshot.HotbarPresetCount; p++)
        {
            HotbarPresetSave saved = data.hotbarPresets[p];
            if (saved == null) return "Hotbar preset " + (p + 1) + " is empty.";
            string problem = ReadHotbarPreset(saved.skills, saved.items, snapshot.HotbarPresets[p], p + 1, catalog, snapshot);
            if (problem != null) return problem;
        }
        return null;
    }

    // 프리셋 하나의 9칸을 검사하고 target에 넣는다. 고르지 않은 프리셋도 같은 규칙이다 (수량 0인 아이템 칸은 허용한다)
    private static string ReadHotbarPreset(string[] skills, string[] items, HotbarPreset target, int number, PlayerSaveCatalog catalog, PlayerSnapshot snapshot)
    {
        string label = "Hotbar preset " + number + " ";
        if (skills == null || items == null || skills.Length != PlayerSnapshot.HotbarSize || items.Length != PlayerSnapshot.HotbarSize)
            return label + "must have " + PlayerSnapshot.HotbarSize + " slots.";

        for (int i = 0; i < PlayerSnapshot.HotbarSize; i++)
        {
            string skillId = skills[i];
            string itemId = items[i];
            if (!string.IsNullOrEmpty(skillId) && !string.IsNullOrEmpty(itemId)) return label + "slot " + (i + 1) + " has both a skill and an item.";

            if (!string.IsNullOrEmpty(skillId))
            {
                if (!catalog.TryGet(skillId, out UISkillData skill)) return Missing("skill", skillId);
                if (!snapshot.LearnedSkills.Contains(skill) || !skill.IsActive) return label + "slot " + (i + 1) + ": " + skill.displayName + " is not a learned active skill.";
                target.Skills[i] = skill;
            }
            if (!string.IsNullOrEmpty(itemId))
            {
                if (!catalog.TryGet(itemId, out ItemData item)) return Missing("item", itemId);
                if (!item.CanUse) return label + "slot " + (i + 1) + ": " + item.DisplayName + " cannot be used from the hotbar.";
                target.Items[i] = item;
            }
        }
        return null;
    }

    private static string ReadQuests(PlayerSaveData data, PlayerSaveCatalog catalog, PlayerSnapshot snapshot)
    {
        if (data.quests == null) return "The quest list is missing.";

        foreach (QuestSave saved in data.quests)
        {
            if (saved == null) return "A quest entry is empty.";
            if (!catalog.TryGet(saved.questId, out QuestData quest)) return Missing("quest", saved.questId);
            if (snapshot.Quests.Exists(state => SameQuest(state.Quest, quest))) return quest.displayName + " is listed twice.";
            if (saved.amounts == null || saved.amounts.Length != quest.objectives.Length) return quest.displayName + ": objective count does not match.";

            bool allDone = true;
            for (int i = 0; i < saved.amounts.Length; i++)
            {
                int required = quest.objectives[i].requiredAmount;
                if (saved.amounts[i] < 0 || saved.amounts[i] > required) return quest.displayName + ": objective progress is out of range.";
                allDone &= saved.amounts[i] >= required;
            }

            // QuestLog는 목표를 다 채우는 순간 완료로 바꾸고, 완료한 퀘스트만 보상을 받는다
            if (saved.completed != allDone) return quest.displayName + ": completion does not match the objectives.";
            if (saved.rewardClaimed && !saved.completed) return quest.displayName + ": reward claimed before completion.";

            snapshot.Quests.Add(new QuestState
            {
                Quest = quest,
                Amounts = (int[])saved.amounts.Clone(),
                Completed = saved.completed,
                RewardClaimed = saved.rewardClaimed
            });
        }
        return null;
    }

    // ---------- ID 도우미 ----------

    // 비어 있는 칸(null)은 빈 문자열. 목록에 없는 에셋이면 false
    private static bool TryGetId(PlayerSaveCatalog catalog, ScriptableObject asset, out string id, out string error)
    {
        error = null;
        id = "";
        if (asset == null) return true;
        if (catalog.TryGetId(asset, out id)) return true;

        string label = asset is ItemData item ? item.DisplayName : asset.GetType().Name;
        error = label + " is not in the save catalog (AbyssRPG > Save > Rebuild Player Save Catalog).";
        return false;
    }

    // 빈 ID는 '없음'으로 받아들이고, 적혀 있는데 찾지 못하면 false
    private static bool TryGetOptional<T>(PlayerSaveCatalog catalog, string id, out T asset) where T : ScriptableObject
    {
        asset = null;
        return string.IsNullOrEmpty(id) || catalog.TryGet(id, out asset);
    }

    private static bool SameQuest(QuestData a, QuestData b) =>
        a == b || (!string.IsNullOrEmpty(a.questId) && a.questId == b.questId);

    private static string Missing(string kind, string id) =>
        "Missing " + kind + " '" + id + "' (not in the save catalog).";
}

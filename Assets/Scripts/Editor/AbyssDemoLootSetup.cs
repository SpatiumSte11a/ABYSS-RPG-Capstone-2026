#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using Abyss.UI;
using UnityEditor;
using UnityEngine;

// Local editor-only configuration. Does not touch GitHub, room prefabs or dungeon scenes.
// Preview first; Apply modifies only Assets/Prefabs/Player/Player.prefab.
public static class AbyssDemoLootSetup
{
    private const string PlayerPrefab = "Assets/Prefabs/Player/Player.prefab";
    private const string PropRoot = "Assets/Data/PropTiles/";
    private const string ItemsRoot = "Assets/GameData/Items/";

    private static readonly string[] Foods =
    {
        "Apple", "Avocado", "Banana", "Chicken", "Egg", "Grapes", "Pear",
        "Pineapple", "PorkChop", "Ribs", "RoastBeef", "ShankCut", "Steak", "Watermelon"
    };

    private static readonly (SkillClass klass, string folder, string[] slots)[] Classes =
    {
        (SkillClass.Warrior, "Warrior", new[] { "WarriorArmor", "WarriorBoots", "WarriorHelmet" }),
        (SkillClass.Mage, "Mage", new[] { "MageRobe", "MageBoots", "MageHelmet" }),
        (SkillClass.Archer, "Archer", new[] { "ArcherArmor", "ArcherBoots", "ArcherHelmet" }),
        (SkillClass.Rogue, "Rogue", new[] { "RogueArmor", "RogueBoots", "RogueHelmet" })
    };

    [MenuItem("Tools/ABYSS RPG/Loot/1. Preview Demo Loot (no changes)")]
    private static void Preview()
    {
        List<string> missing = CheckAssets();
        GameObject player = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab);
        PlayerPropInteractor interactor = player != null ? player.GetComponent<PlayerPropInteractor>() : null;
        int oldEntries = 0;
        if (interactor != null)
        {
            SerializedObject serialized = new SerializedObject(interactor);
            SerializedProperty existing = serialized.FindProperty("chestLoot");
            oldEntries = existing != null ? existing.arraySize : -1;
        }
        else
            missing.Add("Player.prefab is missing a working PlayerPropInteractor component.");

        string summary =
            "ABYSS DEMO LOOT — PREVIEW (NO FILES CHANGED)\n" +
            "Player prefab: " + PlayerPrefab + "\n" +
            "Existing chestLoot entries: " + oldEntries + "\n" +
            "Expected: 3 chests, 4 barrel types, 5 box types, 14 foods, 24 class armor pieces, 6 potion entries.\n" +
            "Chest01: food 100%, HP20 35%, MP20 25%.\n" +
            "Chest02: HP20 100%, food 50%, MP20 40%, bronze class gear 10%.\n" +
            "Chest03: HP50 100%, food 70%, MP50 60%, silver class gear 25%.\n" +
            "Barrels: 20% for 2-8 Gold. Boxes: 15% for 1 food.\n" +
            (missing.Count == 0 ? "All referenced assets were found." : "MISSING:\n" + string.Join("\n", missing));

        Debug.Log(summary);
        EditorUtility.DisplayDialog("ABYSS demo loot: preview",
            missing.Count == 0 ? "All references found. Check the Console for the exact tables.\nNo files changed."
                : $"Found {missing.Count} missing references. See Console. Do NOT Apply until fixed.", "OK");
    }

    [MenuItem("Tools/ABYSS RPG/Loot/2. Apply Demo Loot to Player Prefab")]
    private static void Apply()
    {
        List<string> missing = CheckAssets();
        if (missing.Count > 0)
        {
            Debug.LogError("[ABYSS Loot] Missing assets:\n" + string.Join("\n", missing));
            EditorUtility.DisplayDialog("ABYSS Loot", "Missing loot assets. Run Preview and see Console.", "OK");
            return;
        }

        GameObject root = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab);
        PlayerPropInteractor current = root != null ? root.GetComponent<PlayerPropInteractor>() : null;
        if (current == null)
        {
            Debug.LogError("[ABYSS Loot] Player prefab is missing PlayerPropInteractor: " + PlayerPrefab);
            return;
        }

        SerializedObject initial = new SerializedObject(current);
        int existingCount = initial.FindProperty("chestLoot")?.arraySize ?? -1;
        if (!EditorUtility.DisplayDialog("ABYSS demo loot",
            $"Configure loot tables on {PlayerPrefab}?\n\n" +
            $"Existing chestLoot entries: {existingCount} (these will be replaced by 6 potion rules).\n" +
            "Food/gear pools and barrel/box rules will also be configured.\n\n" +
            "Only Player.prefab will be changed. A backup is created outside the Unity project.",
            "Apply", "Cancel")) return;

        string projectDir = Directory.GetParent(Application.dataPath).FullName;
        string localPrefab = Path.Combine(projectDir, PlayerPrefab.Replace('/', Path.DirectorySeparatorChar));
        string backupDir = Path.Combine(Application.persistentDataPath, "ABYSS_LootBackups", "DemoLoot_" + DateTime.Now.ToString("yyyyMMdd_HHmmss"));
        Directory.CreateDirectory(backupDir);
        string backupFile = Path.Combine(backupDir, "Player.prefab");
        File.Copy(localPrefab, backupFile, true);

        GameObject prefabContents = null;
        try
        {
            prefabContents = PrefabUtility.LoadPrefabContents(PlayerPrefab);
            PlayerPropInteractor component = prefabContents.GetComponent<PlayerPropInteractor>();
            if (component == null) throw new InvalidOperationException("PlayerPropInteractor not found in loaded Player.prefab");

            SerializedObject serialized = new SerializedObject(component);
            SetObject(serialized, "chest01", LoadProp(1));
            SetObject(serialized, "chest02", LoadProp(2));
            SetObject(serialized, "chest03", LoadProp(3));

            SetArray(serialized, "foodPool", LoadFood());
            SetArray(serialized, "barrelTiles", LoadPropRange("Barrel", 4));
            SetArray(serialized, "boxTiles", LoadPropRange("Box", 5));

            SetFloat(serialized, "chest01FoodChance", 1f);
            SetFloat(serialized, "chest02FoodChance", .50f);
            SetFloat(serialized, "chest02BronzeChance", .10f);
            SetFloat(serialized, "chest03FoodChance", .70f);
            SetFloat(serialized, "chest03SilverChance", .25f);
            SetFloat(serialized, "barrelGoldChance", .20f);
            SetFloat(serialized, "boxFoodChance", .15f);
            SetInt(serialized, "barrelGoldMin", 2);
            SetInt(serialized, "barrelGoldMax", 8);

            SerializedProperty classGear = Require(serialized, "classEquipment");
            classGear.arraySize = Classes.Length;
            for (int i = 0; i < Classes.Length; i++)
            {
                var klass = Classes[i];
                SerializedProperty entry = classGear.GetArrayElementAtIndex(i);
                entry.FindPropertyRelative("classId").enumValueIndex = (int)klass.klass;
                SetArray(entry.FindPropertyRelative("bronze"), LoadGear(klass.folder, klass.slots, "Bronze"));
                SetArray(entry.FindPropertyRelative("silver"), LoadGear(klass.folder, klass.slots, "Silver"));
            }

            // Potion entries use the original chestLoot design. Food and class gear
            // are separate one-per-chest rolls in the updated runtime component.
            var rules = new (PropTile chest, ItemData potion, float chance)[]
            {
                (LoadProp(1), LoadPotion("HealthPotion20"), .35f),
                (LoadProp(1), LoadPotion("ManaPotion20"), .25f),
                (LoadProp(2), LoadPotion("HealthPotion20"), 1f),
                (LoadProp(2), LoadPotion("ManaPotion20"), .40f),
                (LoadProp(3), LoadPotion("HealthPotion50"), 1f),
                (LoadProp(3), LoadPotion("ManaPotion50"), .60f)
            };
            SerializedProperty chestLoot = Require(serialized, "chestLoot");
            chestLoot.arraySize = rules.Length;
            for (int i = 0; i < rules.Length; i++)
            {
                SerializedProperty entry = chestLoot.GetArrayElementAtIndex(i);
                entry.FindPropertyRelative("chest").objectReferenceValue = rules[i].chest;
                entry.FindPropertyRelative("item").objectReferenceValue = rules[i].potion;
                entry.FindPropertyRelative("count").intValue = 1;
                entry.FindPropertyRelative("probability").floatValue = rules[i].chance;
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(prefabContents, PlayerPrefab);
            AssetDatabase.SaveAssets();
            Debug.Log("[ABYSS Loot] Configured Player.prefab successfully. Backup: " + backupFile);
            EditorUtility.DisplayDialog("ABYSS demo loot", "Configured Player.prefab.\n\nBackup saved outside Assets:\n" + backupFile, "OK");
        }
        catch (Exception ex)
        {
            Debug.LogError("[ABYSS Loot] Failed; check Player.prefab and restore from backup if needed. " + ex);
            EditorUtility.DisplayDialog("ABYSS demo loot failed", ex.Message + "\n\nBackup: " + backupFile, "OK");
        }
        finally
        {
            if (prefabContents != null) PrefabUtility.UnloadPrefabContents(prefabContents);
        }
    }

    // Safe balance adjustment: updates only two percentages, preserving all chest data.
    [MenuItem("Tools/ABYSS RPG/Loot/3. Update Barrel and Box Chances (20% / 15%)")]
    private static void UpdateBreakableChancesOnly()
    {
        GameObject player = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab);
        PlayerPropInteractor interactor = player != null ? player.GetComponent<PlayerPropInteractor>() : null;
        if (interactor == null)
        {
            EditorUtility.DisplayDialog("ABYSS loot", "Player.prefab / PlayerPropInteractor was not found.", "OK");
            return;
        }

        SerializedObject before = new SerializedObject(interactor);
        SerializedProperty currentBarrel = before.FindProperty("barrelGoldChance");
        SerializedProperty currentBox = before.FindProperty("boxFoodChance");
        if (currentBarrel == null || currentBox == null)
        {
            EditorUtility.DisplayDialog("ABYSS loot", "Missing loot rate fields. Keep the installed demo PlayerPropInteractor.cs.", "OK");
            return;
        }

        if (!EditorUtility.DisplayDialog("ABYSS loot balance",
            "Update only the drop chances on Player.prefab?\n\n" +
            $"Barrels: {currentBarrel.floatValue * 100f:0.#}% -> 20% (2-8 Gold)\n" +
            $"Boxes: {currentBox.floatValue * 100f:0.#}% -> 15% (1 random food)\n\n" +
            "Chest loot tables, class items, and all other settings will stay unchanged.",
            "Update", "Cancel")) return;

        string projectDir = Directory.GetParent(Application.dataPath).FullName;
        string localPrefab = Path.Combine(projectDir, PlayerPrefab.Replace('/', Path.DirectorySeparatorChar));
        string backupDir = Path.Combine(Application.persistentDataPath, "ABYSS_LootBackups",
            "Rates_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff"));
        Directory.CreateDirectory(backupDir);
        string backupFile = Path.Combine(backupDir, "Player.prefab");
        File.Copy(localPrefab, backupFile, true);

        GameObject prefabContents = null;
        try
        {
            prefabContents = PrefabUtility.LoadPrefabContents(PlayerPrefab);
            PlayerPropInteractor target = prefabContents.GetComponent<PlayerPropInteractor>();
            if (target == null) throw new InvalidOperationException("PlayerPropInteractor not found.");
            SerializedObject serialized = new SerializedObject(target);
            SetFloat(serialized, "barrelGoldChance", .20f);
            SetFloat(serialized, "boxFoodChance", .15f);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(prefabContents, PlayerPrefab);
            AssetDatabase.SaveAssets();
            Debug.Log("[ABYSS Loot] Barrel chance = 20%; Box chance = 15%. Backup: " + backupFile);
            EditorUtility.DisplayDialog("ABYSS loot",
                "Updated drop chances on Player.prefab.\nNo chest loot settings changed.\nBackup:\n" + backupFile, "OK");
        }
        catch (Exception ex)
        {
            Debug.LogError("[ABYSS Loot] Drop chance update failed. Backup: " + backupFile + "\n" + ex);
            EditorUtility.DisplayDialog("ABYSS loot failed", ex.Message + "\nBackup: " + backupFile, "OK");
        }
        finally
        {
            if (prefabContents != null) PrefabUtility.UnloadPrefabContents(prefabContents);
        }
    }

    private static List<string> CheckAssets()
    {
        var missing = new List<string>();
        if (AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab) == null)
            missing.Add(PlayerPrefab);
        for (int i = 1; i <= 3; i++)
            Check<PropTile>(PropRoot + $"Chest{i:00}_PropTile.asset", missing);
        for (int i = 1; i <= 4; i++)
            Check<PropTile>(PropRoot + $"Barrel{i:00}_PropTile.asset", missing);
        for (int i = 1; i <= 5; i++)
            Check<PropTile>(PropRoot + $"Box{i:00}_PropTile.asset", missing);
        foreach (string food in Foods)
            Check<ItemData>(ItemsRoot + $"Food/{food}.asset", missing);
        foreach (string potion in new[] { "HealthPotion20", "HealthPotion50", "ManaPotion20", "ManaPotion50" })
            Check<ItemData>(ItemsRoot + $"Potions/{potion}.asset", missing);
        foreach (var klass in Classes)
            foreach (string slot in klass.slots)
                foreach (string quality in new[] { "Bronze", "Silver" })
                    Check<ItemData>(ItemsRoot + $"ClassEquipment/{klass.folder}/{slot}_{quality}.asset", missing);
        return missing;
    }

    private static void Check<T>(string path, List<string> missing) where T : UnityEngine.Object
    {
        if (AssetDatabase.LoadAssetAtPath<T>(path) == null) missing.Add(path);
    }

    private static PropTile LoadProp(int index) =>
        AssetDatabase.LoadAssetAtPath<PropTile>(PropRoot + $"Chest{index:00}_PropTile.asset");

    private static PropTile[] LoadPropRange(string prefix, int count)
    {
        PropTile[] result = new PropTile[count];
        for (int i = 1; i <= count; i++)
            result[i - 1] = AssetDatabase.LoadAssetAtPath<PropTile>(PropRoot + $"{prefix}{i:00}_PropTile.asset");
        return result;
    }

    private static ItemData LoadPotion(string name) =>
        AssetDatabase.LoadAssetAtPath<ItemData>(ItemsRoot + $"Potions/{name}.asset");

    private static ItemData[] LoadFood()
    {
        ItemData[] result = new ItemData[Foods.Length];
        for (int i = 0; i < Foods.Length; i++)
            result[i] = AssetDatabase.LoadAssetAtPath<ItemData>(ItemsRoot + $"Food/{Foods[i]}.asset");
        return result;
    }

    private static ItemData[] LoadGear(string folder, string[] slots, string quality)
    {
        ItemData[] result = new ItemData[slots.Length];
        for (int i = 0; i < slots.Length; i++)
            result[i] = AssetDatabase.LoadAssetAtPath<ItemData>(ItemsRoot + $"ClassEquipment/{folder}/{slots[i]}_{quality}.asset");
        return result;
    }

    private static SerializedProperty Require(SerializedObject serialized, string property)
    {
        SerializedProperty found = serialized.FindProperty(property);
        if (found == null) throw new InvalidOperationException($"Missing serialized field: {property}. Is PlayerPropInteractor.cs updated?");
        return found;
    }

    private static void SetObject(SerializedObject source, string name, UnityEngine.Object value) =>
        Require(source, name).objectReferenceValue = value;

    private static void SetFloat(SerializedObject source, string name, float value) =>
        Require(source, name).floatValue = value;

    private static void SetInt(SerializedObject source, string name, int value) =>
        Require(source, name).intValue = value;

    private static void SetArray<T>(SerializedObject source, string name, T[] values) where T : UnityEngine.Object =>
        SetArray(Require(source, name), values);

    private static void SetArray<T>(SerializedProperty prop, T[] values) where T : UnityEngine.Object
    {
        if (prop == null) throw new InvalidOperationException("A loot array field was not found.");
        prop.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++)
            prop.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
    }
}
#endif

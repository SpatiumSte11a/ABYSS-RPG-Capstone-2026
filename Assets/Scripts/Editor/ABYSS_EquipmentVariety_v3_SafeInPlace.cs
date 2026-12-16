// ABYSS RPG — one-time Equipment Variety v3 operation (Editor only).
// Does NOT replace or create ItemData, EquipmentItemData, scene, prefab, or .meta files.
// Existing EquipmentItemData objects are updated in place; all Unity GUIDs are preserved.
// Backup is made OUTSIDE the Unity project BEFORE changing any asset.
// This file may be removed after the gameplay test and check-in.

#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEngine;

public static class ABYSS_EquipmentVarietyV3
{
    private const string EquipmentRoot = "Assets/GameData/Equipment/";
    private const string ItemRoot = "Assets/GameData/Items/";
    private const string ClassesRoot = "Assets/Data/PlayerClasses/";
    private const string BackupMarker = "ABYSS_EQUIPMENT_VARIETY_V3_BACKUP.txt";
    private const int ExpectedCount = 112;

    // Relative equipment asset path | baseDamage | attackRange | armor | accuracyBonus |
    // critChanceBonus | dodgeBonus | armorPenetrationBonus | blockChanceBonus |
    // bonusAttribute (or -) | attributeBonus | canBlock (0/1).
    // All 112 explicitly named: skips all other assets, including hidden/private copies.
    private static readonly string[] Profiles =
    {
            "Weapons/Sword_Bronze|12|1|0|0|0|0|0|0|-|0|0",
            "Weapons/Sword_Silver|15|1|0|6|0|0|0|0|-|0|0",
            "Weapons/Sword_Gold|18|1|0|0|5|0|0|0|STR|1|0",
            "Weapons/Sword_Emerald|17|1|0|0|0|3|0|0|-|0|0",
            "Weapons/Sword_Diamond|25|1|0|0|0|0|12|0|-|0|0",
            "Weapons/Sword_Adamantite|31|1|0|0|0|0|0|6|-|0|1",
            "Weapons/Sword_Arcanite|27|1|0|4|3|0|0|3|STR|1|1",
            "Weapons/Dagger_Bronze|12|1|0|0|0|0|0|0|-|0|0",
            "Weapons/Dagger_Silver|14|1|0|7|0|0|0|0|-|0|0",
            "Weapons/Dagger_Gold|16|1|0|0|7|0|0|0|-|0|0",
            "Weapons/Dagger_Emerald|15|1|0|0|0|5|0|0|AGI|1|0",
            "Weapons/Dagger_Diamond|22|1|0|0|0|0|13|0|-|0|0",
            "Weapons/Dagger_Adamantite|27|1|0|0|2|0|0|0|-|0|0",
            "Weapons/Dagger_Arcanite|24|1|0|0|5|0|6|0|-|0|0",
            "Weapons/Bow_Bronze|12|4|0|0|0|0|0|0|-|0|0",
            "Weapons/Bow_Silver|15|4|0|7|0|0|0|0|-|0|0",
            "Weapons/Bow_Gold|18|4|0|0|6|0|0|0|-|0|0",
            "Weapons/Bow_Emerald|16|5|0|0|0|2|0|0|PER|1|0",
            "Weapons/Bow_Diamond|23|4|0|0|0|0|12|0|-|0|0",
            "Weapons/Bow_Adamantite|31|3|0|0|0|0|0|0|-|0|0",
            "Weapons/Bow_Arcanite|25|5|0|0|3|0|5|0|-|0|0",
            "Weapons/Staff_Bronze|10|3|0|0|0|0|0|0|-|0|0",
            "Weapons/Staff_Silver|13|3|0|6|0|0|0|0|-|0|0",
            "Weapons/Staff_Gold|16|3|0|0|5|0|0|0|-|0|0",
            "Weapons/Staff_Emerald|15|4|0|0|0|2|0|0|-|0|0",
            "Weapons/Staff_Diamond|22|3|0|0|0|0|0|0|WIS|1|0",
            "Weapons/Staff_Adamantite|29|2|0|0|0|0|0|0|-|0|0",
            "Weapons/Staff_Arcanite|24|4|0|0|3|0|0|0|WIS|1|0",
            "ClassEquipment/Warrior/WarriorArmor_Bronze|0|1|4|0|0|0|0|0|-|0|0",
            "ClassEquipment/Warrior/WarriorArmor_Silver|0|1|6|2|0|0|0|0|-|0|0",
            "ClassEquipment/Warrior/WarriorArmor_Gold|0|1|7|0|2|0|0|0|-|0|0",
            "ClassEquipment/Warrior/WarriorArmor_Emerald|0|1|8|0|0|2|0|0|-|0|0",
            "ClassEquipment/Warrior/WarriorArmor_Diamond|0|1|12|0|0|0|4|0|-|0|0",
            "ClassEquipment/Warrior/WarriorArmor_Adamantite|0|1|20|0|0|0|0|0|-|0|0",
            "ClassEquipment/Warrior/WarriorArmor_Arcanite|0|1|15|0|0|0|0|4|VIT|1|0",
            "ClassEquipment/Warrior/WarriorHelmet_Bronze|0|1|2|0|0|0|0|0|-|0|0",
            "ClassEquipment/Warrior/WarriorHelmet_Silver|0|1|3|2|0|0|0|0|-|0|0",
            "ClassEquipment/Warrior/WarriorHelmet_Gold|0|1|3|0|2|0|0|0|-|0|0",
            "ClassEquipment/Warrior/WarriorHelmet_Emerald|0|1|4|0|0|2|0|0|-|0|0",
            "ClassEquipment/Warrior/WarriorHelmet_Diamond|0|1|6|0|0|0|3|0|-|0|0",
            "ClassEquipment/Warrior/WarriorHelmet_Adamantite|0|1|10|0|0|0|0|0|-|0|0",
            "ClassEquipment/Warrior/WarriorHelmet_Arcanite|0|1|8|0|0|0|0|3|-|0|0",
            "ClassEquipment/Warrior/WarriorBoots_Bronze|0|1|1|0|0|0|0|0|-|0|0",
            "ClassEquipment/Warrior/WarriorBoots_Silver|0|1|2|1|0|0|0|0|-|0|0",
            "ClassEquipment/Warrior/WarriorBoots_Gold|0|1|2|0|1|0|0|0|-|0|0",
            "ClassEquipment/Warrior/WarriorBoots_Emerald|0|1|2|0|0|3|0|0|-|0|0",
            "ClassEquipment/Warrior/WarriorBoots_Diamond|0|1|4|0|0|0|2|0|-|0|0",
            "ClassEquipment/Warrior/WarriorBoots_Adamantite|0|1|6|0|0|0|0|0|-|0|0",
            "ClassEquipment/Warrior/WarriorBoots_Arcanite|0|1|4|0|0|3|0|0|-|0|0",
            "ClassEquipment/Archer/ArcherArmor_Bronze|0|1|2|0|0|0|0|0|-|0|0",
            "ClassEquipment/Archer/ArcherArmor_Silver|0|1|3|4|0|0|0|0|-|0|0",
            "ClassEquipment/Archer/ArcherArmor_Gold|0|1|3|0|3|0|0|0|-|0|0",
            "ClassEquipment/Archer/ArcherArmor_Emerald|0|1|4|0|0|3|0|0|-|0|0",
            "ClassEquipment/Archer/ArcherArmor_Diamond|0|1|6|0|0|0|4|0|-|0|0",
            "ClassEquipment/Archer/ArcherArmor_Adamantite|0|1|9|0|0|0|0|0|-|0|0",
            "ClassEquipment/Archer/ArcherArmor_Arcanite|0|1|7|3|2|0|0|0|-|0|0",
            "ClassEquipment/Archer/ArcherHelmet_Bronze|0|1|1|0|0|0|0|0|-|0|0",
            "ClassEquipment/Archer/ArcherHelmet_Silver|0|1|2|4|0|0|0|0|-|0|0",
            "ClassEquipment/Archer/ArcherHelmet_Gold|0|1|2|0|3|0|0|0|-|0|0",
            "ClassEquipment/Archer/ArcherHelmet_Emerald|0|1|3|0|0|2|0|0|-|0|0",
            "ClassEquipment/Archer/ArcherHelmet_Diamond|0|1|4|0|0|0|3|0|-|0|0",
            "ClassEquipment/Archer/ArcherHelmet_Adamantite|0|1|6|0|0|0|0|0|-|0|0",
            "ClassEquipment/Archer/ArcherHelmet_Arcanite|0|1|5|2|0|0|0|0|PER|1|0",
            "ClassEquipment/Archer/ArcherBoots_Bronze|0|1|1|0|0|0|0|0|-|0|0",
            "ClassEquipment/Archer/ArcherBoots_Silver|0|1|1|3|0|0|0|0|-|0|0",
            "ClassEquipment/Archer/ArcherBoots_Gold|0|1|2|0|2|0|0|0|-|0|0",
            "ClassEquipment/Archer/ArcherBoots_Emerald|0|1|2|0|0|5|0|0|-|0|0",
            "ClassEquipment/Archer/ArcherBoots_Diamond|0|1|3|0|0|0|2|0|-|0|0",
            "ClassEquipment/Archer/ArcherBoots_Adamantite|0|1|5|0|0|0|0|0|-|0|0",
            "ClassEquipment/Archer/ArcherBoots_Arcanite|0|1|4|0|0|4|0|0|-|0|0",
            "ClassEquipment/Rogue/RogueArmor_Bronze|0|1|2|0|0|0|0|0|-|0|0",
            "ClassEquipment/Rogue/RogueArmor_Silver|0|1|3|3|0|0|0|0|-|0|0",
            "ClassEquipment/Rogue/RogueArmor_Gold|0|1|3|0|3|0|0|0|-|0|0",
            "ClassEquipment/Rogue/RogueArmor_Emerald|0|1|3|0|0|4|0|0|-|0|0",
            "ClassEquipment/Rogue/RogueArmor_Diamond|0|1|5|0|0|0|5|0|-|0|0",
            "ClassEquipment/Rogue/RogueArmor_Adamantite|0|1|8|0|0|0|0|0|-|0|0",
            "ClassEquipment/Rogue/RogueArmor_Arcanite|0|1|6|0|2|3|0|0|-|0|0",
            "ClassEquipment/Rogue/RogueHelmet_Bronze|0|1|1|0|0|0|0|0|-|0|0",
            "ClassEquipment/Rogue/RogueHelmet_Silver|0|1|2|3|0|0|0|0|-|0|0",
            "ClassEquipment/Rogue/RogueHelmet_Gold|0|1|2|0|3|0|0|0|-|0|0",
            "ClassEquipment/Rogue/RogueHelmet_Emerald|0|1|2|0|0|3|0|0|-|0|0",
            "ClassEquipment/Rogue/RogueHelmet_Diamond|0|1|4|0|0|0|3|0|-|0|0",
            "ClassEquipment/Rogue/RogueHelmet_Adamantite|0|1|6|0|0|0|0|0|-|0|0",
            "ClassEquipment/Rogue/RogueHelmet_Arcanite|0|1|5|0|3|0|0|0|-|0|0",
            "ClassEquipment/Rogue/RogueBoots_Bronze|0|1|1|0|0|0|0|0|-|0|0",
            "ClassEquipment/Rogue/RogueBoots_Silver|0|1|1|2|0|0|0|0|-|0|0",
            "ClassEquipment/Rogue/RogueBoots_Gold|0|1|1|0|3|0|0|0|AGI|1|0",
            "ClassEquipment/Rogue/RogueBoots_Emerald|0|1|1|0|0|5|0|0|-|0|0",
            "ClassEquipment/Rogue/RogueBoots_Diamond|0|1|2|0|0|0|2|0|-|0|0",
            "ClassEquipment/Rogue/RogueBoots_Adamantite|0|1|4|0|0|0|0|0|-|0|0",
            "ClassEquipment/Rogue/RogueBoots_Arcanite|0|1|3|0|0|4|0|0|-|0|0",
            "ClassEquipment/Mage/MageRobe_Bronze|0|1|1|0|0|0|0|0|-|0|0",
            "ClassEquipment/Mage/MageRobe_Silver|0|1|2|3|0|0|0|0|-|0|0",
            "ClassEquipment/Mage/MageRobe_Gold|0|1|2|0|3|0|0|0|-|0|0",
            "ClassEquipment/Mage/MageRobe_Emerald|0|1|3|0|0|2|0|0|-|0|0",
            "ClassEquipment/Mage/MageRobe_Diamond|0|1|4|0|0|0|0|0|WIS|1|0",
            "ClassEquipment/Mage/MageRobe_Adamantite|0|1|7|0|0|0|0|0|-|0|0",
            "ClassEquipment/Mage/MageRobe_Arcanite|0|1|5|0|3|0|0|0|WIS|1|0",
            "ClassEquipment/Mage/MageHelmet_Bronze|0|1|1|0|0|0|0|0|-|0|0",
            "ClassEquipment/Mage/MageHelmet_Silver|0|1|1|3|0|0|0|0|-|0|0",
            "ClassEquipment/Mage/MageHelmet_Gold|0|1|2|0|2|0|0|0|-|0|0",
            "ClassEquipment/Mage/MageHelmet_Emerald|0|1|2|0|0|2|0|0|-|0|0",
            "ClassEquipment/Mage/MageHelmet_Diamond|0|1|3|0|0|0|0|0|-|0|0",
            "ClassEquipment/Mage/MageHelmet_Adamantite|0|1|5|0|0|0|0|0|-|0|0",
            "ClassEquipment/Mage/MageHelmet_Arcanite|0|1|4|0|2|0|0|0|-|0|0",
            "ClassEquipment/Mage/MageBoots_Bronze|0|1|1|0|0|0|0|0|-|0|0",
            "ClassEquipment/Mage/MageBoots_Silver|0|1|1|2|0|0|0|0|-|0|0",
            "ClassEquipment/Mage/MageBoots_Gold|0|1|1|0|2|0|0|0|-|0|0",
            "ClassEquipment/Mage/MageBoots_Emerald|0|1|1|0|0|3|0|0|-|0|0",
            "ClassEquipment/Mage/MageBoots_Diamond|0|1|2|0|0|0|0|0|-|0|0",
            "ClassEquipment/Mage/MageBoots_Adamantite|0|1|3|0|0|0|0|0|-|0|0",
            "ClassEquipment/Mage/MageBoots_Arcanite|0|1|2|0|0|2|0|0|-|0|0",
    };

    private sealed class Plan
    {
        public string Path;
        public string ItemPath;
        public EquipmentItemData Equipment;
        public ItemData Item;
        public string Guid;
        public int Damage;
        public int Range;
        public float Armor;
        public float Accuracy;
        public float Crit;
        public float Dodge;
        public float Penetration;
        public float Block;
        public AttributeType Attribute;
        public int AttributeBonus;
        public bool CanBlock;
    }

    [MenuItem("Tools/ABYSS/Equipment Variety v3/1 - Preview (no changes)")]
    public static void Preview()
    {
        if (!Preflight(out List<Plan> plans, out string problem))
        {
            EditorUtility.DisplayDialog("ABYSS: cancelled", problem, "OK");
            Debug.LogError("[ABYSS Equipment v3] PREVIEW FAILED: " + problem);
            return;
        }
        string[] lines = new string[plans.Count + 1];
        lines[0] = "PATH | OLD: damage/range/armor/accuracy/crit/dodge/pen/block/stat | NEW";
        for (int i = 0; i < plans.Count; i++)
        {
            Plan x = plans[i];
            lines[i + 1] = x.Path + " | OLD: " + StatsText(x.Equipment) + " | NEW: " + StatsText(x);
        }
        string previewPath = Path.Combine(BackupParent(), "ABYSS_EquipmentVariety_v3_PREVIEW.txt");
        File.WriteAllLines(previewPath, lines);
        Debug.Log("[ABYSS Equipment v3] Checked " + plans.Count + " valid links. Preview: " + previewPath);
        EditorUtility.DisplayDialog("ABYSS Equipment v3", "Checked all 112 item links: OK.\nNo files changed.\n\nPreview:\n" + previewPath, "OK");
    }

    [MenuItem("Tools/ABYSS/Equipment Variety v3/2 - Apply balance (with backup)")]
    public static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("ABYSS", "Exit Play Mode first.", "OK");
            return;
        }
        if (!Preflight(out List<Plan> plans, out string problem))
        {
            EditorUtility.DisplayDialog("ABYSS: cancelled", problem, "OK");
            Debug.LogError("[ABYSS Equipment v3] NOT APPLIED: " + problem);
            return;
        }
        if (!EditorUtility.DisplayDialog("ABYSS Equipment v3",
            "All 112 ItemData / EquipmentItemData links are valid.\n\n" +
            "Apply ONLY numeric combat stats to the 112 existing EquipmentItemData?\n" +
            "No .meta, ItemData, scenes or prefabs will be replaced.\n" +
            "A complete .asset backup will be written OUTSIDE the Unity project first.",
            "Apply", "Cancel")) return;

        string backupPath;
        try
        {
            backupPath = NewBackupPath();
            Directory.CreateDirectory(backupPath);
            foreach (Plan x in plans)
            {
                string source = AbsoluteProjectPath(x.Path);
                string copy = Path.Combine(backupPath, x.Path.Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(copy));
                File.Copy(source, copy, false);
            }
            File.WriteAllText(Path.Combine(backupPath, BackupMarker),
                "112 original EquipmentItemData .asset files; Unity GUIDs live in untouched .meta files.\n" +
                "Created: " + DateTime.Now.ToString("O") + "\n");
        }
        catch (Exception ex)
        {
            EditorUtility.DisplayDialog("ABYSS: cancelled", "Could not finish backup. No assets changed.\n" + ex.Message, "OK");
            Debug.LogError("[ABYSS Equipment v3] Backup failed BEFORE editing: " + ex);
            return;
        }

        int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("ABYSS Equipment Variety v3");
        try
        {
            foreach (Plan x in plans)
            {
                Undo.RecordObject(x.Equipment, "ABYSS Equipment Variety v3");
                var e = x.Equipment;
                e.baseDamage = x.Damage;
                e.attackRange = x.Range;
                e.armor = x.Armor;
                e.accuracyBonus = x.Accuracy;
                e.critChanceBonus = x.Crit;
                e.dodgeBonus = x.Dodge;
                e.armorPenetrationBonus = x.Penetration;
                e.blockChanceBonus = x.Block;
                e.attributeBonus = x.AttributeBonus;
                if (x.AttributeBonus > 0) e.bonusAttribute = x.Attribute;
                e.canBlock = x.CanBlock;
                // Intentionally untouched: slot, m_Name, itemName, attackType,
                // weaponFamily, isShield, requiredAttribute, requiredBaseAttribute.
                EditorUtility.SetDirty(e);
            }
            AssetDatabase.SaveAssets();
            Undo.CollapseUndoOperations(undoGroup);
        }
        catch (Exception ex)
        {
            Debug.LogError("[ABYSS Equipment v3] Apply failed: " + ex +
                           "\nBackup saved at: " + backupPath + ". Use Restore command.");
            EditorUtility.DisplayDialog("ABYSS: problem", "Editing failed.\nUse Restore command with:\n" + backupPath, "OK");
            return;
        }

        foreach (Plan x in plans)
        {
            if (AssetDatabase.AssetPathToGUID(x.Path) != x.Guid || x.Item.equipment != x.Equipment)
            {
                Debug.LogError("[ABYSS Equipment v3] POST-CHECK FAILED: " + x.Path +
                               " | Restore from: " + backupPath);
                EditorUtility.DisplayDialog("ABYSS: link problem", "GUID or ItemData link changed. Restore from:\n" + backupPath, "OK");
                return;
            }
        }
        Debug.Log("[ABYSS Equipment v3] SUCCESS. Updated 112 original assets. Backup: " + backupPath);
        EditorUtility.DisplayDialog("ABYSS Equipment v3", "112 assets updated. GUIDs and ItemData links verified.\n\nBackup outside project:\n" + backupPath +
            "\n\nTest Class Selection, Tutorial, Shop, Inventory before check-in.", "OK");
    }

    [MenuItem("Tools/ABYSS/Equipment Variety v3/3 - Restore from backup")]
    public static void Restore()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("ABYSS", "Exit Play Mode first.", "OK");
            return;
        }
        string selected = EditorUtility.OpenFolderPanel("Choose ABYSS Equipment v3 backup", BackupParent(), "");
        if (string.IsNullOrEmpty(selected)) return;
        if (!File.Exists(Path.Combine(selected, BackupMarker)))
        {
            EditorUtility.DisplayDialog("ABYSS", "This folder is not an ABYSS Equipment v3 backup.", "OK");
            return;
        }
        if (!Preflight(out List<Plan> plans, out string problem))
        {
            EditorUtility.DisplayDialog("ABYSS", "Current item links are not valid:\n" + problem +
                "\nRestore aborted; no files changed.", "OK");
            return;
        }
        foreach (Plan x in plans)
        {
            if (!File.Exists(Path.Combine(selected, x.Path.Replace('/', Path.DirectorySeparatorChar))))
            {
                EditorUtility.DisplayDialog("ABYSS", "Incomplete backup; missing " + x.Path, "OK");
                return;
            }
        }
        if (!EditorUtility.DisplayDialog("ABYSS: restore original values?",
            "This will overwrite current numeric data in all 112 .asset files with the backup.\n" +
            "This does NOT touch any .meta or ItemData.\n\n" + selected, "Restore", "Cancel")) return;
        try
        {
            foreach (Plan x in plans)
            {
                string source = Path.Combine(selected, x.Path.Replace('/', Path.DirectorySeparatorChar));
                File.Copy(source, AbsoluteProjectPath(x.Path), true);
            }
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            Debug.Log("[ABYSS Equipment v3] Restored all 112 .asset files from " + selected);
            EditorUtility.DisplayDialog("ABYSS", "Restored 112 original .asset files.\n.meta / GUID unchanged.", "OK");
        }
        catch (Exception ex)
        {
            Debug.LogError("[ABYSS Equipment v3] Restore error: " + ex);
            EditorUtility.DisplayDialog("ABYSS", "Restore failed: " + ex.Message, "OK");
        }
    }

    private static bool Preflight(out List<Plan> plans, out string problem)
    {
        plans = new List<Plan>();
        problem = null;
        if (Profiles.Length != ExpectedCount)
        {
            problem = "Unexpected plan count: " + Profiles.Length;
            return false;
        }
        var paths = new HashSet<string>();
        foreach (string row in Profiles)
        {
            string[] f = row.Split('|');
            if (f.Length != 12)
            {
                problem = "Malformed balance row: " + row;
                return false;
            }
            string path = EquipmentRoot + f[0] + ".asset";
            string itemPath = ItemRoot + f[0] + ".asset";
            if (!paths.Add(path))
            {
                problem = "Duplicate balance path: " + path;
                return false;
            }
            var equipment = AssetDatabase.LoadAssetAtPath<EquipmentItemData>(path);
            var item = AssetDatabase.LoadAssetAtPath<ItemData>(itemPath);
            if (equipment == null || item == null)
            {
                problem = "Missing or wrong asset type:\n" + path + "\n" + itemPath;
                return false;
            }
            if (item.category != ItemCategory.Equipment || item.equipment != equipment)
            {
                problem = "Broken ItemData -> EquipmentItemData link:\n" + itemPath +
                          "\nPlease run your known working link repair first.";
                return false;
            }
            bool weapon = f[0].StartsWith("Weapons/", StringComparison.Ordinal);
            EquipmentSlot slot = weapon ? EquipmentSlot.Weapon :
                (f[0].Contains("Helmet_") ? EquipmentSlot.Helmet :
                f[0].Contains("Boots_") ? EquipmentSlot.Boots : EquipmentSlot.Body);
            if (equipment.slot != slot)
            {
                problem = "Unexpected equipment slot: " + path + " expected " + slot;
                return false;
            }
            string guid = AssetDatabase.AssetPathToGUID(path);
            if (string.IsNullOrEmpty(guid) || !File.Exists(AbsoluteProjectPath(path)))
            {
                problem = "Asset/GUID missing: " + path;
                return false;
            }
            Plan p;
            try
            {
                p = new Plan
                {
                    Path = path,
                    ItemPath = itemPath,
                    Equipment = equipment,
                    Item = item,
                    Guid = guid,
                    Damage = int.Parse(f[1], CultureInfo.InvariantCulture),
                    Range = int.Parse(f[2], CultureInfo.InvariantCulture),
                    Armor = float.Parse(f[3], CultureInfo.InvariantCulture),
                    Accuracy = float.Parse(f[4], CultureInfo.InvariantCulture),
                    Crit = float.Parse(f[5], CultureInfo.InvariantCulture),
                    Dodge = float.Parse(f[6], CultureInfo.InvariantCulture),
                    Penetration = float.Parse(f[7], CultureInfo.InvariantCulture),
                    Block = float.Parse(f[8], CultureInfo.InvariantCulture),
                    Attribute = f[9] == "-" ? AttributeType.STR :
                        (AttributeType)Enum.Parse(typeof(AttributeType), f[9]),
                    AttributeBonus = int.Parse(f[10], CultureInfo.InvariantCulture),
                    CanBlock = f[11] == "1"
                };
            }
            catch (Exception ex)
            {
                problem = "Invalid balance entry " + path + ": " + ex.Message;
                return false;
            }
            if (p.Range < 1 || p.Damage < 0 || p.Armor < 0 || p.AttributeBonus < 0)
            {
                problem = "Invalid balance values in " + path;
                return false;
            }
            plans.Add(p);
        }

        foreach (string family in new[] { "Warrior", "Archer", "Mage", "Rogue" })
        {
            string assetPath = ClassesRoot + family + "Class.asset";
            PlayerClassDefinition cls = AssetDatabase.LoadAssetAtPath<PlayerClassDefinition>(assetPath);
            if (cls == null || !cls.IsComplete)
            {
                problem = "Class selection is incomplete BEFORE editing: " + assetPath;
                return false;
            }
            string expected = family == "Warrior" ? "Sword" : family == "Rogue" ? "Dagger" : family == "Archer" ? "Bow" : "Staff";
            string expectedPath = ItemRoot + "Weapons/" + expected + "_Bronze.asset";
            ItemData starting = AssetDatabase.LoadAssetAtPath<ItemData>(expectedPath);
            if (cls.startingWeapon != starting)
            {
                problem = "Unexpected class starting weapon: " + assetPath;
                return false;
            }
        }
        if (plans.Count != ExpectedCount)
        {
            problem = "Expected 112 assets but got " + plans.Count;
            return false;
        }
        return true;
    }

    private static string StatsText(EquipmentItemData e) =>
        $"{e.baseDamage}/{e.attackRange}/{e.armor:0.##}/{e.accuracyBonus:0.##}/" +
        $"{e.critChanceBonus:0.##}/{e.dodgeBonus:0.##}/{e.armorPenetrationBonus:0.##}/" +
        $"{e.blockChanceBonus:0.##}/{(e.attributeBonus > 0 ? e.bonusAttribute.ToString() : "-")}+{e.attributeBonus}";

    private static string StatsText(Plan e) =>
        $"{e.Damage}/{e.Range}/{e.Armor:0.##}/{e.Accuracy:0.##}/" +
        $"{e.Crit:0.##}/{e.Dodge:0.##}/{e.Penetration:0.##}/" +
        $"{e.Block:0.##}/{(e.AttributeBonus > 0 ? e.Attribute.ToString() : "-")}+{e.AttributeBonus}";

    private static string ProjectRoot() => Directory.GetParent(Application.dataPath).FullName;
    private static string AbsoluteProjectPath(string relative) =>
        Path.Combine(ProjectRoot(), relative.Replace('/', Path.DirectorySeparatorChar));
    private static string BackupParent()
    {
        string root = ProjectRoot();
        string dir = Path.Combine(Directory.GetParent(root).FullName,
            Path.GetFileName(root) + "_EquipmentVariety_Backups");
        Directory.CreateDirectory(dir);
        return dir;
    }
    private static string NewBackupPath() =>
        Path.Combine(BackupParent(), DateTime.Now.ToString("yyyyMMdd_HHmmss") + "_" +
            Guid.NewGuid().ToString("N").Substring(0, 6));
}
#endif

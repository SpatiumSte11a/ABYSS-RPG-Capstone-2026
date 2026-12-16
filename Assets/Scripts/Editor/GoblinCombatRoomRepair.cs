#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// Safely restore ONLY goblin room prefabs that lost their required 9x9 fighting
// space after the large structures pass. Original backups were created by
// GoblinRoomStructuresEditor BEFORE it placed large structures.
public sealed class GoblinCombatRoomRepair : EditorWindow
{
    private const string RootFolder = "Assets/Prefabs/Dungeon/RoomPrefabs/GoblinFloor";
    private const string PrefKey = "ABYSS_Goblin9x9_LastStructureBackup";

    private string backupFolder = "";
    private Vector2 scroll;
    private string report = "Choose the TIMESTAMPED backup session from ABYSS_GoblinStructures_Backups, then click Preview.";

    [MenuItem("Tools/ABYSS RPG/Decor/Goblin 9x9 Repair")]
    public static void Open() => GetWindow<GoblinCombatRoomRepair>("Goblin 9x9 Repair");

    private void OnEnable() => backupFolder = EditorPrefs.GetString(PrefKey, "");

    private void OnGUI()
    {
        EditorGUILayout.LabelField("ABYSS - GOBLIN COMBAT ROOM REPAIR", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "The green-floor audit requires at least one completely open 9x9 fighting area in each Normal/Branch room. " +
            "The original structures pass checked connected doors, but did not reserve a 9x9 area. " +
            "This tool identifies invalid rooms and restores ONLY those rooms to the state just before the structures pass. " +
            "Your earlier grass / flower decorations are included in those backups.", MessageType.Info);
        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField("PRE-STRUCTURES BACKUP SESSION (timestamped folder)");
        EditorGUILayout.SelectableLabel(backupFolder, GUILayout.Height(40));
        if (GUILayout.Button("Choose backup session folder..."))
        {
            string project = Directory.GetParent(Application.dataPath).FullName;
            string defaultParent = Path.Combine(Directory.GetParent(project).FullName, "ABYSS_GoblinStructures_Backups");
            string folder = EditorUtility.OpenFolderPanel("Select the timestamped ABYSS_GoblinStructures_Backups session", defaultParent, "");
            if (!string.IsNullOrEmpty(folder))
            {
                backupFolder = folder;
                EditorPrefs.SetString(PrefKey, folder);
                report = "Backup folder selected. Preview before restoring.";
            }
        }

        EditorGUILayout.Space(6);
        if (GUILayout.Button("1. PREVIEW invalid rooms (NO CHANGES)", GUILayout.Height(35))) Run(false);
        if (GUILayout.Button("2. RESTORE ONLY invalid rooms from backup", GUILayout.Height(35))) Run(true);
        EditorGUILayout.HelpBox(
            "Restore touches only the failing room prefabs. Their current versions are copied to a NEW checkpoint folder " +
            "outside Assets before restoring. Changes made manually to one of those rooms after the large-structures " +
            "pass will be replaced by the pre-structures copy. Close Prefab Mode before using Restore. " +
            "After Restore, return to Goblin Structures: first PREVIEW BOTH, then APPLY BOTH using the fixed editor script.", MessageType.Warning);
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.TextArea(report, GUILayout.MinHeight(145), GUILayout.ExpandHeight(true));
        EditorGUILayout.EndScrollView();
    }

    private static List<string> FindGoblinRooms()
    {
        return AssetDatabase.FindAssets("t:Prefab", new[] { RootFolder })
            .Select(AssetDatabase.GUIDToAssetPath)
            .Where(path => path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase) &&
                           path.StartsWith(RootFolder + "/", StringComparison.Ordinal))
            .Distinct().OrderBy(path => path, StringComparer.Ordinal).ToList();
    }

    private static bool HasOpenArea(string prefabPath, out string problem)
    {
        problem = "";
        GameObject loaded = null;
        try
        {
            loaded = PrefabUtility.LoadPrefabContents(prefabPath);
            RoomPreset room = loaded.GetComponent<RoomPreset>();
            if (room == null)
            {
                problem = "Missing RoomPreset component";
                return false;
            }
            if (!RoomPresetValidator.ValidatePreset(room, out problem)) return false;
            if (!GoblinCombatSpaceSafety.HasRequiredSpace(room))
            {
                problem = "No free 9x9 combat area";
                return false;
            }
            return true;
        }
        finally
        {
            if (loaded != null) PrefabUtility.UnloadPrefabContents(loaded);
        }
    }

    private void Run(bool apply)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Goblin 9x9", "Exit Play Mode first.", "OK");
            return;
        }
        if (string.IsNullOrWhiteSpace(backupFolder) || !Directory.Exists(backupFolder))
        {
            EditorUtility.DisplayDialog("Goblin 9x9", "Choose the original timestamped backup session first.", "OK");
            return;
        }
        string project = Directory.GetParent(Application.dataPath).FullName;
        string sessionCheck = Path.Combine(backupFolder, "Assets", "Prefabs", "Dungeon", "RoomPrefabs", "GoblinFloor");
        if (!Directory.Exists(sessionCheck))
        {
            EditorUtility.DisplayDialog("Goblin 9x9",
                "Choose one TIMESTAMPED session folder inside ABYSS_GoblinStructures_Backups. " +
                "It must contain Assets/Prefabs/Dungeon/RoomPrefabs/GoblinFloor.", "OK");
            return;
        }

        var invalid = new List<string>();
        var problems = new List<string>();
        List<string> paths = FindGoblinRooms();
        foreach (string path in paths)
        {
            try
            {
                if (!HasOpenArea(path, out string reason))
                {
                    invalid.Add(path);
                    problems.Add(Path.GetFileNameWithoutExtension(path) + ": " + reason);
                }
            }
            catch (Exception ex)
            {
                invalid.Add(path);
                problems.Add(Path.GetFileNameWithoutExtension(path) + ": failed to inspect: " + ex.Message);
            }
        }

        var available = invalid.Where(path => File.Exists(Path.Combine(backupFolder,
            path.Replace('/', Path.DirectorySeparatorChar)))).ToList();
        int missing = invalid.Count - available.Count;
        report = $"Scanned {paths.Count} Goblin room prefabs.\n" +
                 $"Rooms failing validation or 9x9 check: {invalid.Count}.\n" +
                 $"Restorable from selected backup: {available.Count}. Missing backup: {missing}.\n" +
                 string.Join("\n", problems.Take(35));
        Repaint();
        if (!apply)
        {
            Debug.Log("[Goblin 9x9 Repair] PREVIEW ONLY\n" + report);
            EditorUtility.DisplayDialog("Goblin 9x9 - PREVIEW",
                $"Invalid rooms: {invalid.Count}; backups available: {available.Count}; missing: {missing}.\n" +
                "Details are in the repair window and Console. NO CHANGES SAVED.", "OK");
            return;
        }
        if (available.Count == 0)
        {
            EditorUtility.DisplayDialog("Goblin 9x9", "No failing rooms with matching backups. Nothing changed.", "OK");
            return;
        }
        if (!EditorUtility.DisplayDialog("Restore failing Goblin rooms?",
            $"Restore {available.Count} failing room prefabs from the selected pre-structures backup?\n\n" +
            "Only these rooms will be overwritten. Any later manual edits inside them will be reverted. " +
            "Other rooms, profile assets, stamps and the loot system will stay untouched. " +
            "A SECOND checkpoint backup will be created first.\n\n" +
            "Make sure all Prefab Mode windows are closed.", "Restore invalid rooms", "Cancel")) return;

        string checkpointRoot = Path.Combine(Directory.GetParent(project).FullName,
            "ABYSS_Goblin9x9_RepairCheckpoints", DateTime.Now.ToString("yyyyMMdd_HHmmss_fff"));
        var restored = new List<string>();
        var failed = new List<string>();
        try
        {
            for (int i = 0; i < available.Count; i++)
            {
                string path = available[i];
                if (EditorUtility.DisplayCancelableProgressBar("ABYSS Goblin 9x9 repair",
                    path, available.Count == 0 ? 1f : (float)i / available.Count))
                {
                    failed.Add("Cancelled by user. Earlier restored rooms stay restored.");
                    break;
                }
                string relative = path.Replace('/', Path.DirectorySeparatorChar);
                string local = Path.Combine(project, relative);
                string source = Path.Combine(backupFolder, relative);
                string checkpoint = Path.Combine(checkpointRoot, relative);
                bool checkpointCreated = false;
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(checkpoint));
                    File.Copy(local, checkpoint, true);
                    checkpointCreated = true;
                    // Preserve current .meta / GUID. Only the prefab YAML is replaced.
                    File.Copy(source, local, true);
                    AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                    if (!HasOpenArea(path, out string reason))
                        throw new InvalidOperationException("Backup does not pass audit: " + reason);
                    restored.Add(path);
                }
                catch (Exception ex)
                {
                    // Never leave a broken or incompatible backup in the project.
                    if (checkpointCreated)
                    {
                        try
                        {
                            File.Copy(checkpoint, local, true);
                            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                        }
                        catch (Exception rollback)
                        {
                            failed.Add(path + ": rollback failed; restore original from " + checkpoint + ": " + rollback.Message);
                            continue;
                        }
                    }
                    failed.Add(path + ": " + ex.Message);
                }
            }
        }
        finally { EditorUtility.ClearProgressBar(); }

        report += $"\n\nRESTORE COMPLETE: {restored.Count} restored, {failed.Count} warnings.\n" +
                  "Current-room checkpoints: " + checkpointRoot + "\n" +
                  string.Join("\n", failed.Take(30)) + "\n\n" +
                  "NEXT: Open Goblin Large Structures & Props -> PREVIEW BOTH -> APPLY BOTH -> run the 300-seed audit.";
        Debug.Log("[Goblin 9x9 Repair] " + report);
        Repaint();
        EditorUtility.DisplayDialog("Goblin 9x9 - RESTORED",
            $"Restored: {restored.Count}; warnings: {failed.Count}.\n\n" +
            "Now PREVIEW BOTH and APPLY BOTH in the fixed Goblin Structures editor, then run the 300-seed audit. " +
            "See Console for report.\n\nCheckpoints: " + checkpointRoot, "OK");
    }
}
#endif

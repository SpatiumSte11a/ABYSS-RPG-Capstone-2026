#if UNITY_EDITOR
using System;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

// Safely updates movement checks in the CURRENT local scripts, not stale GitHub copies.
// Creates backups outside Assets before any edit. Projectile checks are left intact.
public static class StaticTilemapMovementMigration
{
    [MenuItem("Tools/ABYSS RPG/Static Tilemaps/Apply Movement Checks (with backup)")]
    private static void Apply()
    {
        if (!EditorUtility.DisplayDialog("ABYSS — movement checks",
            "Make timestamped backups of PlayerController, EnemyController and DungeonEntityPlacer, " +
            "then replace ONLY known movement checks? Projectile checks will not change.",
            "Apply", "Cancel"))
            return;

        string projectRoot = Directory.GetParent(Application.dataPath).FullName;
        string backupRoot = Path.Combine(projectRoot, "ABYSS_Backups", "StaticTilemaps_" +
            DateTime.Now.ToString("yyyyMMdd_HHmmss"));

        int changedFiles = 0;
        changedFiles += PatchPlayer(projectRoot, backupRoot);
        changedFiles += PatchEnemy(projectRoot, backupRoot);
        changedFiles += PatchSpawns(projectRoot, backupRoot);

        AssetDatabase.Refresh();
        Debug.Log($"[ABYSS Static Tiles] Patched {changedFiles} script(s). " +
                  $"Backups: {backupRoot}. Verify Unity Console before testing movement.");
        EditorUtility.DisplayDialog("ABYSS — finished",
            $"Patched {changedFiles} script(s).\nBackups (outside Assets):\n{backupRoot}\n" +
            "Check Console for warnings about any unmatched patterns.", "OK");
    }

    private static int PatchPlayer(string root, string backups)
    {
        string path = "Assets/Scripts/Player/PlayerController.cs";
        return Patch(root, backups, path, source =>
        {
            // These are direct wall-tile checks used for movement in PlayerController.
            // Do not touch GridVision or projectile checks in other scripts.
            string result = Regex.Replace(source,
                @"\bwalls\.HasTile\(\s*([A-Za-z_][A-Za-z0-9_]*)\s*\)",
                "DungeonCellRules.BlocksMovement($1, walls)");
            if (result == source && source.Contains("walls.HasTile("))
                Debug.LogWarning("[ABYSS Static Tiles] PlayerController: nonstandard Walls.HasTile call remains. Inspect it manually.");
            return result;
        });
    }

    private static int PatchEnemy(string root, string backups)
    {
        string path = "Assets/Scripts/Enemies/EnemyController.cs";
        return Patch(root, backups, path, source =>
        {
            string result = Regex.Replace(source,
                @"!\s*floor\.HasTile\(\s*cell\s*\)\s*\|\|\s*walls\.HasTile\(\s*cell\s*\)",
                "!DungeonCellRules.IsWalkable(cell, floor, walls)");
            if (result == source && !source.Contains("DungeonCellRules.IsWalkable(cell, floor, walls)"))
                Debug.LogWarning("[ABYSS Static Tiles] EnemyController: movement pattern not found. Check walking code manually. Projectile checks were NOT changed.");
            return result;
        });
    }

    private static int PatchSpawns(string root, string backups)
    {
        string path = "Assets/Scripts/Gameplay/DungeonEntityPlacer.cs";
        return Patch(root, backups, path, source =>
        {
            string result = Regex.Replace(source,
                @"dungeonBuilder\.Floor\.HasTile\(\s*cell\s*\)\s*&&\s*!dungeonBuilder\.Walls\.HasTile\(\s*cell\s*\)",
                "DungeonCellRules.IsWalkable(cell, dungeonBuilder.Floor, dungeonBuilder.Walls)");
            if (result == source && source.Contains("dungeonBuilder.Walls.HasTile(cell)"))
                Debug.LogWarning("[ABYSS Static Tiles] DungeonEntityPlacer: movement pattern not found. Check spawn validation manually.");
            return result;
        });
    }

    private static int Patch(string root, string backups, string relative,
        Func<string, string> transform)
    {
        string path = Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));
        if (!File.Exists(path))
        {
            Debug.LogWarning("[ABYSS Static Tiles] Script missing: " + relative);
            return 0;
        }
        string original = File.ReadAllText(path);
        string updated = transform(original);
        if (updated == original) return 0;
        string backup = Path.Combine(backups, relative.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(backup));
        File.Copy(path, backup, true);
        File.WriteAllText(path, updated);
        Debug.Log("[ABYSS Static Tiles] Patched " + relative);
        return 1;
    }
}
#endif


#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

// ABYSS Goblin Floor prefab decorator. Works ONLY on local prefab assets;
// never changes generator, room libraries, scenes, or GitHub.
public sealed class GoblinRoomAutoDecorEditor : EditorWindow
{
    private const string BaseFolder = "Assets/Prefabs/Dungeon/RoomPrefabs/GoblinFloor";
    private const string VarietyFolder = BaseFolder + "/Variety";
    private const string ProfileFolder = "Assets/Editor";
    private const string ProfilePath = ProfileFolder + "/ABYSS_GoblinRoomDecorProfile.asset";

    private GoblinRoomDecorProfile profile;
    [SerializeField] private bool previewOnly = true;
    private Vector2 scroll;

    private enum Scope { Variety, MainOnly, Both }

    [MenuItem("Tools/ABYSS RPG/Decor/Goblin Floor Auto Decor")]
    public static void ShowWindow()
    {
        GetWindow<GoblinRoomAutoDecorEditor>("Goblin Room Decor").minSize = new Vector2(540, 620);
    }

    private void OnEnable() => profile = AssetDatabase.LoadAssetAtPath<GoblinRoomDecorProfile>(ProfilePath);

    private void OnGUI()
    {
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.LabelField("ABYSS - GOBLIN ROOM DECORATOR", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Uses the ACTUAL tile assets you choose from your green palette. " +
            "Only existing GoblinFloor room PREFABS are processed. No changes to Floor, Walls, doors, " +
            "room library, scripts or scene. Open Unity Play Mode only AFTER the batch finishes.",
            MessageType.Info);

        if (profile == null)
        {
            EditorGUILayout.HelpBox("Create the local decoration profile, then assign tile assets from Assets/Tilemaps/Tiles/NewBiomes (or your own tiles).", MessageType.Warning);
            if (GUILayout.Button("Create decoration profile")) CreateProfile();
            EditorGUILayout.EndScrollView();
            return;
        }

        EditorGUILayout.ObjectField("Configuration", profile, typeof(GoblinRoomDecorProfile), false);
        SerializedObject so = new SerializedObject(profile);
        so.Update();
        Draw(so, "grassTiles", "Grass variations (GroundDecor)");
        if (GUILayout.Button("Add selected Project Tile assets as GRASS")) AddSelectedTiles("grassTiles");
        Draw(so, "flowerTiles", "Flowers (GroundDecor)");
        if (GUILayout.Button("Add selected Project Tile assets as FLOWERS")) AddSelectedTiles("flowerTiles");
        Draw(so, "bushTiles", "Small walkable bushes (GroundDecor)");
        if (GUILayout.Button("Add selected Project Tile assets as BUSHES")) AddSelectedTiles("bushTiles");
        Draw(so, "trees", "Trees: trunk + canopy pairs");
        EditorGUILayout.Space(7);
        EditorGUILayout.LabelField("Density", EditorStyles.boldLabel);
        Draw(so, "grassChance", "Grass probability");
        Draw(so, "flowerChance", "Flower probability");
        Draw(so, "bushChance", "Bush probability");
        Draw(so, "treeChance", "Tree probability");
        Draw(so, "maxTreesPerRoom", "Max trees per room");
        EditorGUILayout.LabelField("Preserve gameplay", EditorStyles.boldLabel);
        Draw(so, "doorClearance", "Keep clear near doors (cells)");
        Draw(so, "treesInBossAndStartRooms", "Trees in start/boss rooms");
        Draw(so, "deterministicSeed", "Seed (same seed => same decoration)");
        if (so.ApplyModifiedProperties())
        {
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssetIfDirty(profile);
        }

        EditorGUILayout.Space(12);
        int varietyCount = FindPrefabPaths(Scope.Variety).Count;
        int mainCount = FindPrefabPaths(Scope.MainOnly).Count;
        EditorGUILayout.LabelField($"Detected: Variety {varietyCount}, Main GoblinFloor {mainCount}, total {varietyCount + mainCount}", EditorStyles.boldLabel);
        previewOnly = EditorGUILayout.ToggleLeft("PREVIEW ONLY - do not save prefabs (recommended for first run)", previewOnly);
        EditorGUILayout.HelpBox(previewOnly
            ? "PREVIEW: runs the exact decorator on temporary prefab instances; no prefab files are saved."
            : "APPLY: makes backups OUTSIDE the Unity project before saving modified prefabs. You must confirm the batch.",
            previewOnly ? MessageType.Info : MessageType.Warning);

        if (GUILayout.Button($"1. Decorate VARIETY ({varietyCount} prefabs)", GUILayout.Height(39))) Run(Scope.Variety);
        if (GUILayout.Button($"2. Decorate MAIN GoblinFloor ({mainCount} prefabs)", GUILayout.Height(39))) Run(Scope.MainOnly);
        if (GUILayout.Button($"3. Decorate BOTH ({varietyCount + mainCount} prefabs)", GUILayout.Height(33))) Run(Scope.Both);
        EditorGUILayout.HelpBox(
            "Safety: skips painted tiles, reserves door approaches and the room center, checks tree collisions against RoomPresetValidator. " +
            "Each tree trunk is solid (Props); its upper canopy is walkable (Overlays). Trees are optional. " +
            "A repeat run with the same seed/settings does not change already painted decoration.", MessageType.None);
        EditorGUILayout.EndScrollView();
    }

    private static void Draw(SerializedObject so, string name, string label)
    {
        SerializedProperty prop = so.FindProperty(name);
        if (prop != null) EditorGUILayout.PropertyField(prop, new GUIContent(label), true);
    }

    private void AddSelectedTiles(string arrayField)
    {
        TileBase[] selected = Selection.objects.OfType<TileBase>()
            .Where(t => AssetDatabase.Contains(t)).Distinct().ToArray();
        if (selected.Length == 0)
        {
            EditorUtility.DisplayDialog("ABYSS Goblin Decor", "Select one or several Tile assets (.asset) in the Project panel first, then click this button.", "OK");
            return;
        }
        var so = new SerializedObject(profile);
        SerializedProperty field = so.FindProperty(arrayField);
        var existing = new HashSet<UnityEngine.Object>();
        for (int i = 0; i < field.arraySize; i++)
            existing.Add(field.GetArrayElementAtIndex(i).objectReferenceValue);
        foreach (TileBase tile in selected)
        {
            if (!existing.Add(tile)) continue;
            int i = field.arraySize;
            field.arraySize++;
            field.GetArrayElementAtIndex(i).objectReferenceValue = tile;
        }
        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssetIfDirty(profile);
    }

    private void CreateProfile()
    {
        if (!AssetDatabase.IsValidFolder(ProfileFolder)) AssetDatabase.CreateFolder("Assets", "Editor");
        profile = CreateInstance<GoblinRoomDecorProfile>();
        AssetDatabase.CreateAsset(profile, ProfilePath);
        AssetDatabase.SaveAssets();
        Selection.activeObject = profile;
        EditorGUIUtility.PingObject(profile);
    }

    private static List<string> FindPrefabPaths(Scope scope)
    {
        if (!AssetDatabase.IsValidFolder(BaseFolder)) return new List<string>();
        string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { BaseFolder });
        IEnumerable<string> all = guids.Select(AssetDatabase.GUIDToAssetPath)
            .Where(p => p.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
            .Distinct();
        return all.Where(path =>
        {
            string dir = Path.GetDirectoryName(path)?.Replace('\\', '/') ?? "";
            bool isVariety = dir == VarietyFolder || dir.StartsWith(VarietyFolder + "/", StringComparison.Ordinal);
            bool isMain = dir == BaseFolder;
            return scope == Scope.Both ? isVariety || isMain :
                scope == Scope.Variety ? isVariety : isMain;
        }).OrderBy(x => x, StringComparer.Ordinal).ToList();
    }

    private static List<TileBase> ValidTiles(TileBase[] raw) =>
        raw == null ? new List<TileBase>() : raw.Where(t => t != null).Distinct().ToList();

    private static List<GoblinRoomDecorProfile.TreePair> ValidTrees(GoblinRoomDecorProfile p)
    {
        var trees = new List<GoblinRoomDecorProfile.TreePair>();
        if (p.trees == null) return trees;
        foreach (var pair in p.trees)
        {
            if (pair == null || pair.trunk == null || pair.canopy == null) continue;
            trees.Add(pair);
        }
        return trees;
    }

    private static bool IsValidBlockingTrunk(TileBase tile)
    {
        // Normal Tile assets are solid in Props (see PropRules.BlocksMovement).
        if (tile is PropTile special)
            return special.interaction == PropInteractionKind.None && special.blocksMovement &&
                !special.blocksVision && (special.additionalFootprintCells == null || special.additionalFootprintCells.Length == 0);
        return tile != null;
    }

    private void Run(Scope scope)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("ABYSS Goblin Decor", "Exit Play Mode first.", "OK");
            return;
        }
        if (profile == null) return;
        var grass = ValidTiles(profile.grassTiles);
        var flowers = ValidTiles(profile.flowerTiles);
        var bushes = ValidTiles(profile.bushTiles);
        var trees = ValidTrees(profile);
        if (grass.Count + flowers.Count + bushes.Count + trees.Count == 0)
        {
            EditorUtility.DisplayDialog("ABYSS Goblin Decor", "Assign at least one TileBase .asset to Grass, Flowers, Bushes or a complete Tree pair.", "OK");
            return;
        }
        if (trees.Any(t => !IsValidBlockingTrunk(t.trunk)))
        {
            EditorUtility.DisplayDialog("ABYSS Goblin Decor", "Tree trunk must be a plain Tile asset, or a non-interactive PropTile with blocksMovement=true and no additional footprint / vision block. Do not use barrels/chests as trunks.", "OK");
            return;
        }
        if (profile.trees != null && profile.trees.Any(t => t != null && ((t.trunk == null) != (t.canopy == null))))
        {
            EditorUtility.DisplayDialog("ABYSS Goblin Decor", "One tree pair has only trunk or canopy. Set both, or clear both.", "OK");
            return;
        }
        var paths = FindPrefabPaths(scope);
        if (paths.Count == 0)
        {
            EditorUtility.DisplayDialog("ABYSS Goblin Decor", "No room prefabs found in selected folder. Verify folder paths.", "OK");
            return;
        }
        if (!previewOnly && !EditorUtility.DisplayDialog("Apply ABYSS room decorations?",
            $"Modify up to {paths.Count} LOCAL prefab files?\n\nA complete backup will be stored OUTSIDE Assets.\nExisting painting, paths, doors, Floor/Walls and libraries will be preserved.\n\nRun PREVIEW first.",
            "Apply with backups", "Cancel")) return;

        string root = Directory.GetParent(Application.dataPath).FullName;
        // Parent of the UNITY PROJECT, not a directory tracked by this Git repository.
        string backup = Path.Combine(Directory.GetParent(root).FullName, "ABYSS_GoblinDecor_Backups",
            DateTime.Now.ToString("yyyyMMdd_HHmmss_fff"));
        int scanned = 0, saved = 0, skipped = 0, rejected = 0, flowersPainted = 0, grassPainted = 0, bushesPainted = 0, treesPainted = 0;
        List<string> failures = new List<string>();
        try
        {
            for (int i = 0; i < paths.Count; i++)
            {
                string path = paths[i];
                if (EditorUtility.DisplayCancelableProgressBar(previewOnly ? "Goblin Decor: PREVIEW" : "Goblin Decor: APPLY", path, (float)i / paths.Count))
                {
                    failures.Add("CANCELLED - earlier saved files, if any, are still saved.");
                    break;
                }
                GameObject rootPrefab = null;
                try
                {
                    rootPrefab = PrefabUtility.LoadPrefabContents(path);
                    RoomPreset room = rootPrefab.GetComponent<RoomPreset>();
                    if (room == null || room.data == null || room.floor == null || room.walls == null ||
                        room.props == null || room.opaqueProps == null || room.groundDecor == null || room.overlays == null)
                    {
                        failures.Add(path + ": missing RoomPreset or a required Tilemap");
                        skipped++;
                        continue;
                    }
                    if (!RoomPresetValidator.ValidatePreset(room, out string before))
                    {
                        failures.Add(path + ": already invalid BEFORE decoration: " + before);
                        skipped++;
                        continue;
                    }

                    int hash = HashPath(path, profile.deterministicSeed);
                    Result result = Decorate(room, hash, profile, grass, flowers, bushes, trees);
                    if (!RoomPresetValidator.ValidatePreset(room, out string after))
                    {
                        failures.Add(path + ": INVALID after decoration - NOT SAVED: " + after);
                        skipped++;
                        continue;
                    }
                    scanned++;
                    rejected += result.Rejected;
                    grassPainted += result.Grass;
                    flowersPainted += result.Flowers;
                    bushesPainted += result.Bushes;
                    treesPainted += result.Trees;

                    if (!previewOnly && result.HasChanges)
                    {
                        string sourceFile = Path.Combine(root, path.Replace('/', Path.DirectorySeparatorChar));
                        string destFile = Path.Combine(backup, path.Replace('/', Path.DirectorySeparatorChar));
                        Directory.CreateDirectory(Path.GetDirectoryName(destFile));
                        File.Copy(sourceFile, destFile, true);
                        // A .meta is not edited, but copying it makes full manual restoration easier.
                        if (File.Exists(sourceFile + ".meta")) File.Copy(sourceFile + ".meta", destFile + ".meta", true);
                        PrefabUtility.SaveAsPrefabAsset(rootPrefab, path);
                        saved++;
                    }
                }
                catch (Exception ex)
                {
                    skipped++;
                    failures.Add(path + ": " + ex.Message);
                }
                finally
                {
                    if (rootPrefab != null) PrefabUtility.UnloadPrefabContents(rootPrefab);
                }
            }
            if (!previewOnly && saved > 0) AssetDatabase.SaveAssets();
        }
        finally { EditorUtility.ClearProgressBar(); }

        string report =
            $"ABYSS Goblin Decor: {(previewOnly ? "PREVIEW (NO PREFABS SAVED)" : "APPLY")}\n" +
            $"Scope: {scope}, found {paths.Count}, valid processed {scanned}, saved {saved}, skipped {skipped}\n" +
            $"New grass {grassPainted}, flowers {flowersPainted}, bushes {bushesPainted}, trees {treesPainted}; blocked tree tries {rejected}\n" +
            $"Backup folder (only if any prefabs saved): {backup}\n" +
            (failures.Count > 0 ? "Problems:\n" + string.Join("\n", failures.Take(25)) : "No reported errors.");
        Debug.Log(report);
        EditorUtility.DisplayDialog("ABYSS Goblin Decor result", report.Length > 1700 ? report.Substring(0, 1650) + "... (full report in Console)" : report, "OK");
    }

    private struct Result
    {
        public int Grass, Flowers, Bushes, Trees, Rejected;
        public bool HasChanges => Grass + Flowers + Bushes + Trees > 0;
    }

    private static Result Decorate(RoomPreset room, int hash, GoblinRoomDecorProfile settings,
        List<TileBase> grass, List<TileBase> flowers, List<TileBase> bushes,
        List<GoblinRoomDecorProfile.TreePair> trees)
    {
        Result result = new Result();
        RectInt bounds = room.SourceBounds;
        var doors = new List<Vector3Int>();
        foreach (Vector2Int dir in DungeonMap.Directions4)
            if (room.HasDoor(dir) && room.TryGetDoorCell(dir, out Vector3Int door)) doors.Add(door);

        bool allowTrees = trees.Count > 0 && settings.maxTreesPerRoom > 0 && settings.treeChance > 0f &&
            (settings.treesInBossAndStartRooms || room.data.roomType == RoomType.Normal || room.data.roomType == RoomType.Branch);
        // Existing matching trees count towards the per-room cap. This keeps repeated runs idempotent.
        int totalTrees = 0;
        if (allowTrees)
        {
            foreach (Vector2Int p in bounds.allPositionsWithin)
                if (trees.Any(t => room.props.GetTile((Vector3Int)p) == t.trunk &&
                                   room.overlays.GetTile((Vector3Int)p + Vector3Int.up) == t.canopy))
                    totalTrees++;
        }

        // Place large, blocking pieces FIRST. Every proposed tree is validated against actual room walkability.
        if (allowTrees && totalTrees < settings.maxTreesPerRoom)
        {
            foreach (Vector2Int p in bounds.allPositionsWithin)
            {
                if (totalTrees >= settings.maxTreesPerRoom) break;
                Vector3Int cell = (Vector3Int)p;
                if (Unit(hash, cell, 101) >= settings.treeChance) continue;
                if (!CanPaint(room, cell) || !HasOpen3x3(room, cell)) continue;
                if (TooNearDoor(cell, doors, Mathf.Max(3, settings.doorClearance + 1))) continue;
                // Keep the central arena of larger rooms open for surrounding mechanics.
                Vector2 center = bounds.center;
                if (Mathf.Abs(cell.x - center.x) + Mathf.Abs(cell.y - center.y) < 4f) continue;
                Vector3Int upper = cell + Vector3Int.up;
                if (!bounds.Contains((Vector2Int)upper) || !CanPaint(room, upper)) continue;
                if (room.overlays.HasTile(upper) || room.overlays.HasTile(cell)) continue;
                // Keep two trees from forming an impenetrable cluster.
                if (HasNearbyTreeTrunk(room, trees, cell, 3)) continue;

                var pair = trees[SelectIndex(hash, cell, 102, trees.Count)];
                if (pair.trunk == null || pair.canopy == null) continue;
                room.props.SetTile(cell, pair.trunk);
                room.overlays.SetTile(upper, pair.canopy);
                if (!RoomPresetValidator.ValidatePreset(room, out _))
                {
                    room.props.SetTile(cell, null);
                    room.overlays.SetTile(upper, null);
                    result.Rejected++;
                    continue;
                }
                totalTrees++;
                result.Trees++;
            }
        }

        // Small visual decorations never alter walkability or line of sight.
        float a = grass.Count > 0 ? settings.grassChance : 0f;
        float b = flowers.Count > 0 ? settings.flowerChance : 0f;
        float c = bushes.Count > 0 ? settings.bushChance : 0f;
        foreach (Vector2Int p in bounds.allPositionsWithin)
        {
            Vector3Int cell = (Vector3Int)p;
            if (!CanPaint(room, cell)) continue;
            if (TooNearDoor(cell, doors, settings.doorClearance)) continue;
            float r = Unit(hash, cell, 201);
            if (r < a)
            {
                room.groundDecor.SetTile(cell, grass[SelectIndex(hash, cell, 202, grass.Count)]);
                result.Grass++;
            }
            else if (r < a + b)
            {
                room.groundDecor.SetTile(cell, flowers[SelectIndex(hash, cell, 203, flowers.Count)]);
                result.Flowers++;
            }
            else if (r < a + b + c)
            {
                room.groundDecor.SetTile(cell, bushes[SelectIndex(hash, cell, 204, bushes.Count)]);
                result.Bushes++;
            }
        }
        return result;
    }

    private static bool CanPaint(RoomPreset room, Vector3Int cell)
    {
        return room.SourceBounds.Contains((Vector2Int)cell) &&
            room.floor.HasTile(cell) && !room.walls.HasTile(cell) &&
            !room.props.HasTile(cell) && !room.opaqueProps.HasTile(cell) &&
            !room.groundDecor.HasTile(cell) && !room.overlays.HasTile(cell) &&
            (room.wallOverlays == null || !room.wallOverlays.HasTile(cell));
    }

    private static bool HasOpen3x3(RoomPreset room, Vector3Int cell)
    {
        for (int dx = -1; dx <= 1; dx++)
            for (int dy = -1; dy <= 1; dy++)
                if (!CanPaint(room, cell + new Vector3Int(dx, dy, 0))) return false;
        return true;
    }

    private static bool HasNearbyTreeTrunk(RoomPreset room, List<GoblinRoomDecorProfile.TreePair> trees,
        Vector3Int cell, int distance)
    {
        for (int dx = -distance; dx <= distance; dx++)
            for (int dy = -distance; dy <= distance; dy++)
            {
                if (Mathf.Abs(dx) + Mathf.Abs(dy) > distance) continue;
                TileBase tile = room.props.GetTile(cell + new Vector3Int(dx, dy, 0));
                if (tile != null && trees.Any(t => t.trunk == tile)) return true;
            }
        return false;
    }

    private static bool TooNearDoor(Vector3Int cell, List<Vector3Int> doors, int radius)
    {
        foreach (Vector3Int door in doors)
            if (Mathf.Abs(cell.x - door.x) + Mathf.Abs(cell.y - door.y) <= radius) return true;
        return false;
    }

    // Stable FNV-1a hashing, unlike string.GetHashCode() which can change across editor sessions.
    private static int HashPath(string name, int seed)
    {
        unchecked
        {
            uint h = 2166136261u ^ (uint)seed;
            foreach (char ch in name) h = (h ^ ch) * 16777619u;
            return (int)h;
        }
    }

    private static uint Hash(int seed, Vector3Int cell, int salt)
    {
        unchecked
        {
            uint h = (uint)seed;
            h = (h ^ (uint)(cell.x * 73856093)) * 16777619u;
            h = (h ^ (uint)(cell.y * 19349663)) * 16777619u;
            h = (h ^ (uint)salt) * 16777619u;
            h ^= h >> 16;
            h *= 0x7feb352du;
            h ^= h >> 15;
            h *= 0x846ca68bu;
            h ^= h >> 16;
            return h;
        }
    }

    private static float Unit(int seed, Vector3Int cell, int salt) =>
        (Hash(seed, cell, salt) & 0x00FFFFFFu) / 16777216f;

    private static int SelectIndex(int seed, Vector3Int cell, int salt, int n) =>
        (int)(Hash(seed, cell, salt) % (uint)n);
}
#endif

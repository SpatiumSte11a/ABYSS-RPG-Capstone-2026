#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

// Additional pass for existing green room prefabs. Does NOT run the older grass/flower editor.
// Buildings and trees are complete, hand-painted tilemap stamps; never shuffle individual pieces.
public sealed class GoblinRoomStructuresEditor : EditorWindow
{
    private const string BaseFolder = "Assets/Prefabs/Dungeon/RoomPrefabs/GoblinFloor";
    private const string VarietyFolder = BaseFolder + "/Variety";
    private const string EditorFolder = "Assets/Editor";
    private const string StampFolder = EditorFolder + "/ABYSS_GoblinStructureStamps";
    private const string ProfilePath = EditorFolder + "/ABYSS_GoblinStructuresProfile.asset";
    private const string PropFolder = "Assets/Data/PropTiles/";

    // These markers live in the room prefab (not in the runtime dungeon). They make a repeated
    // Apply with the same profile a NO-OP for every category already applied successfully.
    private const string BuildingMarker = "__ABYSS_Auto_Buildings_v1";
    private const string TreeMarker = "__ABYSS_Auto_Trees_v1";
    private const string BoxMarker = "__ABYSS_Auto_Boxes_v1";
    private const string BarrelMarker = "__ABYSS_Auto_Barrels_v1";

    private GoblinRoomStructuresProfile profile;
    [SerializeField] private bool previewOnly = true;
    [SerializeField] private bool addBuildings = true;
    [SerializeField] private bool addTrees = true;
    [SerializeField] private bool addBoxes = true;
    [SerializeField] private bool addBarrels = true;
    private Vector2 scroll;

    private enum Scope { Variety, Main, Both }
    private enum Target { Props, OpaqueProps, Overlays }

    private sealed class StampTile
    {
        public Vector3Int Offset;
        public TileBase Tile;
        public Target Target;
        public Matrix4x4 Transform;
        public Color Color;
    }

    private sealed class Stamp
    {
        public string Name;
        public readonly List<StampTile> Tiles = new List<StampTile>();
        public readonly HashSet<Vector3Int> Blocked = new HashSet<Vector3Int>();
        public readonly HashSet<Vector3Int> Footprint = new HashSet<Vector3Int>();
    }

    private struct Totals
    {
        public int Rooms, Saved, Skipped, Buildings, Trees, Boxes, Barrels, Rejected, AlreadyApplied;
        public bool Changed;
    }

    [MenuItem("Tools/ABYSS RPG/Decor/Goblin Large Structures & Props")]
    public static void Open()
    {
        var window = GetWindow<GoblinRoomStructuresEditor>("Goblin Structures");
        window.minSize = new Vector2(600, 650);
    }

    private void OnEnable() => profile = AssetDatabase.LoadAssetAtPath<GoblinRoomStructuresProfile>(ProfilePath);

    private void OnGUI()
    {
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.LabelField("ABYSS - GOBLIN LARGE STRUCTURES", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "SECOND DECORATION PASS. Your existing flowers/grass/mushrooms are never erased. " +
            "A building is a COMPLETE multi-cell prefab stamp: OpaqueProps foundation + Overlays roof. " +
            "A tree is Props trunk + Overlays canopy. Boxes/barrels use the ORIGINAL PropTile assets and existing loot system.",
            MessageType.Info);

        if (profile == null)
        {
            if (GUILayout.Button("1. Create profile and 10 EMPTY stamp prefabs", GUILayout.Height(40)))
                CreateProfileAndTemplates();
            EditorGUILayout.HelpBox("This creates 6 empty building stamps and 4 empty tree stamps. " +
                "You must PAINT each complete object in Prefab Mode, using Tile Palette. " +
                "It cannot infer left/middle/right from numbered tiles.", MessageType.Warning);
            EditorGUILayout.EndScrollView();
            return;
        }

        EditorGUILayout.ObjectField("Settings", profile, typeof(GoblinRoomStructuresProfile), false);
        if (GUILayout.Button("Create / reconnect missing stamp templates (keeps existing art)"))
            CreateTemplates(profile);

        var so = new SerializedObject(profile);
        so.Update();
        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("PAINTED TEMPLATES - click a prefab and open Prefab Mode", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(so.FindProperty("buildings"), new GUIContent("Six buildings"), true);
        EditorGUILayout.PropertyField(so.FindProperty("trees"), new GUIContent("Four trees"), true);
        EditorGUILayout.HelpBox(
            "BUILDING: paint ONLY full foundations on OpaqueProps and the correctly assembled roof on Overlays. " +
            "TREE: paint blocking lower trunk on Props, upper trunk/leaves on Overlays. " +
            "The bottom-left occupied cell is the anchor; all relative positions are preserved. " +
            "Do not use the old single-tile TreePair for multi-cell trees.", MessageType.None);

        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("DENSITY / GAMEPLAY", EditorStyles.boldLabel);
        foreach (string field in new[] {
            "buildingRoomChance", "treeRoomChance", "maxTreesPerRoom", "extraTreeChance",
            "boxRoomChance", "barrelRoomChance", "maxBoxesPerRoom", "maxBarrelsPerRoom",
            "extraBoxChance", "extraBarrelChance", "doorClearance", "centerClearance",
            "minDistanceBetweenObjects", "allowInStartAndBossRooms", "deterministicSeed"
        }) EditorGUILayout.PropertyField(so.FindProperty(field));
        if (so.ApplyModifiedProperties())
        {
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssetIfDirty(profile);
        }

        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("WHAT TO PLACE", EditorStyles.boldLabel);
        addBuildings = EditorGUILayout.ToggleLeft("Buildings (6 templates; skip unpainted)", addBuildings);
        addTrees = EditorGUILayout.ToggleLeft("Trees (4 templates; skip unpainted)", addTrees);
        addBoxes = EditorGUILayout.ToggleLeft("Breakable boxes (including the two-cell-wide box)", addBoxes);
        addBarrels = EditorGUILayout.ToggleLeft("Breakable barrels", addBarrels);

        int v = FindRooms(Scope.Variety).Count, m = FindRooms(Scope.Main).Count;
        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField($"Found {v} Variety + {m} Main = {v + m} Goblin room prefabs", EditorStyles.boldLabel);
        previewOnly = EditorGUILayout.ToggleLeft("PREVIEW ONLY (do not save prefab files)", previewOnly);
        EditorGUILayout.HelpBox(previewOnly
            ? "Preview executes the same placement/validation on temporary prefab copies; NOTHING is saved."
            : "Apply makes timestamped backups OUTSIDE the Unity project before saving. " +
              "Each successfully applied category is marked, so running it again will NOT add another set.",
            previewOnly ? MessageType.Info : MessageType.Warning);
        if (GUILayout.Button($"1. DECORATE VARIETY ({v})", GUILayout.Height(37))) Run(Scope.Variety);
        if (GUILayout.Button($"2. DECORATE MAIN ({m})", GUILayout.Height(37))) Run(Scope.Main);
        if (GUILayout.Button($"3. DECORATE BOTH ({v + m})", GUILayout.Height(37))) Run(Scope.Both);
        EditorGUILayout.HelpBox("Safety: does not change Floor, Walls, doors, existing decorations, generators or loot rates. " +
            "Checks each blocked placement with RoomPresetValidator AND the goblin 9x9 fighting-space audit. " +
            "Large objects avoid doors and the center; not every room has space for a building. " +
            "Use Preview, then open several prefab rooms, and audit dungeon seeds after Apply.", MessageType.None);
        EditorGUILayout.EndScrollView();
    }

    private static void EnsureFolders()
    {
        if (!AssetDatabase.IsValidFolder(EditorFolder)) AssetDatabase.CreateFolder("Assets", "Editor");
        if (!AssetDatabase.IsValidFolder(StampFolder)) AssetDatabase.CreateFolder(EditorFolder, "ABYSS_GoblinStructureStamps");
    }

    private void CreateProfileAndTemplates()
    {
        EnsureFolders();
        profile = AssetDatabase.LoadAssetAtPath<GoblinRoomStructuresProfile>(ProfilePath);
        if (profile == null)
        {
            profile = CreateInstance<GoblinRoomStructuresProfile>();
            AssetDatabase.CreateAsset(profile, ProfilePath);
        }
        CreateTemplates(profile);
        Selection.activeObject = profile;
        EditorGUIUtility.PingObject(profile);
    }

    private static void CreateTemplates(GoblinRoomStructuresProfile target)
    {
        EnsureFolders();
        if (target.buildings == null || target.buildings.Length != 6)
            Array.Resize(ref target.buildings, 6);
        if (target.trees == null || target.trees.Length != 4)
            Array.Resize(ref target.trees, 4);

        for (int i = 0; i < 6; i++)
        {
            string path = $"{StampFolder}/Building_{i + 1:00}.prefab";
            if (target.buildings[i] == null) target.buildings[i] = EnsureStampPrefab(path, true);
        }
        for (int i = 0; i < 4; i++)
        {
            string path = $"{StampFolder}/Tree_{i + 1:00}.prefab";
            if (target.trees[i] == null) target.trees[i] = EnsureStampPrefab(path, false);
        }
        EditorUtility.SetDirty(target);
        AssetDatabase.SaveAssets();
        Debug.Log("[ABYSS Goblin Structures] Template stamps ready: " + StampFolder);
    }

    private static GameObject EnsureStampPrefab(string path, bool building)
    {
        GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (asset != null) return asset;
        GameObject root = new GameObject(Path.GetFileNameWithoutExtension(path), typeof(Grid));
        try
        {
            var grid = root.GetComponent<Grid>();
            grid.cellSize = Vector3.one;
            grid.cellGap = Vector3.zero;
            if (building) CreateTilemap(root.transform, "OpaqueProps", 20);
            else CreateTilemap(root.transform, "Props", 20);
            CreateTilemap(root.transform, "Overlays", 50);
            asset = PrefabUtility.SaveAsPrefabAsset(root, path);
            if (asset == null) throw new InvalidOperationException("Failed to create " + path);
            return asset;
        }
        finally { DestroyImmediate(root); }
    }

    private static void CreateTilemap(Transform parent, string name, int order)
    {
        var layer = new GameObject(name, typeof(Tilemap), typeof(TilemapRenderer));
        layer.transform.SetParent(parent, false);
        var renderer = layer.GetComponent<TilemapRenderer>();
        renderer.sortingLayerName = "World";
        renderer.sortingOrder = order;
    }

    private static List<string> FindRooms(Scope scope)
    {
        if (!AssetDatabase.IsValidFolder(BaseFolder)) return new List<string>();
        return AssetDatabase.FindAssets("t:Prefab", new[] { BaseFolder })
            .Select(AssetDatabase.GUIDToAssetPath)
            .Where(p => p.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
            .Distinct()
            .Where(p =>
            {
                string d = Path.GetDirectoryName(p)?.Replace('\\', '/') ?? "";
                bool variety = d == VarietyFolder || d.StartsWith(VarietyFolder + "/", StringComparison.Ordinal);
                bool main = d == BaseFolder;
                return scope == Scope.Both ? (variety || main) : scope == Scope.Variety ? variety : main;
            })
            .OrderBy(p => p, StringComparer.Ordinal)
            .ToList();
    }

    private static bool HasPaintedCells(Tilemap map)
    {
        if (map == null) return false;
        foreach (Vector3Int p in map.cellBounds.allPositionsWithin)
            if (map.HasTile(p)) return true;
        return false;
    }

    private static Tilemap TemplateMap(GameObject prefab, string name)
    {
        if (prefab == null) return null;
        Transform layer = prefab.transform.Find(name);
        return layer != null ? layer.GetComponent<Tilemap>() : null;
    }

    private static void ReadMap(Tilemap map, Target target, List<StampTile> collected)
    {
        if (map == null) return;
        // Stamps are always authored as children of one Grid with zero local offset.
        if (map.transform.localPosition != Vector3.zero || map.transform.localRotation != Quaternion.identity ||
            map.transform.localScale != Vector3.one)
            throw new InvalidOperationException($"Stamp Tilemap '{map.name}' must have Position 0, Rotation 0, Scale 1.");
        foreach (Vector3Int cell in map.cellBounds.allPositionsWithin)
        {
            TileBase tile = map.GetTile(cell);
            if (tile == null) continue;
            collected.Add(new StampTile
            {
                Offset = cell,
                Tile = tile,
                Target = target,
                Transform = map.GetTransformMatrix(cell),
                Color = map.GetColor(cell)
            });
        }
    }

    private static Stamp ReadStamp(GameObject prefab, bool building)
    {
        if (prefab == null) return null;
        if (prefab.GetComponent<Grid>() == null)
            throw new InvalidOperationException(prefab.name + ": stamp root must have Grid component.");
        var result = new Stamp { Name = prefab.name };
        ReadMap(TemplateMap(prefab, building ? "OpaqueProps" : "Props"),
            building ? Target.OpaqueProps : Target.Props, result.Tiles);
        ReadMap(TemplateMap(prefab, "Overlays"), Target.Overlays, result.Tiles);
        bool baseFound = result.Tiles.Any(t => t.Target != Target.Overlays);
        bool roofFound = result.Tiles.Any(t => t.Target == Target.Overlays);
        if (!baseFound && !roofFound) return null;  // Empty blank template: safe to skip.
        if (!baseFound || !roofFound)
            throw new InvalidOperationException(prefab.name + ": paint BOTH its base/trunk AND roof/canopy.");
        if (result.Tiles.Any(t => t.Target == Target.Props &&
                t.Tile is PropTile interactive && interactive.interaction != PropInteractionKind.None))
            throw new InvalidOperationException(prefab.name + ": interactive PropTiles are for BOXES/BARRELS, not tree trunks.");

        int minX = result.Tiles.Min(t => t.Offset.x), minY = result.Tiles.Min(t => t.Offset.y);
        foreach (StampTile t in result.Tiles)
        {
            t.Offset = new Vector3Int(t.Offset.x - minX, t.Offset.y - minY, 0);
            result.Footprint.Add(t.Offset);
            if (t.Target != Target.Overlays) result.Blocked.Add(t.Offset);
        }
        return result;
    }

    private static List<Stamp> LoadStamps(GameObject[] prefabs, bool buildings, List<string> invalid)
    {
        List<Stamp> stamps = new List<Stamp>();
        if (prefabs == null) return stamps;
        foreach (GameObject prefab in prefabs.Where(p => p != null).Distinct())
        {
            try
            {
                if (!AssetDatabase.Contains(prefab)) throw new Exception("Use a saved Prefab asset, not a scene object.");
                Stamp stamp = ReadStamp(prefab, buildings);
                if (stamp != null) stamps.Add(stamp);
            }
            catch (Exception e) { invalid.Add(prefab.name + ": " + e.Message); }
        }
        return stamps;
    }

    private static PropTile LoadProp(string name) =>
        AssetDatabase.LoadAssetAtPath<PropTile>(PropFolder + name + "_PropTile.asset");

    private void Run(Scope scope)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("ABYSS Goblin Structures", "Exit Play Mode first.", "OK"); return;
        }
        if (profile == null || !(addBuildings || addTrees || addBoxes || addBarrels)) return;
        var invalid = new List<string>();
        List<Stamp> buildings = addBuildings ? LoadStamps(profile.buildings, true, invalid) : new List<Stamp>();
        List<Stamp> trees = addTrees ? LoadStamps(profile.trees, false, invalid) : new List<Stamp>();
        if (invalid.Count > 0)
        {
            EditorUtility.DisplayDialog("Invalid stamp templates",
                string.Join("\n", invalid.Take(15)) + "\n\nFix these before running the batch.", "OK"); return;
        }
        PropTile[] singleBoxes = { LoadProp("Box01"), LoadProp("Box04"), LoadProp("Box05") };
        PropTile wideLeft = LoadProp("Box02"), wideRight = LoadProp("Box03");
        PropTile[] barrels = Enumerable.Range(1, 4).Select(i => LoadProp($"Barrel{i:00}")).ToArray();
        if (addBoxes && (singleBoxes.Any(x => x == null) || wideLeft == null || wideRight == null ||
            wideLeft.groupPart != PropGroupPart.HorizontalLeft || wideRight.groupPart != PropGroupPart.HorizontalRight))
        {
            EditorUtility.DisplayDialog("ABYSS Goblin Structures", "Missing or incorrectly grouped Box01..Box05 PropTile assets.", "OK"); return;
        }
        if (addBarrels && barrels.Any(x => x == null))
        {
            EditorUtility.DisplayDialog("ABYSS Goblin Structures", "Missing Barrel01..Barrel04 PropTile assets.", "OK"); return;
        }
        if (buildings.Count == 0 && trees.Count == 0 && !addBoxes && !addBarrels)
        {
            EditorUtility.DisplayDialog("ABYSS Goblin Structures",
                "All selected building/tree stamps are EMPTY. Paint at least one full base + roof first.", "OK"); return;
        }
        List<string> paths = FindRooms(scope);
        if (paths.Count == 0) { EditorUtility.DisplayDialog("ABYSS Goblin Structures", "No GoblinFloor prefabs found.", "OK"); return; }
        if (!previewOnly && !EditorUtility.DisplayDialog("Apply Goblin structures?",
            $"Modify up to {paths.Count} LOCAL room prefabs?\n\n" +
            $"Painted building stamps: {buildings.Count}; trees: {trees.Count}.\n" +
            "Existing Floor/Walls/flowers/doors and old Props are preserved.\n" +
            "Each modified prefab is BACKED UP outside the Unity project before saving.\n\n" +
            "Do Preview first.", "Apply with backups", "Cancel")) return;

        string project = Directory.GetParent(Application.dataPath).FullName;
        string backup = Path.Combine(Directory.GetParent(project).FullName,
            "ABYSS_GoblinStructures_Backups", DateTime.Now.ToString("yyyyMMdd_HHmmss_fff"));
        Totals total = default;
        var errors = new List<string>();
        try
        {
            for (int i = 0; i < paths.Count; i++)
            {
                string path = paths[i];
                if (EditorUtility.DisplayCancelableProgressBar("ABYSS Goblin Structures - " + (previewOnly ? "PREVIEW" : "APPLY"),
                        path, (float)i / paths.Count)) { errors.Add("CANCELLED - previous files, if any, were already saved."); break; }
                GameObject loaded = null;
                try
                {
                    loaded = PrefabUtility.LoadPrefabContents(path);
                    RoomPreset room = loaded.GetComponent<RoomPreset>();
                    if (room == null || room.data == null || room.floor == null || room.walls == null ||
                        room.groundDecor == null || room.props == null || room.opaqueProps == null || room.overlays == null)
                    { errors.Add(path + ": missing a required RoomPreset / Tilemap"); total.Skipped++; continue; }
                    if (!RoomPresetValidator.ValidatePreset(room, out string reason))
                    { errors.Add(path + ": invalid BEFORE decoration: " + reason); total.Skipped++; continue; }
                    if (!GoblinCombatSpaceSafety.HasRequiredSpace(room))
                    { errors.Add(path + ": missing 9x9 fighting area BEFORE decoration. Restore this prefab from the pre-structures backup using Tools > ABYSS RPG > Decor > Goblin 9x9 Repair."); total.Skipped++; continue; }

                    int seed = StableHash(path, profile.deterministicSeed);
                    Totals result = Decorate(room, seed, profile, buildings, trees,
                        singleBoxes, wideLeft, wideRight, barrels);
                    if (!RoomPresetValidator.ValidatePreset(room, out string after))
                    { errors.Add(path + ": invalid AFTER decoration: " + after); total.Skipped++; continue; }
                    if (!GoblinCombatSpaceSafety.HasRequiredSpace(room))
                    { errors.Add(path + ": missing 9x9 fighting area AFTER decoration; no prefab saved."); total.Skipped++; continue; }
                    total.Rooms++;
                    total.Buildings += result.Buildings;
                    total.Trees += result.Trees;
                    total.Boxes += result.Boxes;
                    total.Barrels += result.Barrels;
                    total.Rejected += result.Rejected;
                    total.AlreadyApplied += result.AlreadyApplied;
                    if (!previewOnly && result.Changed)
                    {
                        string local = Path.Combine(project, path.Replace('/', Path.DirectorySeparatorChar));
                        string target = Path.Combine(backup, path.Replace('/', Path.DirectorySeparatorChar));
                        Directory.CreateDirectory(Path.GetDirectoryName(target));
                        File.Copy(local, target, true);
                        if (File.Exists(local + ".meta")) File.Copy(local + ".meta", target + ".meta", true);
                        if (PrefabUtility.SaveAsPrefabAsset(loaded, path) == null)
                            throw new InvalidOperationException("PrefabUtility could not save " + path);
                        total.Saved++;
                    }
                }
                catch (Exception e) { total.Skipped++; errors.Add(path + ": " + e.Message); }
                finally { if (loaded != null) PrefabUtility.UnloadPrefabContents(loaded); }
            }
            if (!previewOnly && total.Saved > 0) AssetDatabase.SaveAssets();
        }
        finally { EditorUtility.ClearProgressBar(); }

        string report = $"ABYSS Goblin Structures: {(previewOnly ? "PREVIEW (NO CHANGES SAVED)" : "APPLY")}\n" +
            $"Scope {scope}, found {paths.Count}, validated {total.Rooms}, saved {total.Saved}, skipped {total.Skipped}\n" +
            $"Added: buildings {total.Buildings}, trees {total.Trees}, boxes {total.Boxes}, barrels {total.Barrels}\n" +
            $"Rejected obstructing placements {total.Rejected}; already applied categories {total.AlreadyApplied}\n" +
            $"Valid templates: buildings {buildings.Count}, trees {trees.Count}\n" +
            $"Backups (Apply only): {backup}\n" +
            (errors.Count > 0 ? "Problems:\n" + string.Join("\n", errors.Take(15)) : "No reported errors.");
        Debug.Log(report);
        EditorUtility.DisplayDialog("ABYSS Goblin Structures result",
            report.Length > 1700 ? report.Substring(0, 1680) + "... (full text in Console)" : report, "OK");
    }

    private Totals Decorate(RoomPreset room, int baseSeed, GoblinRoomStructuresProfile p,
        List<Stamp> buildings, List<Stamp> trees,
        PropTile[] singleBoxes, PropTile wideLeft, PropTile wideRight, PropTile[] barrels)
    {
        Totals result = default;
        // Start/boss rooms remain free unless the user explicitly opts in.
        if (!p.allowInStartAndBossRooms && room.data.roomType != RoomType.Normal && room.data.roomType != RoomType.Branch)
            return result;

        // Independent deterministic RNG per category. Skipped/previously applied categories
        // cannot shift the random result for categories not yet placed.
        if (addBuildings && buildings.Count > 0 && room.transform.Find(BuildingMarker) == null)
        {
            System.Random random = new System.Random(DeriveSeed(baseSeed, 101));
            if (random.NextDouble() < p.buildingRoomChance && TryPlaceStamp(room, buildings, random, p, ref result))
            { result.Buildings++; AddMarker(room, BuildingMarker); result.Changed = true; }
        }
        else if (addBuildings && room.transform.Find(BuildingMarker) != null) result.AlreadyApplied++;

        if (addTrees && trees.Count > 0 && room.transform.Find(TreeMarker) == null)
        {
            System.Random random = new System.Random(DeriveSeed(baseSeed, 202));
            if (random.NextDouble() < p.treeRoomChance)
            {
                int count = Mathf.Max(0, p.maxTreesPerRoom);
                for (int j = 0; j < count; j++)
                {
                    if (j > 0 && random.NextDouble() > p.extraTreeChance) break;
                    if (TryPlaceStamp(room, trees, random, p, ref result)) { result.Trees++; result.Changed = true; }
                }
                if (result.Trees > 0) AddMarker(room, TreeMarker);
            }
        }
        else if (addTrees && room.transform.Find(TreeMarker) != null) result.AlreadyApplied++;

        if (addBoxes && room.transform.Find(BoxMarker) == null)
        {
            System.Random random = new System.Random(DeriveSeed(baseSeed, 303));
            if (random.NextDouble() < p.boxRoomChance)
            {
                for (int j = 0; j < p.maxBoxesPerRoom; j++)
                {
                    if (j > 0 && random.NextDouble() > p.extraBoxChance) break;
                    if (TryPlaceBox(room, random, p, singleBoxes, wideLeft, wideRight, ref result))
                    { result.Boxes++; result.Changed = true; }
                }
                if (result.Boxes > 0) AddMarker(room, BoxMarker);
            }
        }
        else if (addBoxes && room.transform.Find(BoxMarker) != null) result.AlreadyApplied++;

        if (addBarrels && room.transform.Find(BarrelMarker) == null)
        {
            System.Random random = new System.Random(DeriveSeed(baseSeed, 404));
            if (random.NextDouble() < p.barrelRoomChance)
            {
                for (int j = 0; j < p.maxBarrelsPerRoom; j++)
                {
                    if (j > 0 && random.NextDouble() > p.extraBarrelChance) break;
                    PropTile choice = barrels[random.Next(barrels.Length)];
                    if (TryPlaceProp(room, random, p, new[] { choice }, false, ref result))
                    { result.Barrels++; result.Changed = true; }
                }
                if (result.Barrels > 0) AddMarker(room, BarrelMarker);
            }
        }
        else if (addBarrels && room.transform.Find(BarrelMarker) != null) result.AlreadyApplied++;
        return result;
    }

    private static void AddMarker(RoomPreset room, string name)
    {
        GameObject marker = new GameObject(name);
        marker.transform.SetParent(room.transform, false);
        marker.hideFlags = HideFlags.HideInHierarchy;
    }

    private static bool TryPlaceStamp(RoomPreset room, List<Stamp> stamps, System.Random random,
        GoblinRoomStructuresProfile profile, ref Totals result)
    {
        for (int attempt = 0; attempt < 65; attempt++)
        {
            Stamp stamp = stamps[random.Next(stamps.Count)];
            Vector3Int origin = RandomCell(room.SourceBounds, random);
            if (!CanPlace(room, origin, stamp.Footprint, stamp.Blocked, profile)) { result.Rejected++; continue; }
            PaintStamp(room, origin, stamp, true);
            if (RoomPresetValidator.ValidatePreset(room, out _) && GoblinCombatSpaceSafety.HasRequiredSpace(room)) return true;
            PaintStamp(room, origin, stamp, false);
            result.Rejected++;
        }
        return false;
    }

    private static void PaintStamp(RoomPreset room, Vector3Int origin, Stamp stamp, bool add)
    {
        foreach (StampTile t in stamp.Tiles)
        {
            Tilemap map = t.Target == Target.Props ? room.props :
                t.Target == Target.OpaqueProps ? room.opaqueProps : room.overlays;
            Vector3Int pos = origin + t.Offset;
            map.SetTile(pos, add ? t.Tile : null);
            if (add)
            {
                map.SetTileFlags(pos, TileFlags.None);
                map.SetTransformMatrix(pos, t.Transform);
                map.SetColor(pos, t.Color);
            }
        }
    }

    private static bool TryPlaceBox(RoomPreset room, System.Random random, GoblinRoomStructuresProfile p,
        PropTile[] singles, PropTile left, PropTile right, ref Totals result)
    {
        // Box02 + Box03 are ONE horizontal grouped box. Never place either half on its own.
        bool wide = random.Next(4) == 0;
        if (wide) return TryPlaceProp(room, random, p, new[] { left, right }, true, ref result);
        return TryPlaceProp(room, random, p, new[] { singles[random.Next(singles.Length)] }, true, ref result);
    }

    private static bool TryPlaceProp(RoomPreset room, System.Random random, GoblinRoomStructuresProfile profile,
        PropTile[] tiles, bool box, ref Totals result)
    {
        // Tall boxes have virtual upper art (0,+1). Reserve it even though the game
        // correctly treats that upper footprint as non-colliding for breakable props.
        var footprint = new HashSet<Vector3Int>();
        var blocked = new HashSet<Vector3Int>();
        for (int x = 0; x < tiles.Length; x++)
        {
            var c = new Vector3Int(x, 0, 0);
            footprint.Add(c); blocked.Add(c);
            if (box) footprint.Add(c + Vector3Int.up);
        }
        for (int attempt = 0; attempt < 50; attempt++)
        {
            Vector3Int origin = RandomCell(room.SourceBounds, random);
            if (!CanPlace(room, origin, footprint, blocked, profile)) { result.Rejected++; continue; }
            for (int x = 0; x < tiles.Length; x++) room.props.SetTile(origin + new Vector3Int(x, 0, 0), tiles[x]);
            if (RoomPresetValidator.ValidatePreset(room, out _) && GoblinCombatSpaceSafety.HasRequiredSpace(room)) return true;
            for (int x = 0; x < tiles.Length; x++) room.props.SetTile(origin + new Vector3Int(x, 0, 0), null);
            result.Rejected++;
        }
        return false;
    }

    private static Vector3Int RandomCell(RectInt bounds, System.Random rng) =>
        new Vector3Int(rng.Next(bounds.xMin, bounds.xMax), rng.Next(bounds.yMin, bounds.yMax), 0);

    private static bool CanPlace(RoomPreset room, Vector3Int origin,
        HashSet<Vector3Int> footprint, HashSet<Vector3Int> blocked, GoblinRoomStructuresProfile p)
    {
        RectInt bounds = room.SourceBounds;
        var doors = new List<Vector3Int>();
        foreach (Vector2Int direction in DungeonMap.Directions4)
            if (room.HasDoor(direction) && room.TryGetDoorCell(direction, out Vector3Int door)) doors.Add(door);
        Vector2 center = bounds.center;
        int pad = Mathf.Max(0, p.minDistanceBetweenObjects);
        foreach (Vector3Int rel in footprint)
        {
            Vector3Int cell = origin + rel;
            if (!bounds.Contains((Vector2Int)cell) || !room.floor.HasTile(cell) || room.walls.HasTile(cell) ||
                room.props.HasTile(cell) || room.opaqueProps.HasTile(cell) || room.overlays.HasTile(cell) ||
                (room.wallOverlays != null && room.wallOverlays.HasTile(cell))) return false;
            foreach (Vector3Int door in doors)
                if (Mathf.Abs(door.x - cell.x) + Mathf.Abs(door.y - cell.y) <= p.doorClearance) return false;
            if (blocked.Contains(rel) && Mathf.Abs(cell.x - center.x) + Mathf.Abs(cell.y - center.y) <= p.centerClearance)
                return false;
            if (pad > 0 && blocked.Contains(rel))
            {
                for (int dx = -pad; dx <= pad; dx++)
                    for (int dy = -pad; dy <= pad; dy++)
                    {
                        if (Mathf.Abs(dx) + Mathf.Abs(dy) > pad) continue;
                        Vector3Int adjacent = cell + new Vector3Int(dx, dy, 0);
                        // Don't restrict the gap to walls: authored room borders are expected.
                        if (room.props.HasTile(adjacent) || room.opaqueProps.HasTile(adjacent)) return false;
                    }
            }
        }
        return true;
    }

    private static int DeriveSeed(int seed, int salt)
    {
        unchecked { return (seed * 16777619) ^ salt; }
    }

    private static int StableHash(string value, int seed)
    {
        unchecked
        {
            uint hash = 2166136261u ^ (uint)seed;
            foreach (char c in value) hash = (hash ^ c) * 16777619u;
            return (int)hash;
        }
    }
}
#endif

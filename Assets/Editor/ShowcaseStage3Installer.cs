#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

// Stage 3 only: original Easy configuration, entry return portals, demo shops,
// and separately the compact Slime encounter. Never touches campaign assets.
public static class ShowcaseStage3Installer
{
    private const string Hub = "Assets/Scenes/Showcase.unity";
    private const string SceneFolder = "Assets/Scenes/ShowcaseDungeons/";
    private const string Slime = SceneFolder + "Showcase_SlimeForest.unity";
    private const string GeneratorFolder = "Assets/GameData/Showcase/Generators/";
    private const string PortalPath = "Assets/Prefabs/World/Portal.prefab";
    private const string SelectorPath = "Assets/GameData/Showcase/ShowcaseDungeonFloorSelect.asset";
    private const string HelperName = "Showcase Dungeon Arrival";
    private const string ArenaName = "Showcase Slime Arena";
    private static readonly string[] Names = { "Showcase_Goblins", "Showcase_Skeletons", "Showcase_Golems", "Showcase_Desert" };
    private static readonly string[] Sources = {
        "Assets/Data/DungeonFloors/Goblins/GoblinFloorGenerator.asset",
        "Assets/Data/DungeonTest/ShellPack_Generator.asset",
        "Assets/Data/DungeonFloors/Golems/GolemFloorGenerator.asset",
        "Assets/Data/DungeonFloors/Desert/DesertFloorGenerator.asset"
    };
    private static readonly string[] SlimeTypes = { "SlimeSmall", "SlimeMedium", "SlimeHat", "SlimeSword", "SlimeBoss" };
    private static readonly Vector3Int[] Dirs = { Vector3Int.right, Vector3Int.left, Vector3Int.up, Vector3Int.down };

    [MenuItem("AbyssRPG/Showcase/4 - Restore Easy and Add Return Portals and Sales")]
    public static void UpdateDungeons()
    {
        if (!CanEdit()) return;
        try
        {
            // Validate all scene references before making the first change.
            LoadPortal();
            Require(AssetDatabase.LoadAssetAtPath<SceneAsset>(Hub) != null, "HUB scene missing.");
            for (int i = 0; i < Names.Length; i++)
            {
                var path = SceneFolder + Names[i] + ".unity";
                Require(AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null, "Missing scene " + path);
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                var builder = Single<DungeonBuilder>(scene);
                GetDemoGenerator(builder, Names[i]);
                GetOriginal(i);
                ValidateArrival(scene, builder.Floor, builder.Walls);
                Debug.Log("[Showcase stage 3] Preflight OK: " + Names[i]);
            }
            var hub = EditorSceneManager.OpenScene(Hub, OpenSceneMode.Single);
            var shops = GetShops(hub);
            Require(shops.Length == 2, "Expected two independent Showcase shops.");
            Require(shops.Any(s => s.showEquipment), "No Showcase shop has an equipment tab.");

            for (int i = 0; i < Names.Length; i++)
            {
                var scene = EditorSceneManager.OpenScene(SceneFolder + Names[i] + ".unity", OpenSceneMode.Single);
                var builder = Single<DungeonBuilder>(scene);
                var target = GetDemoGenerator(builder, Names[i]);
                var src = GetOriginal(i).GetPreset(DungeonDifficulty.Easy);
                var dest = target.GetPreset(DungeonDifficulty.Easy);
                Undo.RecordObject(target, "Restore Showcase Easy");
                dest.mainRooms = 3;
                dest.gridSize = src.gridSize;
                dest.minBranches = 2;
                dest.maxBranches = 2;
                dest.minBranchLength = 1;
                dest.maxBranchLength = 2;
                dest.minLoops = src.minLoops;
                dest.maxLoops = src.maxLoops;
                Record(target);
                builder.Difficulty = DungeonDifficulty.Easy;
                Record(builder);
                AddArrival(scene, builder.Floor, builder.Walls, builder.Props, builder.OpaqueProps, false);
                EditorSceneManager.MarkSceneDirty(scene);
                Require(EditorSceneManager.SaveScene(scene), "Cannot save " + scene.name);
                AssetDatabase.SaveAssets();
                Debug.Log("[Showcase stage 3] " + scene.name + ": Easy 3 main rooms, 2 branches (1-2 each), grid=" + dest.gridSize + ", loops=" + dest.minLoops + "-" + dest.maxLoops + "; return portal installed.");
            }
            hub = EditorSceneManager.OpenScene(Hub, OpenSceneMode.Single);
            shops = GetShops(hub);
            foreach (var shop in shops)
            {
                Undo.RecordObject(shop, "Showcase flat sale price");
                shop.showcaseFlatSalePrice = true;
                shop.buysMaterials = true;
                foreach (var good in shop.goods) if (good != null && good.item != null) good.price = 1;
                Record(shop);
                Debug.Log("[Showcase stage 3] " + shop.name + ": buy 1 G; sell 1 G per item; materials enabled.");
            }
            AssetDatabase.SaveAssets();
            Debug.Log("=== SHOWCASE STAGE 3 CORE COMPLETE ===\n4 original Easy presets restored; entry return portals installed; 2 demo shops updated.\nNo campaign assets or HUB tiles changed. Slime installation is a separate command.\nPlay Mode verification still required.");
        }
        catch (Exception e) { Debug.LogError("[Showcase stage 3] Stopped: " + e + "\nPreviously saved demo changes remain; rerun after resolving the issue."); }
    }

    [MenuItem("AbyssRPG/Showcase/5 - Enable Compact Slime Forest")]
    public static void EnableSlime()
    {
        if (!CanEdit()) return;
        try
        {
            Require(AssetDatabase.LoadAssetAtPath<SceneAsset>(Slime) != null, "Prepared Slime scene missing.");
            var settings = AssetDatabase.LoadAssetAtPath<DungeonFloorSelectSettings>(SelectorPath);
            Require(settings != null && settings.floors != null && settings.floors.Count(f => f != null && f.scene == "Showcase_SlimeForest" && f.requiredQuest == null) == 1, "Prepared Slime selector entry missing or locked.");
            var scene = EditorSceneManager.OpenScene(Slime, OpenSceneMode.Single);
            Require(All<DungeonBuilder>(scene).Length == 0, "Expected the extracted static Slime scene.");
            Require(All<ShowcaseLayout>(scene).Length == 0, "Old multi-zone layout is still present in the extracted scene.");
            Require(All<SceneEnemySpawner>(scene).Length == 0 && All<FixedEnemySpawn>(scene).Length == 0 && All<EnemyController>(scene).Length == 0,
                "An additional enemy spawner or enemy is already in the Slime scene; inspect before installing.");
            var grid = Single<Grid>(scene);
            var floor = Map(grid, "Floor"); var walls = Map(grid, "Walls");
            var props = Map(grid, "Props"); var opaque = Map(grid, "OpaqueProps");
            ValidateArrival(scene, floor, walls);
            var defaultSpawns = All<SceneSpawnPoint>(scene).Where(s => new SerializedObject(s).FindProperty("isDefault").boolValue).ToArray();
            Require(defaultSpawns.Length == 1, "Expected one default arrival point in the Slime scene.");
            var entry = grid.WorldToCell(defaultSpawns[0].transform.position);
            DungeonCellRules.Rebuild(props, opaque);
            Require(DungeonCellRules.IsWalkable(entry, floor, walls), "Slime entry is blocked: " + entry);
            var reachable = Distances(entry, floor, walls);
            Require(reachable.Count >= 20, "Not enough walkable cells connected to the Slime entry.");
            var prefabs = SlimeTypes.Select(LoadEnemy).ToArray();
            var lord = LoadEnemy("SlimeLord");
            var existing = All<ShowcaseSlimeArena>(scene);
            Require(existing.Length <= 1, "Duplicate Slime arena components.");
            Vector3Int bossCell; Vector3Int[] ordinaryCells;
            if (existing.Length == 1 && existing[0].ordinaryCells != null && existing[0].ordinaryCells.Length == prefabs.Length)
            {
                bossCell = existing[0].bossCell; ordinaryCells = existing[0].ordinaryCells;
                Require(ordinaryCells.Concat(new[] { bossCell }).Distinct().Count() == prefabs.Length + 1 &&
                    ordinaryCells.Concat(new[] { bossCell }).All(c => c != entry && reachable.ContainsKey(c)), "Existing edited Slime spawn cells are invalid; correct in Inspector.");
            }
            else ChooseCells(entry, floor, walls, reachable, prefabs.Length, out bossCell, out ordinaryCells);
            // Do not rewrite any tile or move the player spawn.
            var arrival = AddArrival(scene, floor, walls, props, opaque, true);
            arrival.fixedEntryCell = entry;
            Record(arrival);
            var arena = existing.Length == 1 ? existing[0] : new GameObject(ArenaName).AddComponent<ShowcaseSlimeArena>();
            Undo.RecordObject(arena, "Configure compact Slime encounter");
            arena.arrival = arrival; arena.ordinaryPrefabs = prefabs; arena.ordinaryCells = ordinaryCells;
            arena.bossPrefab = lord; arena.bossCell = bossCell; arena.enabled = true;
            Record(arena);
            var fog = grid.transform.Find("Fog");
            if (fog != null && fog.TryGetComponent(out TilemapRenderer renderer)) { renderer.enabled = true; Record(renderer); }
            EditorSceneManager.MarkSceneDirty(scene);
            Require(EditorSceneManager.SaveScene(scene), "Cannot save compact Slime scene.");
            var build = EditorBuildSettings.scenes.ToList();
            var index = build.FindIndex(s => s.path == Slime);
            if (index < 0) build.Add(new EditorBuildSettingsScene(Slime, true));
            else build[index] = new EditorBuildSettingsScene(Slime, true);
            EditorBuildSettings.scenes = build.ToArray();
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = arena.gameObject;
            for (int i = 0; i < ordinaryCells.Length; i++) Debug.Log("[Showcase slime] " + SlimeTypes[i] + " at " + ordinaryCells[i]);
            Debug.Log("=== SHOWCASE SLIME FOREST ENABLED ===\nEntry=" + entry + ", boss=" + bossCell + ", reachable cells=" + reachable.Count + ".\nFive ordinary slimes + Slime Lord; entry and boss-return portals.\nPositions were chosen from reachable walkable cells, not hand-labelled rooms. Inspect the selected arena gizmos and adjust if needed. No tiles modified.");
        }
        catch (Exception e) { Debug.LogError("[Showcase slime] Stopped: " + e); }
    }

    private static void ChooseCells(Vector3Int entry, Tilemap floor, Tilemap walls, Dictionary<Vector3Int,int> distance, int count, out Vector3Int boss, out Vector3Int[] normal)
    {
        // Use a broad interior cell near the far end, not a one-tile corridor.
        var candidates = distance.Keys.Where(c => distance[c] >= 5 && Clearance(c, floor, walls) >= 1).ToList();
        Require(candidates.Count >= count + 1, "Not enough open interior spawn cells; inspect the map.");
        int maxDistance = candidates.Max(c => distance[c]);
        boss = candidates.Where(c => distance[c] >= maxDistance - 3)
            .OrderByDescending(c => Clearance(c, floor, walls)).ThenByDescending(c => distance[c]).ThenBy(c => c.x).ThenBy(c => c.y).First();
        var bossAt = boss;
        var fromBoss = Distances(bossAt, floor, walls);
        var ordinary = candidates.Where(c => c != bossAt && fromBoss.ContainsKey(c) && fromBoss[c] >= 5 && distance[c] <= maxDistance - 3).ToList();
        Require(ordinary.Count >= count, "Not enough ordinary spawn cells separated from the boss.");
        // Cluster near the first broad area on the route; preserve a safe entry.
        var anchor = ordinary.OrderBy(c => distance[c]).ThenByDescending(c => Clearance(c, floor, walls)).ThenBy(c => c.x).ThenBy(c => c.y).First();
        var fromAnchor = Distances(anchor, floor, walls);
        var selected = new List<Vector3Int>();
        foreach (var cell in ordinary.OrderBy(c => fromAnchor[c]).ThenByDescending(c => Clearance(c, floor, walls)).ThenBy(c => c.x).ThenBy(c => c.y))
        {
            if (selected.Any(s => (s - cell).sqrMagnitude < 4)) continue;
            selected.Add(cell); if (selected.Count == count) break;
        }
        if (selected.Count < count)
            foreach (var cell in ordinary.OrderBy(c => fromAnchor[c]).ThenBy(c => c.x).ThenBy(c => c.y))
            { if (!selected.Contains(cell)) selected.Add(cell); if (selected.Count == count) break; }
        Require(selected.Count == count, "Could not choose the required ordinary spawn count.");
        normal = selected.ToArray();
    }
    private static int Clearance(Vector3Int c, Tilemap floor, Tilemap walls)
    {
        int clear = 0;
        for (int r = 1; r <= 3; r++)
        {
            bool ok = true;
            for (int x = -r; x <= r && ok; x++) for (int y = -r; y <= r; y++)
                if (!DungeonCellRules.IsWalkable(c + new Vector3Int(x,y,0), floor, walls)) { ok = false; break; }
            if (!ok) break; clear = r;
        }
        return clear;
    }
    private static Dictionary<Vector3Int,int> Distances(Vector3Int start, Tilemap floor, Tilemap walls)
    {
        var dist = new Dictionary<Vector3Int,int> { { start, 0 } }; var q = new Queue<Vector3Int>(); q.Enqueue(start);
        while (q.Count > 0)
        {
            var c = q.Dequeue();
            foreach (var d in Dirs)
            {
                var n = c + d;
                if (dist.ContainsKey(n) || !DungeonCellRules.IsWalkable(n, floor, walls)) continue;
                dist.Add(n, dist[c]+1); q.Enqueue(n);
            }
        }
        return dist;
    }
    private static void ValidateArrival(Scene scene, Tilemap floor, Tilemap walls)
    {
        Require(floor != null && walls != null, scene.name + ": missing Floor/Walls.");
        Single<Grid>(scene); Single<EntitySpawner>(scene);
        Require(All<ShowcaseDungeonArrival>(scene).Length <= 1, scene.name + ": duplicate arrival helper.");
    }
    private static ShowcaseDungeonArrival AddArrival(Scene scene, Tilemap floor, Tilemap walls, Tilemap props, Tilemap opaque, bool fixedMap)
    {
        ValidateArrival(scene, floor, walls);
        var old = All<ShowcaseDungeonArrival>(scene);
        var helper = old.Length == 1 ? old[0] : new GameObject(HelperName).AddComponent<ShowcaseDungeonArrival>();
        Undo.RecordObject(helper, "Configure Showcase arrival portal");
        helper.spawner = Single<EntitySpawner>(scene); helper.grid = Single<Grid>(scene);
        helper.floor = floor; helper.walls = walls; helper.props = props; helper.opaqueProps = opaque;
        helper.portalPrefab = LoadPortal(); helper.fixedMap = fixedMap; helper.enabled = true;
        Record(helper); return helper;
    }
    private static GridPathGenerator GetDemoGenerator(DungeonBuilder builder, string name)
    {
        var p = new SerializedObject(builder).FindProperty("generator");
        var a = p != null ? p.objectReferenceValue as GridPathGenerator : null;
        Require(a != null && AssetDatabase.GetAssetPath(a) == GeneratorFolder + name + "_Generator.asset", name + ": expected independent Showcase generator.");
        Require(a.GetPreset(DungeonDifficulty.Easy).difficulty == DungeonDifficulty.Easy, name + ": missing Easy preset.");
        return a;
    }
    private static GridPathGenerator GetOriginal(int index)
    {
        var a = AssetDatabase.LoadAssetAtPath<GridPathGenerator>(Sources[index]);
        Require(a != null && a.GetPreset(DungeonDifficulty.Easy).difficulty == DungeonDifficulty.Easy, "Original Easy generator missing: " + Sources[index]);
        var easy = a.GetPreset(DungeonDifficulty.Easy);
        Require(easy.mainRooms == 3 && easy.minBranches == 2 && easy.maxBranches == 2 && easy.minBranchLength == 1 && easy.maxBranchLength == 2,
            "Original Easy configuration has changed locally: " + Sources[index] + ". Inspect before restoring.");
        return a;
    }
    private static ShopData[] GetShops(Scene scene)
    {
        var result = new List<ShopData>();
        foreach (var npc in All<ShopkeeperNpc>(scene))
        {
            var p = new SerializedObject(npc).FindProperty("shop"); var shop = p != null ? p.objectReferenceValue as ShopData : null;
            Require(shop != null, "Missing shop on " + npc.name);
            var path = AssetDatabase.GetAssetPath(shop);
            Require((path.StartsWith("Assets/ShowcaseGenerated/", StringComparison.Ordinal) || path.StartsWith("Assets/GameData/Showcase/", StringComparison.Ordinal)) &&
                (shop.name == "ShowcaseGeneralStore" || shop.name == "ShowcaseBlacksmith"), "Refusing non-Showcase shop: " + path);
            Require(shop.goods != null, "Missing goods on " + shop.name);
            result.Add(shop);
        }
        return result.Distinct().ToArray();
    }
    private static ScenePortal LoadPortal()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PortalPath);
        var portal = prefab != null ? prefab.GetComponent<ScenePortal>() : null;
        Require(portal != null, "Original portal prefab missing."); return portal;
    }
    private static EnemyController LoadEnemy(string name)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Enemies/Slimes/" + name + ".prefab");
        var enemy = prefab != null ? prefab.GetComponent<EnemyController>() : null;
        Require(enemy != null && enemy.GetComponent<UnitStats>() != null, "Missing enemy prefab or stats: " + name); return enemy;
    }
    private static Tilemap Map(Grid grid, string name)
    {
        var matches = grid.GetComponentsInChildren<Tilemap>(true).Where(t => t.name == name).ToArray();
        Require(matches.Length == 1, "Expected exactly one " + name + " tilemap."); return matches[0];
    }
    private static T[] All<T>(Scene scene) where T : Component => scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<T>(true)).ToArray();
    private static T Single<T>(Scene scene) where T : Component
    { var a = All<T>(scene); Require(a.Length == 1, scene.name + ": expected one " + typeof(T).Name + ", got " + a.Length); return a[0]; }
    private static bool CanEdit() => !EditorApplication.isPlayingOrWillChangePlaymode && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();
    private static void Require(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }
    private static void Record(UnityEngine.Object obj)
    { EditorUtility.SetDirty(obj); if (PrefabUtility.IsPartOfPrefabInstance(obj)) PrefabUtility.RecordPrefabInstancePropertyModifications(obj); }
}
#endif

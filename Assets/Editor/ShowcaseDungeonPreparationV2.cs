#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// Stage 1: preserve the custom Slime area and prepare independent dungeon copies.
// Does not edit campaign scenes, original generator assets, UI code, saves or build list.
public static class ShowcaseDungeonPreparationV2
{
    private const string HubPath = "Assets/Scenes/Showcase.unity";
    private const string SceneFolder = "Assets/Scenes/ShowcaseDungeons";
    private const string DataFolder = "Assets/GameData/Showcase";
    private const string GeneratorFolder = DataFolder + "/Generators";
    private const string SelectorPath = DataFolder + "/ShowcaseDungeonFloorSelect.asset";
    private const string PortalPath = "Assets/Prefabs/World/Portal.prefab";
    private const string PortalName = "Showcase Dungeon Portal";
    private static readonly string[] Sources = {
        HubPath, // The custom Slime area is extracted from the current HUB copy.
        "Assets/Scenes/Dungeons Floor/DungeonFloor01_Goblins.unity",
        "Assets/Scenes/Dungeons Floor/DungeonTest.unity",
        "Assets/Scenes/Dungeons Floor/DungeonFloor03_Golems.unity",
        "Assets/Scenes/Dungeons Floor/DungeonFloor04_Desert.unity"
    };
    private static readonly string[] Destinations = {
        "Showcase_SlimeForest", "Showcase_Goblins", "Showcase_Skeletons",
        "Showcase_Golems", "Showcase_Desert"
    };
    private static readonly string[] Titles = {
        "Slime Forest", "Goblin Dungeon", "Skeleton Dungeon", "Golem Dungeon", "Desert Dungeon"
    };

    [MenuItem("AbyssRPG/Showcase/1 - Prepare Separate Dungeons V2")]
    public static void Prepare()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var created = new List<string>();
        GameObject newPortal = null;
        bool hubSaved = false;
        string originalScene = SceneManager.GetActiveScene().path;
        try
        {
            Require(AssetDatabase.LoadAssetAtPath<SceneAsset>(HubPath) != null, "Showcase scene is missing.");
            Require(!SceneManager.GetActiveScene().isDirty, "Save your active scene before running this tool.");
            var portalPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PortalPath);
            Require(portalPrefab != null && portalPrefab.GetComponent<ScenePortal>() != null, "Original Portal prefab is missing or has no ScenePortal.");
            string sourceSettingsPath = AssetDatabase.FindAssets("t:DungeonFloorSelectSettings")
                .Select(AssetDatabase.GUIDToAssetPath)
                .FirstOrDefault(p => p.EndsWith("/Resources/DungeonFloorSelect.asset", StringComparison.Ordinal));
            Require(!string.IsNullOrEmpty(sourceSettingsPath), "Original DungeonFloorSelect settings path missing.");
            var sourceSettings = AssetDatabase.LoadAssetAtPath<DungeonFloorSelectSettings>(sourceSettingsPath);
            Require(sourceSettings != null && sourceSettings.floors != null && sourceSettings.floors.Length > 0, "Original DungeonFloorSelect settings missing.");
            foreach (var source in Sources)
                Require(AssetDatabase.LoadAssetAtPath<SceneAsset>(source) != null, "Original scene missing: " + source);
            foreach (var dest in Destinations)
                Require(!Exists(SceneFolder + "/" + dest + ".unity"), "Existing Showcase copy found: " + dest + ". Nothing overwritten.");
            Require(!Exists(SelectorPath), "Existing Showcase selector asset found. Nothing overwritten.");
            for (int i = 1; i < Destinations.Length; i++)
                Require(!Exists(GeneratorFolder + "/" + Destinations[i] + "_Generator.asset"), "Existing Showcase generator found: " + Destinations[i]);

            // Validate the real HUB spawn and chosen portal cell before creating anything.
            Scene hub = EditorSceneManager.OpenScene(HubPath, OpenSceneMode.Single);
            var layout = All<ShowcaseLayout>(hub).Single();
            Require(layout.grid != null && layout.floor != null && layout.walls != null && layout.spawner != null, "Missing Showcase layout references.");
            Require(!hub.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).Any(t => t.name == PortalName), "Prepared portal already exists.");
            var spawn = All<SceneSpawnPoint>(hub).Single(s => {
                var p = new SerializedObject(s).FindProperty("isDefault");
                return p != null && p.boolValue;
            });
            var cell = layout.grid.WorldToCell(spawn.transform.position) + Vector3Int.right;
            Require(layout.floor.HasTile(cell) && !layout.walls.HasTile(cell), "Cell immediately right of player spawn has no floor or contains a wall. Paint/clear that cell and rerun.");
            Require((layout.props == null || !layout.props.HasTile(cell)) && (layout.opaqueProps == null || !layout.opaqueProps.HasTile(cell)), "A prop occupies the requested portal cell.");
            if (layout.pairs != null)
                Require(!layout.pairs.Any(p => p != null && p.hubPortal != null && layout.grid.WorldToCell(p.hubPortal.position) == cell), "An old HUB portal already occupies the requested cell. Move it first; keep all zone return anchors until extraction.");

            // Validate the compact forest before creating anything. Never fall back to the campaign forest.
            var slime = SlimePair(layout);
            var slimeCells = CountSlimeCells(layout, slime);
            Require(slimeCells > 9, "The custom Slime area is still only the initial staging pad or was deleted. Restore your painted map first.");
            Debug.Log("[Showcase] Custom Slime floor cells to preserve: " + slimeCells);

            EnsureFolder(SceneFolder);
            EnsureFolder(GeneratorFolder);
            var sceneMap = new Dictionary<string, string>(StringComparer.Ordinal) { { "Town", "Showcase" } };
            sceneMap.Add("SlimeForest", Destinations[0]);
            for (int i = 1; i < Sources.Length; i++)
                sceneMap.Add(Path.GetFileNameWithoutExtension(Sources[i]), Destinations[i]);
            for (int i = 0; i < Sources.Length; i++)
            {
                string dst = SceneFolder + "/" + Destinations[i] + ".unity";
                Require(AssetDatabase.CopyAsset(Sources[i], dst), "Cannot copy " + Sources[i]);
                created.Add(dst);
                Scene scene = EditorSceneManager.OpenScene(dst, OpenSceneMode.Single);
                var builders = All<DungeonBuilder>(scene);
                if (i == 0)
                {
                    Require(builders.Length == 0, "The custom HUB unexpectedly contains a DungeonBuilder.");
                    ExtractSlimeMap(scene, slimeCells);
                    Debug.Log("[Showcase stage 1] Preserved the custom hand-painted Slime map from the HUB. Enemy placement and boss exit are not configured yet.");
                }
                else
                {
                    Require(builders.Length == 1, "Expected exactly one DungeonBuilder in " + scene.name);
                    CopyGenerator(builders[0], Destinations[i], created);
                }
                int redirects = i == 0 ? 0 : RedirectExits(scene, sceneMap);
                if (i != 0) Require(redirects > 0, "No known exit destinations were found in " + scene.name);
                EditorSceneManager.MarkSceneDirty(scene);
                Require(EditorSceneManager.SaveScene(scene), "Could not save " + dst);
                // Persist generated assets before opening another scene can unload them.
                AssetDatabase.SaveAssets();
                Debug.Log("[Showcase stage 1] " + scene.name + ": " + redirects + " destination fields remapped.");
            }

            // Opening scenes in Single mode may unload unreferenced assets.
            // Reload by path; never rely on the earlier Unity object reference.
            sourceSettings = AssetDatabase.LoadAssetAtPath<DungeonFloorSelectSettings>(sourceSettingsPath);
            Require(sourceSettings != null && sourceSettings.floors != null && sourceSettings.floors.Length > 0,
                "Original DungeonFloorSelect settings could not be reloaded: " + sourceSettingsPath);
            var selector = Object.Instantiate(sourceSettings);
            selector.name = "ShowcaseDungeonFloorSelect";
            selector.floors = Enumerable.Range(0, Sources.Length).Select(i => {
                string sourceScene = i == 0 ? "SlimeForest" : Path.GetFileNameWithoutExtension(Sources[i]);
                var old = sourceSettings.floors.FirstOrDefault(f => f != null && f.scene == sourceScene);
                return new DungeonFloorSelectSettings.Floor {
                    label = i == 0 ? "[Forest]" : (old != null ? old.label : "[B" + i + "]"),
                    title = old != null ? old.title : Titles[i],
                    scene = Destinations[i], requiredQuest = null, clearQuest = null,
                    art = old != null ? old.art : null,
                    artFace = old != null ? old.artFace : 0.3f,
                    recommendedLevel = 0,
                    color = old != null ? old.color : new Color(0.18f, 0.32f, 0.20f, 1f)
                };
            }).ToArray();
            AssetDatabase.CreateAsset(selector, SelectorPath);
            created.Add(SelectorPath);
            AssetDatabase.SaveAssets();

            hub = EditorSceneManager.OpenScene(HubPath, OpenSceneMode.Single);
            layout = All<ShowcaseLayout>(hub).Single();
            portalPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PortalPath);
            Require(portalPrefab != null && portalPrefab.GetComponent<ScenePortal>() != null,
                "Original Portal prefab could not be reloaded: " + PortalPath);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(portalPrefab, hub);
            Require(go != null, "Portal instantiation failed.");
            newPortal = go;
            Undo.RegisterCreatedObjectUndo(go, "Prepare Showcase portal");
            go.name = PortalName;
            go.transform.position = layout.grid.GetCellCenterWorld(cell);
            var portal = go.GetComponent<ScenePortal>();
            portal.Configure(layout.spawner, Destinations[1], string.Empty);
            // Integration must explicitly connect the new settings before enabling travel.
            portal.enabled = false;
            foreach (var old in go.GetComponentsInChildren<DemoTownDungeonPortal>(true)) old.enabled = false;
            PrefabUtility.RecordPrefabInstancePropertyModifications(go);
            PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform);
            PrefabUtility.RecordPrefabInstancePropertyModifications(portal);
            EditorUtility.SetDirty(portal);
            EditorSceneManager.MarkSceneDirty(hub);
            AssetDatabase.SaveAssets();
            Require(EditorSceneManager.SaveScene(hub), "Could not save HUB portal.");
            hubSaved = true;
            Selection.activeGameObject = go;
            Debug.Log("=== SHOWCASE DUNGEON PREPARATION: STAGE 1 COMPLETE ===\n" +
                "4 separate procedural scenes, 1 compact Slime scene (map only), 4 independent generator assets, 1 unlocked selector settings asset, 1 disabled HUB portal.\n" +
                "Original scenes, room libraries, old HUB portals, shop assets, campaign scripts and build list unchanged.\n" +
                "Do not enable the new portal or run the copied scenes until runtime routing/session isolation is installed.\n" +
                "Next: original selector integration, compact Slime enemies and boss exit, F9/scene-name dependencies, transfer/save isolation, death and last-boss routing.");
        }
        catch (Exception ex)
        {
            // Never roll back a committed HUB after the final successful save.
            if (!hubSaved)
            {
                var active = SceneManager.GetActiveScene();
                if (newPortal != null) Object.DestroyImmediate(newPortal);
                if (created.Contains(active.path)) EditorSceneManager.OpenScene(HubPath, OpenSceneMode.Single);
                int removed = 0;
                foreach (var path in created.AsEnumerable().Reverse())
                {
                    if (!Exists(path)) continue;
                    if (AssetDatabase.DeleteAsset(path)) removed++;
                    else Debug.LogWarning("[Showcase stage 1] Rollback could not remove: " + path);
                }
                Debug.Log("[Showcase stage 1] Rollback removed " + removed + " newly generated assets. Original HUB and campaign assets were not deleted.");
                AssetDatabase.Refresh();
                if (!string.IsNullOrEmpty(originalScene) && originalScene != SceneManager.GetActiveScene().path && AssetDatabase.LoadAssetAtPath<SceneAsset>(originalScene) != null)
                    EditorSceneManager.OpenScene(originalScene, OpenSceneMode.Single);
            }
            Debug.LogError("[Showcase stage 1] Preparation stopped: " + ex.Message + "\n" + ex);
        }
    }

    // The old ShowcaseLayout uses this exact nearest-center partition to show zones.
    // Keep the same partition, including painted walls and decoration outside Floor.
    private static ShowcaseLayout.PortalPair SlimePair(ShowcaseLayout layout)
    {
        Require(layout.hubCenter != null && layout.pairs != null && layout.pairs.Length == 5,
            "Original five-zone layout references are required for map extraction.");
        Require(layout.pairs.All(p => p != null && p.zonePortal != null),
            "Do not delete or move the old remote zone return markers before extraction.");
        var matches = layout.pairs.Where(p => p.zoneName != null &&
            p.zoneName.IndexOf("Slime", StringComparison.OrdinalIgnoreCase) >= 0).ToArray();
        Require(matches.Length == 1, "Could not identify the custom Slime zone uniquely.");
        return matches[0];
    }

    private static bool InSlime(ShowcaseLayout layout, ShowcaseLayout.PortalPair slime, Vector3Int cell)
    {
        float best = (cell - layout.grid.WorldToCell(layout.hubCenter.position)).sqrMagnitude;
        ShowcaseLayout.PortalPair region = null;
        foreach (var pair in layout.pairs)
        {
            float distance = (cell - layout.grid.WorldToCell(pair.zonePortal.position)).sqrMagnitude;
            if (distance < best) { best = distance; region = pair; }
        }
        return region == slime;
    }

    private static int CountSlimeCells(ShowcaseLayout layout, ShowcaseLayout.PortalPair slime)
    {
        int count = 0;
        foreach (var c in layout.floor.cellBounds.allPositionsWithin)
            if (layout.floor.HasTile(c) && InSlime(layout, slime, c)) count++;
        return count;
    }

    private static void ExtractSlimeMap(Scene scene, int expectedFloorCells)
    {
        var layout = All<ShowcaseLayout>(scene).Single();
        var slime = SlimePair(layout);
        var entryCell = layout.grid.WorldToCell(slime.zonePortal.position);
        var entryWorld = layout.grid.GetCellCenterWorld(entryCell);
        Require(layout.floor.HasTile(entryCell) && !layout.walls.HasTile(entryCell),
            "The Slime arrival cell is not walkable.");
        var spawn = All<SceneSpawnPoint>(scene).Single(s => {
            var p = new SerializedObject(s).FindProperty("isDefault");
            return p != null && p.boolValue;
        });
        // Preserve tile assets, tile colors, transforms and renderer settings.
        // Only the new copy is edited; no tile in the HUB is removed.
        foreach (var map in layout.grid.GetComponentsInChildren<UnityEngine.Tilemaps.Tilemap>(true))
        {
            if (map == layout.fogMap) { map.ClearAllTiles(); continue; }
            var remove = new List<Vector3Int>();
            foreach (var c in map.cellBounds.allPositionsWithin)
                if (map.HasTile(c) && !InSlime(layout, slime, c)) remove.Add(c);
            foreach (var c in remove) map.SetTile(c, null);
            map.CompressBounds();
            EditorUtility.SetDirty(map);
        }
        Require(CountSlimeCells(layout, slime) == expectedFloorCells,
            "Slime floor count changed during extraction.");
        // Retain all original systems, but remove the old multi-zone travel controller,
        // NPCs and portal objects from the copied scene only.
        spawn.transform.position = entryWorld;
        EditorUtility.SetDirty(spawn.transform);
        if (PrefabUtility.IsPartOfPrefabInstance(spawn.transform))
            PrefabUtility.RecordPrefabInstancePropertyModifications(spawn.transform);
        if (layout.cameraFollow != null)
        {
            var camera = layout.cameraFollow.transform;
            camera.position = new Vector3(entryWorld.x, entryWorld.y, camera.position.z);
            EditorUtility.SetDirty(camera);
        }
        if (layout.npcs != null) Object.DestroyImmediate(layout.npcs.gameObject);
        var portalRoots = scene.GetRootGameObjects().Where(g => g.name == "Showcase Portals").ToArray();
        Require(portalRoots.Length == 1, "Expected original Showcase Portals root in the copied scene.");
        Object.DestroyImmediate(portalRoots[0]);
        // Existing scene-loading portals are deliberately kept disabled until runtime integration.
        foreach (var portal in All<ScenePortal>(scene)) { portal.enabled = false; EditorUtility.SetDirty(portal); }
        if (layout.fogMap != null)
        {
            var renderer = layout.fogMap.GetComponent<UnityEngine.Tilemaps.TilemapRenderer>();
            if (renderer != null) { renderer.enabled = true; EditorUtility.SetDirty(renderer); }
        }
        Object.DestroyImmediate(layout.gameObject);
        Debug.Log("[Showcase] Extracted " + expectedFloorCells + " Slime floor cells; arrival cell " + entryCell + ".");
    }

    [MenuItem("AbyssRPG/Showcase/2 - Move Existing Showcase Shop Assets")]
    public static void MoveShops()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        const string old = "Assets/ShowcaseGenerated";
        if (!EditorUtility.DisplayDialog("Move Showcase shops?",
            "Move only ShowcaseGeneralStore.asset and ShowcaseBlacksmith.asset to Assets/GameData/Showcase. Unity keeps their GUIDs and scene references. No other asset is moved or deleted.",
            "Move", "Cancel")) return;
        try
        {
            EnsureFolder(DataFolder);
            var names = new[] { "ShowcaseGeneralStore.asset", "ShowcaseBlacksmith.asset" };
            foreach (string name in names)
            {
                string from = old + "/" + name, to = DataFolder + "/" + name;
                bool existsFrom = Exists(from), existsTo = Exists(to);
                Require(existsFrom != existsTo, "Expected one existing copy of " + name + " (old or new location).");
                Require(AssetDatabase.LoadAssetAtPath<ShopData>(existsFrom ? from : to) != null, "Not a ShopData asset: " + name);
                if (existsFrom) Require(string.IsNullOrEmpty(AssetDatabase.ValidateMoveAsset(from, to)), "Cannot move " + name);
            }
            foreach (string name in names)
            {
                string from = old + "/" + name, to = DataFolder + "/" + name;
                if (!Exists(from)) continue;
                string error = AssetDatabase.MoveAsset(from, to);
                Require(string.IsNullOrEmpty(error), error);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[Showcase] Shop assets are now in " + DataFolder + ". Empty old folder may be removed manually.");
        }
        catch (Exception ex) { Debug.LogError("[Showcase] Shop move stopped: " + ex.Message); }
    }

    private static void CopyGenerator(DungeonBuilder builder, string name, List<string> created)
    {
        var so = new SerializedObject(builder);
        var generator = so.FindProperty("generator");
        var source = generator != null ? generator.objectReferenceValue as GridPathGenerator : null;
        Require(source != null, builder.name + " does not use GridPathGenerator. No substitute created.");
        var copy = Object.Instantiate(source);
        copy.name = name + "_Generator";
        string path = GeneratorFolder + "/" + copy.name + ".asset";
        AssetDatabase.CreateAsset(copy, path);
        created.Add(path);
        var settings = new SerializedObject(copy);
        var presets = settings.FindProperty("presets");
        Require(presets != null && presets.isArray, "GridPathGenerator difficulty preset array missing.");
        SerializedProperty easy = null;
        for (int i = 0; i < presets.arraySize; i++)
        {
            var candidate = presets.GetArrayElementAtIndex(i);
            var difficulty = candidate.FindPropertyRelative("difficulty");
            if (difficulty != null && difficulty.intValue == (int)DungeonDifficulty.Easy) { easy = candidate; break; }
        }
        Require(easy != null, "Easy difficulty preset missing in " + source.name);
        SetInt(easy, "mainRooms", 5);
        SetInt(easy, "gridSize", Mathf.Max(5, easy.FindPropertyRelative("gridSize").intValue));
        SetInt(easy, "minBranches", 1);
        SetInt(easy, "maxBranches", 1);
        SetInt(easy, "minBranchLength", 1);
        SetInt(easy, "maxBranchLength", 2);
        SetInt(easy, "minLoops", 0);
        SetInt(easy, "maxLoops", 0);
        // Room libraries, tile sets, population, post-process and room art are untouched.
        settings.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(copy);
        generator.objectReferenceValue = copy;
        so.ApplyModifiedPropertiesWithoutUndo();
        builder.Difficulty = DungeonDifficulty.Easy;
        EditorUtility.SetDirty(builder);
        if (PrefabUtility.IsPartOfPrefabInstance(builder)) PrefabUtility.RecordPrefabInstancePropertyModifications(builder);
        Debug.Log("[Showcase stage 1] " + name + ": Easy, 5 main rooms + 1 branch (1-2 rooms); original room library retained.");
    }

    private static int RedirectExits(Scene scene, Dictionary<string,string> mapping)
    {
        int count = 0;
        foreach (var component in All<MonoBehaviour>(scene))
        {
            if (component == null) continue;
            bool portal = component is ScenePortal;
            bool boss = component is DemoBossExits;
            bool golem = component.GetType().Name == "GolemGateSequence";
            if (!portal && !boss && !golem) continue;
            var so = new SerializedObject(component);
            if (portal)
            {
                var p = so.FindProperty("targetScene");
                if (p != null && p.stringValue == "Town")
                {
                    var spawn = so.FindProperty("targetSpawnId");
                    if (spawn != null) spawn.stringValue = "Start";
                }
                count += Remap(so, "targetScene", mapping);
            }
            if (boss || golem)
            {
                count += Remap(so, "nextFloorScene", mapping);
                count += Remap(so, "townScene", mapping);
                var spawn = so.FindProperty("townSpawnId");
                if (spawn != null) spawn.stringValue = "Start";
                var sign = so.FindProperty("townSignText");
                if (sign != null) sign.stringValue = "To HUB";
                var flag = so.FindProperty("markGoblinBossCleared");
                if (flag != null) flag.boolValue = false;
                var message = so.FindProperty("openedMessage");
                if (message != null) message.stringValue = message.stringValue.Replace("Town", "HUB");
            }
            if (so.ApplyModifiedPropertiesWithoutUndo())
            {
                EditorUtility.SetDirty(component);
                if (PrefabUtility.IsPartOfPrefabInstance(component)) PrefabUtility.RecordPrefabInstancePropertyModifications(component);
            }
        }
        return count;
    }

    private static int Remap(SerializedObject so, string key, Dictionary<string,string> mapping)
    {
        var p = so.FindProperty(key);
        if (p == null || p.propertyType != SerializedPropertyType.String || !mapping.TryGetValue(p.stringValue, out string value)) return 0;
        p.stringValue = value;
        return 1;
    }
    private static void SetInt(SerializedProperty parent, string key, int value)
    {
        var p = parent.FindPropertyRelative(key);
        Require(p != null, "Difficulty preset missing field: " + key);
        p.intValue = value;
    }
    private static bool Exists(string path) => AssetDatabase.LoadMainAssetAtPath(path) != null || File.Exists(path);
    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        var parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        Require(!string.IsNullOrEmpty(AssetDatabase.CreateFolder(parent, Path.GetFileName(path))), "Cannot create folder " + path);
    }
    private static T[] All<T>(Scene scene) where T : Component => scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<T>(true)).ToArray();
    private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
}
#endif

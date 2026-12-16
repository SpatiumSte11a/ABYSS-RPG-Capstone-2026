#if UNITY_EDITOR
using System;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Stage 2: wire the prepared HUB and four procedural dungeon copies only.
// Does not delete tiles, overwrite a campaign scene or touch campaign assets.
public static class ShowcaseRuntimeInstaller
{
    private const string Hub = "Assets/Scenes/Showcase.unity";
    private const string Folder = "Assets/Scenes/ShowcaseDungeons/";
    private const string Selector = "Assets/GameData/Showcase/ShowcaseDungeonFloorSelect.asset";
    private static readonly string[] Names = { "Showcase_Goblins", "Showcase_Skeletons", "Showcase_Golems", "Showcase_Desert" };
    [MenuItem("AbyssRPG/Showcase/3 - Install Runtime Stage 2")]
    public static void Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        try
        {
            Require(AssetDatabase.LoadAssetAtPath<SceneAsset>(Hub) != null, "Missing prepared HUB.");
            Require(AssetDatabase.LoadAssetAtPath<SceneAsset>(Folder + "Showcase_SlimeForest.unity") != null, "Missing extracted Slime map.");
            foreach (var name in Names)
                Require(AssetDatabase.LoadAssetAtPath<SceneAsset>(Folder + name + ".unity") != null, "Missing prepared scene: " + name);
            var settings = AssetDatabase.LoadAssetAtPath<DungeonFloorSelectSettings>(Selector);
            Require(settings != null && settings.floors != null && settings.floors.Length == 5, "Missing prepared floor selector.");
            Require(settings.floors.All(f => f != null && f.requiredQuest == null && f.clearQuest == null), "Prepared selector still has quest requirements.");
            Require(Names.All(n => settings.floors.Count(f => f.scene == n) == 1), "Selector destinations do not match the prepared scenes.");
            Require(DungeonFloorSelectSettings.Current != null, "Original selector art/settings missing in Resources.");
            // Preflight the HUB before editing anything.
            var scene = EditorSceneManager.OpenScene(Hub, OpenSceneMode.Single);
            var layout = All<ShowcaseLayout>(scene).Single();
            Require(layout.grid != null && layout.floor != null && layout.walls != null && layout.spawner != null, "HUB layout references missing.");
            var portal = All<ScenePortal>(scene).Single(p => p.gameObject.name == "Showcase Dungeon Portal");
            var cell = layout.grid.WorldToCell(portal.transform.position);
            DungeonCellRules.Rebuild(layout.props, layout.opaqueProps);
            Require(DungeonCellRules.IsWalkable(cell, layout.floor, layout.walls), "HUB portal cell is blocked.");
            // Validate the prepared procedural copies; the F9 router uses the existing reloader if present.
            foreach (var name in Names)
            {
                scene = EditorSceneManager.OpenScene(Folder + name + ".unity", OpenSceneMode.Single);
                var builder = All<DungeonBuilder>(scene).Single();
                Require(builder.Difficulty == DungeonDifficulty.Easy, name + " is not Easy.");
                var generator = new SerializedObject(builder).FindProperty("generator").objectReferenceValue as GridPathGenerator;
                Require(generator != null && AssetDatabase.GetAssetPath(generator).StartsWith("Assets/GameData/Showcase/Generators/", StringComparison.Ordinal), name + " uses a shared or missing generator.");
                var easy = generator.GetPreset(DungeonDifficulty.Easy);
                Require(easy.mainRooms == 5 && easy.minBranches == 1 && easy.maxBranches == 1 && easy.minBranchLength == 1 && easy.maxBranchLength == 2, name + " does not have approved Variant B.");
                var rel = All<DungeonTestReloader>(scene);
                Require(rel.Length <= 1, name + " has multiple F9 reloaders.");
                // Existing inactive reloaders must be made usable by the debug router.
                Require(rel.Length == 0 || rel[0].gameObject.activeInHierarchy, name + " has an inactive F9 reloader; inspect before installing.");
                Debug.Log("[Showcase stage 2] Preflight OK: " + name);
            }
            foreach (var name in Names)
            {
                scene = EditorSceneManager.OpenScene(Folder + name + ".unity", OpenSceneMode.Single);
                var rel = All<DungeonTestReloader>(scene);
                if (rel.Length == 0)
                {
                    var helper = new GameObject("Showcase F9 Reloader");
                    helper.AddComponent<DungeonTestReloader>();
                }
                else rel[0].enabled = true;
                EditorSceneManager.MarkSceneDirty(scene);
                Require(EditorSceneManager.SaveScene(scene), "Cannot save " + name);
            }
            // Keep the existing scene list entries and their order; append only the demo scenes.
            // Slime is deliberately unavailable until the compact combat arena is configured.
            var build = EditorBuildSettings.scenes.ToList();
            foreach (string path in new[] { Hub }.Concat(Names.Select(n => Folder + n + ".unity")))
            {
                int index = build.FindIndex(s => s.path == path);
                if (index < 0) build.Add(new EditorBuildSettingsScene(path, true));
                else if (!build[index].enabled) build[index] = new EditorBuildSettingsScene(path, true);
            }
            var slimePath = Folder + "Showcase_SlimeForest.unity";
            int slimeIndex = build.FindIndex(s => s.path == slimePath);
            if (slimeIndex >= 0 && build[slimeIndex].enabled)
            {
                // Do not expose the map-only Slime scene as a playable destination.
                // A separate arena installer will enable it once its boss exit exists.
                build[slimeIndex] = new EditorBuildSettingsScene(slimePath, false);
            }
            // Reload references after Single-mode scene switches.
            scene = EditorSceneManager.OpenScene(Hub, OpenSceneMode.Single);
            layout = All<ShowcaseLayout>(scene).Single();
            portal = All<ScenePortal>(scene).Single(p => p.gameObject.name == "Showcase Dungeon Portal");
            settings = AssetDatabase.LoadAssetAtPath<DungeonFloorSelectSettings>(Selector);
            Require(settings != null, "Prepared selector failed to reload.");
            layout.enabled = true;
            layout.dungeonPortal = portal;
            layout.selectorSettings = settings;
            portal.Configure(layout.spawner, Names[0], string.Empty);
            portal.enabled = false; // the original selector arms it only after selection
            foreach (var legacy in portal.GetComponentsInChildren<DemoTownDungeonPortal>(true)) legacy.enabled = false;
            foreach (var root in scene.GetRootGameObjects().Where(g => g.name == "Showcase Portals"))
                root.SetActive(false); // retain for manual cleanup; never delete user art
            if (layout.fogMap != null && layout.fogMap.TryGetComponent(out UnityEngine.Tilemaps.TilemapRenderer renderer))
                renderer.enabled = false;
            Record(layout);
            Record(portal);
            EditorSceneManager.MarkSceneDirty(scene);
            Require(EditorSceneManager.SaveScene(scene), "Cannot save HUB.");
            EditorBuildSettings.scenes = build.ToArray();
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = portal.gameObject;
            Debug.Log("=== SHOWCASE STAGE 2 INSTALLED ===\n" +
                "HUB + 4 procedural scenes registered. Original campaign build entries preserved.\n" +
                "Original selector assigned; old portal root disabled; no tiles deleted.\n" +
                "Slime remains unavailable until compact arena setup.\n" +
                "Static setup only. Test HUB -> dungeon -> F9 -> boss -> HUB/stairs; verify save guard and death in Play Mode.");
        }
        catch (Exception ex)
        {
            Debug.LogError("[Showcase stage 2] Stopped: " + ex.Message + "\n" + ex + "\nNo campaign scenes or original generators were edited. Any already-saved demo reloader changes can be safely retained; rerun after fixing the reported issue.");
        }
    }
    private static void Record(UnityEngine.Object o)
    {
        EditorUtility.SetDirty(o);
        if (PrefabUtility.IsPartOfPrefabInstance(o)) PrefabUtility.RecordPrefabInstancePropertyModifications(o);
    }
    private static T[] All<T>(Scene scene) where T : Component => scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<T>(true)).ToArray();
    private static void Require(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }
}
#endif

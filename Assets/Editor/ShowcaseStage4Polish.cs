#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Two independent commands: portal labels are repeatable; spawn movement is
// an explicit one-time coordinate change with a preview and validation.
public static class ShowcaseStage4Polish
{
    private const string Hub = "Assets/Scenes/Showcase.unity";
    private const string Folder = "Assets/Scenes/ShowcaseDungeons/";
    private const string Slime = Folder + "Showcase_SlimeForest.unity";
    private const string Prefab = "Assets/Prefabs/FloatingText.prefab";
    private static readonly string[] Paths = { Hub, Slime, Folder + "Showcase_Goblins.unity", Folder + "Showcase_Skeletons.unity", Folder + "Showcase_Golems.unity", Folder + "Showcase_Desert.unity" };
    private static readonly Vector3Int[] Directions = { Vector3Int.right, Vector3Int.left, Vector3Int.up, Vector3Int.down };
    private static T[] All<T>(Scene scene) where T : Component => scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<T>(true)).ToArray();
    private static bool CanEdit() => !EditorApplication.isPlayingOrWillChangePlaymode && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();
    private static void Require(bool value, string error) { if (!value) throw new InvalidOperationException(error); }

    [MenuItem("AbyssRPG/Showcase/7 - Move Ordinary Slimes Down 4")]
    public static void MoveOrdinarySlimes()
    {
        if (!CanEdit()) return;
        try
        {
            var scene = EditorSceneManager.OpenScene(Slime, OpenSceneMode.Single);
            var arenas = All<ShowcaseSlimeArena>(scene);
            Require(arenas.Length == 1, "Expected exactly one compact Slime arena.");
            var arena = arenas[0]; var arrival = arena.arrival;
            Require(arrival != null && arrival.floor != null && arrival.walls != null && arrival.grid != null, "Missing Slime map references.");
            Require(arena.ordinaryCells != null && arena.ordinaryPrefabs != null && arena.ordinaryCells.Length == 5 && arena.ordinaryPrefabs.Length == 5, "Expected five ordinary spawn cells.");
            var before = arena.ordinaryCells.ToArray();
            var after = before.Select(c => c + Vector3Int.down * 4).ToArray();
            var boss = arena.bossCell;
            DungeonCellRules.Rebuild(arrival.props, arrival.opaqueProps);
            try
            {
                Require(DungeonCellRules.IsWalkable(arrival.fixedEntryCell, arrival.floor, arrival.walls), "Entry cell blocked.");
                var reached = new HashSet<Vector3Int> { arrival.fixedEntryCell };
                var queue = new Queue<Vector3Int>(); queue.Enqueue(arrival.fixedEntryCell);
                while (queue.Count > 0)
                {
                    var c = queue.Dequeue();
                    foreach (var dir in Directions)
                    {
                        var n = c + dir;
                        if (!reached.Contains(n) && DungeonCellRules.IsWalkable(n, arrival.floor, arrival.walls)) { reached.Add(n); queue.Enqueue(n); }
                    }
                }
                Require(after.Distinct().Count() == after.Length, "Duplicate destination cells.");
                for (int i = 0; i < after.Length; i++)
                    Require(after[i] != boss && after[i] != arrival.fixedEntryCell && reached.Contains(after[i]), "Blocked/occupied/unreachable target: " + (arena.ordinaryPrefabs[i] != null ? arena.ordinaryPrefabs[i].name : i.ToString()) + " " + before[i] + " -> " + after[i] + ". No cells changed.");
                var preview = string.Join("\n", before.Select((c,i) => (arena.ordinaryPrefabs[i] != null ? arena.ordinaryPrefabs[i].name : i.ToString()) + ": " + c + " -> " + after[i]));
                if (!EditorUtility.DisplayDialog("Move ordinary slimes down four cells?", preview + "\n\nSlime Lord stays at " + boss + ".\nRun this command only once.", "Apply", "Cancel")) return;
                Undo.RecordObject(arena, "Move ordinary Showcase slimes down four cells");
                arena.ordinaryCells = after;
                EditorUtility.SetDirty(arena);
                if (PrefabUtility.IsPartOfPrefabInstance(arena)) PrefabUtility.RecordPrefabInstancePropertyModifications(arena);
                EditorSceneManager.MarkSceneDirty(scene);
                Require(EditorSceneManager.SaveScene(scene), "Could not save Slime scene; inspect and save manually.");
                Selection.activeGameObject = arena.gameObject;
                Debug.Log("=== SHOWCASE ORDINARY SLIMES MOVED ===\n" + preview + "\nSlime Lord unchanged: " + boss + ". No map tiles changed.", arena);
            }
            finally { DungeonCellRules.Rebuild(null, null); }
        }
        catch (Exception ex) { Debug.LogError("[Showcase ordinary slimes] " + ex.Message); }
    }

    [MenuItem("AbyssRPG/Showcase/8 - Install Localized Portal Labels")]
    public static void InstallLabels()
    {
        if (!CanEdit()) return;
        var start = SceneManager.GetActiveScene().path;
        try
        {
            foreach (var path in Paths) Require(AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null, "Missing scene: " + path);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Prefab);
            Require(prefab != null && prefab.GetComponent<FloatingText>() != null, "Missing original FloatingText prefab.");
            foreach (var path in Paths)
            {
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                // Reload after each scene switch to avoid stale asset references.
                prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Prefab);
                Require(prefab != null && prefab.GetComponent<FloatingText>() != null, "FloatingText prefab unavailable.");
                var managers = All<ShowcasePortalLabels>(scene);
                Require(managers.Length <= 1, "Duplicate label managers in " + scene.name);
                var manager = managers.Length == 1 ? managers[0] : new GameObject("Showcase Portal Labels").AddComponent<ShowcasePortalLabels>();
                Undo.RecordObject(manager, "Install localized Showcase labels");
                manager.signPrefab = prefab.GetComponent<FloatingText>();
                manager.enabled = true;
                EditorUtility.SetDirty(manager);
                EditorSceneManager.MarkSceneDirty(scene);
                Require(EditorSceneManager.SaveScene(scene), "Cannot save " + scene.name);
                Debug.Log("[Showcase labels] " + scene.name + ": localized portal label manager installed.");
            }
            Debug.Log("=== SHOWCASE PORTAL LABELS INSTALLED ===\n6 demo scenes; EN/KR/RU. Existing campaign scenes, routes and map tiles untouched.");
        }
        catch (Exception ex) { Debug.LogError("[Showcase labels] " + ex.Message + " Previously saved demo scenes remain; rerun after fixing."); }
        finally
        {
            if (!string.IsNullOrEmpty(start) && AssetDatabase.LoadAssetAtPath<SceneAsset>(start) != null && !SceneManager.GetActiveScene().isDirty)
                EditorSceneManager.OpenScene(start, OpenSceneMode.Single);
        }
    }
}
#endif

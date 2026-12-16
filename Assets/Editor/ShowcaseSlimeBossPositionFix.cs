#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// One-time editor adjustment. Never edits campaign scenes or runtime scripts.
public static class ShowcaseSlimeBossPositionFix
{
    private const string ScenePath = "Assets/Scenes/ShowcaseDungeons/Showcase_SlimeForest.unity";
    [MenuItem("AbyssRPG/Showcase/6 - Move Slime Lord Right 3 Down 4")]
    public static void MoveBoss()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene = SceneManager.GetSceneByPath(ScenePath);
        if (!scene.IsValid() || !scene.isLoaded)
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var arenas = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<ShowcaseSlimeArena>(true)).ToArray();
        if (arenas.Length != 1 || arenas[0].arrival == null)
        { Debug.LogError("[Showcase boss position] Expected one configured Slime arena. Nothing changed."); return; }
        var arena = arenas[0];
        var arrival = arena.arrival;
        var old = arena.bossCell;
        var next = old + new Vector3Int(3, -4, 0);
        if (arrival.floor == null || arrival.walls == null || arrival.grid == null)
        { Debug.LogError("[Showcase boss position] Missing map references. Nothing changed."); return; }
        DungeonCellRules.Rebuild(arrival.props, arrival.opaqueProps);
        try
        {
            if (!DungeonCellRules.IsWalkable(next, arrival.floor, arrival.walls) ||
                next == arrival.fixedEntryCell || (arena.ordinaryCells != null && arena.ordinaryCells.Contains(next)))
            { Debug.LogError("[Showcase boss position] Target " + next + " is blocked or occupied. Nothing changed."); return; }
            var reached = new HashSet<Vector3Int> { arrival.fixedEntryCell };
            var queue = new Queue<Vector3Int>(); queue.Enqueue(arrival.fixedEntryCell);
            var dirs = new[] { Vector3Int.right, Vector3Int.left, Vector3Int.up, Vector3Int.down };
            while (queue.Count > 0 && !reached.Contains(next))
            {
                var cell = queue.Dequeue();
                foreach (var dir in dirs)
                {
                    var c = cell + dir;
                    if (DungeonCellRules.IsWalkable(c, arrival.floor, arrival.walls) && reached.Add(c)) queue.Enqueue(c);
                }
            }
            if (!reached.Contains(next))
            { Debug.LogError("[Showcase boss position] Target " + next + " is unreachable from the entrance. Nothing changed."); return; }
            if (!EditorUtility.DisplayDialog("Move Slime Lord?", "Current: " + old + "\nNew: " + next + "\nRight 3, down 4. Run only once.", "Apply", "Cancel")) return;
            Undo.RecordObject(arena, "Move Showcase Slime Lord");
            arena.bossCell = next;
            EditorUtility.SetDirty(arena);
            if (PrefabUtility.IsPartOfPrefabInstance(arena)) PrefabUtility.RecordPrefabInstancePropertyModifications(arena);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
            { Debug.LogError("[Showcase boss position] Could not save scene. Check scene and save manually."); return; }
            Selection.activeGameObject = arena.gameObject;
            Debug.Log("[Showcase boss position] PASS: " + old + " -> " + next + ". No other spawn or map tile changed.", arena);
        }
        finally { DungeonCellRules.Rebuild(null, null); }
    }
}
#endif

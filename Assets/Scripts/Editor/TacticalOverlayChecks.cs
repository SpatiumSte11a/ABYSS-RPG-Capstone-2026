using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Abyss.UI.Editor
{
    [InitializeOnLoad]
    public static class TacticalOverlayChecks
    {
        static TacticalOverlayChecks() { EditorApplication.delayCall += Requested; }
        static void Requested()
        {
            if (!File.Exists("Library/tactical-ui-check.request")) return;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)
            { EditorApplication.delayCall += Requested; return; }
            File.Delete("Library/tactical-ui-check.request");
            try { Run(); } catch (Exception error) { Debug.LogException(error); }
        }
        [MenuItem("Abyss UI/Validate Tactical Path")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play mode first.");
            int count = 0;
            Action<bool, string> check = (ok, message) => { if (!ok) throw new Exception(message); count++; };
            var root = new GameObject("Tactical path checks", typeof(Grid));
            root.hideFlags = HideFlags.HideAndDontSave;
            var tile = ScriptableObject.CreateInstance<Tile>();
            EnemyController enemy = null;
            try
            {
                var floor = new GameObject("Floor", typeof(Tilemap)).GetComponent<Tilemap>(); floor.transform.SetParent(root.transform);
                var walls = new GameObject("Walls", typeof(Tilemap)).GetComponent<Tilemap>(); walls.transform.SetParent(root.transform);
                var player = new GameObject("Player", typeof(PlayerController)).GetComponent<PlayerController>(); player.transform.SetParent(root.transform);
                player.Initialize(root.GetComponent<Grid>(), null, walls, floor); player.PlaceAtCell(Vector3Int.zero);
                for (int x = 0; x < 4; x++)
                {
                    for (int y = 0; y < 3; y++)
                    {
                        floor.SetTile(new Vector3Int(x, y), tile);
                    }
                }
                var target = new Vector3Int(3, 0);
                check(player.GetMovementPreview(target).Count == 3, "Straight route");
                check(player.GetMovementPreview(Vector3Int.zero).Count == 0, "No path to own cell");
                check(player.GetMovementPreview(new Vector3Int(9, 9)).Count == 0, "Reject missing floor");
                walls.SetTile(new Vector3Int(1, 0), tile);
                check(player.GetMovementPreview(new Vector3Int(1, 0)).Count == 0, "Reject wall target");
                var route = player.GetMovementPreview(target);
                check(route.Count == 5 && !route.Contains(new Vector3Int(1, 0)), "Detour matches pathfinder");
                var previous = player.CurrentCell;
                foreach (var cell in route)
                {
                    int distance = Mathf.Abs(cell.x - previous.x) + Mathf.Abs(cell.y - previous.y);
                    check(distance == 1, "Cardinal one-tile steps");
                    previous = cell;
                }
                enemy = new GameObject("Enemy", typeof(EnemyController)).GetComponent<EnemyController>(); enemy.transform.SetParent(root.transform);
                enemy.Initialize(root.GetComponent<Grid>(), walls, floor, player); enemy.PlaceAtCell(target);
                if (!EnemyController.AllEnemies.Contains(enemy)) EnemyController.AllEnemies.Add(enemy);
                check(player.GetMovementPreview(target).Count == 0, "Reject occupied target");
                EnemyController.AllEnemies.Remove(enemy);
                for (int y = 0; y < 3; y++) walls.SetTile(new Vector3Int(1, y), tile);
                check(player.GetMovementPreview(target).Count == 0, "Unreachable tile");
                check(player.CurrentCell == Vector3Int.zero && !player.IsActing, "Preview never moves the player");
                check(!player.HasQueuedMovement, "Preview never queues movement");
                Directory.CreateDirectory("Logs");
                File.WriteAllText("Logs/tactical-ui-checks.txt", "PASS: " + count + " tactical path checks.");
                Debug.Log("TACTICAL_UI_CHECKS_PASS: " + count);
            }
            finally
            {
                if (enemy != null) EnemyController.AllEnemies.Remove(enemy);
                UnityEngine.Object.DestroyImmediate(root); UnityEngine.Object.DestroyImmediate(tile);
            }
        }
    }
}

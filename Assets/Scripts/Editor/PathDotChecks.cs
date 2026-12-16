using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Abyss.UI.Editor
{
    // Isolated edit-mode checks; reflection keeps test hooks out of runtime components.
    public static class PathDotChecks
    {
        private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;
        private static T Get<T>(object owner, string name) => (T)owner.GetType().GetField(name, Fields).GetValue(owner);
        private static void Set(object owner, string name, object value) => owner.GetType().GetField(name, Fields).SetValue(owner, value);
        private static void Call(object owner, string name) => owner.GetType().GetMethod(name, Fields).Invoke(owner, null);

        [MenuItem("Abyss UI/Validate Path Dots")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play first.");
            var root = PrefabUtility.LoadPrefabContents("Assets/Prefabs/Player/Player.prefab");
            int checks = 0;
            void Check(bool ok, string message) { if (!ok) throw new Exception(message); checks++; }
            try
            {
                var view = root.GetComponent<PathVisualizer>();
                var dotPrefab = Get<SpriteRenderer>(view, "dotPrefab");
                Check(dotPrefab != null && dotPrefab.sprite != null && dotPrefab.sprite.texture.filterMode == FilterMode.Point, "Pixel dot prefab assigned");
                Check(Get<Transform>(view, "dotRoot") != null, "Pool root assigned");
                Check(Get<PathVisualizer>(root.GetComponent<DestinationHighlight>(), "path") == view, "Destination shares path");
                Check(!root.GetComponentInChildren<LineRenderer>(true).enabled, "Old line hidden");
                Check(!root.GetComponent<PathTileHighlight>().enabled, "Old tile fill hidden");
                var points = Get<List<Vector3>>(view, "points");
                var pool = Get<List<SpriteRenderer>>(view, "pool");
                points.AddRange(new[] { Vector3.zero, Vector3.right, new Vector3(1, 1), new Vector3(2, 1) });
                Set(view, "spacing", .2f);
                Set(view, "destinationGap", .4f);
                Set(view, "revealStarted", Time.unscaledTime - 10);
                Call(view, "DrawDots");
                Check(pool.Count == 13, "Continuous spacing across three segments");
                var positions = pool.Select(dot => dot.transform.position).ToArray();
                Check(positions.Any(p => p.x > 0 && p.x < 1 && Mathf.Abs(p.y) < .001f), "Dots between tile centers");
                Check(positions.Any(p => Mathf.Abs(p.x - 1) < .001f && p.y > 0 && p.y < 1), "Dots follow corner");
                Check(positions.All(p => Vector3.Distance(p, new Vector3(2, 1)) >= .399f), "Destination margin");
                Check(pool.All(dot => Mathf.Abs(dot.bounds.size.x - Get<float>(view, "size")) < .001f), "Constant world size");
                int count = pool.Count;
                points[0] = new Vector3(.5f, 0);
                Call(view, "HideDots"); Call(view, "DrawDots");
                var remaining = pool.Where(dot => dot.enabled).ToArray();
                Check(remaining.Length < count, "Traversed dots removed");
                Check(remaining.All(dot => positions.Any(p => Vector3.Distance(p, dot.transform.position) < .001f)), "Remaining dots stay in place");
                Check(pool.Count == count, "Pool reused");
                Set(view, "revealStarted", Time.unscaledTime);
                Call(view, "HideDots"); Call(view, "DrawDots");
                Check(pool.All(dot => !dot.enabled), "Reveal begins empty");
                Set(view, "revealStarted", Time.unscaledTime - .06f);
                Call(view, "DrawDots");
                Check(pool.Count(dot => dot.enabled) > 0 && pool.Count(dot => dot.enabled) < remaining.Length, "Reveal is progressive");
                points.Clear(); points.Add(Vector3.zero);
                Call(view, "HideDots"); Call(view, "DrawDots");
                Check(pool.All(dot => !dot.enabled), "Arrival clears dots");
                var managerField = typeof(TurnManager).GetField("<Instance>k__BackingField", BindingFlags.Static | BindingFlags.NonPublic);
                var previousManager = managerField.GetValue(null);
                var testWorld = new GameObject("Path test world", typeof(Grid), typeof(TurnManager));
                try
                {
                    var manager = testWorld.GetComponent<TurnManager>();
                    managerField.SetValue(null, manager);
                    var player = root.GetComponent<PlayerController>();
                    player.Initialize(testWorld.GetComponent<Grid>(), null, null, null);
                    player.PlaceAtCell(Vector3Int.zero);
                    var queue = Get<Queue<Vector3Int>>(player, "currentPath");
                    queue.Enqueue(Vector3Int.right);
                    Set(manager, "currentMode", GameMode.Combat);
                    Call(view, "LateUpdate");
                    Check(view.HasDestination && pool.All(dot => !dot.enabled), "Combat has border but no dots");
                    Check(view.Destination == testWorld.GetComponent<Grid>().GetCellCenterWorld(Vector3Int.right), "Destination centered");
                    Set(manager, "currentMode", GameMode.Exploration);
                    Set(view, "revealStarted", Time.unscaledTime - 10);
                    Call(view, "LateUpdate");
                    Check(pool.Any(dot => dot.enabled), "Exploration restores dots");
                    Set(view, "rejectedClick", true);
                    Call(view, "LateUpdate");
                    Check(!view.HasDestination && pool.All(dot => !dot.enabled), "Invalid click clears visuals without clearing route");
                    Check(queue.Count == 1, "Visuals do not mutate movement queue");
                    Set(view, "rejectedClick", false);
                    queue.Clear(); player.PlaceAtCell(Vector3Int.right);
                    Call(view, "LateUpdate");
                    Check(!view.HasDestination && pool.All(dot => !dot.enabled), "Arrival clears destination and dots");
                }
                finally
                {
                    managerField.SetValue(null, previousManager);
                    UnityEngine.Object.DestroyImmediate(testWorld);
                }
                // Prevent edit-mode destruction from calling runtime Destroy on the pool.
                foreach (var dot in pool) UnityEngine.Object.DestroyImmediate(dot.gameObject);
                pool.Clear();
                Debug.Log("Path dots: " + checks + " checks passed.");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }
}

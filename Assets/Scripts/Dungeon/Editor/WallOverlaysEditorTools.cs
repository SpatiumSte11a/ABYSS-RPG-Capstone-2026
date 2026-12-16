#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

// ABYSS: Midground decorations are nonblocking tiles drawn above walls,
// but below characters. Existing Foreground Overlays are left untouched.
internal static class WallOverlaysEditorTools
{
    private const string LayerName = "World";
    private const int Order = 30; // DungeonTest Walls/Props = World 20; player = Characters 0.

    [MenuItem("Tools/ABYSS RPG/Rendering/1. Setup WallOverlays in Open Scene")]
    private static void SetupScene()
    {
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded)
        {
            Debug.LogWarning("[ABYSS WallOverlays] Open DungeonTest before running setup.");
            return;
        }

        DungeonBuilder[] builders = Resources.FindObjectsOfTypeAll<DungeonBuilder>()
            .Where(b => b != null && b.gameObject.scene == scene).ToArray();
        if (builders.Length == 0)
        {
            EditorUtility.DisplayDialog("WallOverlays", "No DungeonBuilder in the active scene.", "OK");
            return;
        }

        if (!EditorUtility.DisplayDialog("WallOverlays setup",
            $"Create/bind WallOverlays in {scene.name} for {builders.Length} DungeonBuilder(s)?\n" +
            "This edits the open local scene only. It does not save or send anything to GitHub.",
            "Setup", "Cancel")) return;

        foreach (DungeonBuilder builder in builders)
        {
            Transform grid = builder.Floor != null ? builder.Floor.transform.parent :
                             builder.Walls != null ? builder.Walls.transform.parent : null;
            if (grid == null)
            {
                Debug.LogWarning($"[ABYSS WallOverlays] No parent Grid for {builder.name}. Skipped.", builder);
                continue;
            }

            Tilemap layer = EnsureLayer(grid);
            Undo.RecordObject(builder, "Assign WallOverlays");
            SerializedObject serialized = new SerializedObject(builder);
            SerializedProperty prop = serialized.FindProperty("wallOverlays");
            if (prop == null)
            {
                Debug.LogError("[ABYSS WallOverlays] DungeonBuilder.cs is not updated.");
                return;
            }
            prop.objectReferenceValue = layer;
            serialized.ApplyModifiedProperties();
            EditorUtility.SetDirty(builder);
            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log($"[ABYSS WallOverlays] Set {builder.name}/WallOverlays: World, Order 30.", builder);
        }
    }

    [MenuItem("Tools/ABYSS RPG/Rendering/2. Setup WallOverlays in Selected Room Prefabs")]
    private static void SetupPrefabs()
    {
        List<string> paths = Selection.objects
            .Select(AssetDatabase.GetAssetPath)
            .Where(p => !string.IsNullOrEmpty(p) && p.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
            .Distinct().ToList();

        if (paths.Count == 0)
        {
            EditorUtility.DisplayDialog("WallOverlays", "Select one or several RoomPreset prefab assets in Project first.", "OK");
            return;
        }
        if (!EditorUtility.DisplayDialog("WallOverlays setup",
            $"Add WallOverlays to {paths.Count} selected prefab(s)? Existing tiles are not moved.",
            "Setup", "Cancel")) return;

        int count = 0;
        foreach (string path in paths)
        {
            GameObject root = null;
            try
            {
                root = PrefabUtility.LoadPrefabContents(path);
                RoomPreset preset = root.GetComponentInChildren<RoomPreset>(true);
                if (preset == null) continue;
                preset.wallOverlays = EnsureLayer(preset.transform);
                EditorUtility.SetDirty(preset);
                PrefabUtility.SaveAsPrefabAsset(root, path);
                count++;
            }
            catch (Exception ex) { Debug.LogError($"[ABYSS WallOverlays] {path}: {ex}"); }
            finally { if (root != null) PrefabUtility.UnloadPrefabContents(root); }
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[ABYSS WallOverlays] Prepared {count} local RoomPreset prefab(s).");
    }

    internal static Tilemap EnsureLayer(Transform grid)
    {
        Transform child = grid.Find("WallOverlays");
        GameObject go;
        if (child == null)
        {
            go = new GameObject("WallOverlays", typeof(Tilemap), typeof(TilemapRenderer));
            go.transform.SetParent(grid, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            if (!EditorUtility.IsPersistent(grid.gameObject))
                Undo.RegisterCreatedObjectUndo(go, "Create WallOverlays");
        }
        else go = child.gameObject;

        Tilemap map = go.GetComponent<Tilemap>();
        if (map == null) map = go.AddComponent<Tilemap>();
        TilemapRenderer renderer = go.GetComponent<TilemapRenderer>();
        if (renderer == null) renderer = go.AddComponent<TilemapRenderer>();
        renderer.sortingLayerName = LayerName;
        renderer.sortingOrder = Order;
        renderer.mode = TilemapRenderer.Mode.Chunk;
        return map;
    }
}

public class WallOverlayTileMoverWindow : EditorWindow
{
    private UnityEngine.Object scope;
    private readonly List<TileBase> selectedTiles = new List<TileBase> { null };
    private Vector2 scroll;

    [MenuItem("Tools/ABYSS RPG/Rendering/3. Move Selected Tiles: Overlays to WallOverlays")]
    private static void Open()
    {
        GetWindow<WallOverlayTileMoverWindow>("ABYSS Wall Tile Mover");
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("Overlays -> WallOverlays (safe, tile-specific)", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Assign a single RoomPreset prefab or its folder, then choose exactly which Tile assets " +
            "belong BEHIND characters (rails, wall trim). Foreground tower tops remain in Overlays. " +
            "No changes are made until you click Apply.", MessageType.Info);

        scope = EditorGUILayout.ObjectField("Prefab or folder", scope, typeof(UnityEngine.Object), false);
        if (scope == null && Selection.activeObject != null)
            EditorGUILayout.LabelField("Tip: You can also use the currently selected Project asset.");

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Tile assets to move (match by asset reference):", EditorStyles.boldLabel);
        scroll = EditorGUILayout.BeginScrollView(scroll, GUILayout.MaxHeight(160));
        for (int i = 0; i < selectedTiles.Count; i++)
        {
            EditorGUILayout.BeginHorizontal();
            selectedTiles[i] = (TileBase)EditorGUILayout.ObjectField(
                "Tile " + (i + 1), selectedTiles[i], typeof(TileBase), false);
            if (GUILayout.Button("X", GUILayout.Width(22)))
            {
                selectedTiles.RemoveAt(i);
                i--;
            }
            EditorGUILayout.EndHorizontal();
        }
        EditorGUILayout.EndScrollView();
        if (GUILayout.Button("+ Add Tile")) selectedTiles.Add(null);
        EditorGUILayout.Space();

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Preview (no changes)")) Run(false);
        if (GUILayout.Button("Apply to local prefabs")) Run(true);
        EditorGUILayout.EndHorizontal();
        EditorGUILayout.HelpBox(
            "Important: The program checks for occupied destination cells. It will skip conflicts, " +
            "never overwrite existing WallOverlays tiles, and does not change Props/collision.", MessageType.None);
    }

    private List<string> FindPrefabPaths()
    {
        UnityEngine.Object target = scope != null ? scope : Selection.activeObject;
        string path = target != null ? AssetDatabase.GetAssetPath(target) : null;
        if (string.IsNullOrEmpty(path)) return new List<string>();
        if (AssetDatabase.IsValidFolder(path))
        {
            return AssetDatabase.FindAssets("t:Prefab", new[] { path })
                .Select(AssetDatabase.GUIDToAssetPath).Distinct().OrderBy(p => p).ToList();
        }
        if (path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
            return new List<string> { path };
        return new List<string>();
    }

    private void Run(bool apply)
    {
        HashSet<TileBase> tileSet = new HashSet<TileBase>(selectedTiles.Where(t => t != null));
        List<string> paths = FindPrefabPaths();
        if (paths.Count == 0 || tileSet.Count == 0)
        {
            EditorUtility.DisplayDialog("Wall tile mover",
                "Choose a RoomPreset prefab (or folder) and at least one Tile asset.", "OK");
            return;
        }
        if (apply && !EditorUtility.DisplayDialog("Confirm local prefab changes",
            $"Move ONLY {tileSet.Count} selected Tile asset type(s) in up to {paths.Count} prefab(s)?\n" +
            "Existing Overlays towers and other unrelated tiles remain unchanged.\n" +
            "This saves prefab assets locally. Make your own backup first.",
            "Apply", "Cancel")) return;

        int changedPrefabs = 0;
        int moved = 0;
        int conflicts = 0;
        int found = 0;
        try
        {
            for (int i = 0; i < paths.Count; i++)
            {
                string path = paths[i];
                if (EditorUtility.DisplayCancelableProgressBar("ABYSS overlay tiles",
                    $"{(apply ? "Moving" : "Inspecting")} {i + 1}/{paths.Count}: {path}",
                    paths.Count > 0 ? (float)i / paths.Count : 0f)) break;

                GameObject root = null;
                try
                {
                    root = PrefabUtility.LoadPrefabContents(path);
                    RoomPreset preset = root.GetComponentInChildren<RoomPreset>(true);
                    if (preset == null) continue;
                    Tilemap source = preset.overlays;
                    if (source == null)
                    {
                        Transform t = preset.transform.Find("Overlays") ??
                                      preset.transform.Find("DecorationsTop");
                        if (t != null) source = t.GetComponent<Tilemap>();
                    }
                    if (source == null) continue;

                    Tilemap target = preset.wallOverlays;
                    if (target == null)
                    {
                        Transform t = preset.transform.Find("WallOverlays");
                        if (t != null) target = t.GetComponent<Tilemap>();
                    }
                    List<Vector3Int> positions = new List<Vector3Int>();
                    foreach (Vector3Int cell in source.cellBounds.allPositionsWithin)
                        if (tileSet.Contains(source.GetTile(cell))) positions.Add(cell);
                    if (positions.Count == 0) continue;
                    found += positions.Count;
                    bool modified = false;
                    if (apply && target != null)
                    {
                        WallOverlaysEditorTools.EnsureLayer(preset.transform);
                        if (preset.wallOverlays != target)
                        {
                            preset.wallOverlays = target;
                            modified = true;
                        }
                    }

                    foreach (Vector3Int cell in positions)
                    {
                        if (target != null && target.HasTile(cell))
                        {
                            conflicts++;
                            Debug.LogWarning($"[ABYSS WallOverlays] Conflict, skipped: {path}, {cell}");
                            continue;
                        }
                        if (!apply) { moved++; continue; }

                        if (target == null)
                        {
                            target = WallOverlaysEditorTools.EnsureLayer(preset.transform);
                            preset.wallOverlays = target;
                            modified = true;
                        }
                        TileBase tile = source.GetTile(cell);
                        TileFlags flags = source.GetTileFlags(cell);
                        Color color = source.GetColor(cell);
                        Matrix4x4 matrix = source.GetTransformMatrix(cell);
                        TileChangeData copy = new TileChangeData
                        {
                            position = cell, tile = tile, color = color, transform = matrix
                        };
                        target.SetTile(copy, true);
                        target.SetTileFlags(cell, TileFlags.None);
                        target.SetTransformMatrix(cell, matrix);
                        target.SetColor(cell, color);
                        target.SetTileFlags(cell, flags);
                        source.SetTile(cell, null);
                        moved++;
                        modified = true;
                    }
                    if (modified)
                    {
                        EditorUtility.SetDirty(preset);
                        PrefabUtility.SaveAsPrefabAsset(root, path);
                        changedPrefabs++;
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogError($"[ABYSS WallOverlays] Failed {path}: {ex}");
                }
                finally
                {
                    if (root != null) PrefabUtility.UnloadPrefabContents(root);
                }
            }
            if (apply) AssetDatabase.SaveAssets();
        }
        finally { EditorUtility.ClearProgressBar(); }

        string report = $"Found selected tiles: {found}\n" +
                        $"{(apply ? "Moved" : "Movable")}: {moved}\n" +
                        $"Occupied-cell conflicts (not modified): {conflicts}\n" +
                        $"Saved prefabs: {changedPrefabs}";
        Debug.Log("[ABYSS WallOverlays] " + report.Replace("\n", ", "));
        EditorUtility.DisplayDialog(apply ? "Tile move finished" : "Preview finished", report, "OK");
    }
}
#endif

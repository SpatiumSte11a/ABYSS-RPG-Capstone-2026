using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

public static class GoblinFloorTools
{
    private const string FirstScene = "Assets/Scenes/DungeonFloor01_Goblins.unity";
    private const string SecondScene = "Assets/Scenes/DungeonTest.unity";
    private const string DataFolder = "Assets/Data/DungeonFloors/Goblins/";
    private const string Menu = "Tools/ABYSS/Dungeon Floors/";

    [MenuItem(Menu + "1 - Open Green Goblin Floor")]
    public static void OpenFirstFloor()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(FirstScene) == null ||
            AssetDatabase.LoadAssetAtPath<SceneAsset>(SecondScene) == null)
        {
            Debug.LogError("The goblin scene and DungeonTest must both be present.");
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != FirstScene)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            scene = EditorSceneManager.OpenScene(FirstScene, OpenSceneMode.Single);
        }
        EnableFloorScenes();
        DungeonBuilder builder = scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<DungeonBuilder>(true)).Single();
        // The downloadable scene has no baked test map. Paint a preview on first open.
        if (builder.Floor.cellBounds.size.x == 0 || builder.Floor.GetUsedTilesCount() == 0)
        {
            builder.Build();
            EditorSceneManager.MarkSceneDirty(scene);
        }
        Selection.activeGameObject = builder.gameObject;
        Debug.Log("Floor 1 is ready to preview. Press Play to spawn the goblin packs.", builder);
    }

    private static void EnableFloorScenes()
    {
        var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        bool changed = false;
        foreach (string path in new[] { FirstScene, SecondScene })
        {
            int index = scenes.FindIndex(entry => entry.path == path);
            if (index < 0)
            {
                scenes.Add(new EditorBuildSettingsScene(path, true));
                changed = true;
            }
            else if (!scenes[index].enabled)
            {
                scenes[index] = new EditorBuildSettingsScene(path, true);
                changed = true;
            }
        }
        if (changed) EditorBuildSettings.scenes = scenes.ToArray();
    }

    [MenuItem(Menu + "2 - Audit Green Rooms and 300 Seeds")]
    public static void Audit()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        try
        {
            var generator = AssetDatabase.LoadAssetAtPath<GridPathGenerator>(DataFolder + "GoblinFloorGenerator.asset");
            Require(generator != null, "GoblinFloorGenerator.asset is missing.");
            var settings = new SerializedObject(generator);
            var library = settings.FindProperty("roomLibrary").objectReferenceValue as RoomPresetLibrary;
            Require(library != null && settings.FindProperty("useRoomPresets").boolValue &&
                settings.FindProperty("requireRoomPresets").boolValue, "Assign the green library and enable strict room presets.");
            SerializedProperty prefabs = new SerializedObject(library).FindProperty("roomPrefabs");
            var doorsByRole = new HashSet<(RoomType, int)>();
            int combatRooms = 0;
            for (int i = 0; i < prefabs.arraySize; i++)
            {
                var room = prefabs.GetArrayElementAtIndex(i).objectReferenceValue as RoomPreset;
                Require(room != null, "Missing room in the green library.");
                bool valid = RoomPresetValidator.ValidatePreset(room, out string problem);
                Require(valid, room.name + ": " + problem);
                int mask = (room.data.doorUp ? 1 : 0) | (room.data.doorDown ? 2 : 0) |
                    (room.data.doorLeft ? 4 : 0) | (room.data.doorRight ? 8 : 0);
                doorsByRole.Add((room.data.roomType, mask));
                if (room.data.roomType == RoomType.Normal || room.data.roomType == RoomType.Branch)
                {
                    CheckFightingSpace(room);
                    combatRooms++;
                }
            }
            for (int mask = 1; mask < 16; mask++)
                Require(doorsByRole.Contains((RoomType.Normal, mask)), "Missing normal-room door mask " + mask);
            foreach (int mask in new[] { 1, 2, 4, 8 })
                Require(doorsByRole.Contains((RoomType.Boss, mask)), "Missing boss entrance " + mask);
            foreach (int mask in new[] { 1, 2, 4, 8, 5, 9, 6, 10 })
                Require(doorsByRole.Contains((RoomType.Start, mask)), "Missing start entrance " + mask);
            Debug.Log($"Goblin combat space PASS: {combatRooms} combat rooms. Running the generator audit.", generator);
            Selection.activeObject = generator;
            RoomShellAudit.AuditSelectedGenerator();
        }
        catch (Exception error) { Debug.LogError("Goblin floor audit failed: " + error.Message); }
    }

    private static void CheckFightingSpace(RoomPreset room)
    {
        var blocked = new HashSet<Vector3Int>();
        PropRules.ReadRoom(room, blocked, new HashSet<Vector3Int>(), out _);
        RectInt bounds = room.SourceBounds;
        var walkable = new HashSet<Vector2Int>();
        foreach (Vector2Int point in bounds.allPositionsWithin)
        {
            Vector3Int cell = (Vector3Int)point;
            if (room.floor.HasTile(cell) && !room.walls.HasTile(cell) && !blocked.Contains(cell) &&
                (room.opaqueProps == null || !room.opaqueProps.HasTile(cell))) walkable.Add(point);
        }
        // Allow artists to move the arena while decorating. Measure any open 9x9.
        const int side = 9;
        for (int y = bounds.yMin; y + side <= bounds.yMax; y++)
        {
            for (int x = bounds.xMin; x + side <= bounds.xMax; x++)
            {
                bool clear = true;
                for (int dy = 0; dy < side && clear; dy++)
                    for (int dx = 0; dx < side; dx++)
                        if (!walkable.Contains(new Vector2Int(x + dx, y + dy))) { clear = false; break; }
                if (clear) return;
            }
        }
        throw new InvalidOperationException(room.name + ": props or walls have removed every open 9x9 fighting area.");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}

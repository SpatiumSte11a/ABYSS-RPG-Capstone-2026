using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Adds authored rooms to the existing green-floor library without replacing its contents.
public static class GoblinRoomVarietyTools
{
    private const string GeneratorGuid = "b7fdaf1643c05016a58ba7b20f3bf4a7";
    private const string PackGuid = "07d5d690598755e09a9a21bb19ad0773";

    [MenuItem("Tools/ABYSS/Dungeon Floors/3 - Add Goblin Room Variety")]
    public static void AddRooms()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogError("Exit Play Mode before adding goblin room presets.");
            return;
        }

        try
        {
            GridPathGenerator generator = LoadByGuid<GridPathGenerator>(GeneratorGuid);
            RoomPresetLibrary pack = LoadByGuid<RoomPresetLibrary>(PackGuid);
            Require(generator != null, "The original GoblinFloorGenerator asset is missing. Install the green floor first.");
            Require(pack != null, "GoblinVarietyLibrary.asset is missing. Import the complete variety pack.");
            Require(generator.CellSize == 20, "These rooms use the green floor's 20-cell slots. Keep Cell Size at 20.");

            SerializedObject generatorSettings = new SerializedObject(generator);
            Require(generatorSettings.FindProperty("useRoomPresets").boolValue, "Enable Use Room Presets on the goblin generator.");
            RoomPresetLibrary target = generatorSettings.FindProperty("roomLibrary").objectReferenceValue as RoomPresetLibrary;
            Require(target != null && target != pack,
                "Keep the original GoblinRoomLibrary assigned to the generator. GoblinVarietyLibrary is an add-on, not a replacement.");

            SerializedProperty sourceRooms = new SerializedObject(pack).FindProperty("roomPrefabs");
            var additions = new List<RoomPreset>();
            var sourceSeen = new HashSet<RoomPreset>();
            var masks = new int[16];
            // Validate the whole pack before changing the user's existing library.
            for (int i = 0; i < sourceRooms.arraySize; i++)
            {
                RoomPreset room = sourceRooms.GetArrayElementAtIndex(i).objectReferenceValue as RoomPreset;
                Require(room != null && sourceSeen.Add(room), "The variety pack contains a missing or duplicate prefab.");
                Require(RoomPresetValidator.ValidatePreset(room, out string reason), room.name + ": " + reason);
                RoomPresetData data = room.data;
                Require(data.roomType == RoomType.Normal && data.roomSize == new Vector2Int(18, 18),
                    room.name + ": expected an 18x18 Normal room.");
                int mask = (data.doorUp ? 1 : 0) | (data.doorDown ? 2 : 0) |
                    (data.doorLeft ? 4 : 0) | (data.doorRight ? 8 : 0);
                masks[mask]++;
                additions.Add(room);
            }
            Require(additions.Count == 90, "Expected 90 new room presets in the complete variety pack.");
            for (int mask = 1; mask < masks.Length; mask++)
                Require(masks[mask] == 6, "Expected six structural variants for door mask " + mask + ".");

            SerializedObject targetSettings = new SerializedObject(target);
            SerializedProperty targetRooms = targetSettings.FindProperty("roomPrefabs");
            var existing = new HashSet<RoomPreset>();
            for (int i = 0; i < targetRooms.arraySize; i++)
            {
                RoomPreset room = targetRooms.GetArrayElementAtIndex(i).objectReferenceValue as RoomPreset;
                if (room != null) existing.Add(room);
            }

            int added = 0;
            foreach (RoomPreset room in additions)
            {
                if (!existing.Add(room)) continue;
                int index = targetRooms.arraySize;
                targetRooms.arraySize++;
                targetRooms.GetArrayElementAtIndex(index).objectReferenceValue = room;
                added++;
            }
            if (added > 0)
            {
                targetSettings.ApplyModifiedProperties();
                EditorUtility.SetDirty(target);
                AssetDatabase.SaveAssetIfDirty(target);
            }

            Selection.activeObject = generator;
            EditorGUIUtility.PingObject(target);
            Debug.Log($"Goblin room variety: added {added}; library now has {target.RoomCount} entries. " +
                "Run Tools > ABYSS > Dungeon Floors > 2 - Audit Green Rooms and 300 Seeds. " +
                "Restart Play Mode to generate the map with the expanded library.", target);
        }
        catch (Exception error)
        {
            Debug.LogError("Goblin room variety was not installed: " + error.Message);
        }
    }

    private static T LoadByGuid<T>(string guid) where T : UnityEngine.Object
    {
        // GUID lookup also works when the artist moves the folders inside Unity.
        string path = AssetDatabase.GUIDToAssetPath(guid);
        return string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<T>(path);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}

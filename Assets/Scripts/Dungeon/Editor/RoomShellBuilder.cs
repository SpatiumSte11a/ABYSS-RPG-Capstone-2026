using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

// Additive authoring tool for ABYSS main 59904692 (2026-10-31).
// Creates independent prefabs and a separate generator; never edits the source template.
public static class RoomShellBuilder
{
    private const string TemplatePath = "Assets/Prefabs/Dungeon/RoomPrefabs/Room_Template.prefab";
    private const string GeneratorPath = "Assets/Data/DungeonTest/GridPathGenerator.asset";
    private const string TileSetPath = "Assets/Data/DungeonTest/DungeonTileSet.asset";
    private const string CataloguePath = "Assets/Data/RoomShellBlueprints_20261031.json";
    private const string OutputParent = "Assets/GeneratedRoomShells";

    [Serializable] private sealed class Catalogue { public int schemaVersion = 0; public Shell[] rooms = null; }
    [Serializable] private sealed class Cell { public int x = 0; public int y = 0; public Vector3Int Position => new Vector3Int(x, y, 0); }
    [Serializable] private sealed class Door { public string side = ""; public int x = 0; public int y = 0; public Vector3Int Position => new Vector3Int(x, y, 0); }
    [Serializable] private sealed class Shell
    {
        public string name = "";
        public string family = "";
        public int width = 0;
        public int height = 0;
        public int roomType = 0;
        public Cell[] floorCells = null;
        public Door[] doors = null;
    }

    [MenuItem("Tools/ABYSS/Room Shells/Create Starter Pack")]
    public static void CreateStarterPack()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogError("Create room shells outside Play Mode.");
            return;
        }

        string output = null;
        try
        {
            TextAsset json = RequireAsset<TextAsset>(CataloguePath);
            Catalogue catalogue = JsonUtility.FromJson<Catalogue>(json.text);
            if (catalogue == null || catalogue.schemaVersion != 1 || catalogue.rooms == null || catalogue.rooms.Length == 0)
                throw new InvalidOperationException("Unsupported or missing room catalogue.");
            GridPathGenerator source = RequireAsset<GridPathGenerator>(GeneratorPath);
            DungeonTileSet tileSet = RequireAsset<DungeonTileSet>(TileSetPath);
            RoomPreset template = RequireAsset<GameObject>(TemplatePath).GetComponent<RoomPreset>();
            if (template == null || template.floor == null)
                throw new InvalidOperationException("Room_Template needs RoomPreset and Floor.");
            if (source.CellSize != 12)
                throw new InvalidOperationException("This starter pack was checked with Cell Size = 12. Review the changed generator settings first.");

            TileBase floorTile = template.floor.GetTile(Vector3Int.zero);
            if (floorTile == null)
                throw new InvalidOperationException("The source template needs a floor tile at (0,0).");

            var names = new HashSet<string>();
            foreach (Shell shell in catalogue.rooms)
            {
                if (shell == null || string.IsNullOrWhiteSpace(shell.name) ||
                    shell.name.IndexOfAny(new[] { '/', '\\', ':' }) >= 0 || !names.Add(shell.name))
                    throw new InvalidOperationException("Invalid or duplicate shell name.");
                if (shell.width < 3 || shell.height < 3 || shell.width > 10 || shell.height > 10 ||
                    shell.floorCells == null || shell.doors == null || shell.doors.Length == 0 ||
                    shell.roomType < 0 || shell.roomType > 2)
                    throw new InvalidOperationException($"Invalid blueprint: {shell.name}.");
            }

            EnsureFolder(OutputParent);
            output = AssetDatabase.GenerateUniqueAssetPath(OutputParent + "/StarterPack");
            EnsureFolder(output);
            EnsureFolder(output + "/Prefabs");
            EnsureFolder(output + "/Data");
            var rooms = new List<RoomPreset>();
            for (int i = 0; i < catalogue.rooms.Length; i++)
            {
                Shell shell = catalogue.rooms[i];
                EditorUtility.DisplayProgressBar("ABYSS room shells", shell.name,
                    (float)i / catalogue.rooms.Length);
                rooms.Add(CreateRoom(shell, output, floorTile, tileSet));
            }

            RoomPresetLibrary library = ScriptableObject.CreateInstance<RoomPresetLibrary>();
            library.name = "ShellLibrary";
            AssetDatabase.CreateAsset(library, output + "/ShellLibrary.asset");
            SerializedObject librarySettings = new SerializedObject(library);
            SerializedProperty list = librarySettings.FindProperty("roomPrefabs");
            list.arraySize = rooms.Count;
            for (int i = 0; i < rooms.Count; i++)
                list.GetArrayElementAtIndex(i).objectReferenceValue = rooms[i];
            librarySettings.FindProperty("logSelectionDiagnostics").boolValue = false;
            librarySettings.ApplyModifiedPropertiesWithoutUndo();

            GridPathGenerator previewGenerator = UnityEngine.Object.Instantiate(source);
            previewGenerator.name = "ShellPack_Generator";
            SerializedObject generatorSettings = new SerializedObject(previewGenerator);
            generatorSettings.FindProperty("roomLibrary").objectReferenceValue = library;
            generatorSettings.FindProperty("useRoomPresets").boolValue = true;
            generatorSettings.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.CreateAsset(previewGenerator, output + "/ShellPack_Generator.asset");
            AssetDatabase.SaveAssets();
            Selection.activeObject = previewGenerator;
            EditorGUIUtility.PingObject(previewGenerator);
            Debug.Log($"Created {rooms.Count} validated room prefabs in {output}. " +
                "The scene and original library are unchanged. " +
                "Next: Tools > ABYSS > Room Shells > Audit Selected Generator (300 seeds).", previewGenerator);
        }
        catch (Exception error)
        {
            Debug.LogException(error);
            if (output != null)
                Debug.LogWarning($"Creation stopped. Any completed new assets remain in {output}; original assets were not modified.");
        }
        finally { EditorUtility.ClearProgressBar(); }
    }

    private static RoomPreset CreateRoom(Shell shell, string output, TileBase floorTile, DungeonTileSet tileSet)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(TemplatePath);
        RoomPresetData data = null;
        try
        {
            root.name = shell.name;
            RoomPreset room = root.GetComponent<RoomPreset>();
            Tilemap[] layers = { room.floor, room.walls, room.groundDecor, room.props, room.opaqueProps, room.overlays };
            var unique = new HashSet<Tilemap>();
            foreach (Tilemap layer in layers)
            {
                if (layer == null || !unique.Add(layer))
                    throw new InvalidOperationException("Template must have six distinct Tilemaps assigned.");
                layer.ClearAllTiles();
            }

            data = ScriptableObject.CreateInstance<RoomPresetData>();
            data.name = shell.name + "_Data";
            data.roomName = shell.name;
            data.roomType = (RoomType)shell.roomType;
            data.roomSize = new Vector2Int(shell.width, shell.height);
            data.useCustomOrigin = false;
            data.doorUp = data.doorDown = data.doorLeft = data.doorRight = false;
            room.data = data;
            Vector3Int origin = room.SourceOrigin;
            var floorCells = new HashSet<Vector3Int>();
            foreach (Cell cell in shell.floorCells)
            {
                if (!room.SourceBounds.Contains((Vector2Int)cell.Position))
                    throw new InvalidOperationException($"{shell.name}: floor outside room bounds.");
                floorCells.Add(cell.Position);
            }

            // Add one virtual floor cell outside each entrance only for choosing wall end caps.
            DungeonMap visualMap = new DungeonMap(shell.width + 2, shell.height + 2, 0);
            foreach (Cell cell in shell.floorCells)
                visualMap[(Vector2Int)(cell.Position - origin) + Vector2Int.one] = CellType.Floor;
            var sides = new HashSet<string>();
            foreach (Door door in shell.doors)
            {
                if (!sides.Add(door.side)) throw new InvalidOperationException("Duplicate door side.");
                Vector2Int direction = Direction(door.side);
                Transform marker = room.GetDoorMarker(direction);
                if (marker == null) throw new InvalidOperationException($"Missing {door.side} socket.");
                Vector3 point = new Vector3(door.x + 0.5f, door.y + 0.5f, 0f);
                marker.position = root.transform.TransformPoint(point);
                if (door.side == "U") data.doorUp = true;
                if (door.side == "D") data.doorDown = true;
                if (door.side == "L") data.doorLeft = true;
                if (door.side == "R") data.doorRight = true;
                Vector2Int outside = (Vector2Int)(door.Position - origin) + Vector2Int.one + direction;
                if (visualMap.InBounds(outside)) visualMap[outside] = CellType.Floor;
            }

            foreach (Vector2Int cell in room.SourceBounds.allPositionsWithin)
            {
                Vector3Int sourceCell = (Vector3Int)cell;
                if (floorCells.Contains(sourceCell)) room.floor.SetTile(sourceCell, floorTile);
                else
                {
                    Vector2Int visualCell = cell - (Vector2Int)origin + Vector2Int.one;
                    visualMap[visualCell] = CellType.Wall;
                }
            }
            foreach (Vector2Int cell in room.SourceBounds.allPositionsWithin)
            {
                if (floorCells.Contains((Vector3Int)cell)) continue;
                Vector2Int visualCell = cell - (Vector2Int)origin + Vector2Int.one;
                TileBase wall = tileSet.GetWall(CellType.Wall, WallAutoTiler.GetShape(visualMap, visualCell));
                if (wall == null) throw new InvalidOperationException("DungeonTileSet has a missing wall tile.");
                room.walls.SetTile((Vector3Int)cell, wall);
            }
            foreach (Tilemap layer in layers) layer.CompressBounds();
            if (!RoomPresetValidator.ValidatePreset(room, out string reason))
                throw new InvalidOperationException($"{shell.name}: {reason}");

            AssetDatabase.CreateAsset(data, output + "/Data/" + data.name + ".asset");
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, output + "/Prefabs/" + shell.name + ".prefab", out bool success);
            if (!success || saved == null) throw new InvalidOperationException($"Could not save {shell.name}.");
            RoomPreset result = saved.GetComponent<RoomPreset>();
            if (!RoomPresetValidator.ValidatePreset(result, out reason))
                throw new InvalidOperationException($"Saved {shell.name}: {reason}");
            return result;
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
            if (data != null && !AssetDatabase.Contains(data)) UnityEngine.Object.DestroyImmediate(data);
        }
    }

    private static Vector2Int Direction(string side)
    {
        switch (side)
        {
            case "U": return Vector2Int.up;
            case "D": return Vector2Int.down;
            case "L": return Vector2Int.left;
            case "R": return Vector2Int.right;
            default: throw new InvalidOperationException("Unknown door side: " + side);
        }
    }

    private static T RequireAsset<T>(string path) where T : UnityEngine.Object
    {
        T asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset == null) throw new InvalidOperationException("Required asset not found: " + path);
        return asset;
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        int slash = path.LastIndexOf('/');
        string parent = path.Substring(0, slash);
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, path.Substring(slash + 1));
    }
}

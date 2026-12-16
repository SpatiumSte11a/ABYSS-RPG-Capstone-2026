using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

// Runs the project's actual generator in memory, without painting or modifying a scene.
public static class RoomShellAudit
{
    [MenuItem("Tools/ABYSS/Room Shells/Audit Selected Generator (300 seeds)")]
    public static void AuditSelectedGenerator()
    {
        GridPathGenerator source = Selection.activeObject as GridPathGenerator;
        if (source == null || EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogError("Select a GridPathGenerator asset in Project, outside Play Mode.");
            return;
        }

        GridPathGenerator generator = null;
        RoomPresetLibrary library = null;
        var report = new StringBuilder();
        var counts = new Dictionary<string, int>();
        int completed = 0, failed = 0, crossLevels = 0;
        bool cancelled = false;
        try
        {
            generator = UnityEngine.Object.Instantiate(source);
            SerializedObject settings = new SerializedObject(generator);
            Require(settings.FindProperty("useRoomPresets").boolValue, "Use Room Presets is disabled.");
            var sourceLibrary = settings.FindProperty("roomLibrary").objectReferenceValue as RoomPresetLibrary;
            Require(sourceLibrary != null, "The generator has no library.");
            library = UnityEngine.Object.Instantiate(sourceLibrary);
            settings.FindProperty("roomLibrary").objectReferenceValue = library;
            settings.ApplyModifiedPropertiesWithoutUndo();
            SerializedObject librarySettings = new SerializedObject(library);
            librarySettings.FindProperty("logSelectionDiagnostics").boolValue = false;
            librarySettings.ApplyModifiedPropertiesWithoutUndo();

            report.AppendLine("ABYSS room/preset audit");
            report.AppendLine("Generator: " + AssetDatabase.GetAssetPath(source));
            report.AppendLine("Library: " + AssetDatabase.GetAssetPath(sourceLibrary));
            report.AppendLine("Cell Size: " + generator.CellSize);
            report.AppendLine("Seed range: 0..99 for Easy, Medium and Hard");
            report.AppendLine("This checks logical generation; inspect rendering in Play Mode separately.");
            SerializedProperty prefabs = librarySettings.FindProperty("roomPrefabs");
            Require(prefabs.arraySize > 0, "The library is empty.");
            var seen = new HashSet<RoomPreset>();
            for (int i = 0; i < prefabs.arraySize; i++)
            {
                var room = prefabs.GetArrayElementAtIndex(i).objectReferenceValue as RoomPreset;
                Require(room != null && seen.Add(room), "Missing or duplicate prefab in the library.");
                Require(RoomPresetValidator.ValidatePreset(room, out string reason), room.name + ": " + reason);
                Require(room.data.roomSize.x <= generator.CellSize - 2 &&
                        room.data.roomSize.y <= generator.CellSize - 2, room.name + ": exceeds slot capacity.");
                CheckBoundary(room);
            }
            report.AppendLine("Validated prefabs: " + seen.Count);

            DungeonDifficulty[] difficulties = { DungeonDifficulty.Easy, DungeonDifficulty.Medium, DungeonDifficulty.Hard };
            foreach (DungeonDifficulty difficulty in difficulties)
            {
                int difficultyPassed = 0, difficultyFailed = 0, difficultyCrosses = 0;
                for (int seed = 0; seed < 100; seed++)
                {
                    if (EditorUtility.DisplayCancelableProgressBar("ABYSS generation audit",
                        $"{difficulty}, seed {seed}; failures {failed}", completed / 300f))
                    { cancelled = true; break; }
                    try
                    {
                        DungeonMap map = generator.Generate(seed, difficulty);
                        CheckMap(map, generator.CellSize);
                        bool hasCross = false;
                        foreach (RoomPresetPlacement placement in map.PresetRooms)
                        {
                            string key = placement.Preset.name;
                            counts[key] = counts.TryGetValue(key, out int n) ? n + 1 : 1;
                            RoomPresetData data = placement.Preset.data;
                            hasCross |= data.doorUp && data.doorDown && data.doorLeft && data.doorRight;
                        }
                        if (hasCross) { crossLevels++; difficultyCrosses++; }
                        difficultyPassed++;
                    }
                    catch (Exception error)
                    {
                        failed++; difficultyFailed++;
                        report.AppendLine($"FAIL {difficulty}, seed {seed}: {error.Message}");
                    }
                    completed++;
                }
                report.AppendLine($"{difficulty}: passed={difficultyPassed}, failed={difficultyFailed}, levelsWithFourWay={difficultyCrosses}");
                if (cancelled) break;
            }
        }
        catch (Exception error)
        {
            failed++;
            report.AppendLine("SETUP FAIL: " + error.Message);
        }
        finally
        {
            EditorUtility.ClearProgressBar();
            if (generator != null) UnityEngine.Object.DestroyImmediate(generator);
            if (library != null) UnityEngine.Object.DestroyImmediate(library);
        }

        bool passed = !cancelled && completed == 300 && failed == 0;
        report.AppendLine($"\nRESULT: {(passed ? "PASS" : cancelled ? "CANCELLED" : "FAIL")}; completed={completed}/300; failures={failed}; levelsWithFourWay={crossLevels}");
        report.AppendLine("Four-way frequency is measured, not guaranteed by this tool.");
        report.AppendLine("\nSelections in successful generations:");
        var names = new List<string>(counts.Keys);
        names.Sort(StringComparer.Ordinal);
        foreach (string name in names) report.AppendLine($"{name}: {counts[name]}");

        string folder = Path.GetDirectoryName(AssetDatabase.GetAssetPath(source)).Replace('\\', '/');
        string path = AssetDatabase.GenerateUniqueAssetPath(folder + "/RoomShellAudit.txt");
        File.WriteAllText(path, report.ToString(), new UTF8Encoding(false));
        AssetDatabase.ImportAsset(path);
        if (passed) Debug.Log($"Room shell audit PASS: {completed} seeds. Report: {path}", source);
        else Debug.LogWarning($"Room shell audit {(cancelled ? "cancelled" : "failed")}. Report: {path}", source);
    }

    private static void CheckBoundary(RoomPreset room)
    {
        RectInt bounds = room.SourceBounds;
        var doors = new HashSet<Vector2Int>();
        foreach (Vector2Int direction in DungeonMap.Directions4)
        {
            if (!room.HasDoor(direction)) continue;
            Require(room.TryGetDoorCell(direction, out Vector3Int cell), room.name + ": missing socket.");
            Require(doors.Add((Vector2Int)cell), room.name + ": two doors occupy the same cell.");
        }
        foreach (Vector2Int cell in bounds.allPositionsWithin)
        {
            if (cell.x != bounds.xMin && cell.x != bounds.xMax - 1 &&
                cell.y != bounds.yMin && cell.y != bounds.yMax - 1) continue;
            bool opening = room.floor.HasTile((Vector3Int)cell) && !room.walls.HasTile((Vector3Int)cell);
            Require(opening == doors.Contains(cell), $"{room.name}: undeclared or closed boundary opening at {cell}.");
        }
    }

    private static void CheckMap(DungeonMap map, int cellSize)
    {
        Require(map != null && map.Rooms.Count >= 2, "Empty or incomplete map.");
        Require(map.Rooms.Count == map.PresetRooms.Count, "A procedural fallback room was used.");
        var bySlot = new Dictionary<Vector2Int, RoomPresetPlacement>();
        var rooms = new HashSet<DungeonRoom>();
        int starts = 0, bosses = 0;
        foreach (RoomPresetPlacement p in map.PresetRooms)
        {
            Require(map.Rooms.Contains(p.Room) && rooms.Add(p.Room), "Invalid or duplicate preset placement.");
            Vector2Int slot = new Vector2Int(p.Room.Center.x / cellSize, p.Room.Center.y / cellSize);
            Require(!bySlot.ContainsKey(slot), "Two rooms occupy one grid slot.");
            bySlot.Add(slot, p);
            if (p.Room.Type == RoomType.Start) starts++;
            if (p.Room.Type == RoomType.Boss) bosses++;
            foreach (Vector2Int local in p.Preset.SourceBounds.allPositionsWithin)
            {
                Vector2Int target = local + (Vector2Int)p.Offset;
                Require(map.InBounds(target), "A preset extends outside the map.");
                bool wall = p.Preset.walls.HasTile((Vector3Int)local);
                Require(wall ? map[target] == CellType.Pillar : map[target] == CellType.Floor,
                    $"{p.Preset.name}: authored geometry changed at {local}.");
            }
        }
        Require(starts == 1 && bosses == 1, "Expected exactly one Start and one Boss.");
        Require(map.IsFloor(map.StartPosition), "Player start is blocked.");
        int[,] distances = map.GetDistances(map.StartPosition);
        foreach (Vector2Int cell in map.CellsOf(CellType.Floor))
            if (map.IsFloor(cell)) Require(distances[cell.x, cell.y] >= 0, $"Unreachable floor at {cell}.");
        var occupied = new HashSet<Vector2Int> { map.StartPosition };
        int bossSpawns = 0;
        foreach (SpawnPoint spawn in map.SpawnPoints)
        {
            Require(map.IsFloor(spawn.Cell) && distances[spawn.Cell.x, spawn.Cell.y] >= 0,
                "Spawn on blocked or unreachable ground.");
            Require(occupied.Add(spawn.Cell), "Overlapping spawns.");
            DungeonRoom container = map.Rooms.Find(r => r.Bounds.Contains(spawn.Cell));
            Require(container != null, "Spawn outside all rooms.");
            if (spawn.Type == SpawnType.Boss)
            { bossSpawns++; Require(container.Type == RoomType.Boss, "Boss spawned in another room."); }
            else Require(container.Type != RoomType.Start, "Enemy spawned in Start.");
        }
        Require(bossSpawns == 1, "Expected one boss spawn.");

        foreach (KeyValuePair<Vector2Int, RoomPresetPlacement> pair in bySlot)
        {
            RoomPresetPlacement p = pair.Value;
            foreach (Vector2Int direction in DungeonMap.Directions4)
            {
                if (!p.Preset.HasDoor(direction)) continue;
                Require(bySlot.TryGetValue(pair.Key + direction, out RoomPresetPlacement next), "Door has no neighbor room.");
                Require(next.Preset.HasDoor(-direction), "Neighbor has no reciprocal door.");
                Require(p.Preset.TryGetDoorCell(direction, out Vector3Int localA), "Missing source socket.");
                Require(next.Preset.TryGetDoorCell(-direction, out Vector3Int localB), "Missing destination socket.");
                Vector2Int start = (Vector2Int)(localA + p.Offset);
                Vector2Int end = (Vector2Int)(localB + next.Offset);
                Require(map.IsFloor(start + direction) && map.IsFloor(end - direction), "Door opens into a wall outside the room.");
                if (direction.x != 0)
                {
                    int x = (start.x + end.x) / 2;
                    CheckSegment(map, start, new Vector2Int(x, start.y));
                    CheckSegment(map, new Vector2Int(x, start.y), new Vector2Int(x, end.y));
                    CheckSegment(map, new Vector2Int(x, end.y), end);
                }
                else
                {
                    int y = (start.y + end.y) / 2;
                    CheckSegment(map, start, new Vector2Int(start.x, y));
                    CheckSegment(map, new Vector2Int(start.x, y), new Vector2Int(end.x, y));
                    CheckSegment(map, new Vector2Int(end.x, y), end);
                }
            }
        }
        CheckExternalCorridors(map);
    }

    private static void CheckExternalCorridors(DungeonMap map)
    {
        // A corridor outside the room rectangles should join exactly two sockets.
        // A component touching more sockets reveals an accidental corridor intersection.
        var interiors = new HashSet<Vector2Int>();
        var sockets = new HashSet<Vector2Int>();
        foreach (RoomPresetPlacement p in map.PresetRooms)
        {
            foreach (Vector2Int roomCell in p.Room.Bounds.allPositionsWithin) interiors.Add(roomCell);
            foreach (Vector2Int direction in DungeonMap.Directions4)
                if (p.Preset.HasDoor(direction) && p.Preset.TryGetDoorCell(direction, out Vector3Int socketCell))
                    sockets.Add((Vector2Int)(socketCell + p.Offset));
        }
        var visited = new HashSet<Vector2Int>();
        foreach (Vector2Int start in map.CellsOf(CellType.Floor))
        {
            if (!map.IsFloor(start) || interiors.Contains(start) || !visited.Add(start)) continue;
            var queue = new Queue<Vector2Int>();
            var ends = new HashSet<Vector2Int>();
            queue.Enqueue(start);
            while (queue.Count > 0)
            {
                Vector2Int cell = queue.Dequeue();
                foreach (Vector2Int direction in DungeonMap.Directions4)
                {
                    Vector2Int next = cell + direction;
                    if (!map.IsFloor(next)) continue;
                    if (interiors.Contains(next))
                    {
                        Require(sockets.Contains(next), $"Corridor enters a room outside a socket at {next}.");
                        ends.Add(next);
                    }
                    else if (visited.Add(next)) queue.Enqueue(next);
                }
            }
            Require(ends.Count == 2, $"External corridor near {start} touches {ends.Count} sockets; expected two.");
        }
    }

    private static void CheckSegment(DungeonMap map, Vector2Int from, Vector2Int to)
    {
        Require(from.x == to.x || from.y == to.y, "Invalid corridor segment.");
        Vector2Int step = new Vector2Int(Math.Sign(to.x - from.x), Math.Sign(to.y - from.y));
        for (Vector2Int cell = from; ; cell += step)
        {
            Require(map.IsFloor(cell), $"Broken corridor at {cell}.");
            if (cell == to) return;
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}

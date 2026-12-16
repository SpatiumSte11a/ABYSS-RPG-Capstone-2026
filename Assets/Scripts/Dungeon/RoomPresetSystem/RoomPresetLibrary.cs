using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "RoomPresetLibrary", menuName = "Dungeon/Room Preset Library")]
public class RoomPresetLibrary : ScriptableObject
{
    [Header("Available Room Prefabs")]
    [SerializeField] private List<RoomPreset> roomPrefabs = new List<RoomPreset>();

    [Header("Temporary Diagnostics")]
    [Tooltip("Enable for one Generate run to see why each room preset is accepted or rejected. Disable afterward.")]
    [SerializeField] private bool logSelectionDiagnostics = false;

    // Existing public API remains available.
    public RoomPreset GetRandomRoom(RoomType roomType, bool up, bool down,
        bool left, bool right, System.Random rng)
    {
        return GetRandomRoom(roomType, up, down, left, right, int.MaxValue, rng);
    }

    public RoomPreset GetRandomRoom(RoomType roomType, bool up, bool down,
        bool left, bool right, int maxRoomSize, System.Random rng)
    {
        List<RoomPreset> candidates = FindCandidates(roomType, up, down, left, right, maxRoomSize);

        if (candidates.Count == 0 && roomType == RoomType.Branch)
            candidates = FindCandidates(RoomType.Normal, up, down, left, right, maxRoomSize);

        RoomPreset selected = candidates.Count == 0
            ? null
            : candidates[rng.Next(candidates.Count)];

        if (logSelectionDiagnostics && (roomType == RoomType.Normal || roomType == RoomType.Branch))
            LogSelection(roomType, up, down, left, right, maxRoomSize, selected);

        return selected;
    }

    private List<RoomPreset> FindCandidates(RoomType type, bool up, bool down,
        bool left, bool right, int maxRoomSize)
    {
        List<RoomPreset> matches = new List<RoomPreset>();

        foreach (RoomPreset room in roomPrefabs)
        {
            if (room == null || room.data == null)
                continue;

            RoomPresetData data = room.data;

            if (data.roomType != type ||
                data.roomSize.x > maxRoomSize || data.roomSize.y > maxRoomSize)
                continue;

            // Exact door matching is kept intentionally: do not open a preset
            // door towards an unconnected dungeon slot.
            if (data.doorUp != up || data.doorDown != down ||
                data.doorLeft != left || data.doorRight != right)
                continue;

            if (!RoomPresetValidator.ValidatePreset(room, out _))
                continue;

            matches.Add(room);
        }

        return matches;
    }

    private void LogSelection(RoomType requiredType, bool up, bool down,
        bool left, bool right, int maxRoomSize, RoomPreset selected)
    {
        string request = $"{requiredType} [U:{up} D:{down} L:{left} R:{right}], maxSize={maxRoomSize}";

        if (selected != null)
        {
            Debug.Log($"[PRESET CHECK] {request} -> SELECTED {selected.name}", this);
            return;
        }

        if (roomPrefabs.Count == 0)
        {
            Debug.LogWarning($"[PRESET CHECK] {request} -> LIBRARY EMPTY", this);
            return;
        }

        foreach (RoomPreset room in roomPrefabs)
        {
            if (room == null || room.data == null)
            {
                Debug.Log($"[PRESET CHECK] {request} -> NULL PREFAB/DATA", this);
                continue;
            }

            RoomPresetData data = room.data;
            bool typeOk = data.roomType == requiredType ||
                          (requiredType == RoomType.Branch && data.roomType == RoomType.Normal);
            bool sizeOk = data.roomSize.x <= maxRoomSize && data.roomSize.y <= maxRoomSize;
            bool doorsOk = data.doorUp == up && data.doorDown == down &&
                           data.doorLeft == left && data.doorRight == right;
            bool valid = RoomPresetValidator.ValidatePreset(room, out string reason);

            Debug.Log(
                $"[PRESET CHECK] {request} -> REJECTED {room.name}: " +
                $"type={(typeOk ? "OK" : "MISMATCH")}, " +
                $"size={(sizeOk ? "OK" : "TOO BIG")}, " +
                $"doors={(doorsOk ? "OK" : "MISMATCH")}, " +
                $"validation={(valid ? "OK" : reason)}. " +
                $"Prefab doors=[U:{data.doorUp} D:{data.doorDown} " +
                $"L:{data.doorLeft} R:{data.doorRight}]",
                this);
        }
    }

    public int RoomCount => roomPrefabs.Count;
}

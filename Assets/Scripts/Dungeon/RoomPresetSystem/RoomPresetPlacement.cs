
using UnityEngine;

public class RoomPresetPlacement
{
    public DungeonRoom Room;
    public RoomPreset Preset;
    public Vector3Int Offset;

    public RoomPresetPlacement(
        DungeonRoom room,
        RoomPreset preset,
        Vector3Int offset)
    {
        Room = room;
        Preset = preset;
        Offset = offset;
    }
}

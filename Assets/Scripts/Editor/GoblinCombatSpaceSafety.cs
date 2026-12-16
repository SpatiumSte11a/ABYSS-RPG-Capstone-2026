#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;

// Matches the goblin floor combat-space rule in GoblinFloorTools.CheckFightingSpace.
// This is an ADDITIONAL constraint, not a replacement for RoomPresetValidator.
internal static class GoblinCombatSpaceSafety
{
    private const int Side = 9;

    internal static bool HasRequiredSpace(RoomPreset room)
    {
        if (room == null || room.data == null || room.floor == null || room.walls == null)
            return false;
        if (room.data.roomType != RoomType.Normal && room.data.roomType != RoomType.Branch)
            return true;

        var blocked = new HashSet<Vector3Int>();
        PropRules.ReadRoom(room, blocked, new HashSet<Vector3Int>(), out _);
        RectInt bounds = room.SourceBounds;

        // Check a square of 9x9 cells anywhere inside the room; don't require the
        // square to be centered. This is the same criterion as GoblinFloorTools.
        for (int y = bounds.yMin; y + Side <= bounds.yMax; y++)
        {
            for (int x = bounds.xMin; x + Side <= bounds.xMax; x++)
            {
                bool open = true;
                for (int dy = 0; dy < Side && open; dy++)
                {
                    for (int dx = 0; dx < Side; dx++)
                    {
                        Vector3Int cell = new Vector3Int(x + dx, y + dy, 0);
                        if (!room.floor.HasTile(cell) || room.walls.HasTile(cell) || blocked.Contains(cell) ||
                            (room.opaqueProps != null && room.opaqueProps.HasTile(cell)))
                        {
                            open = false;
                            break;
                        }
                    }
                }
                if (open) return true;
            }
        }
        return false;
    }
}
#endif

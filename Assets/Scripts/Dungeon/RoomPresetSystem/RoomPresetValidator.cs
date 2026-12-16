using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

// Checks the actual authored room, not a hardcoded 8x8 area.
// Breakable props can be cleared during gameplay, but doorways must remain open.
public class RoomPresetValidator : MonoBehaviour
{
    [SerializeField] private RoomPreset preset;

    [ContextMenu("Validate Room Preset")]
    public void ValidateRoom()
    {
        if (preset == null) preset = GetComponent<RoomPreset>();

        if (ValidatePreset(preset, out string reason))
            Debug.Log($"ROOM PRESET VALIDATION SUCCESS: {preset.data.roomName}", this);
        else
            Debug.LogError($"ROOM PRESET VALIDATION FAILED: {reason}", this);
    }

    // Public so RoomPresetLibrary can avoid selecting broken room layouts.
    public static bool ValidatePreset(RoomPreset preset, out string reason)
    {
        reason = "";
        if (preset == null || preset.data == null ||
            preset.floor == null || preset.walls == null)
        {
            reason = "Missing RoomPreset, RoomPresetData, Floor or Obstacles Tilemap.";
            return false;
        }

        Vector2Int size = preset.data.roomSize;
        if (size.x < 3 || size.y < 3)
        {
            reason = "Room size must be at least 3x3 tiles.";
            return false;
        }

        RectInt area = preset.SourceBounds;
        if (!TilemapFits(preset.floor, area) ||
            !TilemapFits(preset.walls, area) ||
            !TilemapFits(preset.groundDecor, area) ||
            !TilemapFits(preset.overlays, area))
        {
            reason = "A tile is painted outside the defined room bounds. Check size/origin.";
            return false;
        }

        if (!TilemapFits(preset.props, area))
        {
            reason = "A Props Tile is painted outside the room bounds.";
            return false;
        }
        if (!TilemapFits(preset.opaqueProps, area))
        {
            reason = "An OpaqueProps Tile is painted outside the room bounds.";
            return false;
        }

        // All blockers are relevant for the door checks and original geometry checks.
        HashSet<Vector3Int> propMovement = new HashSet<Vector3Int>();
        HashSet<Vector3Int> propVision = new HashSet<Vector3Int>();
        PropRules.ReadRoom(preset, propMovement, propVision, out Vector3Int? outsideFootprint);
        if (outsideFootprint.HasValue)
        {
            reason = $"A Prop gameplay footprint extends outside the room: {outsideFootprint.Value}.";
            return false;
        }

        // These obstacles still block passage even after every breakable is destroyed.
        // Recompute from the actual source tiles rather than subtracting breakable cells
        // from propMovement: a static obstacle may overlap a breakable's footprint.
        HashSet<Vector3Int> permanentMovement = new HashSet<Vector3Int>();
        if (preset.props != null)
        {
            foreach (Vector3Int anchor in preset.props.cellBounds.allPositionsWithin)
            {
                TileBase tile = preset.props.GetTile(anchor);
                if (!PropRules.BlocksMovement(tile) || IsBreakable(tile)) continue;

                foreach (Vector3Int occupied in PropRules.Footprint(tile, anchor))
                {
                    if (area.Contains((Vector2Int)occupied))
                        permanentMovement.Add(occupied);
                }
            }
        }

        if (preset.opaqueProps != null)
        {
            foreach (Vector3Int cell in preset.opaqueProps.cellBounds.allPositionsWithin)
            {
                TileBase tile = preset.opaqueProps.GetTile(cell);
                if (tile == null) continue;

                // OpaqueProps is solid in the runtime even if a PropTile disables
                // blocksMovement. Destroying a breakable removes that tile.
                propMovement.Add(cell);
                if (!IsBreakable(tile))
                    permanentMovement.Add(cell);
            }
        }

        // Without this check, auto walls could appear inside an unpainted hole.
        foreach (Vector2Int position in area.allPositionsWithin)
        {
            Vector3Int cell = (Vector3Int)position;
            if (!preset.floor.HasTile(cell) && !preset.walls.HasTile(cell))
            {
                reason = $"Unpainted cell {cell} inside the room. Fill with Floor or Obstacles.";
                return false;
            }
        }

        // Opaque and transparent static obstacles need floor underneath, not a Wall.
        // Keep this validation for breakable objects too.
        foreach (Vector3Int cell in propMovement)
        {
            if (!preset.floor.HasTile(cell) || preset.walls.HasTile(cell))
            {
                reason = $"Obstacle at {cell} needs Floor underneath and no Wall.";
                return false;
            }
        }

        List<Vector3Int> doors = new List<Vector3Int>();
        foreach (Vector2Int direction in DungeonMap.Directions4)
        {
            if (!preset.HasDoor(direction)) continue;

            if (!preset.TryGetDoorCell(direction, out Vector3Int cell))
            {
                reason = $"Missing enabled door marker for {direction}.";
                return false;
            }

            if (!area.Contains((Vector2Int)cell) || !OnEdge((Vector2Int)cell, direction, area))
            {
                reason = $"Door marker {direction} is not on the correct room edge: {cell}.";
                return false;
            }

            // Unlike the interior, door cells must be clear RIGHT NOW, even if the
            // obstruction could eventually be destroyed. No barrel/box/chest on a door.
            if (!Walkable(preset, cell, area, propMovement) || HasInteractiveProp(preset, cell))
            {
                reason = $"Door {direction} is blocked at {cell}. Keep the door tile clear of walls, props and breakables.";
                return false;
            }

            // Also reserve one cell immediately inside the door. This prevents
            // a usable-looking doorway from leading directly into a blocking barrel.
            Vector3Int inside = cell - new Vector3Int(direction.x, direction.y, 0);
            if (!Walkable(preset, inside, area, propMovement) || HasInteractiveProp(preset, inside))
            {
                reason = $"Door {direction} entry is blocked at {inside}. Keep the first interior cell clear.";
                return false;
            }

            doors.Add(cell);
        }

        if (doors.Count == 0)
        {
            reason = "At least one enabled door is required.";
            return false;
        }

        // Connectivity is checked after breakable boxes and barrels are removed.
        // Static props, unopened chests, opaque non-breakables and walls stay solid.
        HashSet<Vector3Int> visited = new HashSet<Vector3Int> { doors[0] };
        Queue<Vector3Int> queue = new Queue<Vector3Int>();
        queue.Enqueue(doors[0]);

        while (queue.Count > 0)
        {
            Vector3Int cell = queue.Dequeue();
            foreach (Vector2Int d in DungeonMap.Directions4)
            {
                Vector3Int next = cell + (Vector3Int)d;
                if (!visited.Contains(next) && Walkable(preset, next, area, permanentMovement))
                {
                    visited.Add(next);
                    queue.Enqueue(next);
                }
            }
        }

        foreach (Vector3Int door in doors)
        {
            if (!visited.Contains(door))
            {
                reason = $"Door {door} is not connected to other doors even after breaking all breakables.";
                return false;
            }
        }

        foreach (Vector2Int position in area.allPositionsWithin)
        {
            Vector3Int cell = (Vector3Int)position;
            if (Walkable(preset, cell, area, permanentMovement) && !visited.Contains(cell))
            {
                reason = $"Unreachable floor cell {cell} even after breaking all breakables. Check walls, chests and static props.";
                return false;
            }
        }

        return true;
    }

    private static bool IsBreakable(TileBase tile)
    {
        return tile is PropTile prop && prop.interaction == PropInteractionKind.Breakable;
    }

    private static bool HasInteractiveProp(RoomPreset preset, Vector3Int cell)
    {
        return HasInteractiveTile(preset.props, cell) || HasInteractiveTile(preset.opaqueProps, cell);
    }

    private static bool HasInteractiveTile(Tilemap map, Vector3Int cell)
    {
        return map != null && map.GetTile(cell) is PropTile prop &&
               prop.interaction != PropInteractionKind.None;
    }

    private static bool Walkable(RoomPreset preset, Vector3Int cell, RectInt bounds,
        HashSet<Vector3Int> propMovement)
    {
        return bounds.Contains((Vector2Int)cell) &&
               preset.floor.HasTile(cell) && !preset.walls.HasTile(cell) &&
               !propMovement.Contains(cell);
    }

    private static bool OnEdge(Vector2Int cell, Vector2Int side, RectInt bounds)
    {
        if (side == Vector2Int.up) return cell.y == bounds.yMax - 1;
        if (side == Vector2Int.down) return cell.y == bounds.yMin;
        if (side == Vector2Int.left) return cell.x == bounds.xMin;
        if (side == Vector2Int.right) return cell.x == bounds.xMax - 1;
        return false;
    }

    private static bool TilemapFits(Tilemap tilemap, RectInt bounds)
    {
        if (tilemap == null) return true;
        foreach (Vector3Int cell in tilemap.cellBounds.allPositionsWithin)
        {
            if (tilemap.HasTile(cell) && !bounds.Contains((Vector2Int)cell))
                return false;
        }
        return true;
    }
}

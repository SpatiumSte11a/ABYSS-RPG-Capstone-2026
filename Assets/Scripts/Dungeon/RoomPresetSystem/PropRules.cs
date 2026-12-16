using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

// Shared authoring/runtime interpretation of Props Tilemap.
// The actual collision footprint is separate from the visible sprite size.
public static class PropRules
{
    // Legacy plain Tiles remain solid. Existing PropTile flags are preserved.
    public static bool BlocksMovement(TileBase tile)
    {
        if (tile == null) return false;
        return tile is PropTile prop ? prop.blocksMovement : true;
    }

    public static bool BlocksVision(TileBase tile)
    {
        if (tile == null) return false;
        return tile is PropTile prop && prop.blocksVision;
    }

    // FIX: breakable boxes/barrels occupy only their actual painted anchor cell.
    // The additionalFootprintCells saved in old BoxXX_PropTile assets (e.g. (0,1))
    // used to block the cell ABOVE the box. That made the top cell remain blocked
    // by a lower box even after a middle box was destroyed.
    //
    // Keep the extra offsets on the ASSET for interaction hit detection, but
    // ignore them for collision and room generation. This also works when Unity
    // retained an old PropTile asset or created an accidental '* 1.asset' copy.
    // Non-breakable props (e.g. existing minecarts) retain their original footprint.
    public static IEnumerable<Vector3Int> Footprint(TileBase tile, Vector3Int anchor)
    {
        yield return anchor;

        if (tile is not PropTile prop || prop.additionalFootprintCells == null)
            yield break;

        if (prop.interaction == PropInteractionKind.Breakable)
            yield break;

        foreach (Vector2Int offset in prop.additionalFootprintCells)
        {
            if (offset != Vector2Int.zero)
                yield return anchor + new Vector3Int(offset.x, offset.y, 0);
        }
    }

    // Build room-local movement and vision flags using the SAME collision rules
    // as DungeonCellRules.Rebuild in Play Mode.
    public static void ReadRoom(RoomPreset preset,
        HashSet<Vector3Int> movement, HashSet<Vector3Int> vision,
        out Vector3Int? outsideFootprint)
    {
        outsideFootprint = null;
        if (preset == null || preset.props == null) return;

        RectInt room = preset.SourceBounds;
        foreach (Vector3Int source in preset.props.cellBounds.allPositionsWithin)
        {
            TileBase tile = preset.props.GetTile(source);
            if (tile == null) continue;

            foreach (Vector3Int occupied in Footprint(tile, source))
            {
                if (!room.Contains((Vector2Int)occupied))
                {
                    if (!outsideFootprint.HasValue)
                        outsideFootprint = occupied;
                    continue;
                }

                if (BlocksMovement(tile)) movement.Add(occupied);
                if (BlocksVision(tile)) vision.Add(occupied);
            }
        }
    }
}

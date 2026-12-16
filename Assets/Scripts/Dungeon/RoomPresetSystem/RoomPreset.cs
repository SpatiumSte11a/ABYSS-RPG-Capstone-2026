using UnityEngine;
using UnityEngine.Tilemaps;
using UnityEngine.Serialization;

// A hand-painted room. Room tilemaps and DoorSockets use the same Grid coordinates.
public class RoomPreset : MonoBehaviour
{
    [Header("Preset Data")]
    public RoomPresetData data;

    [Header("Tilemaps")]
    public Tilemap floor;
    [FormerlySerializedAs("obstacles")]
    public Tilemap walls;
    [FormerlySerializedAs("decorations")]
    public Tilemap groundDecor;
    [FormerlySerializedAs("decorationsTop")]
    public Tilemap overlays;
    public Tilemap props;
    // Ordinary tiles here block movement AND vision; no PropTile assets needed.
    public Tilemap opaqueProps;
    // Optional nonblocking layer above Walls and below Characters.
    public Tilemap wallOverlays;

    // Old prefabs still keep their original Tilemaps via FormerlySerializedAs.
    // Physically rename the GameObjects only after moving cart/crystal tiles out of Walls.
    public Tilemap Obstacles => walls;
    public Tilemap Decorations => groundDecor;
    public Tilemap DecorationsTop => overlays;

    [Header("Door Sockets")]
    public Transform doorUp;
    public Transform doorDown;
    public Transform doorLeft;
    public Transform doorRight;

    public Vector3Int SourceOrigin
    {
        get
        {
            if (data == null)
                return Vector3Int.zero;

            if (data.useCustomOrigin)
                return new Vector3Int(data.customOrigin.x, data.customOrigin.y, 0);

            return new Vector3Int(-data.roomSize.x / 2, -data.roomSize.y / 2, 0);
        }
    }

    public RectInt SourceBounds => data == null
        ? new RectInt()
        : new RectInt((Vector2Int)SourceOrigin, data.roomSize);

    public bool HasDoor(Vector2Int direction)
    {
        if (data == null)
            return false;

        if (direction == Vector2Int.up) return data.doorUp;
        if (direction == Vector2Int.down) return data.doorDown;
        if (direction == Vector2Int.left) return data.doorLeft;
        if (direction == Vector2Int.right) return data.doorRight;

        return false;
    }

    public Transform GetDoorMarker(Vector2Int direction)
    {
        if (direction == Vector2Int.up) return doorUp;
        if (direction == Vector2Int.down) return doorDown;
        if (direction == Vector2Int.left) return doorLeft;
        if (direction == Vector2Int.right) return doorRight;
        return null;
    }

    // Do not call GridLayout.WorldToCell or GridLayout.LocalToCell on a prefab asset:
    // both can depend on the prefab's scene / native transform state.
    // Instead walk the serialized child localTransforms to this RoomPreset's root Grid.
    // This project uses Rectangular, XY, 1x1 cells with zero gap.
    public bool TryGetDoorCell(Vector2Int direction, out Vector3Int cell)
    {
        cell = Vector3Int.zero;

        if (!HasDoor(direction) || floor == null)
            return false;

        Transform marker = GetDoorMarker(direction);
        if (marker == null)
            return false;

        if (!TryGetPositionRelativeTo(marker, transform, out Vector3 local))
            return false;

        // The RoomPreset root is the Grid (the same origin as the Tilemaps).
        // A socket at (-5, -0.5) belongs to tile (-5, -1).
        Grid grid = GetComponent<Grid>();
        if (grid == null)
            return false;

        if (grid.cellLayout != GridLayout.CellLayout.Rectangle ||
            grid.cellSwizzle != GridLayout.CellSwizzle.XYZ ||
            !Mathf.Approximately(grid.cellGap.x, 0f) ||
            !Mathf.Approximately(grid.cellGap.y, 0f) ||
            grid.cellSize.x <= 0f || grid.cellSize.y <= 0f)
        {
            Debug.LogError(
                $"{name}: Door cell conversion expects a rectangular XY Grid " +
                "with zero gap and positive cell size.", this);
            return false;
        }

        // Unity grid offset is zero for our authoring setup (no grid-specific translation).
        cell = new Vector3Int(
            Mathf.FloorToInt(local.x / grid.cellSize.x),
            Mathf.FloorToInt(local.y / grid.cellSize.y),
            0);
        return true;
    }

    private static bool TryGetPositionRelativeTo(
        Transform child, Transform ancestor, out Vector3 localPosition)
    {
        localPosition = Vector3.zero;
        Matrix4x4 matrix = Matrix4x4.identity;
        Transform current = child;

        while (current != null && current != ancestor)
        {
            matrix = Matrix4x4.TRS(
                current.localPosition,
                current.localRotation,
                current.localScale) * matrix;
            current = current.parent;
        }

        if (current != ancestor)
            return false;

        localPosition = matrix.MultiplyPoint3x4(Vector3.zero);
        return true;
    }
}

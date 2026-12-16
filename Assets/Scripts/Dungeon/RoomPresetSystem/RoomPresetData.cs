using UnityEngine;

[CreateAssetMenu(fileName = "NewRoomPresetData", menuName = "Dungeon/Room Preset Data")]
public class RoomPresetData : ScriptableObject
{
    [Header("Room Information")]
    public string roomName = "Normal Room";
    public RoomType roomType = RoomType.Normal;

    [Header("Room Size in Tiles")]
    [Tooltip("Size of the painted room. Its shape is not stretched by the generator.")]
    public Vector2Int roomSize = new Vector2Int(8, 8);

    [Header("Optional Custom Bottom-Left Cell")]
    [Tooltip("Off: room is centered around (0,0), e.g. 8x8 starts at (-4,-4).")]
    public bool useCustomOrigin = false;
    public Vector2Int customOrigin = new Vector2Int(-4, -4);

    [Header("Required Doors (must match the dungeon graph)")]
    public bool doorUp;
    public bool doorDown;
    public bool doorLeft = true;
    public bool doorRight = true;
}

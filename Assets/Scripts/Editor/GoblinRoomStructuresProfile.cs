#if UNITY_EDITOR
using UnityEngine;

// Editor-only authoring data. This does not replace ABYSS_GoblinRoomDecorProfile.
public sealed class GoblinRoomStructuresProfile : ScriptableObject
{
    [Header("Painted tilemap stamp prefabs - complete objects, NOT individual Tile assets")]
    [Tooltip("Six Building stamp prefabs: OpaqueProps = solid foundations, Overlays = walkable roofs in front of characters.")]
    public GameObject[] buildings = new GameObject[6];
    [Tooltip("Four Tree stamp prefabs: Props = blocking trunk/base, Overlays = nonblocking canopy.")]
    public GameObject[] trees = new GameObject[4];

    [Header("Per-room chance (a template is chosen only if there is space)")]
    [Range(0f, 1f)] public float buildingRoomChance = .35f;
    [Range(0f, 1f)] public float treeRoomChance = .65f;
    [Range(0, 3)] public int maxTreesPerRoom = 2;
    [Range(0f, 1f)] public float extraTreeChance = .30f;
    [Range(0f, 1f)] public float boxRoomChance = .75f;
    [Range(0f, 1f)] public float barrelRoomChance = .75f;
    [Range(0, 3)] public int maxBoxesPerRoom = 2;
    [Range(0, 3)] public int maxBarrelsPerRoom = 2;
    [Range(0f, 1f)] public float extraBoxChance = .25f;
    [Range(0f, 1f)] public float extraBarrelChance = .25f;

    [Header("Keep goblin room gameplay safe")]
    [Range(0, 6)] public int doorClearance = 3;
    [Range(0, 7)] public int centerClearance = 4;
    [Range(0, 4)] public int minDistanceBetweenObjects = 1;
    [Tooltip("Default OFF: start and boss rooms are left free of new large obstacles.")]
    public bool allowInStartAndBossRooms = false;
    public int deterministicSeed = 20261116;
}
#endif

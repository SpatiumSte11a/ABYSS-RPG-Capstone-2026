#if UNITY_EDITOR
using System;
using UnityEngine;
using UnityEngine.Tilemaps;

// Authoring-only settings. Stored in Assets/Editor and never needed at runtime.
public sealed class GoblinRoomDecorProfile : ScriptableObject
{
    [Serializable]
    public sealed class TreePair
    {
        [Tooltip("Single 32x32 bottom/trunk tile. Drawn into Props, BLOCKS movement but not vision.")]
        public TileBase trunk;
        [Tooltip("Single 32x32 top/canopy tile (one cell above trunk). Drawn into Overlays. NON-BLOCKING.")]
        public TileBase canopy;
    }

    [Header("Small, walkable decorations -> GroundDecor")]
    [Tooltip("Select actual Tile assets (.asset), NOT source PNGs or sprites. Multiple tiles add variety.")]
    public TileBase[] grassTiles = Array.Empty<TileBase>();
    public TileBase[] flowerTiles = Array.Empty<TileBase>();
    public TileBase[] bushTiles = Array.Empty<TileBase>();

    [Header("Optional paired trees -> Props + Overlays")]
    [Tooltip("One cell trunk and one cell canopy above it. For multi-cell trees, author manually.")]
    public TreePair[] trees = Array.Empty<TreePair>();

    [Header("Chance per eligible floor cell (independent tree pass)")]
    [Range(0, 0.40f)] public float grassChance = 0.075f;
    [Range(0, 0.40f)] public float flowerChance = 0.025f;
    [Range(0, 0.40f)] public float bushChance = 0.035f;
    [Range(0, 0.10f)] public float treeChance = 0.014f;
    [Range(0, 5)] public int maxTreesPerRoom = 2;

    [Header("Path and gameplay safety")]
    [Min(0)] public int doorClearance = 2;
    [Tooltip("Default OFF so boss arenas and starting rooms remain open.")]
    public bool treesInBossAndStartRooms = false;
    public int deterministicSeed = 20261115;
}
#endif

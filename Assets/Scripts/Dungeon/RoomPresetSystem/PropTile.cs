using UnityEngine;
using UnityEngine.Tilemaps;

// Extends the project's EXISTING PropTile (Dungeon.asmdef).
// Do not move inventory-related types into Dungeon.asmdef.
public enum PropInteractionKind
{
    None = 0,
    Breakable = 1,
    Chest = 2
}

public enum PropGroupPart
{
    Single = 0,
    HorizontalLeft = 1,
    HorizontalRight = 2
}

[CreateAssetMenu(fileName = "NewPropTile", menuName = "Abyss RPG/Prop Tile")]
public class PropTile : Tile
{
    [Header("Gameplay collision (not visual sprite bounds)")]
    public bool blocksMovement = true;
    public bool blocksVision = false;

    [Tooltip("Additional occupied grid cells relative to painted cell. " +
             "For 2-cell-tall boxes use (0,1). For a wider box, paint both halves side by side.")]
    public Vector2Int[] additionalFootprintCells = new Vector2Int[0];

    [Header("Interaction")]
    public PropInteractionKind interaction = PropInteractionKind.None;
    [Min(1)] public int hitsToBreak = 1;

    [Tooltip("Optional opened chest art. When empty, opened chest is dimmed instead.")]
    public Sprite openedSprite;

    [Header("Grouped box pieces")]
    [Tooltip("For the wide 2x2 box: left and right bottom anchors share hits and break together. " +
             "Each piece also occupies (0,1) above it.")]
    public PropGroupPart groupPart = PropGroupPart.Single;
}

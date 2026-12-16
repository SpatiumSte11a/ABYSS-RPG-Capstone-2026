using NUnit.Framework;
using UnityEngine;
using UnityEngine.Tilemaps;

public class StaticTilemapRulesTests
{
    private GameObject root;
    private Tilemap floor;
    private Tilemap walls;
    private Tilemap props;
    private Tilemap opaqueProps;
    private Tile tile;

    [SetUp]
    public void SetUp()
    {
        root = new GameObject("Grid", typeof(Grid));
        floor = MakeMap("Floor");
        walls = MakeMap("Walls");
        props = MakeMap("Props");
        opaqueProps = MakeMap("OpaqueProps");
        tile = ScriptableObject.CreateInstance<Tile>();
        for (int x = 0; x <= 3; x++) floor.SetTile(new Vector3Int(x, 0, 0), tile);
    }

    private Tilemap MakeMap(string name)
    {
        GameObject o = new GameObject(name, typeof(Tilemap));
        o.transform.SetParent(root.transform, false);
        return o.GetComponent<Tilemap>();
    }

    [TearDown]
    public void TearDown()
    {
        DungeonCellRules.Rebuild(null, null);
        Object.DestroyImmediate(root);
        Object.DestroyImmediate(tile);
    }

    [Test]
    public void OrdinaryProps_BlocksWalking_ButNotVision()
    {
        Vector3Int c = new Vector3Int(1, 0, 0);
        props.SetTile(c, tile);
        DungeonCellRules.Rebuild(props, opaqueProps);
        Assert.IsTrue(DungeonCellRules.BlocksMovement(c, walls));
        Assert.IsFalse(DungeonCellRules.BlocksVision(c, walls));
        Assert.IsFalse(DungeonCellRules.IsWalkable(c, floor, walls));
    }

    [Test]
    public void OrdinaryOpaqueProps_BlocksWalking_AndVision()
    {
        Vector3Int c = new Vector3Int(1, 0, 0);
        opaqueProps.SetTile(c, tile);
        DungeonCellRules.Rebuild(props, opaqueProps);
        Assert.IsTrue(DungeonCellRules.BlocksMovement(c, walls));
        Assert.IsTrue(DungeonCellRules.BlocksVision(c, walls));
        Assert.IsFalse(DungeonCellRules.IsWalkable(c, floor, walls));
    }

    [Test]
    public void FloorAndGroundDecoration_DoesNotBlock()
    {
        DungeonCellRules.Rebuild(props, opaqueProps);
        Assert.IsTrue(DungeonCellRules.IsWalkable(new Vector3Int(2, 0, 0), floor, walls));
    }

    [Test]
    public void MapLogic_MarksOpaqueStaticObstacleBeforeSpawning()
    {
        DungeonMap map = new DungeonMap(5, 5, 42);
        Vector2Int c = new Vector2Int(2, 2);
        map[c] = CellType.Floor;
        map.AddPropBlocking(c, true, true);
        Assert.IsFalse(map.IsFloor(c));
        Assert.IsTrue(map.BlocksMovement(c));
        Assert.IsTrue(map.BlocksVision(c));
    }
}

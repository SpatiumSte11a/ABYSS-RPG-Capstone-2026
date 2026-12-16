using System.Linq;
using NUnit.Framework;
using UnityEngine;

public class PropRulesTests
{
    [Test]
    public void Minecart_BlocksMovement_ButNotVision()
    {
        PropTile cart = ScriptableObject.CreateInstance<PropTile>();
        try
        {
            cart.blocksMovement = true;
            cart.blocksVision = false;
            Assert.IsTrue(PropRules.BlocksMovement(cart));
            Assert.IsFalse(PropRules.BlocksVision(cart));
        }
        finally { Object.DestroyImmediate(cart); }
    }

    [Test]
    public void OpaqueTower_Base_BlocksMovementAndVision()
    {
        PropTile tower = ScriptableObject.CreateInstance<PropTile>();
        try
        {
            tower.blocksMovement = true;
            tower.blocksVision = true;
            Assert.IsTrue(PropRules.BlocksMovement(tower));
            Assert.IsTrue(PropRules.BlocksVision(tower));
        }
        finally { Object.DestroyImmediate(tower); }
    }

    [Test]
    public void OneByTwoTower_UpperVisualPart_IsNotBlocked()
    {
        PropTile upper = ScriptableObject.CreateInstance<PropTile>();
        try
        {
            upper.blocksMovement = false;
            upper.blocksVision = false;
            Assert.IsFalse(PropRules.BlocksMovement(upper));
            Assert.IsFalse(PropRules.BlocksVision(upper));
        }
        finally { Object.DestroyImmediate(upper); }
    }

    [Test]
    public void TwoByTwoFootprint_AffectsFourCells()
    {
        PropTile tile = ScriptableObject.CreateInstance<PropTile>();
        try
        {
            tile.additionalFootprintCells = new[]
            {
                Vector2Int.right, Vector2Int.up, Vector2Int.one
            };
            var cells = PropRules.Footprint(tile, new Vector3Int(10, 20, 0)).ToList();
            Assert.AreEqual(4, cells.Count);
            CollectionAssert.AreEquivalent(new[]
            {
                new Vector3Int(10,20,0), new Vector3Int(11,20,0),
                new Vector3Int(10,21,0), new Vector3Int(11,21,0)
            }, cells);
        }
        finally { Object.DestroyImmediate(tile); }
    }

    [Test]
    public void DungeonMap_PreservesFloorUnderMovementBlockingProp()
    {
        DungeonMap map = new DungeonMap(8, 8, 1);
        var cell = new Vector2Int(3, 3);
        map[cell] = CellType.Floor;
        map.AddPropBlocking(cell, true, false);
        Assert.AreEqual(CellType.Floor, map[cell]);
        Assert.IsFalse(map.IsFloor(cell));
        Assert.IsTrue(map.BlocksMovement(cell));
        Assert.IsFalse(map.BlocksVision(cell));
        map[cell] = CellType.Floor;
        Assert.IsTrue(map.IsFloor(cell));
    }
}

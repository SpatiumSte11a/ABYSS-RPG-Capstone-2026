using System;
using UnityEngine;
using UnityEngine.Tilemaps;

public static class GridVision
{
    // ABYSS V23 S4: symmetric centre-to-centre grid traversal.
    // Opaque destination tiles remain visible; intermediate blockers do not.
    public static bool HasLineOfSight(Vector3Int start, Vector3Int target, Tilemap walls)
        => Trace(start, target, walls, null);

    // Projectile-only blockers, e.g. allied units. They never modify optical FoW.
    public static bool HasClearTrajectory(Vector3Int start, Vector3Int target,
        Tilemap walls, Func<Vector3Int, bool> occupied)
        => Trace(start, target, walls, occupied);

    private static bool Trace(Vector3Int start, Vector3Int target, Tilemap walls,
        Func<Vector3Int, bool> occupied)
    {
        if (start.z != target.z) return false;
        if (start == target) return true;
        long dx = Math.Abs((long)target.x - start.x);
        long dy = Math.Abs((long)target.y - start.y);
        int sx = target.x.CompareTo(start.x), sy = target.y.CompareTo(start.y);
        long ix = 0, iy = 0;
        Vector3Int cell = start;
        while (ix < dx || iy < dy)
        {
            // Distances to the next x/y boundaries, in common rational units.
            // An exhausted axis must not be advanced again.
            long nextX = ix < dx ? (2L * ix + 1) * dy : long.MaxValue;
            long nextY = iy < dy ? (2L * iy + 1) * dx : long.MaxValue;
            if (nextX == nextY)
            {
                Vector3Int sideX = cell + new Vector3Int(sx, 0, 0);
                Vector3Int sideY = cell + new Vector3Int(0, sy, 0);
                // Closed diagonal: no peeking or shooting between two blockers.
                if (DungeonCellRules.BlocksVision(sideX, walls) &&
                    DungeonCellRules.BlocksVision(sideY, walls)) return false;
                cell += new Vector3Int(sx, sy, 0);
                ix++; iy++;
            }
            else if (nextX < nextY)
            {
                cell += new Vector3Int(sx, 0, 0);
                ix++;
            }
            else
            {
                cell += new Vector3Int(0, sy, 0);
                iy++;
            }
            if (cell == target) return true;
            if (DungeonCellRules.BlocksVision(cell, walls) ||
                (occupied != null && occupied(cell))) return false;
        }
        return true;
    }
}

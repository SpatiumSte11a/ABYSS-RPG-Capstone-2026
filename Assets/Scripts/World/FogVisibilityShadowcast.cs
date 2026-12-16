using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

// ABYSS V23 S4: compatibility name retained for existing callers and diagnostics.
// All logical visibility uses exactly the same geometry as attacks and perception.
public static class FogVisibilityShadowcast
{
    public static void Compute(Vector3Int origin, int range, Tilemap walls, Tilemap fog,
        HashSet<Vector3Int> visible)
    {
        if (visible == null || fog == null || range < 1) return;
        for (int y = -range; y <= range; y++)
        for (int x = -range; x <= range; x++)
        {
            if ((long)x * x + (long)y * y > (long)range * range) continue;
            Vector3Int cell = origin + new Vector3Int(x, y, 0);
            if (fog.HasTile(cell) && GridVision.HasLineOfSight(origin, cell, walls))
                visible.Add(cell);
        }
    }
}

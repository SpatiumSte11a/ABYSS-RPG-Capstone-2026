using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

// Fast boss exit placement. Keep horizontal signs separated by two empty cells.
public static class BossExitCellSearch
{
    private static readonly Vector3Int[] Directions =
    {
        Vector3Int.up, Vector3Int.down, Vector3Int.left, Vector3Int.right
    };

    private static readonly Vector3Int[] PreferredOffsets =
    {
        new Vector3Int(0, 2, 0), new Vector3Int(0, -2, 0),
        new Vector3Int(3, 0, 0), new Vector3Int(-3, 0, 0),
        new Vector3Int(1, 2, 0), new Vector3Int(-1, 2, 0),
        new Vector3Int(1, -2, 0), new Vector3Int(-1, -2, 0)
    };

    public static bool TryFindPair(DungeonBuilder builder, PlayerController player,
        ScenePortal openingPortal, Vector3Int deathCell,
        out Vector3Int stairs, out Vector3Int town)
    {
        return TryFindCells(builder, player, openingPortal, deathCell, false,
            out stairs, out town);
    }

    public static bool TryFindSingle(DungeonBuilder builder, PlayerController player,
        ScenePortal openingPortal, Vector3Int deathCell, out Vector3Int cell)
    {
        return TryFindCells(builder, player, openingPortal, deathCell, true,
            out cell, out _);
    }

    private static bool TryFindCells(DungeonBuilder builder, PlayerController player,
        ScenePortal openingPortal, Vector3Int deathCell, bool singleOnly,
        out Vector3Int stairs, out Vector3Int town)
    {
        stairs = town = default;
        if (builder == null || builder.Floor == null || player == null ||
            player.MovementGrid == null)
            return false;

        var timer = System.Diagnostics.Stopwatch.StartNew();
        Vector3Int start = player.CurrentCell;
        var reserved = new HashSet<Vector3Int>();
        var groundItems = new HashSet<Vector3Int>();
        Vector3Int? existingTownExit = null;

        foreach (ScenePortal portal in Object.FindObjectsByType<ScenePortal>(
            FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (portal == openingPortal ||
                portal.gameObject.scene != builder.gameObject.scene ||
                !portal.isActiveAndEnabled)
                continue;
            Vector3Int portalCell = builder.Floor.WorldToCell(portal.transform.position);
            reserved.Add(portalCell);
            if (portal.name == "Portal_ReturnToTown_AfterBoss")
                existingTownExit = portalCell;
        }

        foreach (GroundItemPickup item in Object.FindObjectsByType<GroundItemPickup>(
            FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (item.gameObject.scene != builder.gameObject.scene)
                continue;
            groundItems.Add(builder.Floor.WorldToCell(item.transform.position));
        }

        var traps = Object.FindObjectsByType<AbyssSpikeTrapGrid>(
            FindObjectsInactive.Exclude, FindObjectsSortMode.None);

        RectInt bossRoom = default;
        bool hasBossRoom = false;
        if (builder.CurrentMap != null)
        {
            foreach (DungeonRoom room in builder.CurrentMap.Rooms)
            {
                if (room.Type != RoomType.Boss) continue;
                bossRoom = room.Bounds;
                hasBossRoom = true;
                break;
            }
        }

        Vector2 center = hasBossRoom ? bossRoom.center : (Vector2)(Vector2Int)start;
        var placementCache = new Dictionary<Vector3Int, bool>();

        bool Passable(Vector3Int cell)
        {
            if (reserved.Contains(cell)) return false;
            if (!DungeonCellRules.IsWalkable(cell, builder.Floor, builder.Walls))
                return false;
            return cell == start || EnemyController.GetEnemyAtCell(cell) == null;
        }

        bool CanPlace(Vector3Int cell)
        {
            if (placementCache.TryGetValue(cell, out bool cached)) return cached;
            bool valid = !ScenePortal.IsPlayerOnCell(player, cell) &&
                cell != deathCell && cell != builder.StartCell &&
                !reserved.Contains(cell) && !groundItems.Contains(cell) && Passable(cell) &&
                (!existingTownExit.HasValue || HasEnoughSpacing(cell, existingTownExit.Value));

            if (valid)
            {
                valid = !HasTile(builder.Props, cell) &&
                    !HasTile(builder.OpaqueProps, cell) &&
                    !HasInteractiveProp(builder.Props, cell) &&
                    !HasInteractiveProp(builder.Overlays, cell) &&
                    !HasInteractiveProp(builder.GroundDecor, cell) &&
                    !HasInteractiveProp(builder.OpaqueProps, cell) &&
                    !HasInteractiveProp(builder.WallOverlays, cell);
            }
            if (valid)
            {
                foreach (var trap in traps)
                {
                    if (trap.gameObject.scene != builder.gameObject.scene) continue;
                    if (trap.HasTrapAt(cell)) { valid = false; break; }
                }
            }
            placementCache[cell] = valid;
            return valid;
        }

        // Fast path: search only the boss room.
        if (hasBossRoom && bossRoom.Contains((Vector2Int)start))
        {
            var local = BuildPaths(start, Passable, bossRoom);
            if (TrySelect(local, start, center, bossRoom, true, singleOnly, CanPlace,
                out stairs, out town))
            {
                LogResult(timer, "Boss room", stairs, town, singleOnly);
                return true;
            }
        }

        // Fallback: a single connected-map search.
        var reachable = BuildPaths(start, Passable, null);
        bool success = TrySelect(reachable, start, center, bossRoom, hasBossRoom,
            singleOnly, CanPlace, out stairs, out town);
        if (success) LogResult(timer, "Extended search", stairs, town, singleOnly);
        return success;
    }

    private static Dictionary<Vector3Int, Vector3Int> BuildPaths(Vector3Int start,
        System.Func<Vector3Int, bool> passable, RectInt? bounds)
    {
        var parents = new Dictionary<Vector3Int, Vector3Int>();
        var queue = new Queue<Vector3Int>();
        var visited = new HashSet<Vector3Int>();
        if (!passable(start)) return parents;
        parents[start] = start;
        visited.Add(start);
        queue.Enqueue(start);
        while (queue.Count > 0)
        {
            Vector3Int current = queue.Dequeue();
            foreach (Vector3Int direction in Directions)
            {
                Vector3Int next = current + direction;
                if (bounds.HasValue && !bounds.Value.Contains((Vector2Int)next)) continue;
                if (!visited.Add(next) || !passable(next)) continue;
                parents[next] = current;
                queue.Enqueue(next);
            }
        }
        return parents;
    }

    private static bool HasEnoughSpacing(Vector3Int a, Vector3Int b)
    {
        // Horizontal: two empty cells between the exits (three cell steps).
        // Vertical: two cell steps so labels are on separate rows.
        return Mathf.Abs(a.x - b.x) >= 3 || Mathf.Abs(a.y - b.y) >= 2;
    }

    private static bool TrySelect(Dictionary<Vector3Int, Vector3Int> parents,
        Vector3Int start, Vector2 center, RectInt bossRoom, bool hasBossRoom,
        bool singleOnly, System.Func<Vector3Int, bool> canPlace,
        out Vector3Int stairs, out Vector3Int town)
    {
        stairs = town = default;
        var candidates = new List<Vector3Int>(parents.Keys);
        candidates.Remove(start);
        candidates.Sort((a, b) =>
        {
            int comparison = RoomPriority(a, bossRoom, hasBossRoom)
                .CompareTo(RoomPriority(b, bossRoom, hasBossRoom));
            if (comparison != 0) return comparison;
            float da = ((Vector2)(Vector2Int)a - center).sqrMagnitude;
            float db = ((Vector2)(Vector2Int)b - center).sqrMagnitude;
            comparison = da.CompareTo(db);
            if (comparison != 0) return comparison;
            comparison = a.x.CompareTo(b.x);
            return comparison != 0 ? comparison : a.y.CompareTo(b.y);
        });
        var anchors = new List<Vector3Int>(16);
        foreach (Vector3Int candidate in candidates)
        {
            if (!canPlace(candidate)) continue;
            if (singleOnly) { stairs = candidate; return true; }
            anchors.Add(candidate);
            if (anchors.Count >= 16) break;
        }

        // Try close, well-separated pairs in the same room first.
        foreach (Vector3Int a in anchors)
        {
            foreach (Vector3Int offset in PreferredOffsets)
            {
                Vector3Int b = a + offset;
                if (!parents.ContainsKey(b) || !canPlace(b)) continue;
                if (hasBossRoom && bossRoom.Contains((Vector2Int)a) !=
                    bossRoom.Contains((Vector2Int)b)) continue;
                if (!HasEnoughSpacing(a, b) || !IndependentPaths(a, b, start, parents))
                    continue;
                stairs = a; town = b; return true;
            }
        }

        // Keep the minimum separation in the fallback too.
        foreach (Vector3Int a in anchors)
        {
            foreach (Vector3Int b in candidates)
            {
                if (!HasEnoughSpacing(a, b) || !canPlace(b)) continue;
                if (!IndependentPaths(a, b, start, parents)) continue;
                stairs = a; town = b; return true;
            }
        }
        return false;
    }

    private static bool IndependentPaths(Vector3Int a, Vector3Int b, Vector3Int start,
        Dictionary<Vector3Int, Vector3Int> parents)
    {
        return a != b && !PathContains(a, b, start, parents) &&
            !PathContains(b, a, start, parents);
    }

    private static bool PathContains(Vector3Int target, Vector3Int excluded,
        Vector3Int start, Dictionary<Vector3Int, Vector3Int> parents)
    {
        Vector3Int current = target;
        while (current != start)
        {
            if (current == excluded) return true;
            if (!parents.TryGetValue(current, out Vector3Int parent)) return true;
            if (parent == current) return true;
            current = parent;
        }
        return false;
    }

    private static int RoomPriority(Vector3Int cell, RectInt room, bool hasRoom)
    {
        if (!hasRoom || !room.Contains((Vector2Int)cell)) return 2;
        bool interior = cell.x > room.xMin && cell.x < room.xMax - 1 &&
            cell.y > room.yMin && cell.y < room.yMax - 1;
        return interior ? 0 : 1;
    }

    private static bool HasTile(Tilemap map, Vector3Int cell)
    {
        return map != null && map.HasTile(cell);
    }

    private static bool HasInteractiveProp(Tilemap map, Vector3Int cell)
    {
        if (map == null) return false;
        if (map.GetTile(cell) is PropTile direct &&
            direct.interaction != PropInteractionKind.None) return true;
        for (int y = -1; y <= 1; y++)
        {
            for (int x = -1; x <= 1; x++)
            {
                if (x == 0 && y == 0) continue;
                Vector3Int anchor = cell + new Vector3Int(x, y, 0);
                if (!(map.GetTile(anchor) is PropTile prop)) continue;
                if (prop.interaction == PropInteractionKind.None ||
                    prop.additionalFootprintCells == null) continue;
                foreach (Vector2Int offset in prop.additionalFootprintCells)
                {
                    if (anchor + new Vector3Int(offset.x, offset.y, 0) == cell) return true;
                }
            }
        }
        return false;
    }

    private static void LogResult(System.Diagnostics.Stopwatch timer, string searchType,
        Vector3Int stairs, Vector3Int town, bool singleOnly)
    {
        timer.Stop();
        string positions = singleOnly ? $"cell={stairs}" : $"stairs={stairs}, town={town}";
        Debug.Log($"[Boss exits] {searchType}: {timer.Elapsed.TotalMilliseconds:F2} ms | {positions}");
    }
}

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

public static class GridPathfinder
{
    private static readonly Vector3Int[] Directions =
        { Vector3Int.up, Vector3Int.down, Vector3Int.left, Vector3Int.right };

    public static List<Vector3Int> FindPath(Vector3Int start, Vector3Int target,
        Tilemap floor, Tilemap walls, EnemyController ignoredEnemy = null)
    {
        List<Vector3Int> open = new() { start };
        HashSet<Vector3Int> closed = new();
        Dictionary<Vector3Int, Vector3Int> cameFrom = new();
        Dictionary<Vector3Int, int> gScore = new() { [start] = 0 };
        while (open.Count > 0)
        {
            Vector3Int current = GetBestCell(open, gScore, target);
            if (current == target) return ReconstructPath(cameFrom, current);
            open.Remove(current);
            closed.Add(current);
            foreach (Vector3Int direction in Directions)
            {
                Vector3Int neighbor = current + direction;
                if (closed.Contains(neighbor)) continue;
                if (!IsWalkable(neighbor, target, floor, walls, ignoredEnemy)) continue;
                int tentative = gScore[current] + 1;
                if (!gScore.TryGetValue(neighbor, out int score) || tentative < score)
                {
                    cameFrom[neighbor] = current;
                    gScore[neighbor] = tentative;
                    if (!open.Contains(neighbor)) open.Add(neighbor);
                }
            }
        }
        return new List<Vector3Int>();
    }

    private static bool IsWalkable(Vector3Int cell, Vector3Int target,
        Tilemap floor, Tilemap walls, EnemyController ignoredEnemy)
    {
        if (!DungeonCellRules.IsWalkable(cell, floor, walls)) return false;
        EnemyController enemy = EnemyController.GetEnemyAtCell(cell);
        return enemy == null || enemy == ignoredEnemy || cell == target;
    }

    private static Vector3Int GetBestCell(List<Vector3Int> open,
        Dictionary<Vector3Int, int> gScore, Vector3Int target)
    {
        Vector3Int best = open[0];
        int bestScore = GetScore(gScore, best) + Heuristic(best, target);
        for (int i = 1; i < open.Count; i++)
        {
            Vector3Int cell = open[i];
            int score = GetScore(gScore, cell) + Heuristic(cell, target);
            if (score < bestScore) { best = cell; bestScore = score; }
        }
        return best;
    }

    private static int GetScore(Dictionary<Vector3Int, int> score, Vector3Int cell) =>
        score.TryGetValue(cell, out int result) ? result : int.MaxValue;
    private static int Heuristic(Vector3Int a, Vector3Int b) =>
        Mathf.Abs(a.x - b.x) + Mathf.Abs(a.y - b.y);
    private static List<Vector3Int> ReconstructPath(
        Dictionary<Vector3Int, Vector3Int> cameFrom, Vector3Int current)
    {
        List<Vector3Int> path = new();
        while (cameFrom.TryGetValue(current, out Vector3Int previous))
        { path.Add(current); current = previous; }
        path.Reverse();
        return path;
    }
}

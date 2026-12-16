using System.Collections.Generic;
using UnityEngine;

// 얼음 범위. 기본은 커서 타일을 왼쪽 아래로 하는 2x2이고, 3이면 커서가 가운데인 3x3이다. 표시와 실제 판정이 공유한다.
public static class FrostArea
{
    public const int DefaultSize = 2;
    public const int MinOffset = 0, MaxOffset = 1;

    // size 2 → 0..1, size 3 → -1..1
    public static int Min(int size) => -((Mathf.Max(1, size) - 1) / 2);
    public static int Max(int size) => Min(size) + Mathf.Max(1, size) - 1;

    public static IEnumerable<Vector3Int> Cells(Vector3Int anchor) => Cells(anchor, DefaultSize);

    public static IEnumerable<Vector3Int> Cells(Vector3Int anchor, int size)
    {
        for (int y = Min(size); y <= Max(size); y++)
            for (int x = Min(size); x <= Max(size); x++)
                yield return anchor + new Vector3Int(x, y, 0);
    }

    public static bool CanAffect(PlayerController player, Vector3Int anchor, Vector3Int cell) =>
        player != null && player.IsFloorTile(cell) && !player.IsWallTile(cell) &&
        player.HasFireLineOfSight(player.CurrentCell, cell) && player.HasFireLineOfSight(anchor, cell);
}

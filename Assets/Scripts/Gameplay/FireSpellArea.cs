using System;
using System.Collections.Generic;
using Abyss.UI;
using UnityEngine;

// 선택 미리보기와 실제 설치/낙하가 같은 칸을 사용한다. 이동 경로는 계산하지 않는다.
public static class FireSpellArea
{
    public static List<Vector3Int> Cells(UISkillData skill, PlayerController player,
        Vector3Int center, Func<Vector3Int, bool> visible = null)
    {
        var cells = new List<Vector3Int>();
        if (skill == null || skill.fireball == null || player == null) return cells;
        bool Open(Vector3Int cell) => player.IsFloorTile(cell) && !player.IsWallTile(cell) &&
            (visible == null || visible(cell)) && player.HasFireLineOfSight(center, cell) &&
            player.HasFireLineOfSight(player.CurrentCell, cell);
        if (!Open(center)) return cells;
        if (skill.fireball.mode == FireSpellMode.Wall)
        {
            cells.Add(center);
            Vector3Int delta = center - player.CurrentCell;
            Vector3Int side = Mathf.Abs(delta.x) >= Mathf.Abs(delta.y) ? Vector3Int.up : Vector3Int.right;
            foreach (int sign in new[] { -1, 1 })
                for (int step = 1; step <= skill.fireball.wallHalfLength; step++)
                {
                    Vector3Int cell = center + side * (sign * step);
                    if (!Open(cell)) break;
                    cells.Add(cell);
                }
            return cells;
        }
        for (int y = -skill.areaRadius; y <= skill.areaRadius; y++)
            for (int x = -skill.areaRadius; x <= skill.areaRadius; x++)
            {
                Vector3Int cell = center + new Vector3Int(x, y, 0);
                if (Open(cell)) cells.Add(cell);
            }
        return cells;
    }
}

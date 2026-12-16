using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

// 맵 밖으로 튀어나온 나무 윗부분(Canopy)에도 안개를 씌운다.
// FogOfWar는 Floor/Walls 칸에만 안개를 깔기 때문에, 맵 가장자리 나무의 윗부분은
// 아래 칸이 검게 가려져도 혼자 보여서 나무가 잘려 보인다.
// 이 컴포넌트는 그런 칸마다 "바로 아래 나무 밑동 칸"의 안개 색을 그대로 따라가게 만든다.
// FogOfWar 오브젝트에 같이 붙이고, Fog와 Overhang(Canopy) 타일맵을 연결하면 된다.
public class FogEdgeBlend : MonoBehaviour
{
    [Header("Tilemaps")]
    [SerializeField] private Tilemap fog;
    [Tooltip("나무 윗부분처럼 아래 칸 위로 겹쳐 그려지는 타일맵 (예: Canopy)")]
    [SerializeField] private Tilemap overhang;

    [Header("Overhang")]
    [Tooltip("윗부분이 밑동에서 최대 몇 칸 위까지 올라가는지")]
    [SerializeField, Min(1)] private int maxOverhangHeight = 1;

    // 안개가 없던 칸 → 색을 따라갈 아래 칸
    private readonly Dictionary<Vector3Int, Vector3Int> edgeToBase = new();
    private bool isBuilt;

    private void LateUpdate()
    {
        if (fog == null || overhang == null)
            return;

        // FogOfWar가 Start에서 안개를 깐 뒤에 한 번만 가장자리 칸을 찾는다
        if (!isBuilt)
        {
            if (fog.GetUsedTilesCount() == 0)
                return;

            BuildEdgeFog();
            isBuilt = true;
        }

        foreach (KeyValuePair<Vector3Int, Vector3Int> pair in edgeToBase)
        {
            fog.SetColor(pair.Key, fog.GetColor(pair.Value));
        }
    }

    private void BuildEdgeFog()
    {
        foreach (Vector3Int cell in overhang.cellBounds.allPositionsWithin)
        {
            if (!overhang.HasTile(cell) || fog.HasTile(cell))
                continue;

            if (!TryFindBaseCell(cell, out Vector3Int baseCell))
                continue;

            fog.SetTile(cell, fog.GetTile(baseCell));
            fog.SetTileFlags(cell, TileFlags.None);
            fog.SetColor(cell, fog.GetColor(baseCell));
            edgeToBase.Add(cell, baseCell);
        }
    }

    private bool TryFindBaseCell(Vector3Int cell, out Vector3Int baseCell)
    {
        for (int up = 1; up <= maxOverhangHeight; up++)
        {
            baseCell = cell + Vector3Int.down * up;

            if (fog.HasTile(baseCell))
                return true;
        }

        baseCell = cell;
        return false;
    }
}

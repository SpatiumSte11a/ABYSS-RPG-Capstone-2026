using System.Collections.Generic;
using UnityEngine;

// 여러 칸을 차지하는 큰 적 (예: 2x2 슬라임 군주). 적 프리팹에 붙인다.
// 기준 칸은 EnemyController.CurrentCell이고, 거기서 오른쪽·위로 size x size 칸을 차지한다.
// EnemyController.GetEnemyAtCell이 이 목록을 먼저 본다. 그래서 4칸 어디를 클릭해도 공격되고, 플레이어·다른 적이 지나가지 못한다.
// Airborne(공중에 떠서 사라짐) 동안에는 어느 칸에도 없는 것으로 친다.
// 큰 적이 없으면 목록이 비어 있어 다른 적에게는 비용이 없다.
[DisallowMultipleComponent]
[RequireComponent(typeof(EnemyController))]
public sealed class EnemyFootprint : MonoBehaviour
{
    private static readonly List<EnemyFootprint> Active = new();

    [Tooltip("차지하는 칸 수 (한 변). 2면 2x2")]
    [SerializeField, Min(1)] private int size = 2;

    private EnemyController enemy;

    public int Size => size;
    public EnemyController Enemy => enemy != null ? enemy : enemy = GetComponent<EnemyController>();
    public bool Airborne { get; set; }

    public static int Count => Active.Count;

    private void OnEnable()
    {
        if (!Active.Contains(this)) Active.Add(this);
    }

    private void OnDisable() => Active.Remove(this);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetForPlay() => Active.Clear();

    // 기준 칸이 anchor일 때 cell을 덮는지
    public bool Covers(Vector3Int anchor, Vector3Int cell) =>
        cell.x >= anchor.x && cell.x < anchor.x + size && cell.y >= anchor.y && cell.y < anchor.y + size;

    public bool Covers(Vector3Int cell) => Covers(Enemy.CurrentCell, cell);

    // 기준 칸이 anchor일 때 차지하는 칸들
    public IEnumerable<Vector3Int> Cells(Vector3Int anchor)
    {
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                yield return anchor + new Vector3Int(x, y, 0);
    }

    // 차지한 칸들의 가운데 월드 위치
    public Vector3 CenterWorld(Grid grid, Vector3Int anchor)
    {
        Vector3 a = grid.GetCellCenterWorld(anchor);
        Vector3 b = grid.GetCellCenterWorld(anchor + new Vector3Int(size - 1, size - 1, 0));
        return (a + b) * 0.5f;
    }

    // cell에서 이 적까지 가장 가까운 칸 거리 (8방향, Chebyshev)
    public int DistanceTo(Vector3Int cell) => DistanceTo(Enemy.CurrentCell, cell);

    public int DistanceTo(Vector3Int anchor, Vector3Int cell)
    {
        int dx = cell.x < anchor.x ? anchor.x - cell.x : cell.x >= anchor.x + size ? cell.x - (anchor.x + size - 1) : 0;
        int dy = cell.y < anchor.y ? anchor.y - cell.y : cell.y >= anchor.y + size ? cell.y - (anchor.y + size - 1) : 0;
        return Mathf.Max(dx, dy);
    }

    // EnemyController.GetEnemyAtCell이 부른다. cell이 큰 적의 칸이면 true와 그 적(공중이면 null)을 돌려준다.
    // false면 평소처럼 한 칸 적 색인을 본다.
    public static bool TryFind(Vector3Int cell, out EnemyController enemy)
    {
        enemy = null;
        for (int i = Active.Count - 1; i >= 0; i--)
        {
            EnemyFootprint footprint = Active[i];
            if (footprint == null)
            {
                Active.RemoveAt(i);
                continue;
            }

            EnemyController owner = footprint.Enemy;
            if (owner == null || !EnemyController.AllEnemies.Contains(owner) || !footprint.Covers(cell))
                continue;

            enemy = footprint.Airborne ? null : owner;
            return true;
        }
        return false;
    }
}

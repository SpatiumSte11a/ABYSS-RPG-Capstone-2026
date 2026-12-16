using System.Collections.Generic;
using UnityEngine;

// 퀘스트 목적지 구역. 플레이어가 Cells 범위의 칸에 실제로 들어오면 PlayerQuests가 도착으로 처리한다.
// 오브젝트를 선택하면 Scene 뷰에 초록 사각형으로 범위가 보인다.
public sealed class QuestDestination : MonoBehaviour
{
    [SerializeField] private string destinationId = "exit";
    [Tooltip("칸 좌표 → 월드 좌표 변환용 (Scene 뷰 표시에만 쓴다)")]
    [SerializeField] private Grid grid;
    [Tooltip("도착으로 인정하는 칸 범위: 왼쪽 아래 칸(X, Y)과 가로·세로 칸 수")]
    [SerializeField] private RectInt cells = new RectInt(0, 0, 1, 1);

    private static readonly List<QuestDestination> active = new();

    // 지금 씬에 켜져 있는 목적지들
    public static IReadOnlyList<QuestDestination> Active => active;
    public string DestinationId => destinationId;

    private void OnEnable() => active.Add(this);
    private void OnDisable() => active.Remove(this);

    public bool Contains(Vector3Int cell)
    {
        return cell.x >= cells.xMin && cell.x < cells.xMax && cell.y >= cells.yMin && cell.y < cells.yMax;
    }

    private void OnDrawGizmosSelected()
    {
        if (grid == null) return;
        Vector3 min = grid.CellToWorld(new Vector3Int(cells.xMin, cells.yMin, 0));
        Vector3 max = grid.CellToWorld(new Vector3Int(cells.xMax, cells.yMax, 0));
        Gizmos.color = new Color(0.3f, 1f, 0.4f, 0.8f);
        Gizmos.DrawWireCube((min + max) * 0.5f, max - min);
    }
}

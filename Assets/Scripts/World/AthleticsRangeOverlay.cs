using System.Collections.Generic;
using Abyss.UI;
using UnityEngine;

// 체술 이동 스킬(Leap, Dash, Last Push)과 발차기를 고르는 동안, 실제로 고를 수 있는 칸만 바닥에 칠한다.
// 칸 판정은 AthleticsRuntime.CanTargetCell(클릭할 때와 같은 함수)을 그대로 쓴다. 칠해진 칸 = 클릭하면 되는 칸.
// 마우스를 올린 칸이 갈 수 있는 칸이면 지나갈 길과 도착 칸을 더 진하게 칠한다.
// 직업 스킬의 범위 표시(SkillRangeOverlay)와 같은 방식(월드의 반투명 사각형)이다. 타일 원본은 바꾸지 않는다.
public sealed class AthleticsRangeOverlay : MonoBehaviour
{
    [Tooltip("플레이어, 안개, 마우스를 올린 칸을 알려주는 TacticalOverlay. AbyssHUD 프리팹의 'Tactical Overlay'")]
    [SerializeField] private TacticalOverlay overlay;
    [Tooltip("정점 색으로 칠하는 머티리얼 (SkillRangeOverlay와 같은 것)")]
    [SerializeField] private Material material;
    [Tooltip("켜 두면 아래 색 대신 직업 스킬 범위 표시(SkillRangeOverlay)의 색을 그대로 쓴다: " +
             "고를 수 있는 칸 = Range Color, 발차기 대상·도착 칸 = Target Color, 지나갈 길 = Hover Area Color")]
    [SerializeField] private bool matchSkillRangeColors = true;
    [Tooltip("비워 두면 같은 오브젝트의 SkillRangeOverlay를 쓴다")]
    [SerializeField] private SkillRangeOverlay skillRange;
    [Tooltip("갈 수 있는 칸")]
    [SerializeField] private Color moveColor = new Color(0.45f, 1f, 0.55f, 0.16f);
    [Tooltip("마우스를 올린 칸까지 지나갈 길")]
    [SerializeField] private Color pathColor = new Color(0.45f, 1f, 0.55f, 0.3f);
    [Tooltip("마우스를 올린 도착 칸")]
    [SerializeField] private Color destinationColor = new Color(0.6f, 1f, 0.65f, 0.5f);
    [Tooltip("발차기로 찰 수 있는 적이 선 칸")]
    [SerializeField] private Color enemyColor = new Color(1f, 0.25f, 0.2f, 0.3f);

    private readonly List<Vector3> vertices = new();
    private readonly List<int> triangles = new();
    private readonly List<Color> colors = new();
    private readonly List<Vector3Int> path = new();
    private GameObject root;
    private Mesh mesh;
    private MeshRenderer visual;

    private void LateUpdate()
    {
        PlayerController player = overlay != null ? overlay.Player : null;
        AthleticsRuntime athletics = player != null ? player.GetComponent<AthleticsRuntime>() : null;
        if (athletics == null || !athletics.IsSelecting || player.MovementGrid == null || material == null)
        {
            if (visual != null) visual.enabled = false;
            return;
        }

        if (root == null)
        {
            root = new GameObject("Athletics Range Overlay", typeof(MeshFilter), typeof(MeshRenderer));
            mesh = new Mesh { name = "Athletics target tiles" };
            root.GetComponent<MeshFilter>().sharedMesh = mesh;
            visual = root.GetComponent<MeshRenderer>();
            visual.sharedMaterial = material;
            visual.sortingLayerName = "World";
            visual.sortingOrder = 2;
        }

        vertices.Clear(); triangles.Clear(); colors.Clear();
        Grid grid = player.MovementGrid;
        if (skillRange == null) skillRange = GetComponent<SkillRangeOverlay>();
        bool match = matchSkillRangeColors && skillRange != null;
        Color move = match ? skillRange.RangeColor : moveColor;
        Color enemy = match ? skillRange.TargetColor : enemyColor;
        Color pathTile = match ? skillRange.HoverAreaColor : pathColor;
        Color destination = match ? skillRange.TargetColor : destinationColor;
        Color baseColor = athletics.IsChoosingEnemy ? enemy : move;
        int reach = athletics.TargetReach;
        for (int y = -reach; y <= reach; y++)
        {
            for (int x = -reach; x <= reach; x++)
            {
                Vector3Int cell = player.CurrentCell + new Vector3Int(x, y, 0);
                if ((x == 0 && y == 0) || !overlay.IsCellVisible(cell) || !athletics.CanTargetCell(cell)) continue;
                AddTile(grid, cell, baseColor);
            }
        }

        // 마우스를 올린 칸이 고를 수 있는 칸이면 길과 도착 칸을 덧칠한다
        if (!athletics.IsChoosingEnemy && overlay.HasHoverCell && athletics.CanTargetCell(overlay.HoverCell, path))
        {
            for (int i = 0; i < path.Count; i++)
                AddTile(grid, path[i], i == path.Count - 1 ? destination : pathTile);
        }

        mesh.Clear(); mesh.SetVertices(vertices); mesh.SetColors(colors); mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        visual.enabled = true;
    }

    private void AddTile(Grid grid, Vector3Int cell, Color color)
    {
        Vector3 center = grid.GetCellCenterWorld(cell);
        Vector3 right = grid.transform.TransformVector(Vector3.right * grid.cellSize.x * .48f);
        Vector3 up = grid.transform.TransformVector(Vector3.up * grid.cellSize.y * .48f);
        int first = vertices.Count;
        vertices.Add(center - right - up); vertices.Add(center - right + up);
        vertices.Add(center + right + up); vertices.Add(center + right - up);
        for (int i = 0; i < 4; i++) colors.Add(color);
        triangles.Add(first); triangles.Add(first + 1); triangles.Add(first + 2);
        triangles.Add(first); triangles.Add(first + 2); triangles.Add(first + 3);
    }

    private void OnDisable()
    {
        if (visual != null) visual.enabled = false;
    }

    private void OnDestroy()
    {
        if (root != null) Destroy(root);
        if (mesh != null) Destroy(mesh);
    }
}

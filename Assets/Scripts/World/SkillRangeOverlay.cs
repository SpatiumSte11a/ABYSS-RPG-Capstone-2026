using System.Collections.Generic;
using UnityEngine;

// 선택한 스킬의 사거리만 월드에 표시한다. 타일 원본과 전투 데이터는 바꾸지 않는다.
public sealed class SkillRangeOverlay : MonoBehaviour
{
    [SerializeField] private SkillPreview preview;
    [SerializeField] private Material material;
    [SerializeField] private Color rangeColor = new Color(.8f, .9f, 1, .025f);
    [SerializeField] private Color targetColor = new Color(1, .15f, .15f, .16f);
    [SerializeField] private Color hoverAreaColor = new Color(1, .15f, .15f, .03f);
    // 체술 범위 표시(AthleticsRangeOverlay)가 같은 색을 쓰도록 읽는다
    // Preserve existing Inspector RGB and improve alpha even on existing scenes.
    private static Color MinimumAlpha(Color color, float alpha)
    {
        color.a = Mathf.Max(color.a, alpha);
        return color;
    }
    public Color RangeColor => MinimumAlpha(rangeColor, .14f);
    public Color TargetColor => MinimumAlpha(targetColor, .32f);
    public Color HoverAreaColor => MinimumAlpha(hoverAreaColor, .28f);
    private readonly List<Vector3> vertices = new();
    private readonly List<int> triangles = new();
    private readonly List<Color> colors = new();
    private GameObject root;
    private Mesh mesh;
    private MeshRenderer visual;

    private void LateUpdate()
    {
        if (preview == null || !preview.IsSelecting || preview.Player == null)
        {
            if (visual != null) visual.enabled = false;
            SkillTargetHighlight.Clear();
            return;
        }
        if (root == null)
        {
            root = new GameObject("Skill Range Overlay", typeof(MeshFilter), typeof(MeshRenderer));
            mesh = new Mesh { name = "Skill range tiles" };
            root.GetComponent<MeshFilter>().sharedMesh = mesh;
            visual = root.GetComponent<MeshRenderer>();
            visual.sharedMaterial = material;
            visual.sortingLayerName = "World";
            visual.sortingOrder = 2;
        }
        vertices.Clear(); triangles.Clear(); colors.Clear();
        PlayerController player = preview.Player;
        Grid grid = player.MovementGrid;
        // 선택 가능한 칸만 그리므로 무기 직선 스킬은 8방향 선으로 보인다.
        int range = preview.Range;
        for (int y = -range; y <= range; y++)
            for (int x = -range; x <= range; x++)
            {
                var cell = player.CurrentCell + new Vector3Int(x, y, 0);
                if ((x == 0 && y == 0) || !player.IsFloorTile(cell) || player.IsWallTile(cell) || !preview.Visible(cell) || !preview.ShowsRangeCell(cell)) continue;
                var enemy = EnemyController.GetEnemyAtCell(cell);
                AddTile(grid, cell, preview.CanTarget(enemy) ? TargetColor : RangeColor);
            }
        if (preview.TryGetHoverCell(out var hover) && preview.UsesCustomArea)
        {
            foreach (var cell in preview.HoverAreaCells(hover))
                AddTile(grid, cell, HoverAreaColor);
        }
        else if (preview.TryGetHoverCell(out hover))
        {
            for (int y = preview.AreaMin; y <= preview.AreaMax; y++)
                for (int x = preview.AreaMin; x <= preview.AreaMax; x++)
                {
                    var cell = hover + new Vector3Int(x, y, 0);
                    if (!player.IsFloorTile(cell) || player.IsWallTile(cell) || !preview.Visible(cell) ||
                        !player.HasFireLineOfSight(hover, cell) || !player.HasFireLineOfSight(player.CurrentCell, cell)) continue;
                    AddTile(grid, cell, HoverAreaColor);
                }
        }
        mesh.Clear(); mesh.SetVertices(vertices); mesh.SetColors(colors); mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        visual.enabled = true;
        // 몬스터 그림에도 맞출 수 있는지 바로 보이게 한다 (밝은 테두리 / 어둡게)
        SkillTargetHighlight.Refresh(preview);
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

    private void OnDisable() { if (visual != null) visual.enabled = false; }
    private void OnDestroy()
    {
        if (root != null) Destroy(root);
        if (mesh != null) Destroy(mesh);
    }
}

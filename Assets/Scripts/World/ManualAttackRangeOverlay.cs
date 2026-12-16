using System.Collections.Generic;
using Abyss.UI;
using UnityEngine;

// Ctrl 수동 공격 모드(ManualAttack.IsHeld)일 때, 일반 공격(오른쪽 클릭)이 닿는 칸을 바닥에 칠한다.
// 칸 판정은 실제 공격과 같은 PlayerController.CanBasicAttackCell을 그대로 쓴다. 칠해진 칸 = 오른쪽 클릭하면 공격하는 칸.
// 색은 스킬 범위 표시(SkillRangeOverlay)와 똑같이 쓴다:
//  - 바닥 칸: Range Color (헛치기)
//  - 적·부술 수 있는 물체가 있는 칸: Target Color
//  - 마우스를 올린 칸이 칠해진 칸이면 Hover Area Color를 덧칠
// 스킬을 고르는 중이면 스킬 범위 표시(SkillRangeOverlay)가, 체술 이동 스킬을 고르는 중이면 AthleticsRangeOverlay가 보여 주므로 여기서는 그리지 않는다.
public sealed class ManualAttackRangeOverlay : MonoBehaviour
{
    [Tooltip("플레이어, 안개, 마우스를 올린 칸을 알려주는 TacticalOverlay. AbyssHUD 프리팹의 'Tactical Overlay'")]
    [SerializeField] private TacticalOverlay overlay;
    [Tooltip("정점 색으로 칠하는 머티리얼 (SkillRangeOverlay와 같은 것)")]
    [SerializeField] private Material material;
    [Tooltip("색을 가져올 스킬 범위 표시. 비워 두면 같은 오브젝트의 SkillRangeOverlay를 쓴다")]
    [SerializeField] private SkillRangeOverlay skillRange;

    private readonly List<Vector3> vertices = new();
    private readonly List<int> triangles = new();
    private readonly List<Color> colors = new();
    private GameObject root;
    private Mesh mesh;
    private MeshRenderer visual;

    private void LateUpdate()
    {
        PlayerController player = overlay != null ? overlay.Player : null;
        if (skillRange == null) skillRange = GetComponent<SkillRangeOverlay>();
        if (skillRange == null || !ShouldShow(player))
        {
            if (visual != null) visual.enabled = false;
            return;
        }

        if (root == null)
        {
            root = new GameObject("Manual Attack Range Overlay", typeof(MeshFilter), typeof(MeshRenderer));
            mesh = new Mesh { name = "Manual attack tiles" };
            root.GetComponent<MeshFilter>().sharedMesh = mesh;
            visual = root.GetComponent<MeshRenderer>();
            visual.sharedMaterial = material;
            visual.sortingLayerName = "World";
            visual.sortingOrder = 2;
        }

        vertices.Clear(); triangles.Clear(); colors.Clear();
        Grid grid = player.MovementGrid;
        PlayerPropInteractor props = player.GetComponent<PlayerPropInteractor>();
        int range = player.GetAttackRange();
        for (int y = -range; y <= range; y++)
        {
            for (int x = -range; x <= range; x++)
            {
                Vector3Int cell = player.CurrentCell + new Vector3Int(x, y, 0);
                if (!CanAttack(player, props, cell, out bool target)) continue;
                AddTile(grid, cell, target ? skillRange.TargetColor : skillRange.RangeColor);
            }
        }

        if (overlay.HasHoverCell && CanAttack(player, props, overlay.HoverCell, out _))
            AddTile(grid, overlay.HoverCell, skillRange.HoverAreaColor);

        mesh.Clear(); mesh.SetVertices(vertices); mesh.SetColors(colors); mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        visual.enabled = true;
    }

    private bool ShouldShow(PlayerController player)
    {
        if (!ManualAttack.IsHeld || player == null || !player.isActiveAndEnabled || material == null || player.MovementGrid == null)
            return false;
        if (AbyssHUD.BlocksGameplayInput || overlay.SelectingSkill)
            return false;
        AthleticsRuntime athletics = player.GetComponent<AthleticsRuntime>();
        return athletics == null || !athletics.IsSelecting;
    }

    // PlayerController.HandleAttackInput과 같은 조건: 부술 물체, 적, (Ctrl일 때) 걸을 수 있는 빈 바닥
    private bool CanAttack(PlayerController player, PlayerPropInteractor props, Vector3Int cell, out bool target)
    {
        target = false;
        if (cell == player.CurrentCell || !overlay.IsCellVisible(cell) || !player.CanBasicAttackCell(cell))
            return false;

        if (props != null && props.IsBreakable(cell))
        {
            target = true;
            return true;
        }

        EnemyController enemy = EnemyController.GetEnemyAtCell(cell);
        if (enemy != null && enemy.isActiveAndEnabled)
        {
            target = true;
            return true;
        }

        return player.IsWalkableCell(cell);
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

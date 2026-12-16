using System.Collections.Generic;
using UnityEngine;

// Golem5's visual adapter. The existing rule remains the sole owner of tiles, timing and damage.
public sealed class GolemLaserVisual : MonoBehaviour
{
    [SerializeField] private GolemBeamView beamPrefab;
    [SerializeField] private float heightOffset = 0.35f;
    private EnemyController owner;
    private GolemBeamView charging;

    public void BeginCharge(EnemyController enemy, IReadOnlyList<Vector3Int> cells)
    {
        if (!Application.isPlaying) return;
        ClearCharge();
        owner = enemy;
        if (TrySegment(enemy, cells, out Vector3 start, out Vector3 end))
        {
            charging = Instantiate(beamPrefab);
            charging.Play(start, end, true);
        }
    }

    public void Fire(EnemyController enemy, IReadOnlyList<Vector3Int> cells)
    {
        if (!Application.isPlaying) return;
        ClearCharge();
        if (TrySegment(enemy, cells, out Vector3 start, out Vector3 end))
            Instantiate(beamPrefab).Play(start, end, false);
    }

    private bool TrySegment(EnemyController enemy, IReadOnlyList<Vector3Int> cells, out Vector3 start, out Vector3 end)
    {
        start = end = Vector3.zero;
        if (beamPrefab == null || enemy == null || enemy.MovementGrid == null || cells == null || cells.Count == 0)
            return false;
        start = enemy.MovementGrid.GetCellCenterWorld(enemy.CurrentCell);
        end = enemy.MovementGrid.GetCellCenterWorld(cells[cells.Count - 1]);
        // Stop inside the final warned tile; the wall beyond it remains untouched.
        Vector3 direction = (end - start).normalized;
        float cellSize = enemy.MovementGrid.cellSize.x;
        end += direction * (cellSize * 0.35f);
        start.y += heightOffset;
        end.y += heightOffset;
        return true;
    }

    private void LateUpdate()
    {
        if (charging != null && (owner == null || !owner.isActiveAndEnabled || owner.IsDead ||
            owner.Memory.PendingWindUp != EnemyWindUp.GolemLaser)) ClearCharge();
    }

    private void ClearCharge()
    {
        if (charging != null) Destroy(charging.gameObject);
        charging = null;
    }

    private void OnDisable() => ClearCharge();
}

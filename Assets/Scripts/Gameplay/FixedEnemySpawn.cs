using UnityEngine;

// 고정 맵(DungeonScene 등)의 정해진 칸에 적 한 마리를 둔다. 저장 복원이 끝난 실제 플레이어가 생긴 뒤 한 번만 만든다.
// 칸이 막혀 있으면(벽·다른 적·플레이어) 가까운 빈 칸을 찾는다. 실제 생성과 벽·바닥 판정은 기존 EntitySpawner.SpawnEnemy를 쓴다.
// 위치는 Cell에서 고친다. 이 오브젝트를 선택하면 Scene 뷰에 빨간 상자로 칸이 보인다.
public sealed class FixedEnemySpawn : MonoBehaviour
{
    [SerializeField] private EntitySpawner spawner;
    [Tooltip("만들 적 프리팹 (예: Assets/Prefabs/Enemies/Golems/GolemBoss1.prefab)")]
    [SerializeField] private EnemyController enemyPrefab;
    [Tooltip("적을 둘 칸 (타일 좌표)")]
    [SerializeField] private Vector3Int cell;
    [Tooltip("칸이 막혔을 때 빈 칸을 찾을 최대 거리 (칸)")]
    [SerializeField, Min(0)] private int searchRadius = 3;

    public EnemyController Spawned { get; private set; }

    private void Update()
    {
        PlayerController player = spawner != null ? spawner.CurrentPlayer : null;
        if (player == null || !player.TryGetComponent(out PlayerPersistence persistence) || !persistence.IsRestored)
            return;

        enabled = false;
        if (enemyPrefab == null)
        {
            Debug.LogWarning($"{name}: FixedEnemySpawn의 Enemy Prefab을 연결해 주세요.", this);
            return;
        }

        // 정한 칸부터, 막혔으면 한 칸씩 넓혀 가며 빈 칸을 찾는다
        for (int radius = 0; radius <= searchRadius; radius++)
        {
            for (int y = -radius; y <= radius; y++)
            {
                for (int x = -radius; x <= radius; x++)
                {
                    if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(y)) != radius)
                        continue;

                    Vector3Int target = cell + new Vector3Int(x, y, 0);
                    if (target == player.CurrentCell || EnemyController.GetEnemyAtCell(target) != null)
                        continue;

                    Spawned = spawner.SpawnEnemy(enemyPrefab, target);
                    if (Spawned != null)
                        return;
                }
            }
        }

        Debug.LogWarning($"{name}: {cell} 근처에 {enemyPrefab.name}을(를) 둘 빈 칸이 없습니다.", this);
    }

    // 플레이하지 않아도 적이 설 칸을 Scene 뷰에서 볼 수 있게 한다 (선택했을 때만, 씬의 Grid 기준)
    private void OnDrawGizmosSelected()
    {
        Grid grid = FindAnyObjectByType<Grid>();
        if (grid == null)
            return;

        Gizmos.color = Color.red;
        Gizmos.DrawWireCube(grid.GetCellCenterWorld(cell), grid.cellSize);
    }
}

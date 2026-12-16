using UnityEngine;

// 던전씬의 전투 테스트용 설정. 저장 복원이 끝난 실제 플레이어에게만 적용한다.
public sealed class DungeonTrainingSetup : MonoBehaviour
{
    [SerializeField] private EntitySpawner spawner;
    [SerializeField] private EnemyController trainingDummy;
    [SerializeField] private ItemData manaPotion;
    [SerializeField, Min(1)] private int potionCount = 99;

    private void Update()
    {
        PlayerController player = spawner != null ? spawner.CurrentPlayer : null;
        if (player == null || !player.TryGetComponent(out PlayerPersistence persistence) || !persistence.IsRestored)
            return;

        enabled = false;
        if (manaPotion != null && player.TryGetComponent(out PlayerInventory inventory))
        {
            int needed = Mathf.Max(0, potionCount - inventory.CountOf(manaPotion));
            int remaining = inventory.Add(manaPotion, needed);
            if (remaining > 0)
                Debug.LogWarning($"Mana potion supply: inventory full, {remaining} could not be added.", this);
        }

        if (trainingDummy == null) return;
        // 먼저 가까운 칸을 찾는다. 실제 맵의 벽·장애물 판정은 기존 스포너를 사용한다.
        for (int radius = 2; radius <= 8; radius++)
            for (int y = -radius; y <= radius; y++)
                for (int x = -radius; x <= radius; x++)
                {
                    if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(y)) != radius) continue;
                    Vector3Int cell = player.CurrentCell + new Vector3Int(x, y, 0);
                    if (EnemyController.GetEnemyAtCell(cell) != null) continue;
                    if (spawner.SpawnEnemy(trainingDummy, cell) != null) return;
                }
        Debug.LogWarning("No free tile near the player for the training dummy.", this);
    }
}

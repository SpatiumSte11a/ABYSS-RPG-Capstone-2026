using UnityEngine;

// Records only real deaths. Campaign enemy IDs are not changed.
public sealed class EnemyQuestId : MonoBehaviour
{
    [SerializeField] private string enemyId = "slime";
    [SerializeField] private UnitStats stats;
    public string EnemyId => enemyId;
    private void OnEnable()
    {
        if (stats != null) stats.Died += OnDied;
    }
    private void OnDisable()
    {
        if (stats != null) stats.Died -= OnDied;
    }
    private void OnDied()
    {
        // The existing Slime Lord shares the normal slime quest ID.
        // Distinguish its demo death without changing any prefab or campaign quest.
        if (gameObject.scene.name == "Showcase_SlimeForest" && enemyId == "slime" &&
            TryGetComponent(out EnemyController enemy) && enemy.IsBoss)
        {
            QuestLog.RecordKill("showcase_slime_lord");
            return;
        }
        QuestLog.RecordKill(enemyId);
    }
    private void Reset() { stats = GetComponent<UnitStats>(); }
}

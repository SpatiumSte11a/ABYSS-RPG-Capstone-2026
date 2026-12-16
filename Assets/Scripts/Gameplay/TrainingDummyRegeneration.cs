using UnityEngine;

// Optional silent regeneration for a training dummy. No global combat changes.
[DisallowMultipleComponent]
[RequireComponent(typeof(UnitStats))]
[AddComponentMenu("ABYSS RPG/Training Dummy Regeneration")]
public sealed class TrainingDummyRegeneration : MonoBehaviour
{
    [SerializeField, Min(0)] private int healthPerTurn = 100;

    private UnitStats stats;
    private TurnManager subscribedManager;

    private void Awake()
    {
        stats = GetComponent<UnitStats>();
    }

    private void OnEnable()
    {
        Subscribe();
    }

    private void Start()
    {
        // All scene Awake calls have run by Start.
        Subscribe();
    }

    private void OnDisable()
    {
        Unsubscribe();
    }

    private void Subscribe()
    {
        TurnManager manager = TurnManager.Instance;
        if (manager == subscribedManager && manager != null)
            return;

        Unsubscribe();
        if (manager == null)
            return;

        subscribedManager = manager;
        subscribedManager.RoundCompleted += RestoreHealth;
    }

    private void Unsubscribe()
    {
        if (subscribedManager != null)
            subscribedManager.RoundCompleted -= RestoreHealth;
        subscribedManager = null;
    }

    private void RestoreHealth()
    {
        if (stats == null || stats.IsDead || healthPerTurn <= 0)
            return;

        int missing = stats.MaxHealth - stats.CurrentHealth;
        if (missing <= 0)
            return;

        int restored = Mathf.Min(healthPerTurn, missing);
        // RestoreResources updates the health bar without raising HealthRestored
        // (the floating green healing text). Keep existing mana unchanged.
        stats.RestoreResources(stats.CurrentHealth + restored, stats.CurrentMana);
    }
}

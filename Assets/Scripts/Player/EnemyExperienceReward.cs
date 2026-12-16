using UnityEngine;

// XP and gold are granted once from the existing death event, including skill kills.
[DisallowMultipleComponent]
public class EnemyExperienceReward : MonoBehaviour
{
    [SerializeField, Min(0)] private int experience = 25;
    [SerializeField, Min(-1)] private int slimeForestGoldMin = -1;
    [SerializeField, Min(-1)] private int slimeForestGoldMax = -1;
    [SerializeField, Min(-1)] private int dungeonGoldMin = -1;
    [SerializeField, Min(-1)] private int dungeonGoldMax = -1;
    private UnitStats stats;
    private EnemyController controller;
    private bool claimed;
    private bool summoned;

    public int Experience => claimed ? 0 : (summoned ? 1 : experience);

    private void Awake()
    {
        stats = GetComponent<UnitStats>();
        controller = GetComponent<EnemyController>();
    }

    private void OnEnable()
    {
        if (stats == null) stats = GetComponent<UnitStats>();
        if (controller == null) controller = GetComponent<EnemyController>();
        if (stats != null) stats.Died += OnDied;
    }

    private void Start()
    {
        // ExecuteSummon adds the new unit to the owner's memory synchronously.
        // Start runs after that call; retain the identity after the owner dies.
        IsSummonedEnemy(controller);
    }

    private void OnDisable()
    {
        RememberOwnedSummons();
        if (stats != null) stats.Died -= OnDied;
    }

    private void RememberOwnedSummons()
    {
        if (controller == null) return;
        foreach (EnemyController child in controller.Memory.Summons)
        {
            if (child != null && child.TryGetComponent(out EnemyExperienceReward reward))
                reward.summoned = true;
        }
    }

    // Also check the live owner's list on death, in case death precedes Start.
    // No per-turn or per-frame polling, and no changes to the existing AI.
    public static bool IsSummonedEnemy(EnemyController enemy)
    {
        if (enemy == null) return false;
        enemy.TryGetComponent(out EnemyExperienceReward reward);
        if (reward != null && reward.summoned) return true;
        foreach (EnemyController owner in EnemyController.AllEnemies)
        {
            if (owner == null || owner == enemy ||
                owner.gameObject.scene != enemy.gameObject.scene) continue;
            if (!owner.Memory.Summons.Contains(enemy)) continue;
            if (reward != null) reward.summoned = true;
            return true;
        }
        return false;
    }

    private void OnDied()
    {
        if (claimed) return;
        // Mark before granting anything; preserve the legacy double-XP protection.
        claimed = true;
        RememberOwnedSummons();
        bool wasSummoned = IsSummonedEnemy(controller);
        int xp = wasSummoned ? 1 : experience;
        PlayerProgression progression = FindFirstObjectByType<PlayerProgression>();
        if (progression != null)
        {
            PlayerPersistence persistence = progression.GetComponent<PlayerPersistence>();
            if (persistence == null || persistence.IsRestored)
            {
                if (xp > 0)
                {
                    progression.AddExperience(xp);
                    Abyss.UI.AbyssHUD.Notify("+" + xp + " XP");
                }
                int gold = wasSummoned ? 0 : RollGold();
                if (gold > 0)
                {
                    PlayerGold.Add(gold);
                    Abyss.UI.AbyssHUD.Notify("+" + gold + " Gold");
                }
                Debug.Log($"[Economy V5] {name}: XP={xp}, Gold={gold}, Summoned={wasSummoned}", this);
            }
        }
        AbyssDemoFloorClearXP.NotifyEnemyDied(gameObject);
    }

    private int RollGold()
    {
        if (controller == null || controller.IsPassiveTrainingTarget) return 0;
        string balanceScene = EnemyLootDrop.BalanceSceneName(gameObject.scene.name);
        if (balanceScene == "SlimeForest" && slimeForestGoldMin >= 0 && slimeForestGoldMax >= slimeForestGoldMin)
            return Random.Range(slimeForestGoldMin, slimeForestGoldMax + 1);
        if (EnemyLootDrop.IsBalanceDungeon(balanceScene) && dungeonGoldMin >= 0 && dungeonGoldMax >= dungeonGoldMin)
            return Random.Range(dungeonGoldMin, dungeonGoldMax + 1);
        int min, max;
        switch (balanceScene)
        {
            case "SlimeForest": min = 3; max = 6; break;
            case "DungeonFloor01_Goblins": min = 7; max = 12; break;
            case "DungeonTest": min = 10; max = 18; break;
            case "DungeonFloor03_Golems": min = 14; max = 24; break;
            case "DungeonFloor04_Desert": min = 18; max = 30; break;
            default: return 0;
        }
        if (TryGetComponent(out EnemyLootDrop loot))
        {
            switch (loot.Profile)
            {
                case EnemyLootDrop.BossProfile.Slime: return 75;
                case EnemyLootDrop.BossProfile.Goblin: return 150;
                case EnemyLootDrop.BossProfile.Necromancer: return 250;
                case EnemyLootDrop.BossProfile.Golem: return 400;
                case EnemyLootDrop.BossProfile.Lizard: return 300;
                case EnemyLootDrop.BossProfile.Dragon: return 600;
            }
        }
        // An unconfigured boss must not silently receive a normal enemy reward.
        if (controller.IsBoss)
        {
            Debug.LogWarning("[Economy V5] Boss has no configured loot profile: " + name, this);
            return 0;
        }
        return Random.Range(min, max + 1);
    }
}

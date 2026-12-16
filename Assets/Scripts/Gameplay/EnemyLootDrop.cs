using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

[DisallowMultipleComponent]
[RequireComponent(typeof(UnitStats))]
[RequireComponent(typeof(EnemyController))]
public sealed class EnemyLootDrop : MonoBehaviour
{
    public enum BossProfile { Legacy, Slime, Goblin, Necromancer, Golem, Lizard, Dragon }
    public enum Rarity { Common, Uncommon, Rare, Epic, Exclusive }

    [Serializable]
    public sealed class LootEntry
    {
        public ItemData item;
        [Min(1)] public int weight = 1;
    }

    [Header("Boss balance")]
    [SerializeField] private BossProfile profile = BossProfile.Legacy;
    [SerializeField] private LootEntry[] common;
    [SerializeField] private LootEntry[] uncommon;
    [SerializeField] private LootEntry[] rare;
    [SerializeField] private LootEntry[] epic;
    [SerializeField] private LootEntry[] exclusive;

    // Preserve existing serialized test settings until a boss is configured.
    [Header("Legacy settings (ignored by boss profiles)")]
    [SerializeField, Range(0f, 1f)] private float dropChance = 0f;
    [SerializeField] private ItemData[] lootItems;

    [Header("Normal enemy loot (Slime Forest / Dungeon)")]
    [SerializeField] private bool normalDungeonLoot;
    [SerializeField] private bool normalSlimeLoot;
    [SerializeField, Range(0, 100)] private int slimeFoodChance;
    [SerializeField, Range(0, 100)] private int slimeOreChance;
    [SerializeField] private LootEntry[] slimeFood;
    [SerializeField] private LootEntry[] slimeOre;
    [SerializeField] private ItemData[] hunterFood = System.Array.Empty<ItemData>();

    // Absolute probabilities, expressed as integer percentages. The remainder is no drop.
    private static readonly int[,] Chances = {
        { 0, 0, 0, 0, 0 },
        { 12, 8, 0, 0, 0 },
        { 15, 12, 0, 0, 5 },
        { 8, 15, 12, 5, 10 },
        { 3, 7, 15, 10, 25 },
        { 0, 3, 8, 15, 39 },
        { 0, 5, 10, 15, 40 }
    };

    private UnitStats stats;
    private EnemyController enemy;
    private bool rewardClaimed;
    public BossProfile Profile => profile;

    // Only map known Showcase scene names. Campaign and all other scenes retain
    // their original behavior. This is an economy lookup, not a scene destination.
    public static string BalanceSceneName(string scene) => scene switch
    {
        "Showcase_SlimeForest" => "SlimeForest",
        "Showcase_Goblins" => "DungeonFloor01_Goblins",
        "Showcase_Skeletons" => "DungeonTest",
        "Showcase_Golems" => "DungeonFloor03_Golems",
        "Showcase_Desert" => "DungeonFloor04_Desert",
        _ => scene
    };

    public static bool IsBalanceDungeon(string scene)
    {
        scene = BalanceSceneName(scene);
        return scene == "DungeonFloor01_Goblins" || scene == "DungeonTest" ||
            scene == "DungeonFloor03_Golems" || scene == "DungeonFloor04_Desert";
    }

    public static int Chance(BossProfile boss, Rarity rarity)
    {
        int b = (int)boss, r = (int)rarity;
        return b >= 0 && b < Chances.GetLength(0) && r >= 0 && r < 5 ? Chances[b, r] : 0;
    }

    public LootEntry[] GetPool(Rarity rarity)
    {
        switch (rarity)
        {
            case Rarity.Common: return common;
            case Rarity.Uncommon: return uncommon;
            case Rarity.Rare: return rare;
            case Rarity.Epic: return epic;
            case Rarity.Exclusive: return exclusive;
            default: return null;
        }
    }

    // A single 0..99 roll determines exactly one rarity or no reward.
    public static int RollRarity(BossProfile boss, int roll)
    {
        if (roll < 0 || roll >= 100 || boss == BossProfile.Legacy) return -1;
        int end = 0;
        for (int i = 0; i < 5; i++)
        {
            end += Chance(boss, (Rarity)i);
            if (roll < end) return i;
        }
        return -1;
    }

    public static bool TryGetTotalWeight(LootEntry[] pool, out int total)
    {
        total = 0;
        if (pool == null || pool.Length == 0) return false;
        long sum = 0;
        var seen = new HashSet<ItemData>();
        foreach (LootEntry entry in pool)
        {
            if (entry == null || entry.item == null || entry.item.icon == null ||
                entry.weight <= 0 || !seen.Add(entry.item)) return false;
            sum += entry.weight;
            if (sum > int.MaxValue) return false;
        }
        total = (int)sum;
        return total > 0;
    }

    public static ItemData PickWeighted(LootEntry[] pool, int roll)
    {
        if (!TryGetTotalWeight(pool, out int total) || roll < 0 || roll >= total) return null;
        foreach (LootEntry entry in pool)
        {
            if (roll < entry.weight) return entry.item;
            roll -= entry.weight;
        }
        return null;
    }

    // Shared by the actual death handler and the editor audit.
    public ItemData RollBossItem(int rarityRoll, Func<int, int> nextWeightRoll, out int rarity)
    {
        rarity = RollRarity(profile, rarityRoll);
        if (rarity < 0 || nextWeightRoll == null) return null;
        LootEntry[] pool = GetPool((Rarity)rarity);
        if (!TryGetTotalWeight(pool, out int total)) return null;
        return PickWeighted(pool, nextWeightRoll(total));
    }

    // Exclusive roll: ore first, then food, otherwise no drop.
    public ItemData RollSlimeItem(int roll, Func<int, int> nextWeightRoll)
    {
        if (roll < 0 || roll >= 100 || nextWeightRoll == null) return null;
        int oreChance = Mathf.Clamp(slimeOreChance, 0, 100);
        int foodChance = Mathf.Clamp(slimeFoodChance, 0, 100 - oreChance);
        LootEntry[] pool = roll < oreChance ? slimeOre : roll < oreChance + foodChance ? slimeFood : null;
        if (!TryGetTotalWeight(pool, out int total)) return null;
        return PickWeighted(pool, nextWeightRoll(total));
    }

    private void Awake()
    {
        stats = GetComponent<UnitStats>();
        enemy = GetComponent<EnemyController>();
    }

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
        if (rewardClaimed) return;
        rewardClaimed = true;
        // Economy V5: summoned units never generate physical loot.
        if (EnemyExperienceReward.IsSummonedEnemy(enemy)) return;

        ItemData item;
        if ((normalSlimeLoot && BalanceSceneName(gameObject.scene.name) == "SlimeForest") ||
            (normalDungeonLoot && IsBalanceDungeon(gameObject.scene.name)))
        {
            item = RollHeroNormalItem(Random.Range(0, 10000) / 100f);
            if (item == null) return;
        }
        else if (profile == BossProfile.Legacy)
        {
            if (dropChance <= 0f || (dropChance < 1f && Random.value >= dropChance)) return;
            item = SelectLegacyItem();
            if (item == null)
            {
                Debug.LogWarning("[Enemy Loot] No valid legacy item assigned.", this);
                return;
            }
        }
        else
        {
            item = RollHeroBossItem(Random.Range(0, 10000) / 100f, out int rarity);
            if (rarity < 0) return;
            if (item == null)
            {
                Debug.LogError("[Enemy Loot] Invalid pool: " + profile + "/" + (Rarity)rarity, this);
                return;
            }
        }

        Grid grid = enemy != null ? enemy.MovementGrid : null;
        if (grid == null)
        {
            Debug.LogWarning("[Enemy Loot] Movement grid not found.", this);
            return;
        }
        SpriteRenderer sourceRenderer = GetComponentInChildren<SpriteRenderer>();
        GroundItemPickup.Spawn(item, grid, enemy.CurrentCell, gameObject.scene, sourceRenderer);
        Debug.Log("[Enemy Loot] Dropped " + item.name + " at " + enemy.CurrentCell, this);
    }

    // One exclusive roll. Ore keeps priority; hunter food adds only to the available no-drop interval.
    private Component LootOwner => enemy != null && enemy.Player != null ? enemy.Player : ClassBalanceTalents.ActivePlayer();
    private static ItemData PickPool(LootEntry[] pool) => TryGetTotalWeight(pool, out int total) ? PickWeighted(pool, Random.Range(0, total)) : null;
    private ItemData RollHeroNormalItem(float roll)
    {
        var owner = LootOwner;
        float ore = Mathf.Clamp(slimeOreChance * (ClassBalanceTalents.IsHero(owner, Abyss.UI.SkillClass.Rogue) ? 1.25f : 1f), 0f, 100f);
        bool canFood = enemy != null && !enemy.IsBoss && !enemy.IsPassiveTrainingTarget && ClassBalanceTalents.Family(enemy) != 3 && slimeFoodChance > 0;
        float food = canFood ? Mathf.Clamp(slimeFoodChance, 0f, 100f - ore) : 0f;
        float extra = canFood && ClassBalanceTalents.IsHero(owner, Abyss.UI.SkillClass.Archer) ? Mathf.Min(15f, 100f - ore - food) : 0f;
        if (roll < ore) return PickPool(slimeOre);
        if (roll < ore + food) return PickPool(slimeFood);
        if (roll < ore + food + extra) return ClassBalanceTalents.PickHunterFood(hunterFood);
        return null;
    }
    private ItemData RollHeroBossItem(float roll, out int rarity)
    {
        float total = 0f;
        for (int i = 0; i < 5; i++) total += Chance(profile, (Rarity)i);
        float factor = ClassBalanceTalents.IsHero(LootOwner, Abyss.UI.SkillClass.Rogue) && total > 0f ? Mathf.Min(1.25f, 100f / total) : 1f;
        float end = 0f;
        for (int i = 0; i < 5; i++)
        {
            end += Chance(profile, (Rarity)i) * factor;
            if (roll < end) { rarity = i; return PickPool(GetPool((Rarity)i)); }
        }
        rarity = -1; return null;
    }

    private ItemData SelectLegacyItem()
    {
        if (lootItems == null || lootItems.Length == 0) return null;
        var valid = new List<ItemData>();
        foreach (ItemData candidate in lootItems)
            if (candidate != null && candidate.icon != null && !valid.Contains(candidate)) valid.Add(candidate);
        return valid.Count > 0 ? valid[Random.Range(0, valid.Count)] : null;
    }
}

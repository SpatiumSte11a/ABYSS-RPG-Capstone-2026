using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

// 층마다 한 종족만 나온다. 새 종족은 맨 뒤에 추가한다 (씬이 번호로 저장함).
// 새 종족은 맨 뒤에 붙인다 (씬에 번호로 저장된다)
public enum EnemyFaction
{
    Skeleton,
    Goblin,
    Lizard,   // 4층 사막: 리자드맨
    Dragon    // 4층 사막: 드래곤 (보스 포함)
}

public class EntitySpawner : MonoBehaviour
{
    [Header("Map References")]
    [SerializeField] private Grid grid;
    [SerializeField] private Tilemap walls;
    [SerializeField] private Tilemap floor;

    [Header("Camera")]
    [SerializeField] private Camera mainCamera;
    [SerializeField] private CameraFollow cameraFollow;

    [Header("Player Prefab")]
    [SerializeField] private PlayerController playerPrefab;

    [Header("Skeleton Prefabs")]
    [SerializeField] private EnemyController skeletonSwordPrefab;

    [Header("Test Spawn")]
    [SerializeField] private bool spawnTestEntitiesOnStart = true;
    [SerializeField] private EnemyController skeletonArcherPrefab;
    [SerializeField] private EnemyController skeletonDualPrefab;
    [SerializeField] private EnemyController skeletonGeneralPrefab;
    [SerializeField] private EnemyController necromancerPrefab;

    [Header("Goblin Prefabs")]
    [Tooltip("일반 고블린. 보스는 넣지 않는다")]
    [SerializeField] private List<EnemyController> goblinPrefabs = new();
    [Tooltip("비워두면 고블린 층에는 보스가 나오지 않는다")]
    [SerializeField] private EnemyController goblinBossPrefab;

    [Header("Desert Floor Prefabs (4층)")]
    [Tooltip("일반 리자드맨")]
    [SerializeField] private List<EnemyController> lizardPrefabs = new();
    [Tooltip("일반 드래곤. 보스는 넣지 않는다")]
    [SerializeField] private List<EnemyController> dragonPrefabs = new();
    [Tooltip("4층 보스 드래곤 (리자드·드래곤 층의 보스)")]
    [SerializeField] private EnemyController dragonBossPrefab;

    [Header("Test Spawn Positions")]
    [SerializeField] private Vector3Int necromancerSpawnCell = new Vector3Int(3, -6, 0);

    public PlayerController CurrentPlayer { get; private set; }

    public void ConfigureMap(Grid newGrid, Tilemap newWalls, Tilemap newFloor)
    {
        grid = newGrid;
        walls = newWalls;
        floor = newFloor;
    }

    public PlayerController SpawnPlayer(Vector3Int cell)
    {
        if (playerPrefab == null)
        {
            Debug.LogError("Player prefab is not assigned.");
            return null;
        }

        if (grid == null || walls == null || floor == null)
        {
            Debug.LogError("Map references are not assigned.");
            return null;
        }

        // Reuse an already present player instead of creating a second clone.
        if (CurrentPlayer == null)
            CurrentPlayer = FindFirstObjectByType<PlayerController>();

        if (CurrentPlayer == null)
            CurrentPlayer = Instantiate(playerPrefab);

        CurrentPlayer.Initialize(grid, mainCamera, walls, floor);
        CurrentPlayer.PlaceAtCell(cell);

        if (cameraFollow != null)
            cameraFollow.SetTarget(CurrentPlayer.transform);

        return CurrentPlayer;
    }

    public EnemyController SpawnEnemy(EnemyController enemyPrefab, Vector3Int cell)
    {
        if (!DungeonCellRules.IsWalkable(cell, floor, walls)) return null;

        if (enemyPrefab == null)
        {
            Debug.LogError("Enemy prefab is not assigned.");
            return null;
        }

        if (CurrentPlayer == null)
        {
            Debug.LogError("Player must be spawned before enemies.");
            return null;
        }

        if (grid == null || walls == null || floor == null)
        {
            Debug.LogError("Map references are not assigned.");
            return null;
        }

        // Safety check: never instantiate an enemy outside playable dungeon tiles.
        if (!floor.HasTile(cell) || walls.HasTile(cell))
        {
            Debug.LogWarning($"Enemy spawn skipped outside walkable map: {cell}");
            return null;
        }

        EnemyController enemy = Instantiate(enemyPrefab);
        enemy.Initialize(grid, walls, floor, CurrentPlayer);
        enemy.PlaceAtCell(cell);

        if (enemyPrefab == skeletonArcherPrefab)
            enemy.ConfigureCombatStyle(EnemyCombatStyle.Ranged);

        return enemy;
    }

    public EnemyController SpawnSkeletonSword(Vector3Int cell)
    {
        return SpawnEnemy(skeletonSwordPrefab, cell);
    }

    public EnemyController SpawnSkeletonArcher(Vector3Int cell)
    {
        EnemyController archer = SpawnEnemy(skeletonArcherPrefab, cell);
        if (archer != null)
            archer.ConfigureCombatStyle(EnemyCombatStyle.Ranged);
        return archer;
    }

    public EnemyController SpawnNecromancer(Vector3Int cell)
    {
        EnemyController boss = SpawnEnemy(necromancerPrefab, cell);
        if (boss != null)
            boss.ConfigureAsBoss();
        return boss;
    }

    public EnemyController SpawnRandomEnemy(EnemyFaction faction, Vector3Int cell)
    {
        switch (faction)
        {
            case EnemyFaction.Goblin: return SpawnRandomGoblin(cell);
            case EnemyFaction.Lizard: return SpawnRandomFrom(lizardPrefabs, cell, "lizard");
            case EnemyFaction.Dragon: return SpawnRandomFrom(dragonPrefabs, cell, "dragon");
            default: return SpawnRandomSkeleton(cell);
        }
    }

    // 보스가 없는 종족은 null을 돌려준다
    public EnemyController SpawnBoss(EnemyFaction faction, Vector3Int cell)
    {
        if (faction == EnemyFaction.Skeleton)
            return SpawnNecromancer(cell);

        EnemyController bossPrefab = faction == EnemyFaction.Goblin ? goblinBossPrefab : dragonBossPrefab;
        if (bossPrefab == null)
            return null;

        EnemyController boss = SpawnEnemy(bossPrefab, cell);
        if (boss != null)
            boss.ConfigureAsBoss();
        return boss;
    }

    private EnemyController SpawnRandomFrom(List<EnemyController> prefabs, Vector3Int cell, string label)
    {
        prefabs.RemoveAll(prefab => prefab == null);
        if (prefabs.Count == 0)
        {
            Debug.LogError($"No {label} prefabs assigned in EntitySpawner.");
            return null;
        }

        return SpawnEnemy(prefabs[Random.Range(0, prefabs.Count)], cell);
    }

    private EnemyController SpawnRandomGoblin(Vector3Int cell)
    {
        if (goblinPrefabs.Count == 0)
        {
            Debug.LogError("No goblin prefabs assigned in EntitySpawner.");
            return null;
        }

        return SpawnEnemy(goblinPrefabs[Random.Range(0, goblinPrefabs.Count)], cell);
    }

    public EnemyController SpawnRandomSkeleton(Vector3Int cell)
    {
        // Necromancer is EXCLUDED: only SpawnNecromancer() may create the boss.
        List<EnemyController> prefabs = new List<EnemyController>();
        if (skeletonSwordPrefab != null) prefabs.Add(skeletonSwordPrefab);
        if (skeletonArcherPrefab != null) prefabs.Add(skeletonArcherPrefab);
        if (skeletonDualPrefab != null) prefabs.Add(skeletonDualPrefab);
        if (skeletonGeneralPrefab != null) prefabs.Add(skeletonGeneralPrefab);

        if (prefabs.Count == 0)
        {
            Debug.LogError("No skeleton prefabs assigned in EntitySpawner.");
            return null;
        }

        return SpawnEnemy(prefabs[Random.Range(0, prefabs.Count)], cell);
    }

    private void Start()
    {
        // DungeonEntityPlacer is responsible for ALL entities in generated dungeons.
        // Never run the legacy fixed-coordinate test spawns in that scene.
        if (FindFirstObjectByType<DungeonEntityPlacer>() != null)
            return;

        if (!spawnTestEntitiesOnStart)
            return;

        // Legacy test area ONLY. Disable this flag in DungeonTest when DungeonEntityPlacer is used.
        SpawnPlayer(new Vector3Int(10, 0, 0));
        SpawnEnemy(skeletonSwordPrefab, new Vector3Int(3, 0, 0));
        SpawnSkeletonArcher(new Vector3Int(4, 1, 0));
        SpawnEnemy(skeletonDualPrefab, new Vector3Int(2, -5, 0));
        SpawnEnemy(skeletonGeneralPrefab, new Vector3Int(1, -6, 0));
        SpawnNecromancer(necromancerSpawnCell);
    }
}

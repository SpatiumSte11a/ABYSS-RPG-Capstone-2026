using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

// 고정 맵(던전 생성기를 쓰지 않는 씬)에 정해 둔 위치로 적을 생성한다.
// 적 생성은 기존 EntitySpawner.SpawnEnemy를 그대로 사용한다.
public class SceneEnemySpawner : MonoBehaviour
{
    [System.Serializable]
    private class EnemySpawn
    {
        public EnemyController prefab;
        public Vector3Int cell;
        public bool isBoss;
    }

    [SerializeField] private EntitySpawner entitySpawner;
    [SerializeField] private List<EnemySpawn> spawns = new();

    private const string SlimeForest = "SlimeForest";
    private const int SafeHalfWidth = 4;
    private const int SafeHeight = 7;
    private const int SafeBuffer = 3;
    private const int EntryDistance = 9;
    private const int BossDistance = 9;
    private const int GroupSpacing = 5;
    private const int NearPathDistance = 22;
    private const int MiddlePathDistance = 38;
    private const int LayoutAttempts = 8;

    private static readonly string[] SlimeTypes = {
        "SlimeSmall", "SlimeMedium", "SlimeHat", "SlimeSword", "SlimeBoss"
    };
    private static readonly int[] SlimeCounts = { 14, 12, 11, 11, 5 };
    private static readonly int[] GroupCounts = { 8, 12, 7 };
    private const int NearSmallCount = 5;
    private static readonly Vector3Int[] Directions = {
        Vector3Int.right, Vector3Int.left, Vector3Int.up, Vector3Int.down
    };

    // 적 하나를 만들 때마다 (적, 생성 칸)을 알린다. 튜토리얼이 무리별 처치를 셀 때 쓴다
    public event System.Action<EnemyController, Vector3Int> EnemySpawned;

    [Header("Kill Rewards")]
    [SerializeField, Min(0)] private int goldPerKill = 5;
    [SerializeField, Min(0)] private int bossBonusGold = 45;

    private IEnumerator Start()
    {
        if (entitySpawner == null)
        {
            Debug.LogError("SceneEnemySpawner needs an Entity Spawner reference.");
            yield break;
        }

        // 적은 플레이어가 생성된 다음에만 만들 수 있다 (SceneSpawnPoint가 먼저 실행됨).
        while (entitySpawner.CurrentPlayer == null)
            yield return null;

        List<EnemySpawn> visitSpawns = spawns;
        bool forest = gameObject.scene.name == SlimeForest;
        if (forest && !TryBuildForestSpawns(out visitSpawns))
            yield break;

        int spawned = 0;
        foreach (EnemySpawn spawn in visitSpawns)
        {
            EnemyController enemy = entitySpawner.SpawnEnemy(spawn.prefab, spawn.cell);
            if (enemy == null)
                continue;

            if (spawn.isBoss)
                enemy.ConfigureAsBoss();

            TrackKill(enemy, spawn.isBoss);
            EnemySpawned?.Invoke(enemy, spawn.cell);
            spawned++;
        }
        if (forest)
        {
            string message = $"[Slime Forest Groups] Spawned {spawned}/{visitSpawns.Count} enemies; SlimeLord fixed.";
            if (spawned == visitSpawns.Count) Debug.Log(message, this);
            else Debug.LogWarning(message, this);
        }
    }

    // Only this scene uses a new layout each visit. Serialized entries remain the prefab catalog.
    private bool TryBuildForestSpawns(out List<EnemySpawn> result)
    {
        result = new List<EnemySpawn>();
        var player = entitySpawner.CurrentPlayer;
        Grid grid = player.MovementGrid;
        if (grid == null) return ForestError("Missing player grid");

        Tilemap floor = null, walls = null;
        var props = new List<Tilemap>();
        foreach (var map in grid.GetComponentsInChildren<Tilemap>(true))
        {
            switch (map.gameObject.name)
            {
                case "Floor": floor = map; break;
                case "Walls": walls = map; break;
                case "Props":
                case "OpaqueProps": props.Add(map); break;
            }
        }
        if (floor == null || walls == null)
            return ForestError("Missing Floor or Walls tilemap");

        ScenePortal portal = null;
        foreach (var root in gameObject.scene.GetRootGameObjects())
            foreach (var candidate in root.GetComponentsInChildren<ScenePortal>(true))
                if (candidate.gameObject.name == "Portal_ToTown") portal = candidate;
        if (portal == null) return ForestError("Missing Portal_ToTown");
        Vector3Int portalCell = grid.WorldToCell(portal.transform.position);
        Vector3Int entry = player.CurrentCell;

        var catalog = new Dictionary<string, EnemyController>();
        EnemySpawn lord = null;
        foreach (var spawn in spawns)
        {
            if (spawn == null || spawn.prefab == null) continue;
            if (spawn.isBoss && spawn.prefab.name == "SlimeLord")
            {
                if (lord != null) return ForestError("Multiple SlimeLord entries");
                lord = spawn;
            }
            else if (!spawn.isBoss) catalog[spawn.prefab.name] = spawn.prefab;
        }
        if (lord == null) return ForestError("Missing fixed SlimeLord entry");
        foreach (string type in SlimeTypes)
            if (!catalog.ContainsKey(type)) return ForestError("Missing prefab entry: " + type);

        bool Walkable(Vector3Int c)
        {
            if (!floor.HasTile(c) || walls.HasTile(c)) return false;
            foreach (var map in props) if (map.HasTile(c)) return false;
            return true;
        }
        if (!Walkable(entry)) return ForestError("Entry cell is blocked");
        var footprint = lord.prefab.GetComponent<EnemyFootprint>();
        int size = footprint != null ? footprint.Size : 1;
        for (int x = 0; x < size; x++)
            for (int y = 0; y < size; y++)
                if (!Walkable(lord.cell + new Vector3Int(x, y, 0)))
                    return ForestError("Fixed SlimeLord footprint is blocked");

        // Flood fill once. Never spawn in disconnected pockets or on map props.
        var reachable = new Dictionary<Vector3Int, int> { { entry, 0 } };
        var queue = new Queue<Vector3Int>();
        queue.Enqueue(entry);
        while (queue.Count > 0)
        {
            Vector3Int cell = queue.Dequeue();
            foreach (var direction in Directions)
            {
                Vector3Int next = cell + direction;
                if (Walkable(next) && !reachable.ContainsKey(next))
                {
                    reachable.Add(next, reachable[cell] + 1);
                    queue.Enqueue(next);
                }
            }
        }
        if (!reachable.ContainsKey(lord.cell)) return ForestError("Fixed SlimeLord is unreachable");

        var candidates = new List<Vector3Int>();
        foreach (var cell in reachable.Keys)
        {
            // Rectangle: portal row through seven cells north, four cells either side.
            // Add a three-cell buffer for patrols and exclude the immediate player area.
            int dx = Mathf.Abs(cell.x - portalCell.x);
            int dy = cell.y - portalCell.y;
            if (dx <= SafeHalfWidth + SafeBuffer && dy >= -SafeBuffer && dy <= SafeHeight + SafeBuffer)
                continue;
            if (Distance(cell, entry) < EntryDistance || Distance(cell, lord.cell) < BossDistance)
                continue;
            candidates.Add(cell);
        }

        // Use actual walking distance from the entrance, not straight-line distance.
        // 8 singles + 12 pairs + 7 triples = 53 ordinary slimes; the lord stays fixed.
        var bands = new[] { new List<Vector3Int>(), new List<Vector3Int>(), new List<Vector3Int>() };
        var eligible = new HashSet<Vector3Int>(candidates);
        var neighbors = new Dictionary<Vector3Int, List<Vector3Int>>();
        foreach (var cell in candidates)
        {
            int distance = reachable[cell];
            bands[distance <= NearPathDistance ? 0 : distance <= MiddlePathDistance ? 1 : 2].Add(cell);
            // Group members are at most two walkable steps from their anchor.
            var local = new HashSet<Vector3Int> { cell };
            foreach (var direction in Directions)
            {
                Vector3Int next = cell + direction;
                if (!eligible.Contains(next)) continue;
                local.Add(next);
                foreach (var second in Directions)
                {
                    Vector3Int last = next + second;
                    if (eligible.Contains(last)) local.Add(last);
                }
            }
            local.Remove(cell);
            neighbors.Add(cell, new List<Vector3Int>(local));
        }

        List<List<Vector3Int>> groups = null;
        for (int attempt = 0; attempt < LayoutAttempts; attempt++)
        {
            var trial = new List<List<Vector3Int>>();
            var scores = new Dictionary<Vector3Int, int>();
            foreach (var cell in candidates)
                scores[cell] = Mathf.Min(Distance(cell, entry), Distance(cell, lord.cell));
            bool success = true;
            // Place deep groups first, then middle pairs, then entrance singles.
            for (int band = 2; band >= 0 && success; band--)
            {
                for (int i = 0; i < GroupCounts[band]; i++)
                {
                    if (!TryPlaceGroup(bands[band], band + 1, neighbors, candidates, scores, out var group))
                    {
                        success = false;
                        break;
                    }
                    trial.Add(group);
                }
            }
            if (success) { groups = trial; break; }
        }
        if (groups == null) return ForestError("Not enough safe cells for grouped layout; review the forest map");

        // Near the entrance use only Small/Medium.
        // Reserve one elite SlimeBoss for each of five distinct deep groups.
        var singles = new List<EnemyController>();
        var others = new List<EnemyController>();
        for (int i = 0; i < SlimeTypes.Length - 1; i++)
        {
            int singleCount = i == 0 ? NearSmallCount : i == 1 ? GroupCounts[0] - NearSmallCount : 0;
            for (int j = 0; j < singleCount; j++) singles.Add(catalog[SlimeTypes[i]]);
            for (int j = singleCount; j < SlimeCounts[i]; j++) others.Add(catalog[SlimeTypes[i]]);
        }
        Shuffle(singles);
        Shuffle(others);
        var eliteGroups = new List<int>();
        for (int i = 0; i < GroupCounts[2]; i++) eliteGroups.Add(i);
        Shuffle(eliteGroups);
        while (eliteGroups.Count > SlimeCounts[4]) eliteGroups.RemoveAt(eliteGroups.Count - 1);
        if (singles.Count != GroupCounts[0] || eliteGroups.Count != SlimeCounts[4] ||
            others.Count + eliteGroups.Count != GroupCounts[1] * 2 + GroupCounts[2] * 3)
            return ForestError("Monster totals do not match group quotas");

        int singleIndex = 0, otherIndex = 0;
        var planned = new List<EnemySpawn>();
        for (int i = 0; i < groups.Count; i++)
        {
            var group = groups[i];
            Shuffle(group);
            for (int j = 0; j < group.Count; j++)
            {
                EnemyController prefab;
                if (group.Count == 1) prefab = singles[singleIndex++];
                else if (j == 0 && eliteGroups.Contains(i)) prefab = catalog["SlimeBoss"];
                else prefab = others[otherIndex++];
                planned.Add(new EnemySpawn { prefab = prefab, cell = group[j], isBoss = false });
            }
        }
        planned.Add(lord);
        result = planned;
        return true;
    }

    private static bool TryPlaceGroup(List<Vector3Int> band, int size,
        Dictionary<Vector3Int, List<Vector3Int>> neighbors, List<Vector3Int> candidates,
        Dictionary<Vector3Int, int> scores, out List<Vector3Int> group)
    {
        group = null;
        var choices = new List<Vector3Int>();
        int best = 0;
        foreach (var cell in band)
        {
            int score = scores[cell];
            if (score < GroupSpacing) continue;
            int available = 0;
            foreach (var next in neighbors[cell])
                if (scores[next] >= GroupSpacing) available++;
            if (available < size - 1) continue;
            best = Mathf.Max(best, score);
            choices.Add(cell);
        }
        if (choices.Count == 0) return false;
        int threshold = Mathf.Max(GroupSpacing, best - 2);
        choices.RemoveAll(c => scores[c] < threshold);
        Vector3Int anchor = choices[Random.Range(0, choices.Count)];
        var nearby = new List<Vector3Int>();
        foreach (var next in neighbors[anchor])
            if (scores[next] >= GroupSpacing) nearby.Add(next);
        Shuffle(nearby);
        group = new List<Vector3Int> { anchor };
        for (int i = 0; i < size - 1; i++) group.Add(nearby[i]);
        // Do not penalize members of the same group. Only separate different groups.
        foreach (var placed in group)
            foreach (var cell in candidates)
                scores[cell] = Mathf.Min(scores[cell], Distance(cell, placed));
        return true;
    }

    private static void Shuffle<T>(List<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            T temp = list[i]; list[i] = list[j]; list[j] = temp;
        }
    }

    private static int Distance(Vector3Int a, Vector3Int b) =>
        Mathf.Max(Mathf.Abs(a.x - b.x), Mathf.Abs(a.y - b.y));

    private bool ForestError(string message)
    {
        Debug.LogError("[Slime Forest Groups] " + message + "; no partial layout spawned.", this);
        return false;
    }

    // 처치하면 골드를 준다. 퀘스트 처치 수는 적 프리팹의 EnemyQuestId가 센다.
    private void TrackKill(EnemyController enemy, bool isBoss)
    {
        // Slime Forest rewards are owned by EnemyExperienceReward only.
        if (gameObject.scene.name == "SlimeForest" && enemy.TryGetComponent<EnemyExperienceReward>(out _))
            return;
        UnitStats stats = enemy.GetComponent<UnitStats>();
        if (stats == null)
            return;

        int gold = goldPerKill + (isBoss ? bossBonusGold : 0);
        stats.Died += () =>
        {
            PlayerGold.Add(gold);
            Abyss.UI.AbyssHUD.Notify($"+{gold} Gold");
        };
    }

    private void OnDrawGizmosSelected()
    {
        Grid grid = FindAnyObjectByType<Grid>();
        if (grid == null)
            return;

        foreach (EnemySpawn spawn in spawns)
        {
            if (gameObject.scene.name == SlimeForest && !spawn.isBoss) continue;
            Gizmos.color = spawn.isBoss ? Color.magenta : Color.red;
            Gizmos.DrawWireSphere(grid.GetCellCenterWorld(spawn.cell), 0.4f);
        }
    }
}

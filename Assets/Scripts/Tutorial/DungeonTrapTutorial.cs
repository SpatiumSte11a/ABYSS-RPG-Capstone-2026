using System.Collections;
using System.Collections.Generic;
using Abyss.UI;
using UnityEngine;

// 던전 1층에 처음 들어왔을 때의 함정 안내 (DungeonFloor01_Goblins 씬에 하나).
//  1) 플레이어 바로 앞에 시연용 몬스터를 세우고, 근처 칸에 숨은 가시 함정을 하나 더 놓는다.
//  2) 몬스터가 함정 칸까지 걸어가 함정을 밟으면 기존 함정 효과(AbyssSpikeTrapGrid)로 쓰러진다.
//  3) 쓰러진 뒤 안내창(TutorialHint)으로 4종류 함정을 소개한다.
// 시연용 몬스터는 EnemyController를 꺼 두어서 턴·전투·공격 대상·층 클리어 집계에 들어가지 않고,
// 경험치·퀘스트 처치 컴포넌트도 떼어 낸다. 죽는 모션은 프리팹의 UnitDeathMotion을 그대로 쓴다.
// 한 번 본 안내는 TutorialJournal(PlayerPrefs, 새 게임이면 비워짐)에 제목이 남아 다시 나오지 않는다.
// 던전은 매번 랜덤이므로 함정·몬스터 자리는 플레이어가 나타난 칸을 기준으로 실행할 때 고른다.
public sealed class DungeonTrapTutorial : MonoBehaviour
{
    [Header("Scene references")]
    [SerializeField] private DungeonBuilder builder;
    [SerializeField] private EntitySpawner entitySpawner;
    [SerializeField] private AbyssSpikeTrapGrid trapGrid;
    [SerializeField] private TutorialHint hint;
    [Tooltip("몬스터 머리 위 화살표 (비워도 된다)")]
    [SerializeField] private TutorialMarker marker;

    [Header("Demo monster")]
    [Tooltip("걸어가다 함정을 밟을 몬스터 프리팹 (Prefabs/Enemies/Goblins/Gob1)")]
    [SerializeField] private GameObject demoMonsterPrefab;
    [SerializeField, Min(0.5f)] private float walkCellsPerSecond = 2.5f;
    [Tooltip("함정 칸까지 몬스터가 걷는 칸 수")]
    [SerializeField, Min(1)] private int walkCells = 3;
    [Tooltip("함정이 놓일 수 있는 플레이어와의 거리 (칸, 가로+세로)")]
    [SerializeField, Min(1)] private int minTrapDistance = 2;
    [SerializeField, Min(1)] private int maxTrapDistance = 3;

    [Header("Timing (seconds)")]
    [Tooltip("층 이름 배너가 지나간 뒤 몬스터가 걷기 시작할 때까지")]
    [SerializeField, Min(0f)] private float startDelay = 1.5f;
    [Tooltip("몬스터가 쓰러진 뒤 안내창이 뜰 때까지")]
    [SerializeField, Min(0f)] private float afterDeathDelay = 1f;
    [SerializeField, Min(1f)] private float hintSeconds = 18f;

    [Header("Hint")]
    [SerializeField] private string hintTitle = "Watch your step: traps!";
    [TextArea(4, 8)]
    [SerializeField] private string hintBody =
        "The dungeon hides 4 kinds of traps. Each one fires once, then it is disarmed.\n" +
        "SPIKE: spikes shoot up and hurt whoever steps on it.\n" +
        "FIRE: a burst of flame deals heavy damage.\n" +
        "POISON GAS: a toxic cloud spreads and poisons you for a few turns.\n" +
        "ALARM: a loud noise calls nearby enemies to you.\n" +
        "Press Q to search for hidden traps around you.";

    private PlayerController player;

    // 함정 안내가 끝났는지 (이미 본 경우도 true). 다음 튜토리얼(DungeonLootTutorial)이 기다린다
    public bool IsFinished { get; private set; }

    private IEnumerator Start()
    {
        if (TutorialJournal.Contains(hintTitle))
        {
            IsFinished = true;
            enabled = false;
            yield break;
        }

        if (builder == null || entitySpawner == null || trapGrid == null || hint == null || demoMonsterPrefab == null)
        {
            Debug.LogError($"{name}: scene references are missing.", this);
            IsFinished = true;
            yield break;
        }

        PlayerPersistence persistence = null;
        while (player == null || persistence == null || !persistence.IsRestored || !trapGrid.HasBuiltTraps)
        {
            player = entitySpawner.CurrentPlayer;
            if (player != null) player.TryGetComponent(out persistence);
            yield return null;
        }

        yield return new WaitForSeconds(startDelay);

        if (TryPickCells(out Vector3Int trapCell, out List<Vector3Int> path) && trapGrid.AddTutorialSpikeTrap(trapCell))
        {
            PlayerInputLock.Lock(player);
            yield return DemoRoutine(path, trapCell);
            PlayerInputLock.Unlock();
        }
        else
        {
            Debug.LogWarning($"{name}: no room for the trap demo near the start, showing the hint only.", this);
        }

        yield return new WaitForSeconds(afterDeathDelay);
        hint.Show(string.Empty, hintTitle, hintBody);
        // 정한 시간이 지나거나 플레이어가 X로 닫으면 끝난다
        float hideAt = Time.time + hintSeconds;
        while (hint.IsShown && Time.time < hideAt) yield return null;
        hint.Hide();
        IsFinished = true;
    }

    private IEnumerator DemoRoutine(List<Vector3Int> path, Vector3Int trapCell)
    {
        UnitStats monster = SpawnDemoMonster(path[0]);
        if (marker != null) marker.Point(monster.transform);
        yield return new WaitForSeconds(0.6f);

        for (int i = 1; i < path.Count && monster != null; i++)
            yield return StepTo(monster, path[i - 1], path[i]);

        if (marker != null) marker.Hide();
        if (monster == null) yield break;

        trapGrid.TriggerTrapAt(trapCell, monster);
        Debug.Log("TRAP_TUTORIAL: demo monster stepped on " + trapCell + ", dead=" + (monster == null || monster.IsDead), this);
    }

    // 프리팹을 꺼진 부모 밑에 만들어서 Awake/OnEnable 전에 전투용 컴포넌트를 정리한다
    private UnitStats SpawnDemoMonster(Vector3Int cell)
    {
        GameObject holder = new GameObject("TrapTutorialHolder");
        holder.SetActive(false);
        GameObject monster = Instantiate(demoMonsterPrefab, holder.transform);
        monster.name = demoMonsterPrefab.name + " (Trap Demo)";

        // 꺼진 EnemyController는 AllEnemies에 들어가지 않으므로 턴·전투·공격 대상·층 클리어 집계에서 빠진다.
        // 컴포넌트는 남겨 두어 죽는 모션(UnitDeathMotion)이 적처럼 시체를 남기게 한다.
        if (monster.TryGetComponent(out EnemyController enemy)) enemy.enabled = false;
        if (monster.TryGetComponent(out EnemyExperienceReward reward)) DestroyImmediate(reward);
        if (monster.TryGetComponent(out EnemyQuestId questId)) DestroyImmediate(questId);
        if (monster.TryGetComponent(out EnemyAlertIcon alertIcon)) DestroyImmediate(alertIcon);

        monster.transform.SetParent(null, false);
        monster.transform.position = builder.Floor.GetCellCenterWorld(cell);
        Destroy(holder);

        // 가시 함정 한 번에 쓰러지도록 체력을 1로 맞춘다
        UnitStats stats = monster.GetComponent<UnitStats>();
        stats.RestoreResources(1, stats.CurrentMana);
        return stats;
    }

    private IEnumerator StepTo(UnitStats monster, Vector3Int from, Vector3Int to)
    {
        if (monster.TryGetComponent(out UnitFacing facing)) facing.FaceDirection(to - from);
        Vector3 start = builder.Floor.GetCellCenterWorld(from);
        Vector3 target = builder.Floor.GetCellCenterWorld(to);
        float duration = 1f / walkCellsPerSecond;
        for (float t = 0f; t < duration && monster != null; t += Time.deltaTime)
        {
            monster.transform.position = Vector3.Lerp(start, target, t / duration);
            yield return null;
        }
        if (monster != null) monster.transform.position = target;
    }

    // 플레이어 가까이에 함정 칸을 고르고, 그 칸에서 walkCells만큼 떨어진 곳에서 걸어오는 길을 찾는다.
    // path[0]은 몬스터가 나타나는 칸, 마지막은 함정 칸이다. 길은 플레이어 칸과 다른 함정을 지나지 않는다.
    private bool TryPickCells(out Vector3Int trapCell, out List<Vector3Int> path)
    {
        Vector3Int playerCell = player.CurrentCell;
        for (int distance = minTrapDistance; distance <= maxTrapDistance; distance++)
        {
            foreach (Vector3Int candidate in CellsAtDistance(playerCell, distance))
            {
                if (!IsFreeCell(candidate)) continue;
                foreach (Vector3Int spawn in CellsAtDistance(candidate, walkCells))
                {
                    if (!IsFreeCell(spawn) || Distance(spawn, playerCell) < 2) continue;
                    List<Vector3Int> walk = GridPathfinder.FindPath(spawn, candidate, builder.Floor, builder.Walls);
                    if (walk.Count != walkCells || walk.Contains(playerCell)) continue;
                    // 함정 칸 앞의 칸들에 다른 함정이 있으면 먼저 밟아 버리므로 건너뛴다
                    if (walk.GetRange(0, walk.Count - 1).Exists(cell => trapGrid.HasTrapAt(cell))) continue;

                    trapCell = candidate;
                    path = new List<Vector3Int> { spawn };
                    path.AddRange(walk);
                    return true;
                }
            }
        }
        trapCell = default;
        path = null;
        return false;
    }

    private bool IsFreeCell(Vector3Int cell)
    {
        return cell != player.CurrentCell &&
               DungeonCellRules.IsWalkable(cell, builder.Floor, builder.Walls) &&
               !trapGrid.HasTrapAt(cell) &&
               EnemyController.GetEnemyAtCell(cell) == null;
    }

    private static int Distance(Vector3Int a, Vector3Int b)
    {
        return Mathf.Abs(a.x - b.x) + Mathf.Abs(a.y - b.y);
    }

    // 가로+세로 거리가 정확히 distance인 칸들 (위쪽부터 시계 방향 순서)
    private static IEnumerable<Vector3Int> CellsAtDistance(Vector3Int center, int distance)
    {
        for (int dx = -distance; dx <= distance; dx++)
        {
            int dy = distance - Mathf.Abs(dx);
            yield return center + new Vector3Int(dx, dy, 0);
            if (dy != 0) yield return center + new Vector3Int(dx, -dy, 0);
        }
    }
}

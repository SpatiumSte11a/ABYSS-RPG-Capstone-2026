using System.Collections;
using System.Collections.Generic;
using Abyss.UI;
using UnityEngine;
using UnityEngine.Tilemaps;

// 4층(사막) 보스방. DungeonEntityPlacer가 맵·플레이어를 만든 뒤 보스 방을 맡는다 (Placer의 Spawn Boss는 끈다).
//  1) 처음엔 방이 비어 있다 (입구 근처에 보스를 두면 통로로 끌어낼 수 있어서).
//  2) 플레이어가 방 안으로 발을 들이면 입구 통로가 돌무더기로 무너져 막히고, 화면이 흔들리며 "BOSS ROOM"을 크게 알린다.
//     잠시 뒤 플레이어에게서 가장 먼 구석 벽을 뚫고 리자드 우두머리가 나온다 ("LIZARD CHIEF!", Minions Per Pack만큼 부하도 함께).
//  3) 리자드를 모두 쓰러뜨리면 방 구석 벽이 부서지며 드래곤 보스와 부하가 튀어나온다 ("DRAGONS!").
//  4) After the final wave, open the Town portal near the dragon's death cell, not on the loot.
// 무리 구성과 돌무더기 타일은 Inspector에서 바꾼다. 메뉴 AbyssRPG > Build Dungeon Floor 4 (Desert)가 채운다.
public sealed class DesertBossArena : MonoBehaviour
{
    [Header("Scene")]
    [SerializeField] private DungeonBuilder dungeonBuilder;
    [SerializeField] private EntitySpawner entitySpawner;
    [Tooltip("모두 쓰러뜨리면 열리는 마을 포탈 (처음엔 꺼 둔다)")]
    [SerializeField] private ScenePortal exitPortal;

    [Header("Boss room monsters (보스방 전용 색)")]
    [SerializeField] private EnemyController lizardChief;
    [SerializeField] private EnemyController[] lizardMinions = System.Array.Empty<EnemyController>();
    [SerializeField] private EnemyController dragonBoss;
    [SerializeField] private EnemyController[] dragonMinions = System.Array.Empty<EnemyController>();
    [Tooltip("1단계: 리자드 우두머리와 함께 벽을 뚫고 나올 리자드 부하 수 (0이면 우두머리 혼자, 부하는 돌 피부 때 소환)")]
    [SerializeField, Min(0)] private int minionsPerPack = 0;
    [Tooltip("2단계: 드래곤 보스 말고 벽을 뚫고 나올 드래곤 부하 수")]
    [SerializeField, Min(0)] private int dragonMinionCount = 3;
    [Tooltip("돌 피부 소환으로 늘어날 수 있는 살아 있는 리자드 최대 수 (우두머리 포함). 넘으면 덜 부른다")]
    [SerializeField, Min(1)] private int maxAliveLizards = 8;
    [Tooltip("소환된 리자드가 나타날 때 재생할 이펙트 (비우면 재생하지 않는다)")]
    [SerializeField] private GameObject summonEffect;
    [Tooltip("입구가 무너진 뒤 리자드 우두머리가 벽을 뚫고 나오기까지 기다리는 시간(초)")]
    [SerializeField, Min(0f)] private float chiefArrivalDelay = 1.8f;
    [Tooltip("리자드를 다 잡은 뒤 드래곤이 벽을 뚫고 나오기까지 기다리는 시간(초)")]
    [SerializeField, Min(0f)] private float breakInDelay = 1.2f;
    [Tooltip("드래곤이 벽에서 칸 안으로 미끄러져 나오는 시간(초)")]
    [SerializeField, Min(0.05f)] private float burstDuration = 0.45f;

    [Header("Collapse")]
    [Tooltip("입구를 막는 돌무더기 (Walls 타일맵에 놓여 지나갈 수 없다)")]
    [SerializeField] private TileBase rubbleTile;
    [SerializeField] private GameObject collapseEffect;
    [SerializeField] private Color bannerColor = new Color(1f, 0.35f, 0.3f);

    private readonly List<UnitStats> alive = new();
    private readonly List<Vector3Int> entrances = new();
    private RectInt room;
    private bool ready;
    private bool sealedIn;
    private bool cleared;
    private bool lizardPhase;
    private int pendingArrivals;   // 아직 벽에서 나오는 중인 몬스터 수
    private EnemyPack lizardPack;
    private Vector3Int lizardOrigin;
    private Vector3Int lastDeathCell;
    private EnemyController activeDragonBoss;
    private Vector3Int? dragonDeathCell;

    private void OnEnable() => StoneSkinStatus.Started += OnStoneSkinStarted;
    private void OnDisable() => StoneSkinStatus.Started -= OnStoneSkinStarted;

    private IEnumerator Start()
    {
        if (exitPortal != null) exitPortal.gameObject.SetActive(false);
        if (dungeonBuilder == null || entitySpawner == null)
        {
            Debug.LogError($"{name}: assign DungeonBuilder and EntitySpawner.", this);
            yield break;
        }

        // Placer가 Start에서 플레이어를 만든 뒤에 시작한다
        while (dungeonBuilder.CurrentMap == null || entitySpawner.CurrentPlayer == null)
            yield return null;

        DungeonRoom bossRoom = null;
        foreach (DungeonRoom candidate in dungeonBuilder.CurrentMap.Rooms)
            if (candidate.Type == RoomType.Boss) bossRoom = candidate;
        if (bossRoom == null)
        {
            Debug.LogWarning($"{name}: no boss room in this map.", this);
            yield break;
        }

        room = bossRoom.Bounds;
        FindEntrances();
        ready = true;
    }

    private void Update()
    {
        if (!ready || sealedIn) return;
        PlayerController player = entitySpawner.CurrentPlayer;
        if (player == null) return;

        // 입구 칸이 아니라 방 안쪽까지 들어왔을 때 무너진다
        Vector3Int cell = player.CurrentCell;
        bool inside = cell.x >= room.xMin + 2 && cell.x < room.xMax - 2 && cell.y >= room.yMin + 2 && cell.y < room.yMax - 2;
        if (inside && !player.IsActing) Seal();
    }

    // ---------------------------------------------------------------- 입구 막기

    // 방 가장자리의 걸을 수 있는 칸 바로 바깥이 걸을 수 있으면 그 바깥 칸이 입구 통로다
    private void FindEntrances()
    {
        entrances.Clear();
        foreach (Vector2Int position in room.allPositionsWithin)
        {
            Vector3Int cell = (Vector3Int)position;
            if (!Walkable(cell)) continue;
            foreach (Vector3Int direction in EnemyController.CardinalDirections)
            {
                Vector3Int outside = cell + direction;
                if (!room.Contains((Vector2Int)outside) && Walkable(outside) && !entrances.Contains(outside))
                    entrances.Add(outside);
            }
        }
    }

    private void Seal()
    {
        sealedIn = true;
        Tilemap walls = dungeonBuilder.Walls;
        foreach (Vector3Int cell in entrances)
        {
            if (rubbleTile != null && walls != null && !walls.HasTile(cell) && EnemyController.GetEnemyAtCell(cell) == null)
                walls.SetTile(cell, rubbleTile);
            Vector3 point = dungeonBuilder.Floor.GetCellCenterWorld(cell);
            EnemyController.SpawnEffect(collapseEffect, point, point, Color.white); // 재생 후 스스로 사라진다
        }

        GameSfx.Play(SfxId.BoxBreak);
        GameSfx.Play(SfxId.TrapSpike);
        GameSfx.Play(SfxId.CombatStart);
        CameraFollow follow = FindAnyObjectByType<CameraFollow>();
        if (follow != null) follow.Shake(0.18f, 0.6f);

        MapNameDisplay display = FindAnyObjectByType<MapNameDisplay>();
        if (display != null) display.ShowBanner("BOSS ROOM", bannerColor);
        AbyssHUD.Notify("BOSS ROOM! The way back has collapsed. Defeat every monster here to escape.");
        StartCoroutine(LizardChiefBreakIn());
    }

    // ---------------------------------------------------------------- 1단계 리자드 → 2단계 드래곤

    // 1단계: 입구가 막힌 뒤 플레이어에게서 가장 먼 구석 벽을 뚫고 리자드 우두머리(와 부하)가 나온다. 드래곤은 아직 없다
    private IEnumerator LizardChiefBreakIn()
    {
        lizardPhase = true;
        yield return new WaitForSeconds(chiefArrivalDelay);
        if (lizardChief == null) yield break;

        List<(Vector3Int cell, Vector3Int wall)> corners = FarCorners();
        if (corners.Count == 0)
        {
            Debug.LogWarning($"{name}: no free corner for the Lizard Chief.", this);
            yield break;
        }

        CameraFollow follow = FindAnyObjectByType<CameraFollow>();
        if (follow != null) follow.Shake(0.2f, 0.7f);
        GameSfx.Play(SfxId.BoxBreak);
        GameSfx.Play(SfxId.CreatureAlert);
        MapNameDisplay display = FindAnyObjectByType<MapNameDisplay>();
        if (display != null) display.ShowBanner("LIZARD CHIEF!", bannerColor);
        AbyssHUD.Notify("The wall crumbles... The Lizard Chief bursts into the boss room!");

        lizardPack = new EnemyPack();
        lizardOrigin = corners[0].cell;
        int count = lizardMinions.Length > 0 ? 1 + minionsPerPack : 1;
        for (int i = 0; i < count; i++)
        {
            var (cell, wall) = corners[i % corners.Count];
            if (i >= corners.Count && !TryNearFree(cell, out cell)) continue;
            EnemyController prefab = i == 0 ? lizardChief : lizardMinions[Random.Range(0, lizardMinions.Length)];
            pendingArrivals++;
            StartCoroutine(BurstOut(prefab, wall, cell, lizardPack, lizardOrigin));
            yield return new WaitForSeconds(0.3f);
        }
    }

    // 리자드 우두머리가 돌 피부가 되면 곁의 빈 칸에 부하 리자드를 불러온다 (1단계에서만, 최대 수까지)
    private void OnStoneSkinStarted(EnemyController chief, int count)
    {
        if (!ready || cleared || !lizardPhase || chief == null || lizardMinions.Length == 0) return;
        if (!room.Contains((Vector2Int)chief.CurrentCell)) return;
        count = Mathf.Min(count, maxAliveLizards - alive.Count);
        if (count <= 0) return;

        // 우두머리와 가까운 빈 칸부터, 플레이어 바로 옆 칸은 피한다
        Vector3Int player = entitySpawner.CurrentPlayer.CurrentCell;
        var cells = new List<Vector3Int>();
        foreach (Vector3Int cell in NearestFreeCells(chief.CurrentCell, count + 8))
            if (Mathf.Max(Mathf.Abs(cell.x - player.x), Mathf.Abs(cell.y - player.y)) > 1 && cells.Count < count)
                cells.Add(cell);

        foreach (Vector3Int cell in cells)
        {
            EnemyController lizard = entitySpawner.SpawnEnemy(lizardMinions[Random.Range(0, lizardMinions.Length)], cell);
            if (lizard == null) continue;
            // Economy V5: register only Stone Skin reinforcements as summons.
            chief.Memory.Summons.Add(lizard);
            EnemyExperienceReward.IsSummonedEnemy(lizard);
            Track(lizard, lizardPack ?? new EnemyPack(), lizardOrigin);
            lizard.SetAlertState(EnemyAlertState.Hostile);
            // 이펙트(SkillEffectView)는 재생해야 끝난 뒤 스스로 사라진다. 위치만 주는 버전은 재생하지 않아 첫 그림이 남는다
            Vector3 point = lizard.transform.position;
            EnemyController.SpawnEffect(summonEffect, point, point, Color.white);
        }
        if (cells.Count > 0)
        {
            GameSfx.PlayFrom(SfxId.CreatureAlert, this);
            AbyssHUD.Notify(cells.Count + " lizards answer the Chief's call!");
        }
    }

    private void Track(EnemyController enemy, EnemyPack pack, Vector3Int origin)
    {
        if (enemy == null || !enemy.TryGetComponent(out UnitStats stats)) return;
        // 보스방 몬스터는 모두 순찰하지 않고 자리를 지킨다 (방 밖으로 나가지 않게)
        // 보스는 리자드 우두머리와 드래곤 보스(BossRageSettings가 있는 몬스터)뿐이다. 부하는 보스가 아니라 방만 지킨다
        if (enemy.TryGetComponent<BossRageSettings>(out _)) enemy.ConfigureAsBoss();
        else enemy.ConfigureAsArenaGuard();
        enemy.JoinPack(pack, origin);
        alive.Add(stats);
        stats.Died += () => OnArenaMonsterDied(enemy, stats);
    }

    private void OnArenaMonsterDied(EnemyController enemy, UnitStats stats)
    {
        alive.Remove(stats);
        if (enemy != null)
        {
            lastDeathCell = enemy.CurrentCell;
            if (enemy == activeDragonBoss)
                dragonDeathCell = lastDeathCell;
        }
        // 아직 벽에서 나오는 중인 몬스터가 있으면 끝난 게 아니다
        if (alive.Count > 0 || cleared || pendingArrivals > 0) return;

        // 리자드를 다 잡으면 드래곤이 벽을 뚫고 나온다. 포탈은 드래곤까지 다 잡아야 열린다
        if (lizardPhase)
        {
            lizardPhase = false;
            StartCoroutine(DragonsBreakIn());
            return;
        }

        cleared = true;
        GameSfx.Play(SfxId.Victory);
        MapNameDisplay display = FindAnyObjectByType<MapNameDisplay>();
        if (display != null) display.ShowBanner("VICTORY", new Color(1f, 0.85f, 0.35f));
        StartCoroutine(OpenFinalTownExit(dragonDeathCell ?? lastDeathCell));
    }

    // Wait one frame so death subscribers finish spawning ground loot.
    private IEnumerator OpenFinalTownExit(Vector3Int anchor)
    {
        yield return null;
        if (exitPortal == null)
        {
            Debug.LogError("[Desert exit] Missing Town portal reference.", this);
            yield break;
        }

        bool warned = false;
        while (exitPortal != null)
        {
            PlayerController player = entitySpawner.CurrentPlayer;
            if (player != null)
            {
                var timer = System.Diagnostics.Stopwatch.StartNew();
                if (TryFindFinalExitCell(player, anchor, out Vector3Int cell))
                {
                    exitPortal.transform.position = dungeonBuilder.Floor.GetCellCenterWorld(cell);
                    exitPortal.gameObject.SetActive(true);
                    timer.Stop();
                    Debug.Log($"[Desert exit] {timer.Elapsed.TotalMilliseconds:F2} ms | dragon={anchor}, town={cell}", this);
                    AbyssHUD.Notify("The boss room is cleared! A portal back to Town is open.");
                    yield break;
                }
                if (!warned)
                {
                    warned = true;
                    Debug.LogWarning("[Desert exit] No safe reachable cell yet; retrying.", this);
                }
            }
            // Keep retrying if a temporary obstacle prevents the only escape.
            yield return new WaitForSecondsRealtime(0.5f);
        }
    }

    private bool TryFindFinalExitCell(PlayerController player, Vector3Int anchor, out Vector3Int found)
    {
        found = default;
        if (player.MovementGrid == null || dungeonBuilder.Floor == null) return false;
        var blocked = new HashSet<Vector3Int>();
        var loot = new HashSet<Vector3Int>();
        foreach (ScenePortal p in FindObjectsByType<ScenePortal>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (p != exitPortal && p.isActiveAndEnabled && p.gameObject.scene == gameObject.scene)
                blocked.Add(dungeonBuilder.Floor.WorldToCell(p.transform.position));
        }
        foreach (GroundItemPickup item in FindObjectsByType<GroundItemPickup>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (item.gameObject.scene == gameObject.scene)
                loot.Add(dungeonBuilder.Floor.WorldToCell(item.transform.position));
        }
        var traps = FindObjectsByType<AbyssSpikeTrapGrid>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        Vector3Int start = player.CurrentCell;
        bool Passable(Vector3Int c) => !blocked.Contains(c) && Walkable(c) &&
            (c == start || EnemyController.GetEnemyAtCell(c) == null);
        bool CanPlace(Vector3Int c)
        {
            if (ScenePortal.IsPlayerOnCell(player, c) || c == anchor || loot.Contains(c) || !Passable(c)) return false;
            if (dungeonBuilder.Props != null && dungeonBuilder.Props.HasTile(c)) return false;
            if (dungeonBuilder.OpaqueProps != null && dungeonBuilder.OpaqueProps.HasTile(c)) return false;
            foreach (var trap in traps)
                if (trap.gameObject.scene == gameObject.scene && trap.HasTrapAt(c)) return false;
            return !HasExitProp(dungeonBuilder.Props, c) && !HasExitProp(dungeonBuilder.Overlays, c) &&
                !HasExitProp(dungeonBuilder.GroundDecor, c) && !HasExitProp(dungeonBuilder.WallOverlays, c) &&
                !HasExitProp(dungeonBuilder.OpaqueProps, c);
        }

        // One room-local flood fill proves reachability from the player.
        if (room.Contains((Vector2Int)start) && Passable(start))
        {
            var reachable = new HashSet<Vector3Int> { start };
            var queue = new Queue<Vector3Int>();
            queue.Enqueue(start);
            while (queue.Count > 0)
            {
                Vector3Int current = queue.Dequeue();
                foreach (Vector3Int dir in EnemyController.CardinalDirections)
                {
                    Vector3Int next = current + dir;
                    if (room.Contains((Vector2Int)next) && !reachable.Contains(next) && Passable(next))
                    {
                        reachable.Add(next);
                        queue.Enqueue(next);
                    }
                }
            }
            // Prefer a cardinal neighbour: right, left, up, down.
            Vector3Int[] offsets = { Vector3Int.right, Vector3Int.left, Vector3Int.up, Vector3Int.down };
            foreach (Vector3Int offset in offsets)
            {
                Vector3Int c = anchor + offset;
                if (reachable.Contains(c) && CanPlace(c)) { found = c; return true; }
            }
            // If all four are unavailable, use the closest other reachable cell in the arena.
            int best = int.MaxValue;
            foreach (Vector3Int c in reachable)
            {
                int distance = Mathf.Abs(c.x - anchor.x) + Mathf.Abs(c.y - anchor.y);
                if (distance >= best || !CanPlace(c)) continue;
                best = distance;
                found = c;
            }
            if (best != int.MaxValue) return true;
        }
        // Reuse the proven single-exit search only for exceptional layouts.
        return BossExitCellSearch.TryFindSingle(dungeonBuilder, player, exitPortal, anchor, out found);
    }

    private static bool HasExitProp(Tilemap map, Vector3Int cell)
    {
        if (map == null) return false;
        if (map.GetTile(cell) is PropTile direct && direct.interaction != PropInteractionKind.None) return true;
        for (int y = -1; y <= 1; y++)
            for (int x = -1; x <= 1; x++)
            {
                if (x == 0 && y == 0) continue;
                Vector3Int anchor = cell + new Vector3Int(x, y, 0);
                if (map.GetTile(anchor) is not PropTile prop || prop.interaction == PropInteractionKind.None || prop.additionalFootprintCells == null) continue;
                foreach (Vector2Int offset in prop.additionalFootprintCells)
                    if (anchor + (Vector3Int)offset == cell) return true;
            }
        return false;
    }

    // 2단계: 방 구석 벽이 부서지며 드래곤 보스와 부하가 튀어나온다. 보스는 플레이어에게서 가장 먼 구석에서 나온다
    private IEnumerator DragonsBreakIn()
    {
        yield return new WaitForSeconds(breakInDelay);

        List<(Vector3Int cell, Vector3Int wall)> corners = FarCorners();
        if (corners.Count == 0)
        {
            Debug.LogWarning($"{name}: no free corner for the dragons.", this);
            yield break;
        }

        CameraFollow follow = FindAnyObjectByType<CameraFollow>();
        if (follow != null) follow.Shake(0.22f, 0.8f);
        GameSfx.Play(SfxId.BoxBreak);
        GameSfx.Play(SfxId.CreatureAlert);
        MapNameDisplay display = FindAnyObjectByType<MapNameDisplay>();
        if (display != null) display.ShowBanner("DRAGONS!", bannerColor);
        AbyssHUD.Notify("The walls crack open... Dragons burst into the boss room!");

        var pack = new EnemyPack();
        int count = dragonMinions.Length > 0 ? 1 + dragonMinionCount : 1;
        for (int i = 0; i < count; i++)
        {
            var (cell, wall) = corners[i % corners.Count];
            // 구석 수보다 많으면 그 구석 옆 빈 칸에서 나온다
            if (i >= corners.Count && !TryNearFree(cell, out cell)) continue;
            EnemyController prefab = i == 0 ? dragonBoss : dragonMinions[Random.Range(0, dragonMinions.Length)];
            if (prefab == null) continue;
            pendingArrivals++;
            StartCoroutine(BurstOut(prefab, wall, cell, pack, corners[0].cell));
            yield return new WaitForSeconds(0.3f);
        }
    }

    // 방 네 구석의 (빈 바닥 칸, 그 뒤 벽 칸). 플레이어에게서 먼 구석이 앞에 온다
    private List<(Vector3Int cell, Vector3Int wall)> FarCorners()
    {
        PlayerController player = entitySpawner.CurrentPlayer;
        Vector3Int playerCell = player != null ? player.CurrentCell : Vector3Int.RoundToInt(room.center);
        var corners = new List<(Vector3Int cell, Vector3Int wall)>();
        Vector3Int[] roomCorners =
        {
            new Vector3Int(room.xMin, room.yMin, 0), new Vector3Int(room.xMax - 1, room.yMin, 0),
            new Vector3Int(room.xMin, room.yMax - 1, 0), new Vector3Int(room.xMax - 1, room.yMax - 1, 0),
        };
        foreach (Vector3Int corner in roomCorners)
            if (TryCornerCell(corner, playerCell, out Vector3Int cell, out Vector3Int wall))
                corners.Add((cell, wall));
        corners.Sort((a, b) => (b.cell - playerCell).sqrMagnitude.CompareTo((a.cell - playerCell).sqrMagnitude));
        return corners;
    }

    // 벽 칸에서 돌 부서지는 이펙트와 함께 몬스터 그림이 칸 안으로 미끄러져 나온 뒤, 그 칸에 진짜 몬스터가 생긴다.
    // (진짜 유닛을 옮기면 그 사이 AI 턴과 겹쳐 그림과 칸이 어긋나서, 연출용 그림만 움직인다)
    private IEnumerator BurstOut(EnemyController prefab, Vector3Int wall, Vector3Int cell, EnemyPack pack, Vector3Int origin)
    {
        Vector3 from = dungeonBuilder.Floor.GetCellCenterWorld(wall);
        Vector3 to = dungeonBuilder.Floor.GetCellCenterWorld(cell);
        EnemyController.SpawnEffect(collapseEffect, from, from, Color.white);
        GameSfx.Play(SfxId.Charge);

        GameObject ghost = MakeGhost(prefab, from);
        for (float t = 0f; t < burstDuration && ghost != null; t += Time.deltaTime)
        {
            ghost.transform.position = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / burstDuration));
            yield return null;
        }
        if (ghost != null) Destroy(ghost);

        // 연출 중에 플레이어가 그 칸에 들어왔으면 옆 빈 칸에 놓는다
        if (EnemyController.GetEnemyAtCell(cell) != null || cell == entitySpawner.CurrentPlayer.CurrentCell)
            TryNearFree(cell, out cell);
        EnemyController monster = entitySpawner.SpawnEnemy(prefab, cell);
        if (monster != null)
        {
            if (!lizardPhase && prefab == dragonBoss)
                activeDragonBoss = monster;
            Track(monster, pack, origin);
            monster.SetAlertState(EnemyAlertState.Hostile);
        }
        pendingArrivals--;
    }

    // 프리팹의 첫 SpriteRenderer 모습만 따라 한 연출용 그림
    private static GameObject MakeGhost(EnemyController prefab, Vector3 position)
    {
        SpriteRenderer source = prefab.GetComponentInChildren<SpriteRenderer>();
        if (source == null) return null;
        var ghost = new GameObject("BurstGhost");
        ghost.transform.position = position;
        var art = new GameObject("Art");
        art.transform.SetParent(ghost.transform, false);
        art.transform.localPosition = source.transform.position - prefab.transform.position;
        art.transform.localScale = source.transform.lossyScale;
        SpriteRenderer renderer = art.AddComponent<SpriteRenderer>();
        renderer.sprite = source.sprite;
        renderer.color = source.color;
        renderer.flipX = source.flipX;
        renderer.sortingLayerID = source.sortingLayerID;
        renderer.sortingOrder = source.sortingOrder + 1;
        return ghost;
    }

    // 방 구석에서 가장 가까운 빈 바닥 칸과, 그 칸에서 구석 방향으로 처음 만나는 벽 칸
    private bool TryCornerCell(Vector3Int corner, Vector3Int playerCell, out Vector3Int cell, out Vector3Int wall)
    {
        cell = default;
        wall = default;
        float best = float.MaxValue;
        foreach (Vector2Int p in room.allPositionsWithin)
        {
            Vector3Int c = (Vector3Int)p;
            float d = (c - corner).sqrMagnitude;
            if (d >= best || c == playerCell || !Walkable(c) || EnemyController.GetEnemyAtCell(c) != null) continue;
            best = d;
            cell = c;
        }
        if (best == float.MaxValue) return false;

        Vector3Int step = new Vector3Int(System.Math.Sign(corner.x - cell.x), System.Math.Sign(corner.y - cell.y), 0);
        if (step == Vector3Int.zero) step = corner.y >= room.center.y ? Vector3Int.up : Vector3Int.down;
        wall = cell + step;
        for (int guard = 0; guard < 6 && Walkable(wall); guard++) wall += step;
        return true;
    }

    private bool TryNearFree(Vector3Int around, out Vector3Int cell)
    {
        List<Vector3Int> free = NearestFreeCells(around, 2);
        cell = free.Count > 1 ? free[1] : around;
        return free.Count > 1;
    }

    // ---------------------------------------------------------------- 도우미

    private List<Vector3Int> NearestFreeCells(Vector3Int anchor, int count)
    {
        var cells = new List<Vector3Int>();
        var visited = new HashSet<Vector3Int>();
        var queue = new Queue<Vector3Int>();
        // 기준 칸이 벽이면 방 안에서 가장 가까운 바닥부터 찾는다
        Vector3Int start = anchor;
        if (!Walkable(start))
        {
            float best = float.MaxValue;
            foreach (Vector2Int p in room.allPositionsWithin)
            {
                float d = ((Vector3Int)p - anchor).sqrMagnitude;
                if (d < best && Walkable((Vector3Int)p)) { best = d; start = (Vector3Int)p; }
            }
        }
        queue.Enqueue(start);
        visited.Add(start);
        while (queue.Count > 0 && cells.Count < count)
        {
            Vector3Int cell = queue.Dequeue();
            if (EnemyController.GetEnemyAtCell(cell) == null && cell != entitySpawner.CurrentPlayer.CurrentCell)
                cells.Add(cell);
            foreach (Vector3Int direction in EnemyController.CardinalDirections)
            {
                Vector3Int next = cell + direction;
                if (room.Contains((Vector2Int)next) && visited.Add(next) && Walkable(next))
                    queue.Enqueue(next);
            }
        }
        return cells;
    }

    private bool Walkable(Vector3Int cell) =>
        DungeonCellRules.IsWalkable(cell, dungeonBuilder.Floor, dungeonBuilder.Walls);
}

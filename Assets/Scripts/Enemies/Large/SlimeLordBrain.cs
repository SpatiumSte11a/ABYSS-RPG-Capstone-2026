using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 슬라임 군주 (2x2 보스). 규칙(EnemyRuleSet) 대신 이 컴포넌트가 턴을 진행한다 (EnemyTurnOverride).
//  - 일반 공격이 없다. 한 턴에 1칸씩 플레이어 쪽으로 움직이고, 플레이어 칸으로 들어가면 피해를 주며 밀쳐 낸다
//  - 지나온 칸에는 점액(SlimePuddles)이 남는다
//  - 내려찍기: 높이 뛰어올라 사라지고(이 턴에는 맞지 않는다) 내려앉을 칸과 주변 1칸을 붉게 예고 → 다음 턴 내려찍어 피해
//  - 3연속 돌진: [예고] → [돌진 + 바로 다시 겨눠 예고] → [돌진 + 예고] → [돌진]. 돌진은 직선 3칸.
//    돌진이 끝나자마자 그때 플레이어 쪽으로 다음 줄을 보여 주므로, 플레이어는 자기 턴에 피할 수 있다
// 기준 칸(EnemyController.CurrentCell)은 왼쪽 아래 칸이고, 몸은 EnemyFootprint의 size x size 칸 가운데에 그린다.
[RequireComponent(typeof(EnemyFootprint))]
public sealed class SlimeLordBrain : EnemyTurnOverride
{
    [Header("이동 (일반 공격 대신)")]
    [SerializeField, Min(1)] private int stepsPerTurn = 1;
    [SerializeField, Min(0.02f)] private float stepDuration = 0.18f;
    [Tooltip("플레이어 칸으로 들어갈 때 피해 = 공격력 x 이 값. 그리고 1칸 밀쳐 낸다")]
    [SerializeField, Min(0f)] private float contactDamageScale = 1f;

    [Header("점액")]
    [SerializeField, Min(1)] private int puddleRounds = 5;
    [Tooltip("점액 위에 선 플레이어의 회피율 감소 (%). 벗어나면 바로 돌아온다")]
    [SerializeField, Range(0f, 100f)] private float puddleDodgePenalty = 20f;

    [Header("내려찍기")]
    [SerializeField, Min(0)] private int slamCooldownTurns = 5;
    [SerializeField, Range(0f, 1f)] private float slamChance = 0.35f;
    [SerializeField, Min(0f)] private float slamDamageScale = 1.5f;
    [SerializeField, Min(0)] private int slamMinDistance = 2;
    [SerializeField, Min(0)] private int slamMaxDistance = 7;
    [Tooltip("뛰어올라 사라질 높이 (월드 단위, 화면 밖으로 나갈 만큼)")]
    [SerializeField, Min(1f)] private float airHeight = 14f;

    [Header("3연속 돌진")]
    [SerializeField, Min(0)] private int dashCooldownTurns = 6;
    [SerializeField, Range(0f, 1f)] private float dashChance = 0.4f;
    [SerializeField, Min(1)] private int dashCount = 3;
    [SerializeField, Min(1)] private int dashCells = 3;
    [SerializeField, Min(0f)] private float dashDamageScale = 0.8f;
    [SerializeField, Min(0)] private int dashMinDistance = 2;
    [SerializeField, Min(0)] private int dashMaxDistance = 6;

    [Header("연출 (비워도 된다)")]
    [SerializeField] private GameObject landEffect;
    [SerializeField] private GameObject hitEffect;

    private enum Pending { None, Slam, Dash }

    private static readonly Vector3Int[] Directions =
    {
        Vector3Int.right, Vector3Int.left, Vector3Int.up, Vector3Int.down,
        new Vector3Int(1, 1, 0), new Vector3Int(1, -1, 0), new Vector3Int(-1, 1, 0), new Vector3Int(-1, -1, 0)
    };

    private EnemyController enemy;
    private EnemyFootprint footprint;
    private Transform visual;
    private Vector3 visualRest;
    private UnitHop hop;
    private UnitFacing facing;
    private UnitStats stats;
    private Pending pending;
    private int slamCooldownLeft;
    private int dashCooldownLeft;
    private int dashesLeft;
    private Vector3Int dashDirection;
    private bool animating;

    private void Awake()
    {
        enemy = GetComponent<EnemyController>();
        footprint = GetComponent<EnemyFootprint>();
        hop = GetComponent<UnitHop>();
        facing = GetComponent<UnitFacing>();
        stats = GetComponent<UnitStats>();
        visual = transform.Find("Visual");
        if (visual != null) visualRest = visual.localPosition;
    }

    private void OnDisable()
    {
        if (footprint != null) footprint.Airborne = false;
    }

    // 몸을 차지한 칸들 가운데에 둔다 (이동 연출 중이 아닐 때). 스폰(PlaceAtCell)이 칸 가운데에 둔 것도 여기서 맞춘다
    private void LateUpdate()
    {
        if (animating || enemy == null || enemy.MovementGrid == null) return;
        Vector3 center = footprint.CenterWorld(enemy.MovementGrid, enemy.CurrentCell);
        center.z = transform.position.z;
        transform.position = center;
    }

    private SlimePuddles Puddles
    {
        get
        {
            SlimePuddles puddles = SlimePuddles.Ensure(enemy.MovementGrid);
            puddles.Configure(puddleRounds, puddleDodgePenalty);
            return puddles;
        }
    }

    // ===== 턴 =====

    public override IEnumerator TakeTurn()
    {
        if (slamCooldownLeft > 0) slamCooldownLeft--;
        if (dashCooldownLeft > 0) dashCooldownLeft--;
        SlimeUnderBody();   // 제자리에 있어도 몸 밑 점액이 마르지 않게

        PlayerController player = enemy.Player;
        if (player == null || enemy.MovementGrid == null) yield break;

        if (pending == Pending.Slam)
        {
            yield return SlamLand(player);
            yield break;
        }
        if (pending == Pending.Dash)
        {
            yield return Dash(player);
            yield break;
        }

        // 3연속 돌진 중인데 예고가 없는 경우(예고할 줄이 막혔던 등): 이번 턴에 다시 겨눠 예고한다
        if (dashesLeft > 0)
        {
            yield return DashWindUp(Aim(enemy.CurrentCell, player.CurrentCell));
            yield break;
        }

        if (!enemy.IsHostile) yield break;
        bool rooted = RootedStatus.IsRooted(enemy);
        int distance = footprint.DistanceTo(player.CurrentCell);

        if (!rooted && slamCooldownLeft <= 0 && distance >= slamMinDistance && distance <= slamMaxDistance &&
            Random.value < slamChance && TryLandingAnchor(player.CurrentCell, out Vector3Int landing))
        {
            yield return SlamTakeOff(landing);
            yield break;
        }

        if (!rooted && dashCooldownLeft <= 0 && distance >= dashMinDistance && distance <= dashMaxDistance &&
            Random.value < dashChance)
        {
            Vector3Int direction = Aim(enemy.CurrentCell, player.CurrentCell);
            if (CanStep(enemy.CurrentCell + direction, player.CurrentCell, true))
            {
                dashesLeft = dashCount;
                dashCooldownLeft = dashCooldownTurns + 1;
                yield return DashWindUp(direction);
                yield break;
            }
        }

        if (!rooted)
            yield return Crawl(player, stepsPerTurn);
    }

    public override void TakeHiddenTurn()
    {
        if (slamCooldownLeft > 0) slamCooldownLeft--;
        if (dashCooldownLeft > 0) dashCooldownLeft--;

        // 화면 밖에서는 예고 공격을 하지 않는다. 떠 있었으면 제자리에 내려온다
        pending = Pending.None;
        dashesLeft = 0;
        footprint.Airborne = false;
        ResetVisual();
        EnemyTelegraph.Clear(enemy.Memory);

        PlayerController player = enemy.Player;
        if (player == null || !enemy.IsHostile || RootedStatus.IsRooted(enemy)) return;
        for (int i = 0; i < stepsPerTurn; i++)
        {
            if (!TryNextStep(player.CurrentCell, out Vector3Int direction)) break;
            Vector3Int next = enemy.CurrentCell + direction;
            if (footprint.Covers(next, player.CurrentCell)) break;   // 안 보일 때는 부딪히지 않는다
            MoveAnchor(next);
        }
    }

    // ===== 이동 (부딪히면 피해 + 밀침) =====

    private IEnumerator Crawl(PlayerController player, int steps)
    {
        for (int i = 0; i < steps; i++)
        {
            if (enemy.IsDead || player == null) yield break;
            if (!TryNextStep(player.CurrentCell, out Vector3Int direction)) yield break;
            Vector3Int next = enemy.CurrentCell + direction;

            if (footprint.Covers(next, player.CurrentCell))
            {
                // 피했어도(회피·0 피해) 몸은 그대로 밀고 들어온다. 피해만 없다
                yield return Ram(player, direction, contactDamageScale, pushOnDodge: true);
                yield break;   // 부딪히면 이번 턴 이동은 끝
            }

            yield return StepTo(next, stepDuration);
        }
    }

    // 플레이어 쪽으로 한 칸 들어가며 피해를 주고, 맞았으면 밀쳐 낸 뒤 그 칸으로 들어간다. 들어갔으면 true
    // pushOnDodge: 피해를 피해도(회피·0 피해) 몸에 부딪혀 밀려나는 경우. 기어가며 부딪히기와 돌진 모두 켠다
    // dealDamage: 끄면 피해 없이 밀기만 한다 (돌진 중 두 번째 이후로 부딪힐 때)
    private IEnumerator Ram(PlayerController player, Vector3Int direction, float damageScale, bool[] entered = null, bool pushOnDodge = false, bool dealDamage = true, bool ordinaryAttack = true)
    {
        if (facing != null) facing.FaceDirection(direction);
        Vector3Int next = enemy.CurrentCell + direction;
        int applied = dealDamage ? DamagePlayer(player, damageScale, ordinaryAttack, AbyssEnemyAbility.SlimeDash) : 0;
        if (enemy.IsDead || player == null || (player.TryGetComponent(out UnitStats playerStats) && playerStats.IsDead)) yield break;
        if (applied <= 0 && !pushOnDodge) yield break;   // pushOnDodge가 꺼져 있으면 피했을 때 밀지 않고 멈춘다

        if (!TryPushCell(player, next, direction, out Vector3Int pushTo)) yield break;   // 밀 곳이 없으면 그 자리에 멈춘다
        player.CancelAutoMovement();
        StartCoroutine(SlidePlayer(player, pushTo));
        yield return StepTo(next, stepDuration * 0.8f);
        if (entered != null && entered.Length > 0) entered[0] = true;
    }

    private int DamagePlayer(PlayerController player, float damageScale, bool ordinaryAttack = false, AbyssEnemyAbility ability = AbyssEnemyAbility.SlimeSlam)
    {
        if (player == null || stats == null || !player.TryGetComponent(out UnitStats playerStats) || playerStats.IsDead)
            return 0;
        GameSfx.PlayFrom(SfxId.SlimeAttack, enemy);
        int applied;
        if (ordinaryAttack)
        {
            float accuracy = AbyssEnemyCombatStats.MeleeAccuracy(stats) - AthleticsOffBalance.ConsumePenalty(enemy);
            applied = playerStats.ApplyCombatResult(CombatSystem.ResolveEnemyAttack(stats, playerStats,
                stats.Attack * damageScale, accuracy: accuracy));
        }
        else applied = playerStats.ApplyCombatResult(AbyssEnemyAbilityCombat.Resolve(stats, playerStats, stats.Attack * damageScale, ability));
        if (Application.isPlaying)
        {
            UnitImpactFeedback.Report(enemy, playerStats, null, applied, true);
            if (applied > 0) EnemyController.SpawnEffect(hitEffect, transform.position, player.transform.position, Color.white);
        }
        return applied;
    }

    // 몸이 newAnchor로 들어갈 때 플레이어를 밀어낼 칸. 밀린 방향 → 양옆 대각선 → 옆 순서로, 새 몸 밖의 빈 칸
    private bool TryPushCell(PlayerController player, Vector3Int newAnchor, Vector3Int direction, out Vector3Int cell)
    {
        Vector3Int from = player.CurrentCell;
        var tries = new List<Vector3Int> { direction };
        foreach (Vector3Int d in Directions)
            if (d != direction && Vector3.Dot(d, direction) > 0) tries.Add(d);
        foreach (Vector3Int d in Directions)
            if (!tries.Contains(d) && Vector3.Dot(d, direction) == 0) tries.Add(d);

        foreach (Vector3Int d in tries)
        {
            cell = from + d;
            if (!footprint.Covers(newAnchor, cell) && player.IsWalkableCell(cell) && EnemyController.GetEnemyAtCell(cell) == null)
                return true;
        }
        cell = from;
        return false;
    }

    private IEnumerator SlidePlayer(PlayerController player, Vector3Int cell)
    {
        Vector3 start = player.transform.position;
        player.PlaceAtCell(cell);
        Vector3 end = player.transform.position;
        float elapsed = 0f;
        const float duration = 0.16f;
        while (Application.isPlaying && elapsed < duration && player != null)
        {
            elapsed += Time.deltaTime;
            player.transform.position = Vector3.Lerp(start, end, Mathf.SmoothStep(0f, 1f, elapsed / duration));
            yield return null;
        }
        if (player != null) player.transform.position = end;
    }

    // 한 칸 움직이는 연출. 비운 칸에 점액을 남긴다
    private IEnumerator StepTo(Vector3Int next, float duration)
    {
        Vector3Int delta = next - enemy.CurrentCell;
        if (facing != null && delta.x != 0) facing.FaceDirection(delta);
        Vector3 start = transform.position;
        Vector3 end = footprint.CenterWorld(enemy.MovementGrid, next);
        end.z = start.z;
        MoveAnchor(next);

        animating = true;
        float elapsed = 0f;
        while (Application.isPlaying && elapsed < duration)
        {
            if (enemy == null || enemy.IsDead) { animating = false; yield break; }
            elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(elapsed / duration);
            transform.position = Vector3.Lerp(start, end, Mathf.SmoothStep(0f, 1f, progress));
            if (hop != null) hop.SetStepProgress(progress);
            yield return null;
        }
        transform.position = end;
        if (hop != null) hop.Land();
        animating = false;
    }

    // 기준 칸을 옮기고, 비운 칸에 점액을 남긴다 (연출 없음)
    private void MoveAnchor(Vector3Int next)
    {
        Vector3Int before = enemy.CurrentCell;
        Vector3 keep = transform.position;
        enemy.PlaceAtCell(next);
        transform.position = keep;
        SlimePuddles puddles = Puddles;
        foreach (Vector3Int cell in footprint.Cells(before))
            if (!footprint.Covers(next, cell)) puddles.Add(cell);
        SlimeUnderBody();
    }

    // 몸이 차지한 칸에도 점액을 깐다(몸 가장자리 밑으로 점액이 보이고, 떠난 뒤에도 남는다). 공중에 떠 있을 때는 깔지 않는다
    private void SlimeUnderBody()
    {
        if (enemy == null || enemy.IsDead || enemy.MovementGrid == null || footprint.Airborne) return;
        SlimePuddles puddles = Puddles;
        foreach (Vector3Int cell in footprint.Cells(enemy.CurrentCell)) puddles.Add(cell);
    }

    // ===== 길 찾기 (2x2 몸이 들어갈 수 있는 칸만) =====

    // anchor에 몸이 들어갈 수 있는지. allowPlayer면 플레이어 칸도 들어갈 수 있는 것으로 본다(부딪히기)
    private bool CanStep(Vector3Int anchor, Vector3Int playerCell, bool allowPlayer)
    {
        foreach (Vector3Int cell in footprint.Cells(anchor))
        {
            if (!DungeonCellRules.IsWalkable(cell, enemy.Floor, enemy.Walls)) return false;
            EnemyController other = EnemyController.GetEnemyAtCell(cell);
            if (other != null && other != enemy) return false;
            if (!allowPlayer && cell == playerCell) return false;
        }
        return true;
    }

    // 플레이어와 닿는(몸이 플레이어 칸을 덮는) 곳까지 넓이 우선 탐색으로 첫 걸음을 고른다. 못 찾으면 가까워지는 쪽으로
    private bool TryNextStep(Vector3Int playerCell, out Vector3Int direction)
    {
        direction = Vector3Int.zero;
        Vector3Int start = enemy.CurrentCell;
        if (footprint.Covers(start, playerCell)) return false;

        var first = new Dictionary<Vector3Int, Vector3Int> { [start] = Vector3Int.zero };
        var queue = new Queue<Vector3Int>();
        queue.Enqueue(start);
        const int limit = 900;
        while (queue.Count > 0 && first.Count < limit)
        {
            Vector3Int anchor = queue.Dequeue();
            foreach (Vector3Int d in Directions)
            {
                Vector3Int next = anchor + d;
                if (first.ContainsKey(next) || !CanStep(next, playerCell, true)) continue;
                first[next] = anchor == start ? d : first[anchor];
                if (footprint.Covers(next, playerCell))
                {
                    direction = first[next];
                    return true;
                }
                queue.Enqueue(next);
            }
        }

        int best = footprint.DistanceTo(start, playerCell);
        foreach (Vector3Int d in Directions)
        {
            Vector3Int next = start + d;
            int distance = footprint.DistanceTo(next, playerCell);
            if (distance < best && CanStep(next, playerCell, true))
            {
                best = distance;
                direction = d;
            }
        }
        return direction != Vector3Int.zero;
    }

    // 몸 가운데에서 플레이어 쪽 8방향
    private Vector3Int Aim(Vector3Int anchor, Vector3Int playerCell)
    {
        float half = (footprint.Size - 1) * 0.5f;
        float dx = playerCell.x - (anchor.x + half);
        float dy = playerCell.y - (anchor.y + half);
        int sx = Mathf.Abs(dx) < 0.75f ? 0 : (int)Mathf.Sign(dx);
        int sy = Mathf.Abs(dy) < 0.75f ? 0 : (int)Mathf.Sign(dy);
        if (sx == 0 && sy == 0) sx = 1;
        // 한쪽이 훨씬 멀면 곧게 간다
        if (Mathf.Abs(dx) > Mathf.Abs(dy) * 2.5f) sy = 0;
        else if (Mathf.Abs(dy) > Mathf.Abs(dx) * 2.5f) sx = 0;
        return new Vector3Int(sx, sy, 0);
    }

    // ===== 내려찍기 =====

    // 몸이 플레이어 칸을 덮는 내려앉을 자리 (네 가지 중 들어갈 수 있는 곳, 지금 자리에서 가까운 순)
    private bool TryLandingAnchor(Vector3Int playerCell, out Vector3Int anchor)
    {
        anchor = default;
        bool found = false;
        int best = int.MaxValue;
        for (int y = 0; y < footprint.Size; y++)
            for (int x = 0; x < footprint.Size; x++)
            {
                Vector3Int candidate = playerCell - new Vector3Int(x, y, 0);
                if (!CanStep(candidate, playerCell, true)) continue;
                int distance = EnemyController.GridDistance(candidate, enemy.CurrentCell);
                if (distance < best)
                {
                    best = distance;
                    anchor = candidate;
                    found = true;
                }
            }
        return found;
    }

    private IEnumerator SlamTakeOff(Vector3Int landing)
    {
        EnemyMemory memory = enemy.Memory;
        EnemyTelegraph.Begin(memory, EnemyWindUp.WingDive);
        for (int y = -1; y <= footprint.Size; y++)
            for (int x = -1; x <= footprint.Size; x++)
                EnemyTelegraph.AddIfWalkable(enemy, landing + new Vector3Int(x, y, 0));
        pending = Pending.Slam;
        slamCooldownLeft = slamCooldownTurns + 1;

        GameSfx.PlayFrom(SfxId.Telegraph, enemy);
        // 웅크렸다가 위로 솟구쳐 사라진다
        yield return Squash(0.85f, 0.12f);
        if (Application.isPlaying)
        {
            float elapsed = 0f;
            const float duration = 0.35f;
            while (elapsed < duration && visual != null)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                visual.localPosition = RestPosition + Vector3.up * (airHeight * t * t);
                yield return null;
            }
        }
        if (visual != null) visual.localPosition = RestPosition + Vector3.up * airHeight;

        // 공중에 있는 동안에는 어느 칸에도 없다 (맞지 않고 막지 않는다). 그림자만 내려앉을 자리에 보인다
        footprint.Airborne = true;
        enemy.PlaceAtCell(landing);
        Vector3 center = footprint.CenterWorld(enemy.MovementGrid, landing);
        center.z = transform.position.z;
        transform.position = center;
    }

    private IEnumerator SlamLand(PlayerController player)
    {
        pending = Pending.None;
        EnemyMemory memory = enemy.Memory;
        var area = new List<Vector3Int>(memory.TelegraphCells);

        // 위에서 떨어진다
        if (Application.isPlaying && visual != null)
        {
            float elapsed = 0f;
            const float duration = 0.2f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                visual.localPosition = RestPosition + Vector3.up * (airHeight * (1f - t * t));
                yield return null;
            }
        }
        ResetVisual();
        footprint.Airborne = false;
        if (hop != null) hop.Land();

        GameSfx.PlayFrom(SfxId.BoxBreak, enemy);
        CameraFollow follow = FindAnyObjectByType<CameraFollow>();
        if (follow != null) follow.Shake(0.16f, 0.35f);
        if (Application.isPlaying && enemy.MovementGrid != null)
        {
            EnemyController.SpawnEffect(landEffect, transform.position, transform.position, Color.white);
            foreach (Vector3Int cell in area)
                if (!footprint.Covers(cell))
                    EnemyController.SpawnEffect(landEffect, transform.position, enemy.MovementGrid.GetCellCenterWorld(cell), Color.white);
        }

        // 튄 점액: 몸 둘레와 몸 밑
        SlimePuddles puddles = Puddles;
        foreach (Vector3Int cell in area)
            if (!footprint.Covers(cell)) puddles.Add(cell);
        SlimeUnderBody();

        // 몸 아래에 있던 다른 적은 밀어낸다
        foreach (Vector3Int cell in footprint.Cells(enemy.CurrentCell))
        {
            foreach (EnemyController other in EnemyController.AllEnemies.ToArray())
                if (other != null && other != enemy && other.CurrentCell == cell)
                    yield return other.PushAway(enemy.CurrentCell);
        }

        if (player != null && area.Contains(player.CurrentCell))
        {
            int applied = DamagePlayer(player, slamDamageScale);
            if (footprint.Covers(player.CurrentCell))
                PushOut(player);   // 피했어도 몸 아래에는 있을 수 없다
            else if (applied > 0 && TryPushCell(player, enemy.CurrentCell, Aim(enemy.CurrentCell, player.CurrentCell), out Vector3Int pushTo))
                StartCoroutine(SlidePlayer(player, pushTo));
        }
        else if (player != null && footprint.Covers(player.CurrentCell))
            PushOut(player);

        EnemyTelegraph.Clear(memory);
        yield return Squash(1.15f, 0.12f);
    }

    // 몸 아래의 플레이어를 가장 가까운 빈 칸으로
    private void PushOut(PlayerController player)
    {
        player.CancelAutoMovement();
        for (int radius = 1; radius <= 3; radius++)
            for (int y = -radius; y <= footprint.Size - 1 + radius; y++)
                for (int x = -radius; x <= footprint.Size - 1 + radius; x++)
                {
                    Vector3Int cell = enemy.CurrentCell + new Vector3Int(x, y, 0);
                    if (footprint.Covers(cell) || EnemyController.GridDistance(cell, player.CurrentCell) > radius) continue;
                    if (!player.IsWalkableCell(cell) || EnemyController.GetEnemyAtCell(cell) != null) continue;
                    StartCoroutine(SlidePlayer(player, cell));
                    return;
                }
    }

    // ===== 3연속 돌진 =====

    private IEnumerator DashWindUp(Vector3Int direction)
    {
        dashDirection = direction;
        pending = Pending.Dash;
        MarkDashLine(enemy.CurrentCell, direction);
        if (facing != null && direction.x != 0) facing.FaceDirection(direction);
        GameSfx.PlayFrom(SfxId.Telegraph, enemy);
        yield return Squash(0.8f, 0.2f);
    }

    private void MarkDashLine(Vector3Int anchor, Vector3Int direction)
    {
        EnemyTelegraph.Begin(enemy.Memory, EnemyWindUp.Charge);
        Vector3Int at = anchor;
        for (int i = 0; i < dashCells; i++)
        {
            at += direction;
            foreach (Vector3Int cell in footprint.Cells(at))
                if (!footprint.Covers(anchor, cell) && !EnemyTelegraph.Contains(enemy.Memory, cell))
                    EnemyTelegraph.AddIfWalkable(enemy, cell);
        }
    }

    // 예고한 줄로 한 번 돌진한다. 남은 돌진이 있으면 끝나자마자 다시 겨눠 다음 줄을 예고한다
    private IEnumerator Dash(PlayerController player)
    {
        pending = Pending.None;
        dashesLeft = Mathf.Max(0, dashesLeft - 1);
        // 쿨다운은 마지막 돌진이 끝난 뒤부터 센다
        if (dashesLeft == 0) dashCooldownLeft = dashCooldownTurns + 1;
        Vector3Int direction = dashDirection;
        EnemyTelegraph.Clear(enemy.Memory);
        if (player == null || enemy.IsDead) yield break;

        GameSfx.PlayFrom(SfxId.Charge, enemy);
        bool hit = false;
        var struck = new HashSet<EnemyController>();
        for (int step = 0; step < dashCells; step++)
        {
            Vector3Int next = enemy.CurrentCell + direction;
            if (!CanStandOnFloor(next)) break;

            // 앞을 막은 다른 몬스터: 피해를 주고 돌진 방향으로 밀어낸다. 밀리지 않으면 여기서 멈춘다
            List<EnemyController> blockers = OthersIn(next);
            if (blockers.Count > 0)
            {
                foreach (EnemyController other in blockers)
                {
                    if (struck.Add(other)) DamageEnemy(other, dashDamageScale);
                    if (!other.IsDead) yield return Shove(other, next, direction);
                }
                if (OthersIn(next).Count > 0) break;
            }

            // 플레이어와 부딪혀도(맞든 피하든) 돌진은 끝까지 간다. 피해는 처음 부딪힐 때 한 번만 주고,
            // 그 뒤로는 밀고 가기만 한다. 플레이어를 밀 곳이 없을 때(벽 등)만 멈춘다
            if (footprint.Covers(next, player.CurrentCell))
            {
                bool[] entered = { false };
                yield return Ram(player, direction, dashDamageScale, entered, pushOnDodge: true, dealDamage: !hit, ordinaryAttack: false);
                hit = true;
                if (!entered[0]) break;
                continue;
            }
            yield return StepTo(next, stepDuration * 0.45f);
        }
        if (hop != null) hop.Land();

        if (dashesLeft > 0 && !enemy.IsDead && player != null)
        {
            if (Application.isPlaying) yield return new WaitForSeconds(0.15f);
            yield return DashWindUp(Aim(enemy.CurrentCell, player.CurrentCell));
        }
    }

    // 벽·바닥만 본다 (다른 몬스터와 플레이어는 따로 처리)
    private bool CanStandOnFloor(Vector3Int anchor)
    {
        foreach (Vector3Int cell in footprint.Cells(anchor))
            if (!DungeonCellRules.IsWalkable(cell, enemy.Floor, enemy.Walls)) return false;
        return true;
    }

    // 몸이 anchor에 들어갈 때 겹치는 살아 있는 다른 몬스터
    private List<EnemyController> OthersIn(Vector3Int anchor)
    {
        var others = new List<EnemyController>();
        foreach (Vector3Int cell in footprint.Cells(anchor))
        {
            EnemyController other = EnemyController.GetEnemyAtCell(cell);
            if (other != null && other != enemy && !other.IsDead && !others.Contains(other)) others.Add(other);
        }
        return others;
    }

    private void DamageEnemy(EnemyController other, float damageScale)
    {
        if (other == null || stats == null || !other.TryGetComponent(out UnitStats otherStats) || otherStats.IsDead) return;
        int applied = otherStats.ApplyCombatResult(AbyssEnemyAbilityCombat.Resolve(stats, otherStats, stats.Attack * damageScale, AbyssEnemyAbility.SlimeDash));
        if (Application.isPlaying)
        {
            UnitImpactFeedback.Report(enemy, otherStats, null, applied, true);
            EnemyController.SpawnEffect(hitEffect, transform.position, other.transform.position, Color.white);
        }
    }

    // 다른 몬스터를 돌진 방향(막히면 양옆 대각선, 옆) 빈 칸으로 한 칸 밀어낸다. 밀치기 면역(보스 등)이면 밀지 않는다
    private IEnumerator Shove(EnemyController other, Vector3Int newAnchor, Vector3Int direction)
    {
        if (other.ResistsKnockback || other.MovementGrid == null) yield break;
        Vector3Int from = other.CurrentCell;
        var tries = new List<Vector3Int> { direction };
        foreach (Vector3Int d in Directions)
            if (d != direction && Vector3.Dot(d, direction) > 0) tries.Add(d);
        foreach (Vector3Int d in Directions)
            if (!tries.Contains(d) && Vector3.Dot(d, direction) == 0) tries.Add(d);

        PlayerController player = enemy.Player;
        foreach (Vector3Int d in tries)
        {
            Vector3Int cell = from + d;
            if (footprint.Covers(newAnchor, cell) || !other.CanMoveTo(cell)) continue;
            if (player != null && cell == player.CurrentCell) continue;

            Vector3 start = other.transform.position;
            other.PlaceAtCell(cell);
            Vector3 end = other.transform.position;
            float elapsed = 0f;
            const float duration = 0.12f;
            while (Application.isPlaying && elapsed < duration && other != null)
            {
                elapsed += Time.deltaTime;
                other.transform.position = Vector3.Lerp(start, end, Mathf.SmoothStep(0f, 1f, elapsed / duration));
                yield return null;
            }
            if (other != null) other.transform.position = end;
            yield break;
        }
    }

    // ===== 그림 =====

    private Vector3 RestPosition => hop != null ? hop.VisualPosition : visualRest;

    private void ResetVisual()
    {
        if (visual != null) visual.localPosition = RestPosition;
    }

    // 잠깐 납작해졌다(또는 늘어났다) 돌아온다. Visual의 크기를 직접 바꾸고 원래대로 돌린다
    private IEnumerator Squash(float heightRatio, float duration)
    {
        if (!Application.isPlaying || visual == null) yield break;
        Vector3 baseScale = TryGetComponent(out UnitSquash squash) ? squash.VisualRestScale : visual.localScale;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Sin(Mathf.Clamp01(elapsed / duration) * Mathf.PI);
            float h = Mathf.Lerp(1f, heightRatio, t);
            visual.localScale = new Vector3(baseScale.x / Mathf.Sqrt(h), baseScale.y * h, baseScale.z);
            yield return null;
        }
        visual.localScale = baseScale;
    }
}

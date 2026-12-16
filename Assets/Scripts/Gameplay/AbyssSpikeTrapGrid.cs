using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Tilemaps;

// Four one-shot dungeon traps without prefab dependencies.
// Retains the existing component type and serialized spike fields so DungeonTest keeps its setup.
[DisallowMultipleComponent]
public class AbyssSpikeTrapGrid : MonoBehaviour
{
    private enum TrapKind { Spike, Fire, Poison, Signal }

    [Header("Dungeon")]
    [SerializeField] private DungeonBuilder builder;

    [Header("Spike frames: idle, reveal, active, recover")]
    [SerializeField] private Sprite[] frames = new Sprite[4];
    [Header("Fire frames: idle, reveal, active, recover")]
    [SerializeField] private Sprite[] fireFrames = new Sprite[4];
    [Header("Poison frames: idle, reveal, active, recover")]
    [SerializeField] private Sprite[] poisonFrames = new Sprite[4];

    [Header("Poison gas overlay (transparent sprite, no floor tile)")]
    [SerializeField] private Sprite poisonGasSprite;
    [SerializeField, Range(0.1f, 1f)] private float poisonGasOpacity = 0.72f;
    [Header("Signal frames: idle, reveal, active, recover")]
    [SerializeField] private Sprite[] signalFrames = new Sprite[4];

    [Header("Visibility & animation")]
    [SerializeField, Range(0.04f, 0.5f)] private float frameSeconds = 0.12f;
    [SerializeField] private bool hiddenUntilTriggered = true;

    [Header("Traps per dungeon")]
    [SerializeField, Min(0)] private int trapsPerDungeon = 5; // Existing spike count, retained for scene compatibility.
    [SerializeField, Min(0)] private int fireTrapsPerDungeon = 3;
    [SerializeField, Min(0)] private int poisonTrapsPerDungeon = 3;
    [SerializeField, Min(0)] private int signalTrapsPerDungeon = 2;

    [Header("One-shot effects")]
    [SerializeField, Min(1)] private int damage = 5; // Existing spike damage.
    [SerializeField, Min(1)] private int fireDamage = 8;
    [SerializeField, Min(0)] private int poisonInitialDamage = 2;
    [SerializeField, Min(1)] private int poisonDamagePerRound = 2;
    [SerializeField, Min(1)] private int poisonRounds = 3;

    [Header("Poison cloud: center -> 3x3 -> 13-cell diamond")]
    [Tooltip("How many complete player rounds the gas stays after reaching its full 13-cell diamond. Default: 3.")]
    [SerializeField, Min(1)] private int poisonCloudFullRounds = 3;
    [SerializeField, Min(1)] private int signalNoiseRadius = 10;
    [SerializeField] private bool affectEnemies = true;
    [SerializeField] private bool placeOneNearStart = true;

    private sealed class TrapState
    {
        public TrapKind Kind;
        public Vector3Int Cell;
        public SpriteRenderer Visual;
        public bool Consumed;
        public bool Discovered;
        public bool Playing;
        public int FrameIndex;
        public float FrameElapsed;

        // Only poison traps use these fields. -1 = not triggered, -2 = expired.
        public int GasStage = -1;
        public int GasActivationRound;
        public readonly HashSet<Vector3Int> GasCells = new HashSet<Vector3Int>();
        public readonly Dictionary<Vector3Int, SpriteRenderer> GasViews = new Dictionary<Vector3Int, SpriteRenderer>();
        public readonly HashSet<UnitStats> GasExposedUnits = new HashSet<UnitStats>();
    }

    private sealed class PoisonState
    {
        public int RemainingRounds;
        public int AppliedRound;
    }

    private static readonly Vector3Int[] Directions =
    {
        Vector3Int.up, Vector3Int.down, Vector3Int.left, Vector3Int.right
    };

    private readonly List<TrapState> traps = new List<TrapState>();
    private readonly Dictionary<UnitStats, PoisonState> poisoned = new Dictionary<UnitStats, PoisonState>();

    // 독 함정 중독의 남은 라운드 (HUD 상태 아이콘이 읽기만 한다). 중독이 아니면 0
    public int PoisonRoundsLeft(UnitStats unit) =>
        unit != null && poisoned.TryGetValue(unit, out PoisonState state) ? Mathf.Max(0, state.RemainingRounds) : 0;
    private DungeonMap currentMap;
    private PlayerController player;
    private TurnManager turns;
    private bool debugReveal;
    private int roundNumber;
    private int triggeredCount;

    public int TrapCount => traps.Count;
    public int TriggeredCount => triggeredCount;

    // Explicit per-cell hazard processing for multi-tile Athletics movement.
    public void AthleticsTriggerPlayerAtCell(Vector3Int cell, UnitStats victim)
    {
        if (victim == null || victim.IsDead) return;
        if (player == null) player = victim.GetComponent<PlayerController>();
        foreach (TrapState trap in traps)
        {
            if (victim.IsDead) break;
            if (trap.Cell == cell && !trap.Consumed) Trigger(trap, victim);
            if (trap.Kind == TrapKind.Poison && trap.GasStage >= 0 &&
                trap.GasCells.Contains(cell)) ExposeToGas(trap, victim);
        }
    }

    // Searching reveals existing traps without triggering or disarming them.
    public int RevealNearbyTraps(PlayerController searcher, int radius)
    {
        if (searcher == null || radius < 0) return 0;
        int found = 0;
        foreach (TrapState trap in traps)
        {
            Vector3Int offset = trap.Cell - searcher.CurrentCell;
            if (trap.Consumed || trap.Discovered || Mathf.Max(Mathf.Abs(offset.x), Mathf.Abs(offset.y)) > radius ||
                !searcher.HasFireLineOfSight(searcher.CurrentCell, trap.Cell))
                continue;
            trap.Discovered = true;
            RefreshVisual(trap);
            searcher.PlayTrapDiscoveryEffect(trap.Cell);
            found++;
        }
        return found;
    }

    // True once this dungeon's traps have been placed (used by DungeonTrapTutorial).
    public bool HasBuiltTraps => currentMap != null && builder != null && ReferenceEquals(currentMap, builder.CurrentMap);

    public bool HasTrapAt(Vector3Int cell)
    {
        return traps.Exists(trap => trap.Cell == cell);
    }

    // Tutorial: adds one extra hidden spike trap on a chosen cell. Returns false if the cell already has a trap.
    public bool AddTutorialSpikeTrap(Vector3Int cell)
    {
        if (!HasBuiltTraps || HasTrapAt(cell) || !HasAllArt()) return false;
        AddTrap(TrapKind.Spike, cell);
        return true;
    }

    // Tutorial: fires the trap on this cell for a unit that is not driven by EnemyController
    // (the demo monster), using the normal one-shot trap effect.
    public void TriggerTrapAt(Vector3Int cell, UnitStats victim)
    {
        foreach (TrapState trap in traps)
            if (trap.Cell == cell && !trap.Consumed) Trigger(trap, victim);
    }

    private void Update()
    {
        if (builder == null) builder = FindAnyObjectByType<DungeonBuilder>();
        DungeonMap map = builder != null ? builder.CurrentMap : null;
        if (!ReferenceEquals(map, currentMap))
        {
            ClearTraps();
            currentMap = map;
            if (currentMap != null) BuildTraps();
        }

        if (turns != TurnManager.Instance)
        {
            if (turns != null)
            {
                turns.UnitTurnStarted -= OnUnitTurnStarted;
                turns.RoundCompleted -= OnRoundCompleted;
            }
            turns = TurnManager.Instance;
            if (turns != null)
            {
                turns.UnitTurnStarted += OnUnitTurnStarted;
                turns.RoundCompleted += OnRoundCompleted;
            }
        }

        if (Keyboard.current != null && Keyboard.current.f6Key.wasPressedThisFrame)
        {
            debugReveal = !debugReveal;
            foreach (TrapState trap in traps) RefreshVisual(trap);
            Debug.Log("TRAPS_DEBUG_REVEAL: " + (debugReveal ? "ON" : "OFF"), this);
        }

        if (currentMap == null || traps.Count == 0) return;
        if (player == null) player = FindAnyObjectByType<PlayerController>();

        foreach (TrapState trap in traps)
        {
            // Consumed traps NEVER trigger again, even if another unit steps on them.
            if (!trap.Consumed)
            {
                UnitStats victim = GetEnteringUnit(trap.Cell);
                if (victim != null) Trigger(trap, victim);
            }
            // Gas is an area hazard, not just a damaging tile. It can poison a unit
            // entering any affected cell at any time during the cloud lifetime.
            if (trap.Kind == TrapKind.Poison && trap.GasStage >= 0)
                ApplyGasExposure(trap);
            AdvanceAnimation(trap, Time.deltaTime);
        }
    }

    private UnitStats GetEnteringUnit(Vector3Int cell)
    {
        // The player's logical cell changes before the movement animation finishes.
        if (player != null && player.isActiveAndEnabled && !player.IsActing && player.CurrentCell == cell)
        {
            UnitStats playerStats = player.GetComponent<UnitStats>();
            if (playerStats != null && !playerStats.IsDead) return playerStats;
        }

        if (!affectEnemies || builder == null || builder.Floor == null) return null;
        foreach (EnemyController enemy in EnemyController.AllEnemies)
        {
            if (enemy == null || !enemy.isActiveAndEnabled || enemy.IsDead || enemy.CurrentCell != cell)
                continue;
            UnitStats enemyStats = enemy.GetComponent<UnitStats>();
            if (enemyStats == null || enemyStats.IsDead) continue;
            Vector3 center = builder.Floor.GetCellCenterWorld(cell);
            if ((enemy.transform.position - center).sqrMagnitude < 0.04f)
                return enemyStats;
        }
        return null;
    }

    private void Trigger(TrapState trap, UnitStats victim)
    {
        if (victim == null || victim.IsDead || trap.Consumed) return;
        string victimName = victim.name;
        bool victimIsPlayer = player != null && victim.gameObject == player.gameObject;
        trap.Consumed = true; // Mark FIRST so death events/re-entrant callbacks cannot retrigger it.
        triggeredCount++;
        trap.Playing = true;
        trap.FrameIndex = 1;
        trap.FrameElapsed = 0f;
        RefreshVisual(trap);

        int dealt = 0;
        string notice;
        switch (trap.Kind)
        {
            case TrapKind.Spike:
                GameSfx.PlayFrom(SfxId.TrapSpike, victim);
                dealt = victim.ApplyCalculatedDamage(Mathf.Max(1, damage));
                notice = "SPIKE TRAP! -" + dealt + " HP (disarmed)";
                break;
            case TrapKind.Fire:
                GameSfx.PlayFrom(SfxId.TrapFire, victim);
                dealt = victim.ApplyCalculatedDamage(Mathf.Max(1, fireDamage));
                notice = "FIRE TRAP! -" + dealt + " HP (disarmed)";
                break;
            case TrapKind.Poison:
                GameSfx.PlayFrom(SfxId.TrapPoison, victim);
                // Trap fires ONCE; its gas continues expanding across later turns.
                trap.GasActivationRound = roundNumber;
                ChangeGasStage(trap, 0);  // 1 central cell, immediately.
                dealt = ExposeToGas(trap, victim);
                notice = "POISON GAS! -" + dealt + " HP (cloud expanding)";
                break;
            default:
                GameSfx.PlayFrom(SfxId.TrapAlarm, victim);
                // Use the existing no-chain noise investigation behavior.
                EnemyDirector.Instance.ReportNoise(trap.Cell, Mathf.Max(1, signalNoiseRadius));
                notice = "ALARM TRAP! Nearby enemies heard the noise (disarmed)";
                break;
        }

        // Poison exposure shows its own HUD notice, including after expansion.
        if (victimIsPlayer && trap.Kind != TrapKind.Poison)
            Abyss.UI.AbyssHUD.Notify(notice);
        Debug.Log("TRAP_TRIGGERED: " + trap.Kind + ", cell=" + trap.Cell +
                  ", target=" + victimName + ", damage=" + dealt + ", ONESHOT=YES", this);
        if (trap.Kind == TrapKind.Spike)
            Debug.Log("SPIKE_TRAP_TRIGGERED: " + trap.Cell + ", damage=" + dealt, this);
    }

    private void ApplyPoison(UnitStats victim)
    {
        if (poisoned.TryGetValue(victim, out PoisonState existing))
            existing.RemainingRounds = Mathf.Max(existing.RemainingRounds, poisonRounds);
        else
            poisoned[victim] = new PoisonState { RemainingRounds = poisonRounds, AppliedRound = roundNumber };
        Debug.Log("TRAP_POISON_APPLIED: " + victim.name + ", rounds=" + poisonRounds, this);
    }

    private void OnRoundCompleted()
    {
        roundNumber++;
        foreach (TrapState trap in traps)
        {
            if (trap.Kind != TrapKind.Poison || trap.GasStage < 0) continue;

            int age = roundNumber - trap.GasActivationRound;
            // End after the full diamond has persisted for the configured rounds.
            // age 0: center; age 1: 3x3; age 2: full 13-cell diamond;
            // default age 5: expire (3 completed rounds after age 2).
            if (age >= 2 + Mathf.Max(1, poisonCloudFullRounds))
            {
                ExpireGas(trap);
                continue;
            }

            int nextStage = age >= 2 ? 2 : age >= 1 ? 1 : 0;
            if (nextStage != trap.GasStage)
                ChangeGasStage(trap, nextStage);
        }
    }

    // Geometry: center -> full 3x3 (9 cells) -> 3x3 + four cardinal
    // endpoints at distance 2 (13 cells). No corner extensions.
    private static bool InGasShape(Vector3Int delta, int stage)
    {
        int x = Mathf.Abs(delta.x);
        int y = Mathf.Abs(delta.y);
        if (stage == 0) return x == 0 && y == 0;
        if (x <= 1 && y <= 1) return true;
        return stage >= 2 && ((x == 2 && y == 0) || (x == 0 && y == 2));
    }

    // BFS through cardinal neighbors within the current shape. This prevents
    // gas from jumping diagonally across a blocked corner or through a wall.
    private HashSet<Vector3Int> GasReachableCells(Vector3Int center, int stage)
    {
        HashSet<Vector3Int> found = new HashSet<Vector3Int>();
        if (builder == null || builder.Floor == null || builder.Walls == null)
            return found;
        if (!DungeonCellRules.IsWalkable(center, builder.Floor, builder.Walls))
            return found;

        Queue<Vector3Int> queue = new Queue<Vector3Int>();
        found.Add(center);
        queue.Enqueue(center);
        while (queue.Count != 0)
        {
            Vector3Int cell = queue.Dequeue();
            foreach (Vector3Int direction in Directions)
            {
                Vector3Int next = cell + direction;
                if (found.Contains(next) || !InGasShape(next - center, stage) ||
                    !DungeonCellRules.IsWalkable(next, builder.Floor, builder.Walls))
                    continue;
                found.Add(next);
                queue.Enqueue(next);
            }
        }
        return found;
    }

    private void ChangeGasStage(TrapState trap, int stage)
    {
        HashSet<Vector3Int> cells = GasReachableCells(trap.Cell, stage);

        // New cells get cloud-only art; don't stamp another stone floor trap.
        foreach (Vector3Int cell in cells)
        {
            if (trap.GasViews.ContainsKey(cell)) continue;
            GameObject cloud = new GameObject("PoisonGas_" + trap.Cell.x + "_" + trap.Cell.y + "_" + cell.x + "_" + cell.y);
            cloud.transform.SetParent(transform, false);
            cloud.transform.position = builder.Floor.GetCellCenterWorld(cell);
            SpriteRenderer renderer = cloud.AddComponent<SpriteRenderer>();
            renderer.sortingLayerID = trap.Visual != null ? trap.Visual.sortingLayerID : 0;
            renderer.sortingOrder = trap.Visual != null ? trap.Visual.sortingOrder + 1 : 3;
            renderer.sprite = poisonGasSprite != null ? poisonGasSprite : poisonFrames[2];
            renderer.color = new Color(1f, 1f, 1f, poisonGasOpacity);
            trap.GasViews.Add(cell, renderer);
        }
        trap.GasCells.Clear();
        foreach (Vector3Int cell in cells) trap.GasCells.Add(cell);
        trap.GasStage = stage;
        RefreshVisual(trap);
        // Exposure runs in Update, after TurnManager finishes its round.
        // Doing damage in RoundCompleted could overwrite GameOver state.
        Debug.Log("POISON_GAS_STAGE: " + stage + ", cells=" + cells.Count +
                  ", center=" + trap.Cell + ", remainingFullRounds=" +
                  poisonCloudFullRounds, this);
    }

    private void ApplyGasExposure(TrapState trap)
    {
        if (trap.GasStage < 0 || trap.GasCells.Count == 0) return;
        if (player == null) player = FindAnyObjectByType<PlayerController>();

        if (player != null && player.isActiveAndEnabled && !player.IsActing &&
            trap.GasCells.Contains(player.CurrentCell))
        {
            UnitStats stats = player.GetComponent<UnitStats>();
            ExposeToGas(trap, stats);
        }

        if (!affectEnemies) return;
        foreach (EnemyController enemy in EnemyController.AllEnemies)
        {
            if (enemy == null || !enemy.isActiveAndEnabled || enemy.IsDead ||
                !trap.GasCells.Contains(enemy.CurrentCell)) continue;

            // Avoid poisoning an enemy mid-animation before it reaches the cell.
            Vector3 center = builder.Floor.GetCellCenterWorld(enemy.CurrentCell);
            if ((enemy.transform.position - center).sqrMagnitude > 0.04f) continue;
            ExposeToGas(trap, enemy.GetComponent<UnitStats>());
        }
    }

    // Every unit may be poisoned only once by a particular cloud, even if it
    // remains standing in it. Separate poison traps may poison separately.
    private int ExposeToGas(TrapState trap, UnitStats unit)
    {
        if (unit == null || unit.IsDead || trap.GasStage < 0 ||
            !trap.GasCells.Contains(UnitCell(unit)) ||
            !trap.GasExposedUnits.Add(unit)) return 0;

        int dealt = unit.ApplyCalculatedDamage(Mathf.Max(0, poisonInitialDamage));
        if (unit != null && !unit.IsDead) ApplyPoison(unit);
        Debug.Log("POISON_GAS_EXPOSURE: " + unit.name + ", cell=" + UnitCell(unit) +
                  ", damage=" + dealt + ", stage=" + trap.GasStage, this);
        if (player != null && unit.gameObject == player.gameObject)
            Abyss.UI.AbyssHUD.Notify("Poison gas! -" + dealt + " HP");
        return dealt;
    }

    private static Vector3Int UnitCell(UnitStats unit)
    {
        if (unit != null && unit.TryGetComponent(out PlayerController playerUnit))
            return playerUnit.CurrentCell;
        if (unit != null && unit.TryGetComponent(out EnemyController enemyUnit))
            return enemyUnit.CurrentCell;
        return new Vector3Int(int.MinValue, int.MinValue, 0);
    }

    private void ExpireGas(TrapState trap)
    {
        foreach (SpriteRenderer renderer in trap.GasViews.Values)
            if (renderer != null) Destroy(renderer.gameObject);
        trap.GasViews.Clear();
        trap.GasCells.Clear();
        trap.GasExposedUnits.Clear();
        trap.GasStage = -2;
        trap.Playing = false;
        trap.FrameIndex = 0;
        RefreshVisual(trap);
        Debug.Log("POISON_GAS_EXPIRED: " + trap.Cell +
                  ", fullyExpandedRounds=" + Mathf.Max(1, poisonCloudFullRounds), this);
    }

    // TurnManager invokes this before the unit acts and checks GameOver afterwards.
    private void OnUnitTurnStarted(UnitStats unit, Vector3Int cell)
    {
        if (unit == null || !poisoned.TryGetValue(unit, out PoisonState status)) return;
        if (unit.IsDead)
        {
            poisoned.Remove(unit);
            return;
        }
        // Avoid ticking on the same round as the trap triggered.
        if (roundNumber <= status.AppliedRound) return;

        int dealt = unit.ApplyCalculatedDamage(Mathf.Max(1, poisonDamagePerRound));
        status.RemainingRounds--;
        Debug.Log("TRAP_POISON_TICK: " + unit.name + ", damage=" + dealt +
                  ", remaining=" + status.RemainingRounds, this);
        if (player != null && unit.gameObject == player.gameObject)
            Abyss.UI.AbyssHUD.Notify("Poison: -" + dealt + " HP (" + status.RemainingRounds + " turns left)");
        if (unit == null || unit.IsDead || status.RemainingRounds <= 0)
            poisoned.Remove(unit);
    }

    private Sprite[] ArtFor(TrapKind kind)
    {
        switch (kind)
        {
            case TrapKind.Fire: return fireFrames;
            case TrapKind.Poison: return poisonFrames;
            case TrapKind.Signal: return signalFrames;
            default: return frames;
        }
    }

    private void AdvanceAnimation(TrapState trap, float dt)
    {
        if (!trap.Playing) return;
        trap.FrameElapsed += dt;
        if (trap.FrameElapsed < frameSeconds) return;
        trap.FrameElapsed -= frameSeconds;
        trap.FrameIndex++;
        if (trap.FrameIndex >= 4)
        {
            trap.FrameIndex = 0;
            trap.Playing = false;
        }
        RefreshVisual(trap);
    }

    private void RefreshVisual(TrapState trap)
    {
        if (trap.Visual == null) return;
        bool visible = trap.Playing || !hiddenUntilTriggered || trap.Consumed || trap.Discovered || debugReveal;
        trap.Visual.enabled = visible;
        if (!visible) return;
        Sprite[] art = ArtFor(trap.Kind);
        int visibleFrame = trap.Kind == TrapKind.Poison && trap.GasStage >= 0 && !trap.Playing
            ? 2 : trap.Discovered && !trap.Consumed && !trap.Playing ? 1 : trap.FrameIndex;
        if (art != null && art.Length > visibleFrame && art[visibleFrame] != null)
            trap.Visual.sprite = art[visibleFrame];
        // Active poison vent remains lit until the last cloud dissipates.
        bool liveGas = trap.Kind == TrapKind.Poison && trap.GasStage >= 0;
        trap.Visual.color = trap.Consumed && !trap.Playing && !liveGas
            ? new Color(0.68f, 0.72f, 0.76f, 1f)
            : debugReveal && !trap.Consumed && !trap.Playing
                ? new Color(1f, 1f, 1f, 0.68f) : Color.white;
    }

    private bool HasAllArt()
    {
        foreach (TrapKind kind in (TrapKind[])Enum.GetValues(typeof(TrapKind)))
        {
            Sprite[] art = ArtFor(kind);
            if (art == null || art.Length != 4 || Array.Exists(art, sprite => sprite == null))
            {
                Debug.LogError("TRAP_ART_MISSING: " + kind + " needs four frames. Re-run AbyssRPG > Traps > 5 - Install All One-Shot Traps.", this);
                return false;
            }
        }
        return true;
    }

    private void BuildTraps()
    {
        if (builder == null || builder.CurrentMap == null || builder.Floor == null || builder.Walls == null)
            return;
        if (!HasAllArt()) return;

        Tilemap floor = builder.Floor;
        Tilemap walls = builder.Walls;
        Vector3Int start = builder.StartCell;
        HashSet<Vector3Int> reachable = Reachable(start, floor, walls);
        List<Vector3Int> nearby = new List<Vector3Int>();
        List<Vector3Int> candidates = new List<Vector3Int>();

        foreach (DungeonRoom room in currentMap.Rooms)
        {
            if (room.Type != RoomType.Start && room.Type != RoomType.Normal && room.Type != RoomType.Branch)
                continue;
            for (int y = room.Bounds.yMin + 1; y < room.Bounds.yMax - 1; y++)
                for (int x = room.Bounds.xMin + 1; x < room.Bounds.xMax - 1; x++)
                {
                    Vector3Int cell = new Vector3Int(x, y, 0);
                    if (cell == start || !reachable.Contains(cell) || !DungeonCellRules.IsWalkable(cell, floor, walls))
                        continue;
                    if (IsNearEnemySpawn(cell, 1)) continue;
                    int distance = Mathf.Abs(cell.x - start.x) + Mathf.Abs(cell.y - start.y);
                    if (room.Type == RoomType.Start)
                    {
                        if (placeOneNearStart && distance >= 2 && distance <= 5) nearby.Add(cell);
                    }
                    else candidates.Add(cell);
                }
        }

        System.Random rng = new System.Random(unchecked(currentMap.Seed ^ 0x35ABD13));
        Shuffle(nearby, rng);
        Shuffle(candidates, rng);
        HashSet<Vector3Int> occupied = new HashSet<Vector3Int>();
        int[] counts = new int[4];
        if (trapsPerDungeon > 0 && nearby.Count > 0 && TryTake(nearby, occupied, 0, out Vector3Int first))
        {
            AddTrap(TrapKind.Spike, first);
            counts[0]++;
        }
        TrapKind[] order = { TrapKind.Spike, TrapKind.Fire, TrapKind.Poison, TrapKind.Signal };
        int[] requested = { trapsPerDungeon, fireTrapsPerDungeon, poisonTrapsPerDungeon, signalTrapsPerDungeon };
        for (int kind = 0; kind < order.Length; kind++)
        {
            while (counts[kind] < requested[kind])
            {
                if (!TryTake(candidates, occupied, 2, out Vector3Int selected) &&
                    !TryTake(candidates, occupied, 0, out selected))
                    break;
                AddTrap(order[kind], selected);
                counts[kind]++;
            }
        }
        Debug.Log("TRAPS_SPAWNED: Spike=" + counts[0] + ", Fire=" + counts[1] +
                  ", Poison=" + counts[2] + ", Signal=" + counts[3] +
                  ", Total=" + traps.Count + ", seed=" + currentMap.Seed, this);
        Debug.Log("SPIKE_TRAPS_SPAWNED: " + counts[0] + " (one-shot grid)", this);
    }

    private static bool TryTake(List<Vector3Int> source, HashSet<Vector3Int> occupied,
        int spacing, out Vector3Int selected)
    {
        for (int i = 0; i < source.Count; i++)
        {
            Vector3Int cell = source[i];
            if (occupied.Contains(cell)) continue;
            bool tooClose = false;
            foreach (Vector3Int previous in occupied)
            {
                if (Mathf.Abs(previous.x - cell.x) + Mathf.Abs(previous.y - cell.y) <= spacing)
                {
                    tooClose = true;
                    break;
                }
            }
            if (tooClose) continue;
            selected = cell;
            occupied.Add(cell);
            source.RemoveAt(i);
            return true;
        }
        selected = default;
        return false;
    }

    private void AddTrap(TrapKind kind, Vector3Int cell)
    {
        GameObject visual = new GameObject(kind + "Trap_" + cell.x + "_" + cell.y);
        visual.transform.SetParent(transform, false);
        visual.transform.position = builder.Floor.GetCellCenterWorld(cell);
        SpriteRenderer renderer = visual.AddComponent<SpriteRenderer>();
        TilemapRenderer tileRenderer = builder.Floor.GetComponent<TilemapRenderer>();
        if (tileRenderer != null)
        {
            renderer.sortingLayerID = tileRenderer.sortingLayerID;
            renderer.sortingOrder = tileRenderer.sortingOrder + 2;
        }
        TrapState trap = new TrapState { Cell = cell, Kind = kind, Visual = renderer };
        traps.Add(trap);
        RefreshVisual(trap);
    }

    private bool IsNearEnemySpawn(Vector3Int cell, int radius)
    {
        foreach (SpawnPoint spawn in currentMap.SpawnPoints)
            if (Mathf.Abs(spawn.Cell.x - cell.x) <= radius &&
                Mathf.Abs(spawn.Cell.y - cell.y) <= radius)
                return true;
        return false;
    }

    private static HashSet<Vector3Int> Reachable(Vector3Int start, Tilemap floor, Tilemap walls)
    {
        HashSet<Vector3Int> seen = new HashSet<Vector3Int>();
        if (!DungeonCellRules.IsWalkable(start, floor, walls)) return seen;
        Queue<Vector3Int> queue = new Queue<Vector3Int>();
        queue.Enqueue(start);
        seen.Add(start);
        while (queue.Count > 0)
        {
            Vector3Int cell = queue.Dequeue();
            foreach (Vector3Int direction in Directions)
            {
                Vector3Int next = cell + direction;
                if (seen.Add(next))
                {
                    if (DungeonCellRules.IsWalkable(next, floor, walls)) queue.Enqueue(next);
                    else seen.Remove(next);
                }
            }
        }
        return seen;
    }

    private static void Shuffle(List<Vector3Int> cells, System.Random rng)
    {
        for (int i = cells.Count - 1; i > 0; i--)
        {
            int index = rng.Next(i + 1);
            Vector3Int value = cells[i];
            cells[i] = cells[index];
            cells[index] = value;
        }
    }

    private void ClearTraps()
    {
        foreach (TrapState trap in traps)
        {
            foreach (SpriteRenderer renderer in trap.GasViews.Values)
                if (renderer != null) Destroy(renderer.gameObject);
            trap.GasViews.Clear();
            if (trap.Visual != null) Destroy(trap.Visual.gameObject);
        }
        traps.Clear();
        poisoned.Clear();
        triggeredCount = 0;
        roundNumber = 0;
        player = null;
    }

    private void OnDisable()
    {
        if (turns != null)
        {
            turns.UnitTurnStarted -= OnUnitTurnStarted;
            turns.RoundCompleted -= OnRoundCompleted;
        }
        turns = null;
        if (Application.isPlaying) ClearTraps();
        currentMap = null;
    }
}

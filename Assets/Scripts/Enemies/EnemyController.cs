using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

public enum EnemyAlertState
{
    Unaware,
    Hostile,
    Searching,
    Investigating
}

public enum EnemyCombatStyle
{
    Melee,
    Ranged
}

// 적의 "몸체": 위치·스탯·이동/공격 애니메이션을 담당한다.
// 무엇을 할지는 규칙 기반 AI(EnemyBrain + IEnemyRule)가 정하고, 이 클래스는 그 행동을 실행만 한다.
//   턴 흐름: EnemyPerception.BeginTurn(인식 갱신) → EnemyBrain.Decide(규칙으로 행동 결정) → 실행
//   플레이어에게 보이는 적은 애니메이션으로(TakeTurn), 안 보이는 적은 즉시(TakeHiddenTurn) 실행한다.
public class EnemyController : MonoBehaviour
{
    [SerializeField] private Grid grid;
    [SerializeField] private Tilemap walls;
    [SerializeField] private Tilemap floor;
    private SpriteRenderer[] spriteRenderers;
    [SerializeField] private bool knockbackImmune;
    [SerializeField] private bool isBoss;
    [Tooltip("Attackable target without enemy AI turns.")]
    [SerializeField] private bool passiveTrainingTarget;
    public bool IsPassiveTrainingTarget => passiveTrainingTarget;
    public bool IsBoss => isBoss || TryGetComponent<BossRageSettings>(out _);
    public bool CanShadowSwap => !IsDead && !knockbackImmune && !TryGetComponent<BossRageSettings>(out _);
    // 밀쳐내기 저항 (knockbackImmune 또는 보스 분노 설정). 스킬 밀쳐내기·체술 발차기가 같은 규칙을 쓴다
    public bool ResistsKnockback => knockbackImmune || TryGetComponent<BossRageSettings>(out _);

    [Header("AI")]
    [Tooltip("행동 규칙 순서. 비워두면 전투 방식(근접/원거리)에 맞는 기본 규칙을 쓴다")]
    [SerializeField] private EnemyRuleSet ruleSet;
    [Tooltip("전투 중 후보별 점수와 고른 행동을 Console에 출력한다 (디버그용)")]
    [SerializeField] private bool logCombatScores;
    [Tooltip("전투 점수의 상황 배율 수치. 비우면 상황과 상관없이 기본 확률 그대로(1단계 동작)")]
    [SerializeField] private CombatSituationTuning situationTuning;

    [Header("Detection")]
    [SerializeField, Min(1)] private int detectionRange = 6;
    [Tooltip("인식 범위 바깥으로 이만큼은 플레이어를 어렴풋이 보고 의심한다 (칸). 0이면 의심하지 않는다")]
    [SerializeField, Min(0)] private int suspicionExtraRange = 2;
    [SerializeField] private EnemyAlertState alertState = EnemyAlertState.Unaware;

    [Header("Combat Style")]
    [SerializeField] private EnemyCombatStyle combatStyle = EnemyCombatStyle.Melee;
    [SerializeField, Min(1)] private int meleeAttackRange = 1;
    [SerializeField, Min(1)] private int rangedAttackRange = 4;
    [SerializeField, Min(1)] private int preferredRangedDistance = 3;
    [SerializeField, Range(0f, 55f)] private float rangedBaseAccuracy = 50f;
    [SerializeField, Range(0f, 50f)] private float closeRangeAccuracyPenalty = 30f;
    [SerializeField, Min(1)] private int retreatDistance = 1;
    [SerializeField, Min(1)] private int retreatCooldownTurns = 3;
    // Retreat is a choice rather than a guaranteed response to adjacency.
    [SerializeField, Range(0f, 1f)] private float retreatChance = 0.35f;
    // Limit escapes during the entire encounter, not based on spawn coordinates.
    [SerializeField, Range(0, 5)] private int maxRetreatsPerEncounter = 2;
    [SerializeField, Min(0.05f)] private float arrowTravelTime = 0.25f;

    [Header("Search")]
    [SerializeField, Range(3, 4)] private int minSearchTurns = 3;
    [SerializeField, Range(3, 4)] private int maxSearchTurns = 4;
    [SerializeField, Min(1)] private int searchRadius = 2;

    [Header("Patrol (before detecting the player)")]
    [SerializeField] private bool enablePatrol = true;
    [SerializeField, Min(1)] private int patrolRadius = 3;
    [SerializeField, Range(0f, 1f)] private float patrolMoveChance = 0.7f;

    [Header("Combat Timing")]
    [SerializeField] private float attackImpactDelay = 0.25f;
    [SerializeField] private float attackRecoveryDelay = 0.5f;
    [Tooltip("여러 번 때리는 공격(쌍검 등)의 타격 사이 간격 (초)")]
    [SerializeField, Min(0f)] private float multiHitInterval = 0.15f;
    [Tooltip("돌진할 때 한 칸 이동 시간 = 이동 시간(moveDuration) × 이 값")]
    [SerializeField, Range(0.1f, 1f)] private float chargeStepScale = 0.5f;

    [Header("Movement")]
    [SerializeField] private float moveDuration = 0.15f;
    [Tooltip("다른 적을 돌아갈 때 최단 거리보다 더 걸어도 되는 칸 수. 넘으면 돌아가지 않고 뒤에 줄을 선다")]
    [SerializeField, Min(0)] private int maxDetourSteps = 4;

    private static readonly Vector3Int[] PatrolDirections =
    {
        Vector3Int.up, Vector3Int.down,
        Vector3Int.left, Vector3Int.right
    };

    public static List<EnemyController> AllEnemies { get; } = new();

    public EnemyAlertState AlertState => alertState;
    public bool IsHostile => !passiveTrainingTarget && alertState == EnemyAlertState.Hostile;
    public EnemyCombatStyle CombatStyle => combatStyle;
    public Vector3Int CurrentCell { get; private set; }

    // ── AI가 읽는 값 ──────────────────────────────────────────
    public EnemyMemory Memory { get; } = new();
    public EnemyPack Pack { get; private set; }
    public PlayerController Player => player;
    public Grid MovementGrid => grid;
    public Tilemap Floor => floor;
    public Tilemap Walls => walls;
    public int DetectionRange => detectionRange;
    public int SuspicionExtraRange => suspicionExtraRange;
    public int RangedAttackRange => rangedAttackRange;
    public int PreferredRangedDistance => preferredRangedDistance;
    public int RetreatDistance => retreatDistance;
    public int RetreatCooldownTurns => retreatCooldownTurns;
    public float RetreatChance => retreatChance;
    public int MaxRetreatsPerEncounter => maxRetreatsPerEncounter;
    public int MinSearchTurns => minSearchTurns;
    public int MaxSearchTurns => maxSearchTurns;
    public int SearchRadius => searchRadius;
    public bool EnablePatrol => enablePatrol;
    public int PatrolRadius => patrolRadius;
    public float PatrolMoveChance => patrolMoveChance;
    public int MaxDetourSteps => maxDetourSteps;
    public bool LogCombatScores => logCombatScores;
    public CombatSituationTuning SituationTuning => situationTuning;

    // 자기 HP 비율 (0~1). UnitStats가 없으면 1
    public float HealthRatio => Stats != null && Stats.MaxHealth > 0
        ? (float)Stats.CurrentHealth / Stats.MaxHealth
        : 1f;

    // 플레이어 UnitStats. 처음 필요할 때 한 번만 찾아 둔다 (턴마다 GetComponent 하지 않음)
    public UnitStats PlayerStats
    {
        get
        {
            if (cachedPlayerStats == null && player != null)
                player.TryGetComponent(out cachedPlayerStats);
            return cachedPlayerStats;
        }
    }

    // 조사 위치를 받아 움직일 수 있는 적인지. 순찰을 끈 적(보스 등)은 자리를 지킨다.
    public bool CanInvestigate => enablePatrol && Brain.HasRule<InvestigateRule>();
    public bool CanReturnHome => Brain.HasRule<InvestigateRule>();

    // 안개에 가려지지 않아 플레이어에게 보이는 상태인지
    public bool IsRevealed => spriteRenderers == null || spriteRenderers.Length == 0 ||
                              spriteRenderers[0] == null || spriteRenderers[0].enabled;

    public bool IsDead => Stats != null && Stats.IsDead;

    // 상하좌우. 순찰·수색·후퇴 후보를 이 순서로 모은다.
    public static IReadOnlyList<Vector3Int> CardinalDirections => PatrolDirections;

    // CardinalDirections와 같은 순서의 배열. 배열 foreach는 열거자를 만들지 않으므로 매 결정마다 도는 AI 코드는 이것을 쓴다
    // (IReadOnlyList를 foreach하면 박싱된 열거자가 매번 할당된다). 값을 바꾸지 않는다.
    public static readonly Vector3Int[] CardinalDirectionArray =
    {
        Vector3Int.up, Vector3Int.down,
        Vector3Int.left, Vector3Int.right
    };

    private PlayerController player;
    private UnitStats unitStats;
    private UnitFacing unitFacing;
    private UnitAttackEffects attackEffects;
    private UnitAttackMotion attackMotion;
    private UnitHop hop;
    private EnemyBrain brain;
    private UnitStats cachedPlayerStats;

    private EnemyBrain Brain => brain ??= EnemyRules.CreateBrain(ruleSet, combatStyle);

    // 설정 컴포넌트(GuardSettings 등) 캐시. 규칙은 공유 인스턴스라 값을 못 가지므로 적 쪽에 둔다.
    private readonly Dictionary<System.Type, Component> settingsCache = new(4);

    // 이 적의 설정 컴포넌트를 찾는다. 처음 찾은 결과만 기억해 두고 다음부터는 사전에서 바로 돌려준다
    // (TryGetComponent는 에디터에서 호출마다 할당이 잡혀 매 결정마다 부르지 않는다).
    // 못 찾은 결과는 기억하지 않는다: 나중에 AddComponent한 설정도 찾을 수 있게. 캐시한 컴포넌트가 파괴되면 다시 찾는다.
    public bool TryGetSettings<T>(out T settings) where T : Component
    {
        if (settingsCache.TryGetValue(typeof(T), out Component cached) && cached != null)
        {
            settings = (T)cached;
            return true;
        }

        if (TryGetComponent(out settings))
        {
            settingsCache[typeof(T)] = settings;
            return true;
        }

        return false;
    }

    // 자기 UnitStats. Start 전에 불려도(다른 적의 턴, EditMode 테스트) 한 번 찾아 둔다
    private UnitStats Stats
    {
        get
        {
            if (unitStats == null)
                TryGetComponent(out unitStats);
            return unitStats;
        }
    }

    public void Initialize(Grid newGrid, Tilemap newWalls, Tilemap newFloor, PlayerController newPlayer)
    {
        grid = newGrid;
        walls = newWalls;
        floor = newFloor;
        player = newPlayer;
        cachedPlayerStats = null;
    }

    public void PlaceAtCell(Vector3Int cell)
    {
        if (grid == null)
            return;

        FinishDeferredMove(this);
        SetCurrentCell(cell);
        Memory.PatrolOrigin = cell;
        transform.position = grid.GetCellCenterWorld(CurrentCell);
    }

    // Called by EntitySpawner so archers work without changing every prefab manually.
    public void ConfigureCombatStyle(EnemyCombatStyle style)
    {
        combatStyle = style;
        brain = null;

        if (style == EnemyCombatStyle.Ranged)
            detectionRange = Mathf.Max(detectionRange, rangedAttackRange + 1);
    }

    // 무리에 들어간다. 순찰 기준점은 무리가 함께 쓴다.
    public void JoinPack(EnemyPack pack, Vector3Int origin)
    {
        Pack = pack;
        Memory.PatrolOrigin = origin;
        pack.Add(this);
    }

    // 보스방 부하용: 보스는 아니지만(기절 면역·보스 체력바 없음) 순찰하지 않고 방을 지킨다
    public void ConfigureAsArenaGuard()
    {
        enablePatrol = false;
        detectionRange = Mathf.Max(detectionRange, 8);
    }

    public void ConfigureAsBoss()
    {
        isBoss = true;
        knockbackImmune = true;
        enablePatrol = false;
        detectionRange = Mathf.Max(detectionRange, 8);
    }

    public void SetAlertState(EnemyAlertState state)
    {
        if (passiveTrainingTarget)
        {
            alertState = EnemyAlertState.Unaware;
            return;
        }

        if(state==EnemyAlertState.Hostile && EnemyPerception.ReleaseSmokeAggro(this))return;
        alertState = state;
    }

    private void OnEnable()
    {
        if (!AllEnemies.Contains(this))
            AllEnemies.Add(this);

        // 칸 색인에 넣는다 (아직 칸을 받지 않았으면 기존처럼 (0,0,0)에서 잡힌다)
        LinkToCell(CurrentCell);
    }

    // 칸 색인에서는 빼지 않는다: 비활성화된 적을 누가 목록에 직접 다시 넣어도 기존처럼 찾을 수 있게,
    // 목록 소속은 조회할 때 확인한다. 색인에서는 파괴될 때(OnDestroy) 뺀다.
    private void OnDisable()
    {
        AllEnemies.Remove(this);
    }

    private void Start()
    {
        spriteRenderers = GetComponentsInChildren<SpriteRenderer>();

        if (player == null)
            player = FindFirstObjectByType<PlayerController>();

        unitStats = GetComponent<UnitStats>();
        if (unitStats != null)
            unitStats.Died += OnDied;
        unitFacing = GetComponent<UnitFacing>();
        attackEffects = GetComponent<UnitAttackEffects>();
        attackMotion = GetComponent<UnitAttackMotion>();
        hop = GetComponent<UnitHop>();

        if (grid != null)
        {
            SetCurrentCell(grid.WorldToCell(transform.position));
            if (Memory.PatrolOrigin == Vector3Int.zero)
                Memory.PatrolOrigin = CurrentCell;
            transform.position = grid.GetCellCenterWorld(CurrentCell);
        }
    }

    // 죽으면 예고와 표시 칸을 지운다
    private void OnDied()
    {
        EnemyTelegraph.Clear(Memory);
        PlayStats.AddKill(IsBoss);   // 엔딩의 플레이 기록
    }

    private void OnDestroy()
    {
        if (unitStats != null)
            unitStats.Died -= OnDied;

        UnlinkFromCell();
    }

    // ── 턴 ───────────────────────────────────────────────────

    // 플레이어에게 보이는 적: 규칙으로 정한 행동을 애니메이션과 함께 실행한다.
    public IEnumerator TakeTurn()
    {
        if (!CanTakeTurn())
            yield break;

        EnemyPerception.BeginTurn(this);

        // 자기 방식으로 턴을 진행하는 특수 적 (EnemyTurnOverride, 예: 슬라임 군주)
        if (TryGetSettings(out EnemyTurnOverride custom))
        {
            yield return custom.TakeTurn();
            yield break;
        }

        // 쿨다운 감소(BeginTurn) 뒤에 풀어야 쿨다운 턴 수만큼 실제로 다시 방어하지 않는다
        if (Memory.IsGuarding)
            EndGuard();

        if (TryStagger())
            yield break;

        // 그림자 교대 미끼(ShadowDecoy)가 근처에 있으면 이번 턴은 플레이어 대신 미끼를 쫓아가 공격한다(보스는 제외)
        ShadowDecoy decoy = Memory.PendingWindUp == EnemyWindUp.WingDive ? null : ShadowDecoy.TargetFor(this);
        if (decoy != null)
        {
            yield return LuredTurn(decoy);
            yield break;
        }

        var turnContext = new EnemyContext(this, isVisible: true);
        EnemyAction action;
        // Resolve a committed dive before the ordinary movement/combat priorities.
        if (Memory.PendingWindUp == EnemyWindUp.WingDive && new WingDiveRule().TryDecide(turnContext, out EnemyAction diveAction))
            action = diveAction;
        else
            action = Brain.Decide(turnContext);

        // 호환용 확인: 얼어 있으면 이동하지 않는다. 동결 턴은 TurnManager가 이 함수보다 먼저 통째로 넘긴다
        if (action.Type == EnemyActionType.Move && FrostedGround.HoldsInPlace(this, CurrentCell))
            action = EnemyAction.Wait(action.RecheckDetection);
        action = HoldIfRooted(action);

        // 안쪽 동작은 StartCoroutine 없이 이 코루틴 안에서 이어서 돌린다(yield return X()).
        // 안쪽 코루틴의 주인이 이 적이면, 트랩·독가스로 이 적이 도중에 파괴될 때 안쪽이 멈추고
        // 이것을 기다리는 TurnManager의 적 턴도 끝나지 않는다. 대신 각 단계에서 IsGone을 보고 끝낸다.
        switch (action.Type)
        {
            case EnemyActionType.Move:
                if (DeferMoves)
                    DeferMove(action.TargetCell - CurrentCell);
                else
                    yield return TryMove(action.TargetCell - CurrentCell);
                break;
            case EnemyActionType.MeleeAttack:
                yield return AttackPlayer(action.HitCount, action.DamageScale, specialMelee: action.SpecialMelee);
                break;
            case EnemyActionType.RangedAttack:
                yield return ShootPlayer();
                break;
            case EnemyActionType.Guard:
                BeginGuard();
                yield return new WaitForSeconds(attackRecoveryDelay);
                break;
            case EnemyActionType.WindUp:
                if (unitFacing != null)
                    unitFacing.FaceDirection(action.TargetCell - CurrentCell);
                if (Memory.PendingWindUp == EnemyWindUp.Charge && TryGetSettings(out BossSkillMotion chargeMotion))
                    chargeMotion.BeginChargeWindUp(action.TargetCell - CurrentCell);
                else if (Memory.PendingWindUp == EnemyWindUp.HeavyPunch && TryGetSettings(out BossSkillMotion punchMotion))
                    punchMotion.BeginHeavyPunchCharge(Memory.HeavyPunchStage, Memory.HeavyPunchTarget);
                else if (Memory.PendingWindUp == EnemyWindUp.Rockfall && TryGetSettings(out RockfallSettings rockfall) &&
                         rockfall.BossMotion && TryGetSettings(out BossSkillMotion stompMotion))
                    stompMotion.BeginRockfallWindUp();
                else if (Memory.PendingWindUp == EnemyWindUp.Fireball && SkillMotionDrawsSpell(out BossSkillMotion spikeMotion))
                    spikeMotion.BeginSpikeWindUp(action.TargetCell);
                else if (Memory.PendingWindUp == EnemyWindUp.GroundRift && SkillMotionDrawsSpell(out BossSkillMotion bladeMotion))
                    bladeMotion.BeginBladeWindUp(Memory.GroundRiftDirection);
                if (attackEffects != null && !SkillMotionDrawsSpell(out _) && (Memory.PendingWindUp == EnemyWindUp.Fireball ||
                    Memory.PendingWindUp == EnemyWindUp.Lightning || Memory.PendingWindUp == EnemyWindUp.LifeDrain ||
                    Memory.PendingWindUp == EnemyWindUp.PoisonCloud))
                    attackEffects.PlayWeaponOverhead(WeaponFamily.Staff, action.TargetCell - CurrentCell);
                GameSfx.PlayFrom(SfxId.Telegraph, this);
                yield return new WaitForSeconds(attackRecoveryDelay);
                break;
            case EnemyActionType.Charge:
                GameSfx.PlayFrom(SfxId.Charge, this);
                yield return ChargeTo(action.TargetCell, action.HitCount, action.DamageScale);
                break;
            case EnemyActionType.HeavyPunch:
                yield return HeavyPunch(action.TargetCell, action.HitCount, action.DamageScale);
                break;
            case EnemyActionType.Summon:
                GameSfx.PlayFrom(SfxId.Summon, this);
                ExecuteSummon();
                yield return new WaitForSeconds(attackRecoveryDelay);
                break;
            case EnemyActionType.LifeDrain:
                if (attackEffects != null)
                    attackEffects.PlayWeaponOverhead(WeaponFamily.Staff, player.CurrentCell - CurrentCell);
                GameSfx.PlayFrom(SfxId.LifeDrain, this);
                ExecuteLifeDrain(action.DamageScale);
                yield return new WaitForSeconds(attackRecoveryDelay);
                break;
            case EnemyActionType.SpellHit:
                if (unitFacing != null)
                    unitFacing.FaceDirection(player.CurrentCell - CurrentCell);
                if (attackEffects != null && !SkillMotionDrawsSpell(out _))
                {
                    Vector3Int direction = player.CurrentCell - CurrentCell;
                    if (action.Ability == AbyssEnemyAbility.TailSweep)
                        attackEffects.PlaySwordAttack(direction);
                    else
                        attackEffects.PlayWeaponOverhead(WeaponFamily.Staff, direction);
                }
                GameSfx.PlayFrom(SfxId.StaffCast, this);
                if (spellMissileInFlight)
                    yield return WaitForSpellMissile();   // 불덩이가 떨어진 뒤 피해
                if (SpellHitLeadTime > 0f)
                {
                    yield return new WaitForSeconds(SpellHitLeadTime);   // 보스 낙석: 바위가 플레이어 칸에 닿는 순간 피해
                    SpellHitLeadTime = 0f;
                }
                if (IsGone)
                    yield break;
                PresentationCombatSettings.FinishSpell(this, ExecuteSpellHit(action.DamageScale, action.Ability));
                yield return new WaitForSeconds(attackRecoveryDelay);
                break;
            case EnemyActionType.PackHeal:
                ExecutePackHeal();
                yield return new WaitForSeconds(attackRecoveryDelay);
                break;
        }

        if (IsGone)
            yield break;

        // 빗나간 화염구도 불덩이가 떨어질 때까지 다음 유닛이 움직이지 않게 한다 (날아가는 중이 아니면 아무 일도 없음)
        if (spellMissileInFlight)
            yield return WaitForSpellMissile();

        if (IsGone)
            yield break;

        if (action.RecheckDetection)
            EnemyPerception.UpdateDetection(this);
    }

    // 이 적이 파괴됐거나 죽었으면 참. 순서가 중요하다: 파괴된 뒤 IsDead(Stats)를 읽으면 TryGetComponent에서 예외가 난다.
    // this == null은 Unity의 파괴 판정, IsDead는 같은 프레임에 죽어서 아직 Destroy 전인 경우를 잡는다.
    private bool IsGone => this == null || IsDead;

    // 플레이어에게 안 보이는 적: 애니메이션 없이 같은 규칙으로 한 턴을 진행한다.
    // 규칙(HoldWhenHidden)이 화면 밖 공격을 막고, 여기서도 이동 외의 행동은 실행하지 않는다.
    public void TakeHiddenTurn()
    {
        if (!CanTakeTurn())
            return;

        EnemyPerception.BeginTurn(this);

        // 자기 방식으로 턴을 진행하는 특수 적 (EnemyTurnOverride)
        if (TryGetSettings(out EnemyTurnOverride custom))
        {
            custom.TakeHiddenTurn();
            return;
        }

        if (Memory.IsGuarding)
            EndGuard();

        // 화면 밖에서는 예고 공격을 하지 않는다 (쿨다운은 유지)
        EnemyTelegraph.Clear(Memory);

        if (TryStagger())
            return;

        // 화면 밖: 미끼 쪽으로 걷기만 한다(화면 밖 공격은 하지 않는 규칙과 같다)
        ShadowDecoy hiddenDecoy = ShadowDecoy.TargetFor(this);
        if (hiddenDecoy != null)
        {
            if (EnemyController.GridDistance(CurrentCell, hiddenDecoy.Enemy.CurrentCell) > 1 && CanStepFreely() &&
                TryStepToward(hiddenDecoy.Enemy.CurrentCell, out Vector3Int hiddenStep))
                MoveInstant(hiddenStep);
            return;
        }

        EnemyAction action = Brain.Decide(new EnemyContext(this, isVisible: false));

        // 호환용 확인: 얼어 있으면 이동하지 않는다. 동결 턴은 TurnManager가 이 함수보다 먼저 통째로 넘긴다
        if (action.Type == EnemyActionType.Move && FrostedGround.HoldsInPlace(this, CurrentCell))
            action = EnemyAction.Wait(action.RecheckDetection);
        action = HoldIfRooted(action);

        if (action.Type == EnemyActionType.Move)
            MoveInstant(action.TargetCell);

        if (action.RecheckDetection)
            EnemyPerception.UpdateDetection(this);
    }

    // ── 그림자 교대 미끼 (ShadowDecoy) ─────────────────────────────
    // 붙어 있으면(대각선 포함) 근접 공격, 원거리 적은 사거리·사선이 되면 쏘고, 아니면 미끼 쪽으로 한 칸 걷는다.
    // 피해는 기본 공격과 같은 공격력으로 미끼의 UnitStats.TakeDamage(방어 적용)에 준다. 특수 기술은 쓰지 않는다.
    private IEnumerator LuredTurn(ShadowDecoy decoy)
    {
        // 준비하던 예고 공격은 미끼에 정신이 팔려 취소된다(예고 칸이 남지 않게)
        EnemyTelegraph.Clear(Memory);
        Vector3Int target = decoy.Enemy.CurrentCell;
        int distance = GridDistance(CurrentCell, target);
        bool ranged = combatStyle == EnemyCombatStyle.Ranged && distance > 1 && distance <= rangedAttackRange && HasClearShot(CurrentCell, target);
        if (CanBasicMeleeAttack(target) || ranged)
        {
            yield return StrikeDecoy(decoy.Stats, target, ranged);
            yield break;
        }
        if (CanStepFreely() && TryStepToward(target, out Vector3Int step))
        {
            if (DeferMoves)
                DeferMove(step - CurrentCell);
            else
                yield return TryMove(step - CurrentCell);
        }
        else
            yield return new WaitForSeconds(attackRecoveryDelay * 0.5f);
    }

    private IEnumerator StrikeDecoy(UnitStats target, Vector3Int targetCell, bool ranged)
    {
        Vector3Int direction = targetCell - CurrentCell;
        if (unitFacing != null) unitFacing.FaceDirection(direction);
        if (ranged)
        {
            if (attackEffects != null) attackEffects.PlayWeaponOverhead(WeaponFamily.Bow, direction);
        }
        else
        {
            if (attackEffects != null) attackEffects.PlayEnemyMeleeAttack(direction);
            if (attackMotion != null) attackMotion.PlayMelee(direction);
        }
        yield return new WaitForSeconds(attackImpactDelay);
        if (IsGone) yield break;
        if (target != null && !target.IsDead && unitStats != null)
        {
            float accuracy = AbyssEnemyCombatStats.MeleeAccuracy(unitStats) - AthleticsOffBalance.ConsumePenalty(this);
            target.ApplyCombatResult(CombatSystem.ResolveEnemyAttack(unitStats, target, unitStats.Attack, accuracy: accuracy));
        }
        yield return new WaitForSeconds(attackRecoveryDelay);
    }

    private bool CanStepFreely() => !RootedStatus.IsRooted(this) && !FrostedGround.HoldsInPlace(this, CurrentCell);

    // 미끼 칸까지의 길에서 첫 칸. 길의 마지막 칸은 미끼가 서 있는 칸이라 그 앞까지만 간다
    private bool TryStepToward(Vector3Int target, out Vector3Int next)
    {
        next = CurrentCell;
        if (floor == null || walls == null) return false;
        List<Vector3Int> path = GridPathfinder.FindPath(CurrentCell, target, floor, walls, this);
        if (path == null || path.Count < 2) return false;
        next = path[0];
        return next != CurrentCell && CanMoveTo(next);
    }

    // Pinning Shot 속박(RootedStatus): 이동과 돌진만 기다리기로 바꾼다. 공격·주문·방어 등은 그대로
    public EnemyAction HoldIfRooted(EnemyAction action)
    {
        bool moves = action.Type == EnemyActionType.Move || action.Type == EnemyActionType.Charge;
        return moves && RootedStatus.IsRooted(this) ? EnemyAction.Wait(action.RecheckDetection) : action;
    }

    // 돌진이 빗나간 뒤 허덕이는 턴이면 1을 줄이고 이 턴을 아무것도 하지 않고 끝낸다
    private bool TryStagger()
    {
        if (Memory.StaggerTurnsRemaining <= 0)
            return false;

        Memory.StaggerTurnsRemaining--;
        Debug.Log($"{name} is staggered", this);
        return true;
    }

    private bool CanTakeTurn()
    {
        if (passiveTrainingTarget) return false;

        if (player == null || grid == null || floor == null || walls == null)
            return false;

        return unitStats == null || !unitStats.IsDead;
    }

    // ── 판단에 쓰는 질의 ─────────────────────────────────────

    public static int GridDistance(Vector3Int a, Vector3Int b)
    {
        return Mathf.Max(Mathf.Abs(a.x - b.x), Mathf.Abs(a.y - b.y));
    }

    public bool CanMoveTo(Vector3Int cell)
    {
        if (!DungeonCellRules.IsWalkable(cell, floor, walls))
            return false;

        EnemyController enemy = GetEnemyAtCell(cell);
        if (enemy != null && enemy != this)
            return false;

        if (player != null && cell == player.CurrentCell)
            return false;

        return true;
    }

    public bool CanBasicMeleeAttack(Vector3Int target)
    {
        int distance = GridDistance(CurrentCell, target);
        if (distance == 1)
            return GridVision.HasLineOfSight(CurrentCell, target, walls);
        return distance > 1 && distance <= meleeAttackRange && HasClearShot(CurrentCell, target);
    }

    // Checks both walls AND allied units on the attack trajectory.
    public bool HasClearShot(Vector3Int from, Vector3Int target)
    {
        if (walls == null) return false;
        return GridVision.HasClearTrajectory(from, target, walls, cell =>
        {
            EnemyController blocker = GetEnemyAtCell(cell);
            return blocker != null && blocker != this;
        });
    }

    private float GetRangedHitChance(int distance)
    {
        float chance = AbyssEnemyCombatStats.RangedAccuracy(unitStats, Mathf.Clamp(rangedBaseAccuracy, 0f, 55f));
        if (distance <= 1)
            chance -= closeRangeAccuracyPenalty;
        return Mathf.Clamp(chance - SmokeScreen.EnemyRangedPenalty(this), 0f, AbyssCombatMath.MaxAccuracy);
    }

    // FogOfWar is the authoritative visibility source in DungeonTest.
    // Without FogOfWar, use the same 6-cell distance (+ the player's Keen Eye tiles) + line-of-sight rule.
    public bool IsVisibleToPlayer(FogOfWar fog)
    {
        if (fog != null && fog.isActiveAndEnabled)
            return fog.IsCellVisible(CurrentCell);

        if (player == null || walls == null)
            return false;

        Vector3Int delta = player.CurrentCell - CurrentCell;
        delta.z = 0;
        int attributeVision = player.TryGetComponent(out CharacterAttributes attributes)
            ? CharacterStatCalculator.Calculate(attributes).VisionBonusTiles : 0;
        int range = 6 + attributeVision + SkillCombatEffects.VisionBonus(player);
        return delta.sqrMagnitude <= range * range &&
               GridVision.HasLineOfSight(player.CurrentCell, CurrentCell, walls);
    }

    // ── 행동 실행 ────────────────────────────────────────────

    private void MoveInstant(Vector3Int targetCell)
    {
        FinishDeferredMove(this);
        if (!CanMoveTo(targetCell))
            return;

        Vector3Int direction = targetCell - CurrentCell;
        if (unitFacing != null)
            unitFacing.FaceDirection(direction);

        SetCurrentCell(targetCell);
        Vector3 position = grid.GetCellCenterWorld(targetCell);
        position.z = transform.position.z;
        transform.position = position;
    }

    // 플레이어 스킬의 한 칸 밀쳐내기. AI/순찰 기준점/바라보는 방향은 바꾸지 않는다.
    public IEnumerator PushAway(Vector3Int source)
    {
        FinishDeferredMove(this);
        if (IsDead || ResistsKnockback) yield break;
        Vector3Int direction = WeaponSkillArea.Direction(source, CurrentCell);
        Vector3Int next = CurrentCell + direction;
        if (grid == null || direction == Vector3Int.zero || !CanMoveTo(next)) yield break;
        Vector3 start = transform.position;
        Vector3 end = grid.GetCellCenterWorld(next);
        end.z = start.z;
        SetCurrentCell(next);
        EnemyTelegraph.OnDisplaced(this, direction);
        if (Application.isPlaying)
        {
            float elapsed = 0;
            while (elapsed < .14f)
            {
                elapsed += Time.deltaTime;
                transform.position = Vector3.Lerp(start, end, Mathf.SmoothStep(0, 1, elapsed / .14f));
                yield return null;
            }
        }
        transform.position = end;
    }

    private IEnumerator TryMove(Vector3Int direction)
    {
        return TryMove(direction, moveDuration);
    }

    private IEnumerator TryMove(Vector3Int direction, float duration)
    {
        if (direction == Vector3Int.zero)
            yield break;

        Vector3Int next = CurrentCell + direction;
        if (!CanMoveTo(next))
            yield break;

        if (unitFacing != null)
            unitFacing.FaceDirection(direction);

        Vector3 startPosition = transform.position;
        Vector3 targetPosition = grid.GetCellCenterWorld(next);
        targetPosition.z = startPosition.z;

        SetCurrentCell(next);
        float elapsed = 0f;

        while (elapsed < duration)
        {
            // 이동 중 트랩·독가스로 죽으면 바로 끝낸다 (파괴된 적의 transform에 접근하지 않게)
            if (IsGone)
                yield break;

            elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, duration));
            float smooth = Mathf.SmoothStep(0f, 1f, progress);
            transform.position = Vector3.Lerp(startPosition, targetPosition, smooth);

            if (hop != null)
                hop.SetStepProgress(progress);

            yield return null;
        }

        if (IsGone)
            yield break;

        transform.position = targetPosition;
        if (hop != null)
            hop.Land();
    }

    // ── 몰아서 이동 ──────────────────────────────────────────
    // TurnManager가 보이는 적 루프 동안 DeferMoves를 켠다. 켜져 있으면 일반 이동(Move, 미끼 쫓기)은 칸과 방향만 바로 바꾸고
    // (다음 적은 바뀐 칸을 보고 판단한다), 그림 이동은 모아 두었다가 루프 뒤 PlayDeferredMoves로 한꺼번에 재생한다.
    // 꺼져 있으면(기본) 지금처럼 적마다 바로 걷는다. 돌진(ChargeTo)은 미루지 않는다.
    public static bool DeferMoves;

    private struct DeferredMove
    {
        public EnemyController enemy;
        public Vector3 start;
        public Vector3 end;
    }

    private static readonly List<DeferredMove> DeferredMoves = new();

    public static bool HasDeferredMove(EnemyController enemy) => DeferredMoveIndex(enemy) >= 0;

    private static int DeferredMoveIndex(EnemyController enemy)
    {
        for (int i = 0; i < DeferredMoves.Count; i++)
        {
            if (ReferenceEquals(DeferredMoves[i].enemy, enemy))
                return i;
        }
        return -1;
    }

    // TryMove와 같은 확인으로 칸을 옮기고, 그림 이동(시작 → 도착)만 목록에 넣는다
    private void DeferMove(Vector3Int direction)
    {
        if (direction == Vector3Int.zero)
            return;

        Vector3Int next = CurrentCell + direction;
        if (!CanMoveTo(next))
            return;

        if (unitFacing != null)
            unitFacing.FaceDirection(direction);

        Vector3 end = grid.GetCellCenterWorld(next);
        end.z = transform.position.z;
        SetCurrentCell(next);

        int index = DeferredMoveIndex(this);
        if (index >= 0)
        {
            DeferredMove move = DeferredMoves[index];
            move.end = end;
            DeferredMoves[index] = move;
        }
        else
        {
            DeferredMoves.Add(new DeferredMove { enemy = this, start = transform.position, end = end });
        }
    }

    // 다른 코드가 이 적의 그림을 움직이기 전에(밀쳐내기·돌진·자리 옮기기) 미뤄 둔 이동을 도착 위치로 바로 붙인다
    public static void FinishDeferredMove(EnemyController enemy)
    {
        int index = DeferredMoveIndex(enemy);
        if (index < 0)
            return;

        DeferredMove move = DeferredMoves[index];
        DeferredMoves.RemoveAt(index);
        move.enemy.LandDeferredMove(move.end);
    }

    // 미뤄 둔 이동 전체를 같은 시간 동안 함께 재생한다. 적이 아니라 TurnManager가 돌려야 적이 파괴돼도 멈추지 않는다.
    // 재생 중 함정·독가스로 죽은 적은 건너뛴다. 편집 모드에서는 바로 도착시킨다.
    public static IEnumerator PlayDeferredMoves(float duration)
    {
        if (DeferredMoves.Count == 0)
            yield break;

        if (Application.isPlaying && duration > 0f)
        {
            float elapsed = 0f;
            while (elapsed < duration && DeferredMoves.Count > 0)
            {
                elapsed += Time.deltaTime;
                float progress = Mathf.Clamp01(elapsed / duration);
                float smooth = Mathf.SmoothStep(0f, 1f, progress);
                foreach (DeferredMove move in DeferredMoves)
                {
                    if (move.enemy.IsGone)
                        continue;
                    move.enemy.transform.position = Vector3.Lerp(move.start, move.end, smooth);
                    if (move.enemy.hop != null)
                        move.enemy.hop.SetStepProgress(progress);
                }
                yield return null;
            }
        }

        FlushDeferredMoves();
    }

    // 남은 이동을 모두 바로 도착시킨다 (재생 끝, 게임 오버)
    public static void FlushDeferredMoves()
    {
        foreach (DeferredMove move in DeferredMoves)
            move.enemy.LandDeferredMove(move.end);
        DeferredMoves.Clear();
    }

    private void LandDeferredMove(Vector3 end)
    {
        if (IsGone)
            return;

        transform.position = end;
        if (hop != null)
            hop.Land();
    }

    // Golem1 등가시·Golem4 돌칼날처럼 BossSkillMotion이 주문 연출을 직접 그리는 적인지 (지팡이 머리 위 연출을 건너뛴다)
    public bool SkillMotionDrawsSpell(out BossSkillMotion motion)
    {
        if (!TryGetSettings(out motion))
            return false;
        return (motion.SpikeReady && TryGetSettings(out EnemyFireballSettings _)) ||
               (motion.BladeReady && TryGetSettings(out GroundRiftSettings _));
    }

    // 다음 SpellHit 피해를 이만큼 늦춘다 (보스 낙석 연출이 정하고, 피해를 준 뒤 0으로 돌린다)
    public float SpellHitLeadTime { get; set; }

    // 마지막 돌진이 멈춘 이유와 가운데 줄 다음 칸 (연출·테스트용, ChargeTo가 정한다)
    public ChargeStopReason LastChargeStop { get; private set; }
    public Vector3Int LastChargeFrontCell { get; private set; }

    // 돌진: stopCell까지 한 칸씩 빠르게 달린다. 매 칸 CanMoveTo를 다시 보고(TryMove), 막히면 그 자리에서 멈춘다.
    // 플레이어를 치는 돌진이고 도착했을 때 플레이어가 인접하면 한 대 친다.
    // 폭 돌진(ChargeSettings.SideCells > 0)은 지나가는 칸 옆의 플레이어를 멈추지 않고 한 번 친다.
    private IEnumerator ChargeTo(Vector3Int stopCell, int hitCount, float damageScale)
    {
        FinishDeferredMove(this);
        Vector3Int start = CurrentCell;
        Vector3Int delta = stopCell - CurrentCell;
        Vector3Int direction = new Vector3Int(System.Math.Sign(delta.x), System.Math.Sign(delta.y), 0);
        Vector3Int heading = direction != Vector3Int.zero ? direction : Memory.WindUpDirection;
        float stepDuration = moveDuration * chargeStepScale;
        TryGetSettings(out ChargeSettings settings);
        int sideCells = settings != null ? settings.SideCells : 0;
        // 어느 각도 돌진: 예고 때 조준한 선(시작 칸 기준)을 따라간다. 아니면 지금처럼 stopCell 쪽 일직선
        bool alongPath = settings != null && settings.AimAnyAngle && Memory.ChargeAim != Vector3Int.zero;
        if (alongPath)
            heading = Memory.ChargeAim;
        bool hitInPassing = false;
        if (TryGetSettings(out BossSkillMotion motion))
            motion.BeginChargeRun(heading);

        if (alongPath)
        {
            // 어느 각도: 그림은 시작점→정지점 직선으로 미끄러지고, 논리 칸은 지나가며 바꾼다 (칸마다 꺾이지 않게)
            yield return SlideAlongPath(start, stopCell, stepDuration, sideCells, hitCount, damageScale, settings);
            if (IsGone)
                yield break;
            hitInPassing = slideHitPlayer;
        }

        while (!alongPath && CurrentCell != stopCell && direction != Vector3Int.zero)
        {
            Vector3Int before = CurrentCell;
            yield return TryMove(direction, stepDuration);

            // 돌진 중간 칸(트랩 등)에서 죽었으면 끝낸다
            if (IsGone)
                yield break;

            if (CurrentCell == before)
                break;

            if (sideCells > 0 && hitCount > 0 && !hitInPassing && player != null &&
                ChargeRule.IsBeside(CurrentCell, player.CurrentCell, direction, sideCells))
            {
                hitInPassing = true;
                HitPlayerInPassing(damageScale, settings);
            }
        }

        Vector3Int front = alongPath ? ChargeRule.PathCell(start, Memory.ChargeAim, GridDistance(start, CurrentCell) + 1) : CurrentCell + heading;
        int maxCells = settings == null ? int.MaxValue : alongPath ? ChargeRule.PathLength(settings, Memory.ChargeAim) : settings.MaxChargeCells;
        RecordChargeStop(start, front, maxCells, settings);
        if (motion != null)
            motion.EndChargeRun(LastChargeStop, heading);

        if (hitInPassing)
        {
            yield return new WaitForSeconds(attackRecoveryDelay);
        }
        else if (hitCount > 0 && player != null && GridDistance(CurrentCell, player.CurrentCell) == 1)
        {
            // 부딪히는 이펙트는 AttackPlayer가 피해를 주는 순간(attackImpactDelay 뒤)에 재생한다
            GameObject hitEffect = settings != null ? settings.HitEffect : null;
            yield return AttackPlayer(1, damageScale, hitEffect, settings, ordinaryAttack: false);
        }
        else
        {
            Debug.Log($"{name} charges past", this);
            if (TryGetSettings(out ChargeSettings missSettings) && missSettings.StaggerTurns > 0) PlayStaggerEffect();
        }
    }

    private bool slideHitPlayer;

    // 조준 선 돌진의 이동. 갈 칸을 먼저 정하고(벽 모서리·막힌 칸에서 끊음), 그림은 직선으로 일정한 속도로 움직인다.
    // 그림이 다음 칸에 닿을 때 논리 칸을 바꾸고, 그 칸의 주변 8칸에 플레이어가 있으면 한 번 친다(멈출 칸은 끝에서 따로 친다).
    private IEnumerator SlideAlongPath(Vector3Int start, Vector3Int stopCell, float stepDuration, int sideCells,
        int hitCount, float damageScale, ChargeSettings settings)
    {
        slideHitPlayer = false;
        var cells = new System.Collections.Generic.List<Vector3Int>();
        Vector3Int cell = start;
        for (int i = 1; cell != stopCell; i++)
        {
            Vector3Int next = ChargeRule.PathCell(start, Memory.ChargeAim, i);
            if (next == cell || ChargeRule.CutsCorner(this, cell, next) || !CanMoveTo(next))
                break;
            cells.Add(next);
            cell = next;
        }

        if (cells.Count == 0)
            yield break;

        if (unitFacing != null)
            unitFacing.FaceDirection(cells[cells.Count - 1] - start);
        Vector3 from = transform.position;
        Vector3 to = grid.GetCellCenterWorld(cells[cells.Count - 1]);
        to.z = from.z;
        float total = stepDuration * cells.Count;
        float elapsed = 0f;
        int reached = 0;

        while (reached < cells.Count)
        {
            if (IsGone)
                yield break;

            elapsed += total > 0f ? Time.deltaTime : 1f;
            float progress = total > 0f ? Mathf.Clamp01(elapsed / total) : 1f;
            transform.position = Vector3.Lerp(from, to, progress);
            float stepProgress = progress * cells.Count;
            if (hop != null)
                hop.SetStepProgress(stepProgress - Mathf.Floor(stepProgress));

            // 그림이 지나간 칸까지 논리 칸을 따라 바꾼다
            while (reached < cells.Count && stepProgress >= reached + 1 - 0.0001f)
            {
                SetCurrentCell(cells[reached]);
                reached++;
                if (sideCells > 0 && hitCount > 0 && !slideHitPlayer && player != null && CurrentCell != stopCell &&
                    ChargeRule.IsAround(CurrentCell, player.CurrentCell, sideCells))
                {
                    slideHitPlayer = true;
                    HitPlayerInPassing(damageScale, settings);
                }
            }

            if (reached < cells.Count)
                yield return null;
        }

        if (IsGone)
            yield break;
        transform.position = to;
        if (hop != null)
            hop.Land();
    }

    // 정지 이유: 최대 칸을 다 달렸으면 MaxCells, 가운데 줄 다음 칸이 실제 벽 타일이면 Wall, 그 밖(유닛·장애물·바닥 없음)은 Blocked.
    // 정면 벽 충돌만 wallStaggerTurns만큼 허덕인다(다음 플레이어 턴의 반격 기회).
    private void RecordChargeStop(Vector3Int start, Vector3Int front, int maxCells, ChargeSettings settings)
    {
        LastChargeFrontCell = front;

        if (GridDistance(start, CurrentCell) >= maxCells)
            LastChargeStop = ChargeStopReason.MaxCells;
        else if (walls != null && walls.HasTile(LastChargeFrontCell))
            LastChargeStop = ChargeStopReason.Wall;
        else
            LastChargeStop = ChargeStopReason.Blocked;

        if (LastChargeStop == ChargeStopReason.Wall && settings != null && settings.WallStaggerTurns > 0)
            Memory.StaggerTurnsRemaining = Mathf.Max(Memory.StaggerTurnsRemaining, settings.WallStaggerTurns);
    }

    // 강펀치 실행: 충격파가 가장 크게 터지는 순간(BossSkillMotion이 알려 주는 시간) 피해를 준다.
    // hitCount 1이면 플레이어가 피해 칸 안(판단할 때 정함). 근접 공격과 같은 일반 피해(방어력 적용)이고 기절은 없다.
    private IEnumerator HeavyPunch(Vector3Int target, int hitCount, float damageScale)
    {
        if (unitFacing != null)
            unitFacing.FaceDirection(target - CurrentCell);
        float impactDelay = TryGetSettings(out BossSkillMotion motion) ? motion.BeginHeavyPunchHit(target) : 0f;
        GameSfx.PlayFrom(SfxId.GolemAttack, this);
        if (impactDelay > 0f)
            yield return new WaitForSeconds(impactDelay);
        if (IsGone)
            yield break;

        UnitStats playerStats = PlayerStats;
        if (hitCount > 0 && playerStats != null && !playerStats.IsDead && unitStats != null)
        {
            int athleticsPenalty = AthleticsOffBalance.ConsumePenalty(this);
            bool offBalanceMiss = athleticsPenalty > 0 && UnityEngine.Random.Range(0f, 100f) < athleticsPenalty;
            int power = Mathf.Max(1, Mathf.RoundToInt(unitStats.Attack * damageScale));
            HitPlayer(playerStats, unitStats.Attack * damageScale, offBalanceMiss, null, AbyssEnemyAbility.HeavyPunch);
        }
        else
        {
            Debug.Log($"{name} heavy punch misses", this);
        }

        yield return new WaitForSeconds(attackRecoveryDelay);
    }

    // 폭 돌진이 옆을 지나가며 한 번 친다. 근접 공격과 같은 피해·기절이고, 멈추거나 휘두르는 동작은 없다
    private void HitPlayerInPassing(float damageScale, ChargeSettings settings)
    {
        UnitStats playerStats = player.GetComponent<UnitStats>();
        if (playerStats == null || playerStats.IsDead || unitStats == null)
            return;

        int athleticsPenalty = AthleticsOffBalance.ConsumePenalty(this);
        bool offBalanceMiss = athleticsPenalty > 0 && UnityEngine.Random.Range(0f, 100f) < athleticsPenalty;
        int power = Mathf.Max(1, Mathf.RoundToInt(unitStats.Attack * damageScale));
        if (settings != null)
            SpawnEffect(settings.HitEffect, transform.position, player.transform.position, Color.white);
        HitPlayer(playerStats, unitStats.Attack * damageScale, offBalanceMiss, settings, ChargeAbility());
    }

    // 돌진이 빗나가 허덕이기 시작할 때 마비 이펙트를 한 번 재생한다 (ChargeSettings.staggerEffect, 비우면 생략)
    public GameObject PlayStaggerEffect()
    {
        return TryGetSettings(out ChargeSettings settings)
            ? SpawnEffect(settings.StaggerEffect, transform.position)
            : null;
    }

    // 방향이 있는 1회용 이펙트. SkillEffectView면 Play(from, to, tint)로 재생하고 스스로 지워진다.
    // SkillEffectView가 아니면(AttackEffect 등) 기존 SpawnEffect처럼 to 위치에 만들기만 한다.
    public static GameObject SpawnEffect(GameObject prefab, Vector3 from, Vector3 to, Color tint)
    {
        if (prefab == null)
            return null;

        GameObject instance = Instantiate(prefab, to, Quaternion.identity);
        // SkillEffectView는 코루틴(WaitForSeconds)으로 돌기 때문에 게임 실행 중에만 재생한다.
        // 편집 모드 테스트에서는 생성만 확인하고, 테스트가 지운다.
        if (Application.isPlaying && instance.TryGetComponent(out SkillEffectView view))
            view.Play(from, to, tint);
        return instance;
    }

    // 1회용 이펙트를 만든다. 지우는 것은 이펙트(AttackEffect)가 스스로 한다. prefab이 비면 아무것도 하지 않는다.
    public static GameObject SpawnEffect(GameObject prefab, Vector3 position)
    {
        return prefab != null ? Instantiate(prefab, position, Quaternion.identity) : null;
    }

    // ── 네크로맨서 스킬 실행 ─────────────────────────────────

    private static EntitySpawner cachedSpawner;

    // 소환은 EntitySpawner.SpawnEnemy를 그대로 쓴다. 처음 필요할 때 한 번 찾아 둔다.
    private static EntitySpawner Spawner
    {
        get
        {
            if (cachedSpawner == null)
                cachedSpawner = FindFirstObjectByType<EntitySpawner>();
            return cachedSpawner;
        }
    }

    // 예고 칸마다(그때도 비어 있으면) 가중치 뽑기로 해골을 소환하고, 소환물을 전투 상태로 만든다.
    public void ExecuteSummon()
    {
        if (!TryGetSettings(out SummonSettings settings) || Spawner == null || player == null)
        {
            EnemyTelegraph.Clear(Memory);
            return;
        }

        int totalWeight = settings.TotalWeight;
        int alive = SummonRule.CountAliveSummons(Memory);

        foreach (Vector3Int cell in Memory.TelegraphCells)
        {
            if (totalWeight <= 0 || alive >= settings.MaxAliveSummons)
                break;

            if (!CanMoveTo(cell))
                continue;

            EnemyController prefab = settings.PickSummonPrefab(Random.Range(0, totalWeight));
            EnemyController summon = Spawner.SpawnEnemy(prefab, cell);
            if (summon == null)
                continue;

            summon.SetAlertState(EnemyAlertState.Hostile);
            summon.Memory.AlertShared = true;
            summon.Memory.LastKnownPlayerCell = player.CurrentCell;
            summon.Memory.HasLastKnownPlayerCell = true;
            Memory.Summons.Add(summon);
            alive++;

            if (grid != null)
                SpawnEffect(settings.SpawnEffect, grid.GetCellCenterWorld(cell));
        }

        Debug.Log($"{name} summons ({Memory.Summons.Count} alive)", this);
        EnemyTelegraph.Clear(Memory);
    }

    // ── 고블린 보스(Gob5) 스킬 실행 ──────────────────────────

    // 마법 피해: 명중 판정 없이 공격력 × 배율(최소 1)로 TakeDamage한다(방어 적용은 UnitStats 기존 방식). 들어간 피해를 돌려준다.
    // 이펙트는 규칙(FireballRule, LightningRule)의 OnChosen이 재생한다.
    public int ExecuteSpellHit(float damageScale, AbyssEnemyAbility ability = AbyssEnemyAbility.GenericMagic)
    {
        UnitStats playerStats = PlayerStats;
        if (playerStats == null || Stats == null)
            return 0;

        if(!SmokeScreen.EnemySpellHits(this))return 0;
        var resolved = AbyssEnemyAbilityCombat.Resolve(Stats, playerStats, Stats.Attack * damageScale, ability);
        int dealt = playerStats.ApplyCombatResult(resolved);
        Debug.Log($"{name} spell hits {dealt}", this);
        if (ability == AbyssEnemyAbility.VenomSpit && TryGetSettings(out VenomSpitSettings venom))
            AbyssEnemyVenomImpact.ApplyAfterImpact(playerStats, resolved, dealt, venom);
        return dealt;
    }

    private bool spellMissileInFlight;
    private GameObject pendingImpactEffect;
    private Vector3 pendingImpactPoint;
    private System.Action spellMissileLanded;   // 처음 쓸 때 한 번 만든다 (매번 대리자를 만들지 않음)
    private const float SpellMissileMaxWait = 2f;

    public bool IsSpellMissileInFlight => spellMissileInFlight;

    // 화염구 같은 날아가는 마법. missile이 FireballMissileView이고 게임 실행 중이면 날리고, 착지할 때 impact를 재생한다.
    // 아니면(비었거나 편집 모드) 바로 impact를 재생한다. 피해는 TakeTurn이 착지를 기다린 뒤 준다.
    public void LaunchSpellMissile(GameObject missile, GameObject impact, Vector3 to)
    {
        LaunchSpellMissile(missile, impact, to, null);
    }

    private System.Action pendingMissileArrival;

    public void LaunchSpellMissile(GameObject missile, GameObject impact, Vector3 to, System.Action onArrival)
    {
        pendingMissileArrival = onArrival;
        pendingImpactEffect = impact;
        pendingImpactPoint = to;

        if (Application.isPlaying && missile != null)
        {
            GameObject instance = Instantiate(missile, transform.position, Quaternion.identity);
            if (instance.TryGetComponent(out FireballMissileView view))
            {
                spellMissileInFlight = true;
                GameSfx.PlayFrom(SfxId.FireballCast, this);
                view.Launch(transform.position, to, spellMissileLanded ??= OnSpellMissileLanded);
                return;
            }

            Destroy(instance);
        }

        OnSpellMissileLanded();
    }

    // 플레이어에게 공격력 × 배율의 피해를 주고, 실제로 들어간 피해 × healRatio만큼 회복한다. 회복량을 돌려준다.
    public int ExecuteLifeDrain(float damageScale)
    {
        UnitStats playerStats = PlayerStats;
        if (playerStats == null || Stats == null)
            return 0;

        if(!SmokeScreen.EnemySpellHits(this))return 0;
        var resolved = AbyssEnemyAbilityCombat.Resolve(Stats, playerStats, Stats.Attack * damageScale, AbyssEnemyAbility.LifeDrain);
        int dealt = playerStats.ApplyCombatResult(resolved);

        float healRatio = TryGetSettings(out LifeDrainSettings settings) ? settings.HealRatio : 1f;
        if (settings != null)
            SpawnEffect(settings.HitEffect, playerStats.transform.position);
        int heal = Mathf.RoundToInt(dealt * healRatio);
        int before = Stats.CurrentHealth;

        if (heal > 0)
            Stats.Heal(heal);

        if (settings != null)
            SpawnEffect(settings.HealEffect, transform.position);

        Debug.Log($"{name} drains {dealt} life", this);
        return Stats.CurrentHealth - before;
    }

    // 불덩이 착지 콜백. 날아가는 중에 시전자가 파괴됐어도 착지 이펙트는 나오고 소리만 건너뛴다
    // (예외가 나지 않아야 FireballMissileView가 콜백 뒤 스스로 Destroy까지 간다)
    private void OnSpellMissileLanded()
    {
        spellMissileInFlight = false;
        if (this != null)
            GameSfx.PlayFrom(SfxId.FireballImpact, this);
        SpawnEffect(pendingImpactEffect, pendingImpactPoint, pendingImpactPoint, Color.white);
        var onArrival = pendingMissileArrival;
        pendingMissileArrival = null;
        onArrival?.Invoke();
    }

    // 불덩이가 떨어질 때까지 기다린다. 콜백이 오지 않아도 2초 뒤에는 턴을 이어간다(안전장치)
    private IEnumerator WaitForSpellMissile()
    {
        float elapsed = 0f;
        while (spellMissileInFlight && elapsed < SpellMissileMaxWait)
        {
            if (IsGone)
                yield break;
            elapsed += Time.deltaTime;
            yield return null;
        }

        spellMissileInFlight = false;
    }

    // 치유 주술: 자기와 (실행 시점) 반경 안 살아 있는 무리원을 각자 최대 HP × healRatio(최소 1)만큼 회복한다.
    // 회복 처리한 대상 수(자기 포함)를 돌려준다. 최대 HP를 넘는 양은 UnitStats.Heal이 버린다.
    public int ExecutePackHeal()
    {
        if (!TryGetSettings(out PackHealSettings settings))
            return 0;

        int count = HealBySpell(this, settings) ? 1 : 0;

        if (Pack != null)
        {
            IReadOnlyList<EnemyController> members = Pack.Members;
            for (int i = 0; i < members.Count; i++)
            {
                EnemyController member = members[i];
                if (PackHealRule.IsAllyInRange(this, member, settings.Radius) && HealBySpell(member, settings))
                    count++;
            }
        }

        GameSfx.PlayFrom(SfxId.Heal, this);
        Debug.Log($"{name} heals {count} pack members", this);
        return count;
    }

    private static bool HealBySpell(EnemyController target, PackHealSettings settings)
    {
        UnitStats stats = target.Stats;
        if (stats == null || stats.IsDead)
            return false;

        stats.Heal(Mathf.Max(1, Mathf.RoundToInt(stats.MaxHealth * settings.HealRatio)));
        SpawnEffect(settings.HealEffect, target.transform.position);
        return true;
    }

    // hitCount번 때린다. 방어력은 타격마다 적용된다. 기본값(1회, 100%)은 기존 근접 공격과 같다.
    // impactEffect: 피해를 주는 순간 플레이어 위치에 재생할 이펙트 (Gob4 돌진 HeavyImpact). 비우면 없음.
    // stunSource: HP가 실제로 깎였을 때 플레이어를 기절시킬 돌진 설정 (ChargeTo만 넘긴다). 비우면 없음.
    // 기다리는 동안 이 적이 죽으면 피해 없이 끝낸다.
    private IEnumerator AttackPlayer(int hitCount, float damageScale, GameObject impactEffect = null, ChargeSettings stunSource = null, bool ordinaryAttack = true, bool specialMelee = false)
    {
        // Skeleton floor telegraphed melee strikes may crit; other floors retain their policy.
        if (specialMelee && gameObject.scene.name == "DungeonTest" && TryGetSettings(out ThrustSettings _) && TryGetSettings(out CrushingBlowSettings _)) specialMelee = false;
        int athleticsPenalty = AthleticsOffBalance.ConsumePenalty(this);
        bool athleticsOffBalanceMiss = !ordinaryAttack && athleticsPenalty > 0 &&
            UnityEngine.Random.Range(0f, 100f) < athleticsPenalty;
        if (player == null)
            yield break;

        bool checkMeleeReach = meleeAttackRange > 1 && ordinaryAttack && !specialMelee;
        UnitStats playerStats = player.GetComponent<UnitStats>();
        int power = unitStats != null
            ? Mathf.Max(1, Mathf.RoundToInt(unitStats.Attack * damageScale))
            : 0;

        for (int i = 0; i < hitCount; i++)
        {
            if (i > 0)
            {
                yield return new WaitForSeconds(multiHitInterval);
                if (IsGone)
                    yield break;
            }

            if (player == null || (playerStats != null && playerStats.IsDead) ||
                !GridVision.HasLineOfSight(CurrentCell, player.CurrentCell, walls) ||
                (checkMeleeReach && !CanBasicMeleeAttack(player.CurrentCell)))
                break;

            Vector3Int direction = player.CurrentCell - CurrentCell;
            if (unitFacing != null)
                unitFacing.FaceDirection(direction);
            if (attackEffects != null)
                attackEffects.PlayEnemyMeleeAttack(direction);
            if (attackMotion != null)
                attackMotion.PlayMelee(direction);

            yield return new WaitForSeconds(attackImpactDelay);
            if (IsGone)
                yield break;   // 피해를 주기 전에 죽었으면 피해 없음

            if (player == null || !GridVision.HasLineOfSight(CurrentCell, player.CurrentCell, walls) ||
                (checkMeleeReach && !CanBasicMeleeAttack(player.CurrentCell)))
                break;

            if (impactEffect != null && player != null)
                SpawnEffect(impactEffect, transform.position, player.transform.position, Color.white);

            if (player != null && playerStats != null && unitStats != null)
            {
                if (ordinaryAttack)
                {
                    float accuracy = AbyssEnemyCombatStats.MeleeAccuracy(unitStats) - athleticsPenalty;
                    CombatResult resolved = CombatSystem.ResolveEnemyAttack(unitStats, playerStats,
                        unitStats.Attack * damageScale, accuracy: accuracy, canCrit: !specialMelee);
                    int applied = playerStats.ApplyCombatResult(resolved);
                    UnitImpactFeedback.Report(this, playerStats, resolved, applied, true);
                }
                else HitPlayer(playerStats, unitStats.Attack * damageScale, athleticsOffBalanceMiss, stunSource, ChargeAbility());
            }
        }

        yield return new WaitForSeconds(attackRecoveryDelay);
    }

    // 플레이어에게 한 번 피해를 준다 (근접 공격과 폭 돌진이 같이 쓴다)
    private AbyssEnemyAbility ChargeAbility() => IsBoss && gameObject.scene.name == "DungeonFloor03_Golems"
        ? AbyssEnemyAbility.GolemCharge : AbyssEnemyAbility.Charge;

    private void HitPlayer(UnitStats playerStats, float power, bool offBalanceMiss, ChargeSettings stunSource, AbyssEnemyAbility ability)
    {
        if (offBalanceMiss)
        {
            playerStats.ApplyCombatResult(new CombatResult { hit = false });
            return;
        }

        var resolved = AbyssEnemyAbilityCombat.Resolve(unitStats, playerStats, power, ability);
        int applied = playerStats.ApplyCombatResult(resolved);
        // Hit pause + recoil on the player. Enemy attacks have no impact effect of their own.
        UnitImpactFeedback.Report(this, playerStats, resolved, applied, true);
        if (stunSource != null && applied > 0) PlayerStunHandler.Apply(playerStats, stunSource);
    }

    // 방어 자세: 방패를 OffHand에 잠깐 장착한다. 막기와 피해 감소는 CombatSystem이 장비로 계산한다.
    public void BeginGuard()
    {
        if (!TryGetSettings(out GuardSettings settings) ||
            !TryGetSettings(out EquipmentManager equipment))
            return;

        bool equipped = equipment.Equip(settings.GuardShield, EquipmentSlot.OffHand);
        Memory.IsGuarding = true;

        if (equipped)
            SpawnEffect(settings.GuardEffect, transform.position);

        if (settings.GuardIndicator != null)
            settings.GuardIndicator.SetActive(true);

        if (unitFacing != null && player != null)
            unitFacing.FaceDirection(player.CurrentCell - CurrentCell);

        Debug.Log($"{name} guards");
    }

    public void EndGuard()
    {
        Memory.IsGuarding = false;

        if (!TryGetSettings(out GuardSettings settings))
            return;

        if (TryGetSettings(out EquipmentManager equipment))
            equipment.Unequip(EquipmentSlot.OffHand);

        Memory.GuardCooldownRemaining = settings.GuardCooldownTurns;

        if (settings.GuardIndicator != null)
            settings.GuardIndicator.SetActive(false);
    }

    private IEnumerator ShootPlayer()
    {
        if (TryGetSettings(out PresentationCombatSettings presentation) && presentation.shot != PresentationCombatSettings.ShotKind.None)
        {
            yield return presentation.Shoot(this);
            yield break;
        }
        if (player == null || grid == null || unitStats == null || walls == null)
            yield break;

        Vector3Int playerCellAtShot = player.CurrentCell;
        int distance = GridDistance(CurrentCell, playerCellAtShot);
        if (distance > rangedAttackRange || !EnemyPerception.CanSeePlayer(this) ||
            !HasClearShot(CurrentCell, playerCellAtShot))
            yield break;

        float accuracy = Mathf.Max(0f, GetRangedHitChance(distance) - AthleticsOffBalance.ConsumePenalty(this));
        bool hit = AbyssCombatMath.PassRoll(accuracy, Random.value);

        Vector3Int direction = playerCellAtShot - CurrentCell;
        if (unitFacing != null)
            unitFacing.FaceDirection(direction);

        Vector3 from = grid.GetCellCenterWorld(CurrentCell);
        Vector3 to = grid.GetCellCenterWorld(playerCellAtShot);
        from.z = transform.position.z;
        to.z = transform.position.z;

        if (!hit)
        {
            // Aim visibly away from the player's center on a miss.
            Vector2 miss = Random.insideUnitCircle.normalized * 0.75f;
            if (miss.sqrMagnitude < 0.01f)
                miss = Vector2.right * 0.75f;
            to += new Vector3(miss.x, miss.y, 0f);
        }

        // 명중 판정과 경로는 위에서 이미 정했다. 앞으로 기울인 만큼 기다렸다가 쏘는 순간 뒤로 젖힌다
        bool magicShot = attackEffects != null && attackEffects.EnemyMagicShot;
        if (attackEffects != null)
            attackEffects.PlayWeaponOverhead(magicShot ? WeaponFamily.Staff : WeaponFamily.Bow, direction);
        if (attackMotion != null)
        {
            float prepare = attackMotion.PrepareRanged(direction);
            if (prepare > 0f)
            {
                yield return new WaitForSeconds(prepare);

                // 파괴됐으면 컴포넌트에 접근하지 않고 끝낸다
                if (IsGone)
                    yield break;

                // 준비 중에 이 적이 죽거나 꺼졌거나 플레이어가 쓰러졌으면 쏘지 않는다
                if (!isActiveAndEnabled || IsDead || !UnitAttackMotion.CanRelease(player))
                {
                    attackMotion.Cancel();
                    yield break;
                }
            }

            attackMotion.PlayRanged(direction);
        }

        float arrowVfxDuration = 0f;
        if (!magicShot && attackEffects != null)
        {
            Vector3 visualTarget = to;
            if (player.TryGetComponent(out UnitAttackEffects targetEffects))
                visualTarget += targetEffects.BodyCenter - grid.GetCellCenterWorld(playerCellAtShot);
            visualTarget.z = attackEffects.BodyCenter.z;
            arrowVfxDuration = attackEffects.PlayEnemyBowAttackAt(visualTarget, attackEffects.BodyCenter);
        }
        if (magicShot)
        {
            yield return attackEffects.PlayMagicAttack(to);
        }
        else if (arrowVfxDuration > 0f)
        {
            yield return new WaitForSeconds(arrowVfxDuration);
        }
        else
        {
        GameObject arrowObject = new GameObject("EnemyArrow");
        LineRenderer line = arrowObject.AddComponent<LineRenderer>();
        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null)
            shader = Shader.Find("Universal Render Pipeline/Unlit");

        Material arrowMaterial = null;
        if (shader != null)
        {
            arrowMaterial = new Material(shader);
            line.material = arrowMaterial;
        }

        line.useWorldSpace = true;
        line.positionCount = 2;
        line.startWidth = 0.14f;
        line.endWidth = 0.035f;
        line.numCapVertices = 3;
        line.startColor = new Color(1f, 0.78f, 0.24f, 1f);
        line.endColor = new Color(1f, 0.96f, 0.62f, 1f);
        line.sortingOrder = 300;

        float elapsed = 0f;
        float duration = Mathf.Max(0.05f, arrowTravelTime);
        while (elapsed < duration)
        {
            // 화살이 날아가는 중에 쏜 적이 죽으면 화살 선을 지우고 피해 없이 끝낸다
            if (IsGone)
            {
                DestroyArrow(arrowObject, arrowMaterial);
                yield break;
            }

            elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(elapsed / duration);
            Vector3 tip = Vector3.Lerp(from, to, progress);
            Vector3 tail = Vector3.Lerp(from, to, Mathf.Max(0f, progress - 0.12f));
            line.SetPosition(0, tail);
            line.SetPosition(1, tip);
            yield return null;
        }

        DestroyArrow(arrowObject, arrowMaterial);
        }
        if (IsGone)
            yield break;

        if (hit && player != null && player.CurrentCell == playerCellAtShot &&
            HasClearShot(CurrentCell, playerCellAtShot))
        {
            UnitStats playerStats = player.GetComponent<UnitStats>();
            if (playerStats != null)
            {
                CombatResult resolved = CombatSystem.ResolveEnemyAttack(unitStats, playerStats, unitStats.Attack,
                    magic: magicShot, accuracy: accuracy, accuracyAlreadyPassed: true);
                int applied = playerStats.ApplyCombatResult(resolved);
                // Hit pause + recoil on the player. Enemy attacks have no impact effect of their own.
                UnitImpactFeedback.Report(this, playerStats, resolved, applied, true);
            }
        }
        else if (!hit)
        {
            // 기존 빗나감 판정을 플레이어의 MISS 표시에도 전달한다. 피해는 적용하지 않는다.
            if (player != null)
                player.GetComponent<UnitStats>()?.ApplyCombatResult(new CombatResult { hit = false });
            Debug.Log($"{name} missed! (Accuracy {accuracy:0}%)");
        }

        yield return new WaitForSeconds(attackRecoveryDelay);
    }

    // 화살 선과 재질을 지운다. 정적 함수라 쏜 적이 파괴된 뒤에도 부를 수 있다 (편집 모드 테스트에서는 바로 지움)
    private static void DestroyArrow(GameObject arrowObject, Material arrowMaterial)
    {
        if (Application.isPlaying)
        {
            Destroy(arrowObject);
            if (arrowMaterial != null)
                Destroy(arrowMaterial);
            return;
        }

        DestroyImmediate(arrowObject);
        if (arrowMaterial != null)
            DestroyImmediate(arrowMaterial);
    }

    // ── 공용 ─────────────────────────────────────────────────

    // 칸에 서 있는 적 (AllEnemies 순서상 첫 번째). 기존 선형 탐색과 결과가 같다:
    //   AllEnemies에 들어 있는 적만, 죽었지만 비활성화되지 않은 적도 포함, 파괴된 적은 건너뜀.
    // 빈 칸은 칸 색인으로 O(1)에 끝난다. 후보가 있을 때만 AllEnemies에 들어 있는지 확인한다
    // (팀원 코드나 테스트가 AllEnemies를 직접 Clear/Add해도 결과가 같도록).
    public static EnemyController GetEnemyAtCell(Vector3Int cell)
    {
        PerfCounters.Count(PerfCounter.GetEnemyAtCell);

        // 여러 칸을 차지하는 큰 적(EnemyFootprint, 예: 2x2 슬라임 군주)의 칸이면 그 적. 큰 적이 없으면 건너뛴다
        if (EnemyFootprint.Count > 0 && EnemyFootprint.TryFind(cell, out EnemyController large))
            return large;

        // 칸을 받기 전인 적은 CurrentCell이 기본값 (0,0,0)이다. 이 칸만은 기존처럼 목록을 훑어
        // 색인에 아직 없는 적(OnEnable 전, 에디터 도구가 직접 넣은 적)까지 똑같이 찾는다.
        if (cell == Vector3Int.zero)
            return FirstListedEnemyAt(cell);

        SyncIndexIfListChanged();

        if (!CellHeads.TryGetValue(cell, out EnemyController head))
            return null;

        // 거의 항상 후보는 한 마리다
        if (head.nextInCell is null)
        {
            if (head == null)
            {
                head.UnlinkFromCell();   // 파괴됨 (에디터에서 DestroyImmediate 등): 색인에서 정리
                return null;
            }

            return AllEnemies.Contains(head) ? head : null;
        }

        // 한 칸에 여러 마리가 겹치면 AllEnemies 순서상 첫 번째를 고른다
        EnemyController best = null;
        int bestIndex = int.MaxValue;

        for (EnemyController candidate = head, next; candidate is not null; candidate = next)
        {
            next = candidate.nextInCell;

            if (candidate == null)
            {
                candidate.UnlinkFromCell();   // 파괴됨: 색인에서 정리
                continue;
            }

            int index = AllEnemies.IndexOf(candidate);
            if (index >= 0 && index < bestIndex)
            {
                best = candidate;
                bestIndex = index;
            }
        }

        return best;
    }

    // 기존 GetEnemyAtCell (AllEnemies 선형 탐색)
    private static EnemyController FirstListedEnemyAt(Vector3Int cell)
    {
        foreach (EnemyController enemy in AllEnemies)
        {
            if (enemy != null && enemy.CurrentCell == cell)
                return enemy;
        }
        return null;
    }

    // ── 칸 색인 (GetEnemyAtCell) ─────────────────────────────
    // 칸마다 그 칸에 있는 적들을 적 안의 연결(nextInCell)로 잇는다. 할당이 없다.
    // 적의 생명주기로 관리한다: 칸을 받으면(SetCurrentCell) 옮기고, OnEnable에서 넣고(칸을 받기 전이면 (0,0,0)),
    // 파괴될 때(OnDestroy) 뺀다. OnDisable에서는 빼지 않는다(비활성 적을 목록에 직접 다시 넣어도 찾을 수 있게).
    // 파괴됐는데 OnDestroy가 불리지 않은 항목(에디터의 DestroyImmediate 등)은 조회하다 발견하면 정리한다.
    // 목록(AllEnemies) 소속은 조회할 때 확인하므로 AllEnemies는 일반 List 그대로다.

    private static readonly Dictionary<Vector3Int, EnemyController> CellHeads = new();
    private static int syncedListCount = -1;

    // AllEnemies의 마릿수가 바뀌었으면(스폰·죽음, 또는 에디터 도구가 직접 Add/Clear) 목록을 한 번 훑어,
    // 칸 색인에 없거나 칸이 어긋난 적(SetCurrentCell을 거치지 않고 칸이 정해진 적)을 다시 넣는다.
    // 마릿수가 그대로인 동안(한 라운드의 이동·경로 계산)은 아무것도 하지 않는다.
    private static void SyncIndexIfListChanged()
    {
        if (AllEnemies.Count == syncedListCount)
            return;

        syncedListCount = AllEnemies.Count;
        for (int i = 0; i < AllEnemies.Count; i++)
        {
            EnemyController enemy = AllEnemies[i];
            if (enemy != null && (!enemy.inCellIndex || enemy.indexedCell != enemy.CurrentCell))
                enemy.LinkToCell(enemy.CurrentCell);
        }
    }

    private bool inCellIndex;
    private Vector3Int indexedCell;
    private EnemyController nextInCell;

    private void SetCurrentCell(Vector3Int cell)
    {
        CurrentCell = cell;
        LinkToCell(cell);
        EnemyPerception.ReleaseSmokeAggro(this);
    }

    // 현재 칸으로 색인을 옮긴다 (이미 그 칸이면 그대로)
    private void LinkToCell(Vector3Int cell)
    {
        if (inCellIndex)
        {
            if (indexedCell == cell)
                return;
            UnlinkFromCell();
        }

        nextInCell = CellHeads.TryGetValue(cell, out EnemyController head) ? head : null;
        CellHeads[cell] = this;
        indexedCell = cell;
        inCellIndex = true;
    }

    private void UnlinkFromCell()
    {
        if (!inCellIndex)
            return;

        inCellIndex = false;

        if (!CellHeads.TryGetValue(indexedCell, out EnemyController head))
        {
            nextInCell = null;
            return;
        }

        if (ReferenceEquals(head, this))
        {
            if (nextInCell is null)
                CellHeads.Remove(indexedCell);
            else
                CellHeads[indexedCell] = nextInCell;
        }
        else
        {
            for (EnemyController previous = head; previous is not null; previous = previous.nextInCell)
            {
                if (ReferenceEquals(previous.nextInCell, this))
                {
                    previous.nextInCell = nextInCell;
                    break;
                }
            }
        }

        nextInCell = null;
    }

    public static bool HasHostileEnemies()
    {
        foreach (EnemyController enemy in AllEnemies)
        {
            if (enemy != null && enemy.IsHostile)
                return true;
        }
        return false;
    }

    public void SetFogVisible(bool isVisible)
    {
        if (spriteRenderers == null)
            spriteRenderers = GetComponentsInChildren<SpriteRenderer>();

        foreach (SpriteRenderer spriteRenderer in spriteRenderers)
        {
            if (spriteRenderer != null && spriteRenderer.enabled != isVisible)
                spriteRenderer.enabled = isVisible;
        }
    }
}

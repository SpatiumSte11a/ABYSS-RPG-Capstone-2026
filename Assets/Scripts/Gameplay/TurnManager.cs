using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public enum TurnState
{
    PlayerTurn,
    EnemyTurn,
    GameOver
}

public enum GameMode
{
    Exploration,
    Combat
}

public class TurnManager : MonoBehaviour
{
    public static TurnManager Instance { get; private set; }

    [Header("Turn Optimization Test")]
    [SerializeField] private bool useTurnOptimization = true;

    [Header("Turn Timing")]
    [SerializeField] private float enemyActionDelay = 0.03f;
    [SerializeField] private float turnEndDelay = 0.02f;
    [Tooltip("보이는 적들이 공격·예고를 모두 마친 뒤, 이번 턴에 걷기로 한 적들이 함께 한 칸 걷는 시간(초)")]
    [SerializeField, Min(0f)] private float enemyMoveDuration = 0.15f;
    [Tooltip("플레이어가 얼어서 자기 턴을 쉬어 넘길 때, 다음 적 턴 전에 잠깐 기다리는 시간(초). 얼음 연출을 볼 수 있게 한다")]
    [SerializeField, Min(0f)] private float frozenPlayerTurnDelay = 0.35f;

    [Header("Dungeon HP/MP Recovery (every N qualifying turns)")]
    [Tooltip("끄면 던전·슬라임 숲을 걷기만 해서 차는 기본 회복이 없다 (난이도). Physical Conditioning 스킬 회복은 그대로 된다")]
    [SerializeField] private bool baseDungeonRegen = false;
    [SerializeField, Min(1)] private int dungeonRecoveryEveryTurns = 4;
    [SerializeField, Range(0f, 100f)] private float exploreBaseHealthPercent = 2f;
    [SerializeField, Range(0f, 100f)] private float exploreBaseManaPercent = 3f;
    [SerializeField, Range(0f, 100f)] private float exploreConditionedHealthPercent = 5f;
    [SerializeField, Range(0f, 100f)] private float exploreConditionedManaPercent = 5f;
    [SerializeField, Range(0f, 100f)] private float combatConditionedHealthPercent = 2f;
    [SerializeField, Range(0f, 100f)] private float combatConditionedManaPercent = 3f;

    private int dungeonRecoveryProgress;
    private bool deliberateWaitOnCurrentTurn;
    private bool currentTurnStartedInCombat;

    [Header("Old System Simulation")]
    [SerializeField] private float oldEnemyDelay = 0.3f;

    [Header("Game Mode")]
    [SerializeField] private GameMode currentMode = GameMode.Exploration;

    [Header("Town Recovery (only Town, after a completed turn)")]
    [Tooltip("Percent of maximum HP restored per turn in Town. 10% reaches full health within at most 10 turns.")]
    [SerializeField, Range(1f, 100f)] private float townHealthRecoveryPercent = 10f;
    [Tooltip("Percent of maximum MP restored per turn in Town.")]
    [SerializeField, Range(1f, 100f)] private float townManaRecoveryPercent = 10f;

    public GameMode CurrentMode => currentMode;
    public bool IsInCombat => currentMode == GameMode.Combat;
    public TurnState CurrentState { get; private set; } = TurnState.PlayerTurn;
    public bool IsProcessingTurn { get; private set; }
    public bool CanPlayerAct => CurrentState == TurnState.PlayerTurn && !IsProcessingTurn;

    // Raised when the player's turn ends (skill cooldowns count down here).
    public event System.Action PlayerTurnEnded;
    public event System.Action<UnitStats, Vector3Int> UnitTurnStarted;
    public event System.Action RoundCompleted;
    // Finish queued attacks and effects before accepting the next player input.
    public event System.Func<IEnumerator> BeforePlayerTurn;
    private PlayerController turnPlayer;

    private FogOfWar fogOfWar;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    private void Start()
    {
        fogOfWar = FindFirstObjectByType<FogOfWar>();
    }

    public void EndPlayerTurn()
    {
        if (IsProcessingTurn || CurrentState == TurnState.GameOver)
            return;

        currentTurnStartedInCombat = IsInCombat;
        PlayerTurnEnded?.Invoke();
        StartCoroutine(ProcessEnemyTurn());
    }

    // 적 턴을 돌리고 플레이어 턴으로 돌아간다. 플레이어가 얼어 있으면 그 턴을 입력 없이 쉬고(FrozenStatus 한 턴 소비)
    // 같은 흐름으로 다음 라운드를 이어서 돈다. 재사용 대기·버프(PlayerTurnEnded), 상태 피해, RoundCompleted, BeforePlayerTurn은
    // 보통 턴과 똑같이 진행된다. 쉬는 턴은 의도한 대기(Deep Breathing 등)로 치지 않는다.
    // 동결은 남은 턴이 정해져 있고 얼음 바닥은 머무는 동안 다시 굴리지 않으므로 이 반복은 끝난다.
    private IEnumerator ProcessEnemyTurn()
    {
        IsProcessingTurn = true;
        while (true)
        {
            // 안쪽 단계를 그대로 펼쳐서 넘긴다(편집 모드 검사가 MoveNext로 돌려도 같은 순서로 실행된다)
            IEnumerator round = ProcessRound();
            while (round.MoveNext()) yield return round.Current;
            if (CurrentState == TurnState.GameOver) yield break;
            if (!ConsumeFrozenPlayerTurn()) break;

            if (frozenPlayerTurnDelay > 0f) yield return new WaitForSeconds(frozenPlayerTurnDelay);
            if (CurrentState == TurnState.GameOver) yield break;
            currentTurnStartedInCombat = IsInCombat;
            deliberateWaitOnCurrentTurn = true; // Frozen skipped turn cannot charge recovery.
            PlayerTurnEnded?.Invoke();
        }
        CurrentState = TurnState.PlayerTurn;
        IsProcessingTurn = false;
    }

    // 살아 있는 플레이어가 얼어 있으면 이번 턴 하나를 쉬게 하고 true. 자동 이동 경로는 여기서 멈춘다
    private bool ConsumeFrozenPlayerTurn()
    {
        if (turnPlayer == null) turnPlayer = FindAnyObjectByType<PlayerController>();
        if (turnPlayer == null || !turnPlayer.isActiveAndEnabled) return false;
        if (turnPlayer.TryGetComponent(out UnitStats unit) && unit.IsDead) return false;
        if (!turnPlayer.TryGetComponent(out FrozenStatus frozen) || !frozen.ConsumeTurn()) return false;
        turnPlayer.CancelAutoMovement();
        return true;
    }

    // 적 한 바퀴와 플레이어 턴 시작 처리(상태 피해, RoundCompleted, BeforePlayerTurn, 회복)
    private IEnumerator ProcessRound()
    {
        CurrentState = TurnState.EnemyTurn;

        List<EnemyController> enemies =
            new List<EnemyController>(EnemyController.AllEnemies);

        bool animatedAnyEnemy = false;

        if (fogOfWar == null)
            fogOfWar = FindFirstObjectByType<FogOfWar>();

        // 보이는 적의 걷기는 칸만 바로 옮기고, 그림은 루프 뒤에 한꺼번에 걷게 한다(공격·예고·소환은 차례대로 먼저)
        EnemyController.DeferMoves = true;
        foreach (EnemyController enemy in enemies)
        {
            if (enemy == null || !enemy.isActiveAndEnabled)
                continue;

            var unit = enemy.GetComponent<UnitStats>();
            SmokeScreen.RefreshPoisonBeforeTurn(unit, enemy.CurrentCell);
            UnitTurnStarted?.Invoke(unit, enemy.CurrentCell);
            if (CurrentState == TurnState.GameOver) break;
            if (enemy == null || (unit != null && unit.IsDead)) continue;

            // Apply status damage and consume frozen turns even for hidden enemies.
            bool frozenTurn = enemy.TryGetComponent(out FrozenStatus frozen) && frozen.ConsumeTurn();
            bool stunnedTurn = enemy.TryGetComponent(out StunnedStatus stunned) && stunned.ConsumeTurn();
            if (frozenTurn || stunnedTurn) continue;

            if (enemy.IsPassiveTrainingTarget) continue;

            bool visible = enemy.IsVisibleToPlayer(fogOfWar) || enemy.Memory.PendingWindUp == EnemyWindUp.WingDive;

            if (visible)
            {
                animatedAnyEnemy = true;

                yield return StartCoroutine(enemy.TakeTurn());
                if (turnPlayer == null) turnPlayer = FindAnyObjectByType<PlayerController>();
                if (turnPlayer != null && AthleticsRuntime.NeedsReactionAfterEnemy(turnPlayer))
                    yield return AthleticsRuntime.ProcessReactionAfterEnemy(turnPlayer);

                if (CurrentState == TurnState.GameOver)
                    break;

                if (useTurnOptimization)
                {
                    // 걷기만 한 적은 그림이 나중에 움직이므로 기다리지 않는다
                    if (enemyActionDelay > 0f && !EnemyController.HasDeferredMove(enemy))
                        yield return new WaitForSeconds(enemyActionDelay);
                }
                else
                {
                    yield return new WaitForSeconds(oldEnemyDelay);
                }
            }
            else
            {
                // Hidden enemies still perform their logical turn.
                enemy.TakeHiddenTurn();
                if (turnPlayer == null) turnPlayer = FindAnyObjectByType<PlayerController>();
                if (turnPlayer != null && AthleticsRuntime.NeedsReactionAfterEnemy(turnPlayer))
                    yield return AthleticsRuntime.ProcessReactionAfterEnemy(turnPlayer);

                if (CurrentState == TurnState.GameOver)
                    break;

                if (!useTurnOptimization)
                    yield return new WaitForSeconds(oldEnemyDelay);
            }
        }

        EnemyController.DeferMoves = false;
        if (CurrentState == TurnState.GameOver)
        {
            EnemyController.FlushDeferredMoves();
            yield break;
        }
        yield return EnemyController.PlayDeferredMoves(enemyMoveDuration);

        if (useTurnOptimization)
        {
            if (animatedAnyEnemy && turnEndDelay > 0f)
                yield return new WaitForSeconds(turnEndDelay);
        }
        else
        {
            if (turnEndDelay > 0f)
                yield return new WaitForSeconds(turnEndDelay);
        }

        if (CurrentState == TurnState.GameOver)
            yield break;

        if (currentMode == GameMode.Combat &&
            !EnemyController.HasHostileEnemies())
        {
            ExitCombat();
        }

        if (turnPlayer == null) turnPlayer = FindAnyObjectByType<PlayerController>();
        if (turnPlayer != null) UnitTurnStarted?.Invoke(turnPlayer.GetComponent<UnitStats>(), turnPlayer.CurrentCell);
        if (CurrentState == TurnState.GameOver) yield break;
        RoundCompleted?.Invoke();
        if (BeforePlayerTurn != null)
            foreach (System.Func<IEnumerator> action in BeforePlayerTurn.GetInvocationList())
            {
                yield return action();
                if (CurrentState == TurnState.GameOver) yield break;
            }

        // A safe town restores resources gradually; never apply this on scene entry.
        RestoreTownResourcesAfterTurn();
        RestoreDungeonResourcesAfterTurn();

        // Queued effects could have defeated the last hostile enemy.
        if (currentMode == GameMode.Combat && !EnemyController.HasHostileEnemies()) ExitCombat();
    }

    private void RestoreTownResourcesAfterTurn()
    {
        if (SceneManager.GetActiveScene().name != "Town" ||
            currentMode != GameMode.Exploration || CurrentState == TurnState.GameOver)
            return;

        if (turnPlayer == null)
            turnPlayer = FindAnyObjectByType<PlayerController>();
        if (turnPlayer == null || !turnPlayer.isActiveAndEnabled)
            return;

        PlayerPersistence persistence = turnPlayer.GetComponent<PlayerPersistence>();
        if (persistence != null && !persistence.IsRestored)
            return;

        UnitStats stats = turnPlayer.GetComponent<UnitStats>();
        if (stats == null || stats.IsDead)
            return;

        if (stats.CurrentHealth < stats.MaxHealth)
        {
            int hpPerTurn = Mathf.Max(1, Mathf.CeilToInt(stats.MaxHealth * townHealthRecoveryPercent * 0.01f));
            stats.Heal(hpPerTurn);
        }

        if (stats.CurrentMana < stats.MaxMana)
        {
            int mpPerTurn = Mathf.Max(1, Mathf.CeilToInt(stats.MaxMana * townManaRecoveryPercent * 0.01f));
            stats.RestoreMana(mpPerTurn);
        }
    }

    // Only a deliberate PlayerController.SkipTurn() marks a wait.
    // The mark is consumed once after the enemy phase (never by Update polling).
    public void MarkDeliberateWait()
    {
        if (CanPlayerAct) deliberateWaitOnCurrentTurn = true;
    }

    // Only active combat turns charge Physical Conditioning. Town recovery is separate.
    private void RestoreDungeonResourcesAfterTurn()
    {
        bool waited = deliberateWaitOnCurrentTurn;
        deliberateWaitOnCurrentTurn = false;
        bool combatTurn = currentTurnStartedInCombat || CurrentMode == GameMode.Combat;
        if (!combatTurn || CurrentState == TurnState.GameOver)
        {
            dungeonRecoveryProgress = 0;
            return;
        }
        string sceneName = SceneManager.GetActiveScene().name;
        if (!sceneName.StartsWith("Dungeon", System.StringComparison.Ordinal) && sceneName != "SlimeForest")
        {
            dungeonRecoveryProgress = 0;
            return;
        }
        if (turnPlayer == null) turnPlayer = FindAnyObjectByType<PlayerController>();
        if (turnPlayer == null || !turnPlayer.isActiveAndEnabled) return;
        PlayerPersistence persistence = turnPlayer.GetComponent<PlayerPersistence>();
        if (persistence != null && !persistence.IsRestored) return;
        UnitStats unit = turnPlayer.GetComponent<UnitStats>();
        if (unit == null || unit.IsDead) return;
        PlayerSkills skills = turnPlayer.GetComponent<PlayerSkills>();
        bool conditioned = false;
        if (skills != null)
        {
            foreach (Abyss.UI.UISkillData skill in skills.Learned)
                if (skill != null && skill.skillClass == Abyss.UI.SkillClass.Athletics && skill.skillId == "athletics.physicalconditioning")
                { conditioned = true; break; }
        }
        if (!conditioned) { dungeonRecoveryProgress = 0; return; }
        if (!waited && ++dungeonRecoveryProgress >= 4)
        {
            dungeonRecoveryProgress = 0;
            int hpRoom = Mathf.Max(0, Mathf.FloorToInt(unit.MaxHealth * .60f) - unit.CurrentHealth);
            int mpRoom = Mathf.Max(0, Mathf.FloorToInt(unit.MaxMana * .60f) - unit.CurrentMana);
            int hp = Mathf.Min(hpRoom, Mathf.Min(15, Mathf.CeilToInt(unit.MaxHealth * .08f)));
            int mp = Mathf.Min(mpRoom, Mathf.Min(12, Mathf.CeilToInt(unit.MaxMana * .06f)));
            if (hp > 0) unit.Heal(hp);
            if (mp > 0 && !unit.IsDead) unit.RestoreMana(mp);
        }
        if (CurrentMode != GameMode.Combat) dungeonRecoveryProgress = 0;
    }

    public void EnterCombat()
    {
        if (CurrentState == TurnState.GameOver ||
            currentMode == GameMode.Combat)
            return;

        dungeonRecoveryProgress = 0;
        currentMode = GameMode.Combat;
        Debug.Log("Combat Mode");
    }

    public void ExitCombat()
    {
        if (CurrentState == TurnState.GameOver ||
            currentMode == GameMode.Exploration)
            return;

        dungeonRecoveryProgress = 0;
        currentMode = GameMode.Exploration;
        Debug.Log("Exploration Mode");
    }

    public void GameOver()
    {
        CurrentState = TurnState.GameOver;
        IsProcessingTurn = false;
        Debug.Log("GAME OVER");
    }
}

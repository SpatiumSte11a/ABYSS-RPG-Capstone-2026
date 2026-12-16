using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections;
using System.Collections.Generic;
using UnityEngine.Tilemaps;

public class PlayerController : MonoBehaviour
{
    [SerializeField] private Grid grid;
    [SerializeField] private Camera mainCamera;
    [SerializeField] private Tilemap walls;
    [SerializeField] private Tilemap floor;

    private Vector3Int currentCell;
    private Queue<Vector3Int> currentPath = new();
    private bool isFollowingMousePath;
    // 전투 중 자동 이동: 클릭한 경로를 한 턴에 한 칸씩 걷는다. 두 번째 칸부터 매 칸 출발 전에 멈출지 확인한다
    private bool isCombatAutoMove;
    private int combatAutoSteps;
    private readonly List<EnemyController> combatSeenEnemies = new();
    private readonly List<EnemyController> combatVisibleEnemies = new();
    private FogOfWar combatFog;
    private UnitStats damageSource;

    // ABYSS_AUTO_INTERACTION_V3
    private Vector3Int? pendingChest;
    private NpcBase pendingNpc;

    private Vector3Int pendingKeyboardDirection = Vector3Int.zero;
    // 탐험 중 한 칸 이동(또는 적 턴) 동안 누른 WASD. 끝나면 바로 이어서 처리한다(연타가 씹히지 않게)
    private Vector3Int bufferedKeyboardDirection = Vector3Int.zero;

    private UnitFacing unitFacing;
    private UnitAttackEffects attackEffects;
    private UnitHop hop;

    [Header("Combat Timing")]
    [SerializeField] private float attackImpactDelay = 0.25f;
    [SerializeField] private float attackRecoveryDelay = 0.5f;

    [Header("Movement")]
    [SerializeField] private float moveDuration = 0.15f;

    private bool isActing;

    [Header("Trap Search")]
    [SerializeField] private Key searchKey = Key.Q;
    [SerializeField, Min(1)] private int trapSearchRadius = 3;
    [SerializeField] private TrapSearchPulse trapSearchEffect;

    public Vector3Int CurrentCell => currentCell;
    public Grid MovementGrid => grid;
    public Tilemap MovementFloor => floor;
    public Tilemap MovementWalls => walls;
    public bool HasFireLineOfSight(Vector3Int from, Vector3Int to) => walls != null && GridVision.HasLineOfSight(from, to, walls);
    public bool IsFloorTile(Vector3Int cell) => floor != null && floor.HasTile(cell);
    public bool IsWallTile(Vector3Int cell) => walls != null && walls.HasTile(cell);
    // 이동 규칙(바닥, 벽·막는 소품)만 본다. 적이 있는지는 따로 확인한다
    public bool IsWalkableCell(Vector3Int cell) => DungeonCellRules.IsWalkable(cell, floor, walls);
    // 스킬 이동 경로(SkillMovement). 일반 이동과 같은 GridPathfinder를 쓴다. 목적지가 비어 있는지는 부르는 쪽이 확인한다
    public List<Vector3Int> FindSkillPath(Vector3Int target) =>
        floor != null && walls != null ? GridPathfinder.FindPath(currentCell, target, floor, walls) : new List<Vector3Int>();
    public Camera MovementCamera => mainCamera;
    public bool IsActing => isActing;
    public bool HasQueuedMovement => currentPath.Count > 0;
    public IEnumerable<Vector3Int> QueuedPath => currentPath;
    public event System.Action<bool> MousePathSelected;

    public List<Vector3Int> GetMovementPreview(Vector3Int target)
    {
        if (WarriorBuffStatus.HoldsInPlace(this)) return new List<Vector3Int>();
        if (!DungeonCellRules.IsWalkable(target, floor, walls))
            return new List<Vector3Int>();

        if (floor == null || walls == null || target == currentCell ||
            !floor.HasTile(target) || walls.HasTile(target) ||
            EnemyController.GetEnemyAtCell(target) != null)
            return new List<Vector3Int>();
        return GridPathfinder.FindPath(currentCell, target, floor, walls);
    }

    public void Initialize(
    Grid newGrid,
    Camera newMainCamera,
    Tilemap newWalls,
    Tilemap newFloor)
    {
        grid = newGrid;
        mainCamera = newMainCamera;
        walls = newWalls;
        floor = newFloor;
    }

    public void PlaceAtCell(Vector3Int cell)
    {
        if (grid == null)
            return;

        currentCell = cell;
        transform.position = grid.GetCellCenterWorld(currentCell);
    }

    private void Start()
    {
        unitFacing = GetComponent<UnitFacing>();
        attackEffects = GetComponent<UnitAttackEffects>();
        hop = GetComponent<UnitHop>();
        if (TryGetComponent(out damageSource))
            damageSource.DamageTaken += StopCombatAutoMoveOnDamage;

        currentCell = grid.WorldToCell(transform.position);
        transform.position = grid.GetCellCenterWorld(currentCell);
        if (TryGetComponent(out AthleticsRuntime runtime)) runtime.ResetActionOrigin();
    }

    private void Update()
    {
        if (TurnManager.Instance == null)
            return;
        if (TryGetComponent(out AthleticsRuntime athletics) && athletics.BlocksPlayerInput) return;
        if (Abyss.UI.AbyssHUD.BlocksMovement) return;
        if (TryStopCombatAutoMoveByInput()) return;

        if (TurnManager.Instance.CurrentMode == GameMode.Exploration &&
    isFollowingMousePath &&
    Keyboard.current != null)
        {
            Vector3Int direction = Vector3Int.zero;

            if (Keyboard.current.wKey.wasPressedThisFrame)
                direction = Vector3Int.up;
            else if (Keyboard.current.sKey.wasPressedThisFrame)
                direction = Vector3Int.down;
            else if (Keyboard.current.aKey.wasPressedThisFrame)
                direction = Vector3Int.left;
            else if (Keyboard.current.dKey.wasPressedThisFrame)
                direction = Vector3Int.right;

            if (direction != Vector3Int.zero)
            {
                CancelAutoMovement();
                pendingKeyboardDirection = direction;
            }
        }

        if (TurnManager.Instance.CurrentMode == GameMode.Exploration &&
            !isFollowingMousePath &&
            (!TurnManager.Instance.CanPlayerAct || isActing))
        {
            Vector3Int direction = PressedKeyboardDirection();
            if (direction != Vector3Int.zero)
                bufferedKeyboardDirection = direction;
        }

        if (TurnManager.Instance.CurrentMode == GameMode.Exploration &&
            isFollowingMousePath &&
            (Keyboard.current.escapeKey.wasPressedThisFrame ||
             Keyboard.current.spaceKey.wasPressedThisFrame))
        {
            pendingChest = null;
            pendingNpc = null;
            currentPath.Clear();
            isFollowingMousePath = false;

            Debug.Log("Auto movement stopped");
        }

        if ((!TurnManager.Instance.CanPlayerAct || isActing) &&
            TurnManager.Instance.CurrentMode == GameMode.Exploration &&
            (isFollowingMousePath ||
             pendingKeyboardDirection != Vector3Int.zero))
        {
            if (!Abyss.UI.AbyssHUD.BlocksGameplayInput)
                HandleExplorationPathRedirectInput();
        }

        if (!TurnManager.Instance.CanPlayerAct || isActing)
            return;

        if (Keyboard.current != null &&
            Keyboard.current.eKey.wasPressedThisFrame &&
            NpcBase.TryTalkNearby(this))
            return;

        if (Keyboard.current != null &&
            Keyboard.current[searchKey].wasPressedThisFrame &&
            TrySearchTraps())
            return;

        if (pendingKeyboardDirection != Vector3Int.zero)
        {
            Vector3Int direction = pendingKeyboardDirection;
            pendingKeyboardDirection = Vector3Int.zero;
            bufferedKeyboardDirection = Vector3Int.zero;

            MoveToCell(currentCell + direction);
            return;
        }

        // 기억해 둔 키는 탐험 중일 때만 쓴다. 그사이 전투가 시작됐으면 버린다(전투는 한 번 누를 때 한 칸)
        if (bufferedKeyboardDirection != Vector3Int.zero)
        {
            Vector3Int direction = bufferedKeyboardDirection;
            bufferedKeyboardDirection = Vector3Int.zero;

            if (TurnManager.Instance.CurrentMode == GameMode.Exploration && !isFollowingMousePath)
            {
                MoveToCell(currentCell + direction);
                if (isActing || !TurnManager.Instance.CanPlayerAct)
                    return;
            }
        }

        HandleKeyboardInput();

        if (!TurnManager.Instance.CanPlayerAct || isActing)
            return;

        // 탐험 중 WASD를 누르고 있으면 한 칸이 끝날 때마다 계속 걷는다 (마우스 경로와 같은 속도)
        if (TryHeldKeyboardMove())
            return;

        if (!Abyss.UI.AbyssHUD.BlocksGameplayInput)
            HandleMouseInput();
        FollowCurrentPath();
    }

    private void HandleExplorationPathRedirectInput()
    {
        if (!Mouse.current.leftButton.wasPressedThisFrame)
            return;

        SetMousePath();
    }

    public void CancelAutoMovement()
    {
        pendingChest = null;
        pendingNpc = null;
        currentPath.Clear();
        bufferedKeyboardDirection = Vector3Int.zero;
        isFollowingMousePath = false;
        isCombatAutoMove = false;
    }

    private void OnDestroy()
    {
        if (damageSource != null)
            damageSource.DamageTaken -= StopCombatAutoMoveOnDamage;
    }

    // 전투 중 자동 이동 도중 피해를 받으면 멈춘다
    private void StopCombatAutoMoveOnDamage(int damage)
    {
        if (damage > 0 && isCombatAutoMove)
            CancelAutoMovement();
    }

    // 전투 중 자동 이동 도중 클릭·Esc·Space는 멈추기만 한다 (경로를 바꾸거나 턴을 넘기지 않는다)
    private bool TryStopCombatAutoMoveByInput()
    {
        if (!CanStopCombatAutoMove())
            return false;

        bool clicked = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame &&
                       !Abyss.UI.AbyssHUD.BlocksGameplayInput;
        bool stopKey = Keyboard.current != null &&
                       (Keyboard.current.escapeKey.wasPressedThisFrame || Keyboard.current.spaceKey.wasPressedThisFrame);
        if (!clicked && !stopKey)
            return false;

        CancelAutoMovement();
        Debug.Log("Auto movement stopped");
        return true;
    }

    private bool CanStopCombatAutoMove() =>
        isCombatAutoMove && currentPath.Count > 0 && TurnManager.Instance.IsInCombat;

    // 다음 칸이 적의 예고 칸이거나, 직전 칸에서 안 보이던 몬스터가 보이면 참
    private bool ShouldStopCombatAutoMove(Vector3Int nextCell)
    {
        if (EnemyTelegraph.IsTelegraphedByAnyEnemy(nextCell))
            return true;

        CollectVisibleEnemies(combatVisibleEnemies);
        bool spotted = false;
        foreach (EnemyController enemy in combatVisibleEnemies)
        {
            if (!combatSeenEnemies.Contains(enemy))
            {
                spotted = true;
                break;
            }
        }

        combatSeenEnemies.Clear();
        combatSeenEnemies.AddRange(combatVisibleEnemies);
        return spotted;
    }

    private void CollectVisibleEnemies(List<EnemyController> result)
    {
        result.Clear();
        if (combatFog == null)
            combatFog = FindAnyObjectByType<FogOfWar>();

        foreach (EnemyController enemy in EnemyController.AllEnemies)
        {
            if (enemy != null && !enemy.IsDead && !enemy.IsPassiveTrainingTarget && enemy.IsVisibleToPlayer(combatFog))
                result.Add(enemy);
        }
    }

    public void SkipTurn()
    {
        if (TurnManager.Instance == null || !TurnManager.Instance.CanPlayerAct ||
            isActing || Abyss.UI.AbyssHUD.HasOpenWindow) return;
        CancelAutoMovement();
        pendingKeyboardDirection = Vector3Int.zero;
        bufferedKeyboardDirection = Vector3Int.zero;
        TurnManager.Instance.MarkDeliberateWait();
        Debug.Log("Player skipped turn");
        int restored = 0;
        if (TryGetComponent<PlayerSkills>(out var skills))
            restored = skills.RecoverManaOnDeliberateWait();
        Abyss.UI.AbyssHUD.Notify(restored > 0
            ? "Deep Breathing: +" + restored + " MP."
            : "Turn skipped.");
        TurnManager.Instance.EndPlayerTurn();
    }

    public bool TrySearchTraps()
    {
        if (!isActiveAndEnabled || TurnManager.Instance == null || !TurnManager.Instance.CanPlayerAct ||
            isActing || Abyss.UI.PlayerInputLock.IsLocked || Abyss.UI.QuestEndingScreen.IsOpen ||
            Abyss.UI.AbyssHUD.BlocksMovement || Abyss.UI.AbyssHUD.HasOpenWindow ||
            Abyss.UI.UIDragIcon.IsDragging)
            return false;
        if (TryGetComponent<UnitStats>(out var stats) && stats.IsDead) return false;

        var trapGrid = FindAnyObjectByType<AbyssSpikeTrapGrid>();

        CancelAutoMovement();
        pendingKeyboardDirection = Vector3Int.zero;
        bufferedKeyboardDirection = Vector3Int.zero;
        int found = trapGrid != null && trapGrid.isActiveAndEnabled
            ? trapGrid.RevealNearbyTraps(this, trapSearchRadius) : 0;
        if (trapSearchEffect != null)
        {
            float cellSize = grid != null ? Mathf.Max(grid.cellSize.x, grid.cellSize.y) : 1f;
            Instantiate(trapSearchEffect).Play(transform.position, (trapSearchRadius * 2 + 1) * cellSize * 0.75f, false);
        }
        Abyss.UI.AbyssHUD.Notify(found > 0 ? $"Traps found: {found}" : "No new traps found.");
        TurnManager.Instance.EndPlayerTurn();
        return true;
    }

    public void PlayTrapDiscoveryEffect(Vector3Int cell)
    {
        if (trapSearchEffect == null || grid == null) return;
        Instantiate(trapSearchEffect).Play(grid.GetCellCenterWorld(cell),
            Mathf.Max(grid.cellSize.x, grid.cellSize.y) * 1.2f, true);
    }

    private void HandleKeyboardInput()
    {
        if (Keyboard.current.spaceKey.wasPressedThisFrame)
        {
            SkipTurn();
            return;
        }

        Vector3Int direction = Vector3Int.zero;

        if (Keyboard.current.wKey.wasPressedThisFrame)
            direction = Vector3Int.up;
        else if (Keyboard.current.sKey.wasPressedThisFrame)
            direction = Vector3Int.down;
        else if (Keyboard.current.aKey.wasPressedThisFrame)
            direction = Vector3Int.left;
        else if (Keyboard.current.dKey.wasPressedThisFrame)
            direction = Vector3Int.right;

        if (direction != Vector3Int.zero)
        {
            pendingChest = null;
            pendingNpc = null;
            currentPath.Clear();
            isFollowingMousePath = false;
            MoveToCell(currentCell + direction);
        }
    }

    // 이번 프레임에 새로 누른 WASD 방향 (없으면 zero). 기존 키 순서(W, S, A, D)를 따른다
    private static Vector3Int PressedKeyboardDirection()
    {
        if (Keyboard.current == null)
            return Vector3Int.zero;
        if (Keyboard.current.wKey.wasPressedThisFrame) return Vector3Int.up;
        if (Keyboard.current.sKey.wasPressedThisFrame) return Vector3Int.down;
        if (Keyboard.current.aKey.wasPressedThisFrame) return Vector3Int.left;
        if (Keyboard.current.dKey.wasPressedThisFrame) return Vector3Int.right;
        return Vector3Int.zero;
    }

    // 지금 누르고 있는 WASD 방향 (없으면 zero)
    private static Vector3Int HeldKeyboardDirection()
    {
        if (Keyboard.current == null)
            return Vector3Int.zero;
        if (Keyboard.current.wKey.isPressed) return Vector3Int.up;
        if (Keyboard.current.sKey.isPressed) return Vector3Int.down;
        if (Keyboard.current.aKey.isPressed) return Vector3Int.left;
        if (Keyboard.current.dKey.isPressed) return Vector3Int.right;
        return Vector3Int.zero;
    }

    // 탐험 중에만, 마우스 경로를 따라가지 않을 때만 누르고 있는 방향으로 한 칸 간다.
    // 벽 앞이라 움직이지 못했으면 false (그 프레임의 마우스 입력은 그대로 처리한다)
    private bool TryHeldKeyboardMove()
    {
        if (TurnManager.Instance.CurrentMode != GameMode.Exploration || isFollowingMousePath)
            return false;

        Vector3Int direction = HeldKeyboardDirection();
        if (direction == Vector3Int.zero)
            return false;

        MoveToCell(currentCell + direction);
        return isActing || !TurnManager.Instance.CanPlayerAct;
    }

    private void HandleMouseInput()
    {
        if (Mouse.current.rightButton.wasPressedThisFrame)
        {
            HandleAttackInput();
            return;
        }

        if (!Mouse.current.leftButton.wasPressedThisFrame)
            return;

        SetMousePath();
    }

    private void SetMousePath()
    {
        // 표시만 초기화합니다. 거절된 클릭은 기존 이동 경로를 취소하지 않습니다.
        MousePathSelected?.Invoke(false);
        Vector3Int clickedCell = GetMouseCell();

        pendingChest = null;
        pendingNpc = null;

        PlayerPropInteractor props =
            GetComponent<PlayerPropInteractor>();

        if (props != null && props.IsChest(clickedCell))
        {
            QueueInteraction(clickedCell, null);
            return;
        }

        if (NpcBase.TryFindAt(
            GetMouseWorld(), clickedCell, out NpcBase npc))
        {
            QueueInteraction(npc.HomeCell, npc);
            return;
        }

        if (clickedCell == currentCell)
            return;

        if (!floor.HasTile(clickedCell))
            return;

        if (walls.HasTile(clickedCell))
            return;

        if (EnemyController.GetEnemyAtCell(clickedCell) != null)
            return;

        if (!DungeonCellRules.IsWalkable(clickedCell, floor, walls)) return;

        List<Vector3Int> path = GetMovementPreview(clickedCell);

        pendingChest = null;
        pendingNpc = null;
        currentPath.Clear();

        if (path.Count == 0)
        {
            isFollowingMousePath = false;
            return;
        }

        pendingKeyboardDirection = Vector3Int.zero;
        bufferedKeyboardDirection = Vector3Int.zero;

        // 전투 중에도 전체 경로를 넣는다. 한 턴에 한 칸씩 걷고, 첫 칸은 지금처럼 바로 출발한다
        currentPath = new Queue<Vector3Int>(path);
        isCombatAutoMove = TurnManager.Instance.CurrentMode == GameMode.Combat;
        if (isCombatAutoMove)
        {
            combatAutoSteps = 0;
            CollectVisibleEnemies(combatSeenEnemies);
        }

        isFollowingMousePath = currentPath.Count > 0;

        if (isFollowingMousePath && mainCamera != null)
            mainCamera.GetComponent<CameraFollow>()?.ReturnToPlayer();
        isFollowingMousePath = currentPath.Count > 0;
        MousePathSelected?.Invoke(true);
    }

    // NPC 옆 8칸 중 걸어갈 수 있고 길이 가장 짧은 칸
    private void QueueInteraction(
        Vector3Int target, NpcBase npc)
    {
        CancelAutoMovement();

        pendingKeyboardDirection = Vector3Int.zero;
        bufferedKeyboardDirection = Vector3Int.zero;

        if (TurnManager.Instance == null ||
            TurnManager.Instance.IsInCombat)
        {
            Abyss.UI.AbyssHUD.Notify(
                "Cannot interact during combat.");
            return;
        }

        if (!CombatSystem.IsInAttackRange(
            currentCell, target, 1))
        {
            if (!TryCellNextTo(
                target, out Vector3Int destination))
            {
                Abyss.UI.AbyssHUD.Notify(
                    "No accessible path.");
                return;
            }

            List<Vector3Int> path =
                GetMovementPreview(destination);

            if (path.Count == 0)
                return;

            currentPath = new Queue<Vector3Int>(path);
            isFollowingMousePath = true;

            if (mainCamera != null)
                mainCamera.GetComponent<CameraFollow>()
                    ?.ReturnToPlayer();

            MousePathSelected?.Invoke(true);
        }

        pendingNpc = npc;

        if (npc == null)
            pendingChest = target;
    }

    private void CompletePendingInteraction()
    {
        if (!isActiveAndEnabled ||
            TurnManager.Instance == null ||
            !TurnManager.Instance.CanPlayerAct ||
            isActing ||
            TurnManager.Instance.IsInCombat ||
            Abyss.UI.PlayerInputLock.IsLocked)
            return;

        NpcBase npc = pendingNpc;
        Vector3Int? chest = pendingChest;

        pendingNpc = null;
        pendingChest = null;

        if (npc != null)
        {
            if (npc.IsNextTo(currentCell))
                npc.TryTalk(this);

            return;
        }

        if (!chest.HasValue ||
            !CombatSystem.IsInAttackRange(
                currentCell, chest.Value, 1))
            return;

        PlayerPropInteractor props =
            GetComponent<PlayerPropInteractor>();

        if (props != null &&
            props.IsChest(chest.Value) &&
            props.Open(chest.Value))
        {
            TurnManager.Instance.EndPlayerTurn();
        }
    }

    private bool TryCellNextTo(Vector3Int npcCell, out Vector3Int best)
    {
        best = currentCell;
        int bestLength = int.MaxValue;
        for (int y = -1; y <= 1; y++)
            for (int x = -1; x <= 1; x++)
            {
                Vector3Int cell = npcCell + new Vector3Int(x, y, 0);
                if ((x == 0 && y == 0) || !IsWalkableCell(cell) || EnemyController.GetEnemyAtCell(cell) != null) continue;
                List<Vector3Int> path = GetMovementPreview(cell);
                if (path.Count == 0 || path.Count >= bestLength) continue;
                bestLength = path.Count;
                best = cell;
            }
        return bestLength != int.MaxValue;
    }

    private Vector3 GetMouseWorld()
    {
        Vector2 mouseScreenPosition = Mouse.current.position.ReadValue();
        return mainCamera.ScreenToWorldPoint(new Vector3(mouseScreenPosition.x, mouseScreenPosition.y, -mainCamera.transform.position.z));
    }

    private Vector3Int GetMouseCell()
    {
        Vector2 mouseScreenPosition = Mouse.current.position.ReadValue();

        Vector3 mouseWorldPosition = mainCamera.ScreenToWorldPoint(
            new Vector3(
                mouseScreenPosition.x,
                mouseScreenPosition.y,
                -mainCamera.transform.position.z
            )
        );

        return grid.WorldToCell(mouseWorldPosition);
    }


    // Attack range of the equipped weapon (tiles).
    // Also used by the UI (TacticalOverlay) to highlight attackable enemies.
    public int GetAttackRange()
    {
        // Get equipped weapon
        EquipmentManager equipment =
            GetComponent<EquipmentManager>();

        EquipmentItemData weapon =
            equipment != null ? equipment.Weapon : null;

        int attackRange = weapon != null
            ? Mathf.Max(1, weapon.attackRange)
            : 1;

        // PER range bonus applies only to ranged and magic
        if (weapon != null &&
            (weapon.attackType == AttackType.Ranged ||
             weapon.attackType == AttackType.Magic))
        {
            CharacterAttributes attributes =
                GetComponent<CharacterAttributes>();

            if (attributes != null)
            {
                CalculatedStats stats =
                    CharacterStatCalculator.Calculate(attributes);

                attackRange += stats.WeaponRangeBonusTiles;
            }
        }

        return attackRange;
    }


    public bool UsesMagicWeapon => TryGetComponent<EquipmentManager>(out var equipment) &&
        equipment.Weapon != null && equipment.Weapon.attackType == AttackType.Magic;

    // 활 기본 공격 연출에만 쓴다. 사거리와 판정은 다른 무기와 같다
    private bool UsesBowWeapon => TryGetComponent<EquipmentManager>(out var equipment) &&
        equipment.Weapon != null && equipment.Weapon.attackType == AttackType.Ranged &&
        equipment.Weapon.weaponFamily == WeaponFamily.Bow;

    // 머리 위 기본 공격 연출과 몸 움직임(UnitAttackMotion)에만 쓴다. 마법 무기는 종류가 비어 있어도 지팡이 연출을 쓴다
    public WeaponFamily BasicAttackWeaponFamily
    {
        get
        {
            if (!TryGetComponent<EquipmentManager>(out var equipment) || equipment.Weapon == null)
                return WeaponFamily.Unspecified;

            if (equipment.Weapon.attackType == AttackType.Magic)
                return WeaponFamily.Staff;

            return equipment.Weapon.weaponFamily;
        }
    }

    public bool CanBasicAttackCell(Vector3Int cell) =>
        CombatSystem.IsInAttackRange(currentCell, cell, GetAttackRange()) &&
        HasFireLineOfSight(currentCell, cell);

    private void HandleAttackInput()
    {
        Vector3Int targetCell = GetMouseCell();

        PlayerPropInteractor props = GetComponent<PlayerPropInteractor>();
        if (props != null && props.IsBreakable(targetCell))
        {
            if (!CanBasicAttackCell(targetCell)) return;
            CancelAutoMovement();
            StartCoroutine(AttackProp(props, targetCell, targetCell - currentCell));
            return;
        }

        EnemyController enemy =
            EnemyController.GetEnemyAtCell(targetCell);

        if (enemy == null)
        {
            // Ctrl 수동 공격: 적이 없는 바닥 칸도 사거리 안이면 공격한다 (헛치기, 턴을 쓴다)
            if (ManualAttack.IsHeld && targetCell != currentCell &&
                IsWalkableCell(targetCell) && CanBasicAttackCell(targetCell))
            {
                CancelAutoMovement();
                StartCoroutine(AttackProp(null, targetCell, targetCell - currentCell));
            }
            return;
        }

        // Square range: includes diagonals and corners
        if (!CanBasicAttackCell(targetCell))
        {
            return;
        }

        pendingChest = null;
        pendingNpc = null;
        currentPath.Clear();
        isFollowingMousePath = false;

        Vector3Int attackDirection =
            targetCell - currentCell;

        StartCoroutine(
            AttackEnemy(enemy, attackDirection)
        );
    }


    private IEnumerator AttackProp(PlayerPropInteractor props, Vector3Int cell, Vector3Int direction)
    {
        isActing = true;
        if (unitFacing != null) unitFacing.FaceDirection(direction);
        WeaponFamily family = BasicAttackWeaponFamily;
        Vector3 from = attackEffects != null ? attackEffects.BodyCenter : transform.position;
        Vector3 target = grid != null ? grid.GetCellCenterWorld(cell) : transform.position + (Vector3)direction;
        float prepare = attackEffects != null ? attackEffects.PlayBasicWeaponAttack(family, direction) : 0f;
        if (prepare > 0f) yield return new WaitForSeconds(prepare);
        if (!UnitAttackMotion.CanRelease(this))
        {
            UnitAttackMotion.CancelFor(this);
            isActing = false;
            yield break;
        }
        if (attackEffects != null) attackEffects.ReleaseBasicWeaponAttack(family, direction);
        if (UsesMagicWeapon && attackEffects != null)
            yield return attackEffects.PlayMagicAttack(target);
        else if (UsesBowWeapon && attackEffects != null && attackEffects.HasBowShot)
            yield return new WaitForSeconds(attackEffects.PlayBowAttackAt(target, from));
        else
            yield return new WaitForSeconds(attackImpactDelay);
        if (props != null) props.Hit(cell);
        yield return new WaitForSeconds(attackRecoveryDelay);
        isActing = false;
        if (TurnManager.Instance != null) TurnManager.Instance.EndPlayerTurn();
    }


    private IEnumerator AttackEnemy(
    EnemyController enemy,
    Vector3Int attackDirection)
    {
        isActing = true;

        unitFacing.FaceDirection(attackDirection);

        // 머리 위 무기 연출은 장착 무기에 맞춰 여기서 한 번만 띄운다. 화살/마법 탄, 기다리기, 판정은 아래 그대로다
        // 활·지팡이는 몸을 앞으로 기울이는 시간만큼 기다렸다가 쏜다. 근접 무기는 기다리지 않고 바로 숙인다
        // 화살 출발점과 마법 탄 목표는 기울이기 전에 정해서 몸 자세가 경로와 날아가는 시간을 바꾸지 않게 한다
        WeaponFamily family = BasicAttackWeaponFamily;
        Vector3 bodyCenter = attackEffects.BodyCenter;
        Vector3 enemyPosition = enemy.transform.position;
        float prepare = attackEffects.PlayBasicWeaponAttack(family, attackDirection);

        if (prepare > 0f)
        {
            yield return new WaitForSeconds(prepare);

            // 준비 중에 죽거나 꺼졌으면 쏘지 않는다. 턴은 넘기지 않는다
            if (enemy == null || !UnitAttackMotion.CanRelease(this))
            {
                UnitAttackMotion.CancelFor(this);
                isActing = false;
                yield break;
            }
        }

        attackEffects.ReleaseBasicWeaponAttack(family, attackDirection);

        // 활은 화살이 일정한 속도로 날아가므로 거리에 따라 날아가는 시간만큼 기다렸다가 판정한다. 판정은 검과 같다
        bool bowShot = UsesBowWeapon && attackEffects.HasBowShot;
        Vector3 bowImpactPoint = Vector3.zero;
        float impactDelay = attackImpactDelay;

        if (UsesMagicWeapon)
            yield return attackEffects.PlayMagicAttack(enemyPosition);
        else
        {
            if (bowShot)
                impactDelay = attackEffects.PlayBowAttack(enemy, bodyCenter, out bowImpactPoint);

            yield return new WaitForSeconds(impactDelay);
        }


        // 쌍단검 기본 공격: 한 행동 안에서 각각 60% 위력으로 독립 판정한다.
        int basicHits = family == WeaponFamily.Dagger ? 2 : 1;
        for (int hitIndex = 0; hitIndex < basicHits; hitIndex++)
        {
            if (hitIndex > 0)
            {
                yield return new WaitForSeconds(.15f);
                if (enemy == null || enemy.GetComponent<UnitStats>() == null || enemy.GetComponent<UnitStats>().IsDead ||
                    !UnitAttackMotion.CanRelease(this)) break;
                attackEffects.ReleaseBasicWeaponAttack(family, attackDirection);
            }
            if (enemy != null)
            {
                UnitStats playerStats = GetComponent<UnitStats>();
                UnitStats enemyStats = enemy.GetComponent<UnitStats>();

                if (playerStats != null && enemyStats != null && !enemyStats.IsDead)
                {
                    // 궁수 Focus는 판정 직전에 이번 공격 행동으로 옮긴다(빗나가도 쓰인다)
                    SkillCombatEffects skillEffects = GetComponent<SkillCombatEffects>();
                    if (hitIndex == 0 && skillEffects != null)
                        skillEffects.BeginAttackAction();

                    // 배운 패시브(Sword Mastery, Relentless Pursuit)는 타격마다 같은 값이다. 행동이 끝나야 연속 공격 수가 바뀐다
                    float passiveScale = skillEffects != null ? skillEffects.BasicDamageScale(enemyStats) : 1f;
                    float basicDamageMultiplier = (family == WeaponFamily.Dagger ? .6f : 1f) * passiveScale;

                    CombatResult result =
                        CombatSystem.ResolveAttack(playerStats, enemyStats, null, basicDamageMultiplier: basicDamageMultiplier);

                    // 빗나감/회피도 넘겨서 MISS/DODGE가 뜨게 한다
                    int applied = enemyStats.ApplyCombatResult(result);
                    WarriorLifestealStatus.OnDirectDamage(playerStats, enemyStats, applied);

                    // 도적 Poison Coating: 명중하고 살아 있으면 독을 묻힌다
                    if (result.hit && skillEffects != null)
                        skillEffects.OnDirectHit(enemyStats);

                    // 맞은 순간 연출(멈춤·밀림). 마법 기본 공격은 StaffBasicImpact가, 활은 ArcherBasicImpact가 있어서 공용 명중 효과를 더 띄우지 않는다
                    UnitImpactFeedback.Report(this, enemyStats, result, applied, !UsesMagicWeapon && !bowShot);

                    if (bowShot)
                        attackEffects.PlayBowImpact(enemy, bowImpactPoint, result, applied);

                    if (result.damage > 0)
                    {
                        // 이번 공격으로 쓰러뜨렸을 때만 경험치를 준다
                        if (applied > 0 && enemyStats.IsDead)
                        {
                            PlayerProgression progression =
                                GetComponent<PlayerProgression>();

                            EnemyExperienceReward reward =
                                enemy.GetComponent<EnemyExperienceReward>();

                            if (progression != null && reward != null)
                            {
                                progression.AddExperience(reward.Experience);
                            }
                        }

                        Debug.Log(
                            $"ATTACK RESULT: " +
                            $"Damage={result.damage}, " +
                            $"Critical={result.critical}, " +
                            $"Blocked={result.blocked}"
                        );
                    }
                    else if (result.dodged)
                    {
                        Debug.Log("ATTACK RESULT: Enemy dodged!");
                    }
                    else
                    {
                        Debug.Log("ATTACK RESULT: Miss!");
                    }
                }
            }


        }

        yield return new WaitForSeconds(attackRecoveryDelay);

        isActing = false;

        TurnManager.Instance.EndPlayerTurn();
    }

    private void MoveToCell(Vector3Int targetCell)
    {
        if (WarriorBuffStatus.HoldsInPlace(this)) { CancelAutoMovement(); return; }
        if (!DungeonCellRules.IsWalkable(targetCell, floor, walls)) return;

        if (!floor.HasTile(targetCell))
            return;

        if (walls.HasTile(targetCell))
            return;

        EnemyController enemy = EnemyController.GetEnemyAtCell(targetCell);

        if (enemy != null)
            return;

        // 얼어붙은 바닥(Frost Storm)에 발이 묶인 턴: 움직이지 않고 턴만 쓴다. 누른 방향은 다음 턴에 이어서 간다
        if (HoldOnFrost(targetCell))
        {
            pendingKeyboardDirection = targetCell - currentCell;
            return;
        }

        // 슬라임 점액(SlimePuddles)에 발이 붙은 턴: 전투 중 점액 칸에서 나가려면 한 턴이 더 든다.
        // 다음 턴에 저절로 걷지 않는다 (다시 눌러야 움직인다)
        if (HoldOnSlime(targetCell))
        {
            pendingKeyboardDirection = Vector3Int.zero;
            return;
        }

        Vector3Int moveDirection = targetCell - currentCell;

        unitFacing.FaceDirection(moveDirection);

        StartCoroutine(MoveRoutine(targetCell));
    }

    private IEnumerator MoveRoutine(Vector3Int targetCell)
    {
        isActing = true;

        yield return StepRoutine(targetCell);

        // Sprint: keyboard continues straight; mouse path can turn a cardinal corner.
        if (TryGetComponent(out AthleticsRuntime sprint) && sprint.SprintTurns > 0)
        {
            bool mousePath = isFollowingMousePath;
            Vector3Int bonusCell = default;
            bool hasBonus;
            if (mousePath)
            {
                hasBonus = currentPath.Count > 0;
                if (hasBonus) bonusCell = currentPath.Peek();
                hasBonus = hasBonus && sprint.CanSprintPathCell(targetCell, bonusCell);
            }
            else hasBonus = sprint.TrySprintExtraCell(targetCell, out bonusCell);
            if (hasBonus)
            {
                sprint.TriggerCellHazards(targetCell);
                if (TryGetComponent(out UnitStats sprintStats) && !sprintStats.IsDead &&
                    CurrentCell == targetCell && sprint.CanSprintPathCell(targetCell, bonusCell) &&
                    (!mousePath || (isFollowingMousePath && currentPath.Count > 0 && currentPath.Peek() == bonusCell)))
                {
                    if (mousePath) currentPath.Dequeue();
                    if (unitFacing != null) unitFacing.FaceDirection(bonusCell - targetCell);
                    yield return StepRoutine(bonusCell);
                    sprint.TriggerCellHazards(bonusCell);
                }
            }
        }

        isActing = false;

        TurnManager.Instance.EndPlayerTurn();
    }

    // 스킬(물러나기·기습)이 미리 정한 상하좌우 한 칸으로 옮긴다. 턴은 넘기지 않는다(스킬이 끝날 때 한 번 넘긴다).
    // 걷기 직전에 다시 확인해서 그사이 막혔으면(벽·소품·적) 움직이지 않는다. 결과는 CurrentCell로 확인한다.
    public IEnumerator SkillStep(Vector3Int targetCell)
    {
        if (WarriorBuffStatus.HoldsInPlace(this)) yield break;
        Vector3Int direction = targetCell - currentCell;
        if (Mathf.Abs(direction.x) + Mathf.Abs(direction.y) != 1 || !IsWalkableCell(targetCell) ||
            EnemyController.GetEnemyAtCell(targetCell) != null)
            yield break;

        if (unitFacing != null)
            unitFacing.FaceDirection(direction);

        yield return StepRoutine(targetCell);
    }

    public IEnumerator SkillLeap(Vector3Int destination)
    {
        if (!SkillMovement.CanSmokeLeap(this,destination,3)) yield break;
        bool busy=isActing;isActing=true;
        Vector3 start=transform.position;Vector3 end=grid.GetCellCenterWorld(destination);end.z=start.z;
        Vector3Int direction=destination-currentCell;if(unitFacing!=null)unitFacing.FaceDirection(direction);
        if(hop!=null)hop.Land();
        try
        {
            float elapsed=0;const float duration=.25f;
            do
            {
                if(TryGetComponent(out UnitStats stats) && stats.IsDead)yield break;
                elapsed=Application.isPlaying?Mathf.Min(duration,elapsed+Time.deltaTime):duration;
                float u=elapsed/duration;
                transform.position=Vector3.Lerp(start,end,u)+Vector3.up*(Mathf.Sin(u*Mathf.PI)*.45f);
                if(elapsed>=duration)break;
                yield return null;
            }while(true);
            if(!IsWalkableCell(destination)||EnemyController.GetEnemyAtCell(destination)!=null){transform.position=start;yield break;}
            currentCell=destination;transform.position=end;
        }
        finally {isActing=busy;}
    }

    // A fast continuous dash follows each cardinal segment, including corners; never hops or cuts through walls.
    public IEnumerator SkillDashPath(IReadOnlyList<Vector3Int> path)
    {
        // 회피 스텝의 5x5 모서리 칸은 4걸음이 필요하다
        if (path == null || path.Count == 0 || path.Count > 4 || WarriorBuffStatus.HoldsInPlace(this)) yield break;
        Vector3Int previous = currentCell;
        foreach (var cell in path)
        {
            Vector3Int step = cell - previous;
            if (step.z != 0 || Mathf.Abs(step.x) + Mathf.Abs(step.y) != 1 || !SkillMovement.IsFreeCell(this, cell)) yield break;
            previous = cell;
        }
        bool busy = isActing; isActing = true; if (hop != null) hop.Land();
        try
        {
            foreach (var cell in path)
            {
                if (!SkillMovement.IsFreeCell(this, cell)) yield break;
                if (unitFacing != null) unitFacing.FaceDirection(cell-currentCell);
                Vector3 start=transform.position,end=grid.GetCellCenterWorld(cell);end.z=start.z;
                float t=0; const float duration=.065f;
                do
                {
                    if (TryGetComponent(out UnitStats stats) && stats.IsDead) yield break;
                    t=Application.isPlaying?Mathf.Min(duration,t+Time.deltaTime):duration;
                    transform.position=Vector3.Lerp(start,end,t/duration);
                    if(t>=duration)break;yield return null;
                }while(true);
                if (!SkillMovement.IsFreeCell(this, cell)) { transform.position=start; yield break; }
                currentCell=cell;transform.position=end;
            }
        }
        finally { isActing=busy; }
    }

    public static float ChargeDuration(int cells) => cells <= 0 ? 0f : .07f + .035f * Mathf.Min(cells, 3);
    public static float ChargeProgress(float time) => Mathf.Pow(Mathf.Clamp01(time), 1.35f);

    // One accelerating sweep across the route: no per-cell easing or walking hop.
    // Cells are still checked individually so a charge cannot pass a wall or a unit.
    public IEnumerator SkillCharge(IReadOnlyList<Vector3Int> requestedPath)
    {
        if (requestedPath == null || requestedPath.Count == 0 || WarriorBuffStatus.HoldsInPlace(this)) yield break;
        var path = new List<Vector3Int>(3);
        Vector3Int previous = currentCell;
        Vector3Int direction = requestedPath[0] - currentCell;
        if (Mathf.Abs(direction.x) + Mathf.Abs(direction.y) != 1 || direction.z != 0) yield break;
        for (int i = 0; i < requestedPath.Count && i < 3; i++)
        {
            Vector3Int cell = requestedPath[i];
            if (cell - previous != direction || !IsWalkableCell(cell) || EnemyController.GetEnemyAtCell(cell) != null) break;
            path.Add(cell); previous = cell;
        }
        if (path.Count == 0) yield break;
        bool wasActing = isActing;
        isActing = true;
        if (unitFacing != null) unitFacing.FaceDirection(direction);
        if (hop != null) hop.Land();
        Vector3 start = transform.position;
        Vector3 end = grid.GetCellCenterWorld(path[path.Count - 1]); end.z = start.z;
        float duration = ChargeDuration(path.Count), elapsed = 0;
        int entered = 0;
        try
        {
            do
            {
                if (TryGetComponent(out UnitStats stats) && stats.IsDead) yield break;
                elapsed = Application.isPlaying ? Mathf.Min(duration, elapsed + Time.deltaTime) : duration;
                float travel = ChargeProgress(elapsed / duration);
                int reached = Mathf.Min(path.Count, Mathf.FloorToInt(travel * path.Count + .5f));
                while (entered < reached)
                {
                    Vector3Int cell = path[entered];
                    if (!IsWalkableCell(cell) || EnemyController.GetEnemyAtCell(cell) != null)
                    {
                        Vector3 stop = grid.GetCellCenterWorld(currentCell); stop.z = start.z;
                        transform.position = stop;
                        yield break;
                    }
                    currentCell = cell; entered++;
                }
                transform.position = Vector3.LerpUnclamped(start, end, travel);
                if (elapsed >= duration) break;
                yield return null;
            } while (true);
        }
        finally { isActing = wasActing; }
    }

    // 한 칸 이동 연출. 편집 모드 검사에서는 바로 도착한다
    private IEnumerator StepRoutine(Vector3Int targetCell)
    {
        Vector3 startPosition = transform.position;
        Vector3 targetPosition = grid.GetCellCenterWorld(targetCell);

        targetPosition.z = startPosition.z;

        // 슬라임 점액 칸을 드나드는 걸음은 느리게 움직인다
        float stepDuration = moveDuration * SlimePuddles.StepDurationScale(currentCell, targetCell);

        currentCell = targetCell;

        float elapsedTime = 0f;

        while (Application.isPlaying && elapsedTime < stepDuration)
        {
            elapsedTime += Time.deltaTime;

            float progress = Mathf.Clamp01(
                elapsedTime / stepDuration
            );

            // 출발과 도착할 때 살짝 느려지게 해서 부드럽게 움직인다
            float smoothProgress = Mathf.SmoothStep(0f, 1f, progress);

            transform.position = Vector3.Lerp(
                startPosition,
                targetPosition,
                smoothProgress
            );

            if (hop != null)
                hop.SetStepProgress(progress);

            yield return null;
        }

        transform.position = targetPosition;

        if (hop != null)
            hop.Land();
    }

    private void FollowCurrentPath()
    {
        if (!isActiveAndEnabled ||
            isActing ||
            TurnManager.Instance == null ||
            !TurnManager.Instance.CanPlayerAct ||
            Abyss.UI.PlayerInputLock.IsLocked)
            return;

        if (pendingChest.HasValue || pendingNpc != null)
        {
            if (TurnManager.Instance.IsInCombat)
            {
                CancelAutoMovement();
                return;
            }

            if (currentPath.Count == 0)
            {
                isFollowingMousePath = false;
                CompletePendingInteraction();
                return;
            }
        }

        if (currentPath.Count == 0)
        {
            isFollowingMousePath = false; 
            isCombatAutoMove = false;
            return;
        }

        Vector3Int nextCell = currentPath.Peek();

        if (!DungeonCellRules.IsWalkable(nextCell, floor, walls))
        {
            pendingChest = null;
            pendingNpc = null;
            currentPath.Clear();
            isFollowingMousePath = false;
            return;
        }

        if (EnemyController.GetEnemyAtCell(nextCell) != null)
        {
            pendingChest = null;
            pendingNpc = null;
            currentPath.Clear();
            isFollowingMousePath = false;
            return;
        }

        // 전투 중 자동 이동: 두 번째 칸부터 예고 칸 앞이거나 몬스터가 새로(다시) 보이면 멈춘다
        if (isCombatAutoMove && TurnManager.Instance.IsInCombat && combatAutoSteps > 0 &&
            ShouldStopCombatAutoMove(nextCell))
        {
            CancelAutoMovement();
            return;
        }

        // 호환용: 얼어 있으면(FrozenStatus) 경로를 그대로 두고 턴만 쓴다. 보통은 TurnManager가 언 턴을 먼저 넘긴다
        if (HoldOnFrost(nextCell))
            return;

        // 점액에 발이 붙었으면 경로를 그대로 두고 턴만 쓴다
        if (HoldOnSlime(nextCell))
            return;

        if (isCombatAutoMove)
            combatAutoSteps++;
        currentPath.Dequeue();
        MoveToCell(nextCell);
    }

    // 얼어 있으면 제자리에서 턴을 넘긴다. FrostedGround.HoldsInPlace는 확률·연출 없이 현재 동결 상태만 알려준다
    private bool HoldOnFrost(Vector3Int targetCell)
    {
        if (!FrostedGround.HoldsInPlace(this, currentCell))
            return false;

        StartCoroutine(HoldRoutine(targetCell - currentCell));
        return true;
    }

    // 점액에 발이 붙었으면 제자리에서 버둥거리고 턴을 넘긴다 (SlimePuddles.TryHoldPlayer: 점액 칸마다 한 번)
    private bool HoldOnSlime(Vector3Int targetCell)
    {
        if (!SlimePuddles.TryHoldPlayer(this))
            return false;

        StartCoroutine(SlimeHoldRoutine(targetCell - currentCell));
        return true;
    }

    private IEnumerator SlimeHoldRoutine(Vector3Int direction)
    {
        isActing = true;

        if (unitFacing != null && direction != Vector3Int.zero)
            unitFacing.FaceDirection(direction);

        Abyss.UI.AbyssHUD.Notify("Your feet are stuck in slime.");

        // 가려는 쪽으로 살짝 끌려갔다가 돌아온다
        Vector3 start = transform.position;
        Vector3 pull = start + new Vector3(direction.x, direction.y, 0f) * 0.15f;
        float elapsed = 0f;
        float duration = moveDuration * 2f;
        while (Application.isPlaying && elapsed < duration)
        {
            elapsed += Time.deltaTime;
            transform.position = Vector3.Lerp(start, pull, Mathf.Sin(Mathf.Clamp01(elapsed / duration) * Mathf.PI));
            yield return null;
        }
        transform.position = start;

        isActing = false;

        TurnManager.Instance.EndPlayerTurn();
    }

    private IEnumerator HoldRoutine(Vector3Int direction)
    {
        isActing = true;

        if (unitFacing != null && direction != Vector3Int.zero)
            unitFacing.FaceDirection(direction);

        Abyss.UI.AbyssHUD.Notify("You are frozen.");

        yield return new WaitForSeconds(moveDuration);

        isActing = false;

        TurnManager.Instance.EndPlayerTurn();
    }
}

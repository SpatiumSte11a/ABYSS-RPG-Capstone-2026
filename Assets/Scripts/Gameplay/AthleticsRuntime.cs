using System;
using System.Collections;
using System.Collections.Generic;
using Abyss.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

// Athletics gameplay for all character classes. No dependency on the skill tree UI.
// Added to the Player at runtime by PlayerSkills.Awake/Start; never put this on HUD.
[DisallowMultipleComponent]
public sealed class AthleticsRuntime : MonoBehaviour
{
    public const string Prefix = "athletics.";
    private static readonly HashSet<string> Known = new HashSet<string>
    {
        "leap", "evasion", "deepbreathing", "dash", "kick", "physicalconditioning",
        "endurance", "sprint", "momentum", "escapeartist", "agilerecovery",
        "lastpush", "fightingthroughpain", "secondwind"
    };

    private PlayerSkills skills;
    private PlayerController player;
    private UnitStats stats;
    private TurnManager turns;

    // Selection mode belongs to gameplay and does not depend on the HUD structure.
    private UISkillData selected;
    private bool selectingReaction;
    private bool busy;
    private bool lastPushPending;
    private bool reactionFinished;
    private bool reactionUsed;
    private bool secondWindUsed;
    private bool suppressPainOnActivation;
    private bool painFresh;
    private int painTurns;
    private int painRecoveredMana;
    private int painHealedThisTurn;
    private int sprintTurns;
    private bool sprintFresh;
    private bool previousActionMoved;
    private Vector3Int actionOrigin;
    private int escapeCooldown;
    private int lastPushCooldown;
    private int reactionDodgePhases;

    public bool BlocksPlayerInput => busy || selected != null || selectingReaction;
    public bool IsSelecting => selected != null || selectingReaction;
    // 대시·도약·마지막 저력으로 칸을 옮기는 중. 이 동안은 다른 스킬·아이템을 쓸 수 없다(PlayerSkills/InventoryActions.CanAct)
    public bool IsMoving => busy;
    public static bool IsMovingUnit(Component unit) =>
        unit != null && unit.TryGetComponent(out AthleticsRuntime runtime) && runtime.busy;

    // HUD 버프 아이콘이 읽는 남은 턴(읽기 전용)
    public int SprintTurns => sprintTurns;
    public int PainTurns => painTurns;
    public int ReactionDodgePhases => reactionDodgePhases;

    private int cancelledFrame = -1;

    // Esc: 대상 고르기(또는 마지막 저력 선택)를 취소했으면 true. 이번 프레임에 이미 취소했어도 true라서
    // HUD가 같은 Esc로 게임 메뉴를 열지 않는다. 이동 중에는 취소하지 않는다.
    public bool HandleEscape()
    {
        if (cancelledFrame == Time.frameCount) return true;
        if (busy || !IsSelecting) return false;
        CancelSelection();
        return true;
    }

    // 다른 스킬을 누르면 지금 고르던 체술 대상 선택을 끝낸다(마지막 저력 선택과 이동 중은 그대로 둔다)
    public static void CancelTargeting(PlayerSkills owner)
    {
        if (owner == null || !owner.TryGetComponent(out AthleticsRuntime runtime)) return;
        if (!runtime.busy && !runtime.selectingReaction && runtime.selected != null) runtime.CancelSelection();
    }

    // ── 대상 미리보기 (AthleticsRangeOverlay가 읽는다. 클릭할 때와 같은 판정 함수를 쓴다) ─────────

    // Dash 최대 거리: 기본 4칸, 직전 행동이 이동이고 Momentum을 배웠으면 +1
    private int DashReach => 4 + (previousActionMoved && Learned("momentum") ? 1 : 0);

    // 지금 고르는 스킬이 닿는 최대 거리 (미리보기가 살펴볼 범위). 고르는 중이 아니면 0
    public int TargetReach =>
        selectingReaction ? 5 :
        selected == null ? 0 :
        selected.skillId == Prefix + "leap" ? Mathf.Max(1, selected.range) :
        selected.skillId == Prefix + "kick" ? 1 : DashReach;

    // 발차기는 적을 고르고, 나머지(Leap, Dash, Last Push)는 갈 칸을 고른다
    public bool IsChoosingEnemy => !selectingReaction && selected != null && selected.skillId == Prefix + "kick";

    // cell을 지금 클릭하면 받아들여지는지. path가 있으면 지나갈 칸(도착 칸 포함)을 담는다
    public bool CanTargetCell(Vector3Int cell, List<Vector3Int> path = null)
    {
        path?.Clear();
        if (player == null || !IsSelecting || busy) return false;
        if (IsChoosingEnemy)
        {
            EnemyController enemy = EnemyController.GetEnemyAtCell(cell);
            return enemy != null && !enemy.IsDead && EnemyController.GridDistance(player.CurrentCell, cell) == 1;
        }
        if (!selectingReaction && selected.skillId == Prefix + "leap")
        {
            if (!TryBuildLeap(cell, Mathf.Max(1, selected.range))) return false;
            path?.Add(cell);
            return true;
        }
        if (!TryBuildPath(cell, selectingReaction ? 5 : DashReach, out List<Vector3Int> built)) return false;
        path?.AddRange(built);
        return true;
    }
    public bool SecondWindUsed => secondWindUsed;

    public static bool Supports(UISkillData skill)
    {
        if (skill == null || skill.skillClass != SkillClass.Athletics ||
            string.IsNullOrEmpty(skill.skillId) || !skill.skillId.StartsWith(Prefix, StringComparison.Ordinal))
            return false;
        return Known.Contains(skill.skillId.Substring(Prefix.Length));
    }

    public static AthleticsRuntime Ensure(PlayerSkills owner)
    {
        if (owner == null) return null;
        AthleticsRuntime runtime = owner.GetComponent<AthleticsRuntime>();
        if (runtime == null) runtime = owner.gameObject.AddComponent<AthleticsRuntime>();
        runtime.Bind(owner);
        return runtime;
    }

    public void Bind(PlayerSkills owner)
    {
        if (skills == owner && player != null && stats != null) { Subscribe(); return; }
        skills = owner;
        player = owner != null ? owner.Player : null;
        stats = owner != null ? owner.Stats : null;
        if (player != null) actionOrigin = player.CurrentCell;
        Subscribe();
    }

    private void Start()
    {
        if (player != null) actionOrigin = player.CurrentCell;
        Subscribe();
    }

    public void ResetActionOrigin()
    {
        if (player != null) actionOrigin = player.CurrentCell;
    }

    private void Subscribe()
    {
        TurnManager current = TurnManager.Instance;
        if (current == null || current == turns) return;
        Unsubscribe();
        turns = current;
        turns.PlayerTurnEnded += OnPlayerTurnEnded;
        turns.UnitTurnStarted += OnUnitTurnStarted;
        turns.RoundCompleted += OnRoundCompleted;
    }

    private void Unsubscribe()
    {
        if (turns == null) return;
        turns.PlayerTurnEnded -= OnPlayerTurnEnded;
        turns.UnitTurnStarted -= OnUnitTurnStarted;
        turns.RoundCompleted -= OnRoundCompleted;
        turns = null;
    }

    private void OnDestroy() => Unsubscribe();

    private bool Learned(string id)
    {
        if (skills == null) return false;
        foreach (UISkillData data in skills.Learned)
            if (data != null && data.skillClass == SkillClass.Athletics &&
                data.skillId == Prefix + id) return true;
        return false;
    }

    private void OnPlayerTurnEnded()
    {
        if (player != null)
        {
            previousActionMoved = player.CurrentCell != actionOrigin;
            actionOrigin = player.CurrentCell;
        }
        if (sprintFresh) sprintFresh = false;
        else if (sprintTurns > 0) sprintTurns--;
        if (painFresh) painFresh = false;
        else if (painTurns > 0) painTurns--;
        painHealedThisTurn = 0;
        if (escapeCooldown > 0) escapeCooldown--;
        if (lastPushCooldown > 0) lastPushCooldown--;
    }

    private void OnUnitTurnStarted(UnitStats unit, Vector3Int cell)
    {
        if (unit == null || unit != stats || stats.IsDead || !Learned("escapeartist") || escapeCooldown > 0)
            return;
        bool escaped = false;
        if (TryGetComponent(out RootedStatus rooted) && rooted.TurnsLeft > 0)
        {
            rooted.ClearForAthleticsEscape();
            escaped = true;
        }
        if (TryGetComponent(out StunnedStatus stunned) && stunned.TurnsLeft > 0)
        {
            stunned.ClearForAthleticsEscape();
            escaped = true;
        }
        if (!escaped) return;
        escapeCooldown = 15; // Provisional: 15 player turns, no total CC immunity.
        AthleticsEffects.BreakFree(transform.position);
        AbyssHUD.Notify("Escape Artist: broke free!");
    }

    private void OnRoundCompleted()
    {
        if (reactionDodgePhases > 0) reactionDodgePhases--;
    }

    public static int ReactionDodgeBonus(Component target)
    {
        if (target == null || !target.TryGetComponent(out AthleticsRuntime runtime)) return 0;
        return runtime.reactionDodgePhases > 0 && runtime.stats != null && !runtime.stats.IsDead ? 10 : 0;
    }

    // Balancing provisional: a small discount for every two Athletics skills learned.
    // Never affects spells/weapon skills from other trees.
    public static int EnduranceManaDiscount(PlayerSkills owner, UISkillData skill, int cost)
    {
        if (owner == null || skill == null || skill.skillClass != SkillClass.Athletics ||
            skill.kind != SkillKind.Active || cost <= 0) return cost;
        AthleticsRuntime runtime = Ensure(owner);
        if (!runtime.Learned("endurance")) return cost;
        int percent = Mathf.Min(20, (owner.TreePoints(SkillClass.Athletics) / 2) * 5);
        return Mathf.Max(1, Mathf.CeilToInt(cost * (100f - percent) / 100f));
    }

    public static int EnduranceCooldownReduction(PlayerSkills owner, UISkillData skill, int cd)
    {
        if (owner == null || skill == null || skill.skillClass != SkillClass.Athletics ||
            skill.kind != SkillKind.Active || cd <= 1) return cd;
        AthleticsRuntime runtime = Ensure(owner);
        if (!runtime.Learned("endurance")) return cd;
        int steps = Mathf.Min(2, owner.TreePoints(SkillClass.Athletics) / 4);
        return Mathf.Max(1, cd - steps);
    }

    public static bool CanUse(PlayerSkills owner, UISkillData skill, out string reason)
    {
        reason = null;
        if (!Supports(skill) || !IsActiveAthletics(skill)) reason = "Athletics skill is not connected.";
        else if (!owner.IsLearned(skill)) reason = "Learn this skill first.";
        else if (skill.previewOnly) reason = "Preview-only skill.";
        else if (!owner.CanAct) reason = "Wait for your turn.";
        else if (owner.CooldownLeft(skill) > 0) reason = "On cooldown.";
        else if (owner.Stats.CurrentMana < owner.ManaCost(skill)) reason = "Not enough MP.";
        else
        {
            AthleticsRuntime runtime = Ensure(owner);
            if (runtime.BlocksPlayerInput) reason = "Finish the current Athletics action first.";
            else if ((skill.skillId == Prefix + "leap" || skill.skillId == Prefix + "dash") &&
                (WarriorBuffStatus.HoldsInPlace(runtime.player) ||
                 FrostedGround.HoldsInPlace(runtime.player, runtime.player.CurrentCell)))
                reason = "Cannot move while held in place.";
        }
        return reason == null;
    }

    private static bool IsActiveAthletics(UISkillData skill)
    {
        if (skill == null || skill.kind != SkillKind.Active) return false;
        switch (skill.skillId)
        {
            case Prefix + "leap": case Prefix + "evasion": case Prefix + "dash":
            case Prefix + "kick": case Prefix + "sprint": case Prefix + "fightingthroughpain": return true;
            default: return false;
        }
    }

    public static bool TryUse(PlayerSkills owner, UISkillData skill)
    {
        // 대상을 고르는 중에 같은 스킬을 다시 누르면 취소, 다른 체술 스킬을 누르면 그 스킬로 바꾼다
        AthleticsRuntime current = Ensure(owner);
        if (current != null && !current.busy && !current.selectingReaction && current.selected != null)
        {
            bool same = current.selected == skill;
            current.CancelSelection();
            if (same) return false;
        }
        if (!CanUse(owner, skill, out string reason))
        {
            GameSfx.PlayUi(SfxId.Error);
            AbyssHUD.Notify(reason);
            return false;
        }
        AthleticsRuntime runtime = Ensure(owner);
        switch (skill.skillId)
        {
            case Prefix + "leap": case Prefix + "dash": case Prefix + "kick":
                runtime.selected = skill;
                AbyssHUD.Notify(skill.displayName + ": left-click destination / enemy. Right-click or ESC to cancel.");
                return true;
            default:
                return runtime.ActivateSelf(skill);
        }
    }

    private bool ActivateSelf(UISkillData skill)
    {
        bool painActivation = skill.skillId == Prefix + "fightingthroughpain";
        suppressPainOnActivation = painActivation;
        bool paid = stats != null && stats.TrySpendMana(skills.ManaCost(skill));
        suppressPainOnActivation = false;
        if (!paid) return false;
        if (skill.skillId == Prefix + "evasion")
        {
            // Does not protect the casting enemy phase; starts on the next player turn.
            AthleticsEvasionStatus.Apply(stats, Mathf.Clamp(skill.power, 0, 100), 3);
        }
        else if (skill.skillId == Prefix + "sprint")
        {
            sprintTurns = 2;
            sprintFresh = true;
        }
        else if (skill.skillId == Prefix + "fightingthroughpain")
        {
            painTurns = 3;
            painFresh = true;
            painRecoveredMana = 0;
            painHealedThisTurn = 0;
        }
        GameSfx.Play(SfxId.BuffUp);
        AthleticsEffects.Activate(skill.skillId, transform.position);
        AbyssHUD.Notify(skill.displayName + " activated.");
        turns.EndPlayerTurn();
        skills.AthleticsRegisterCooldown(skill);
        return true;
    }

    private void Update()
    {
        if (turns == null) Subscribe();
        if (!IsSelecting || player == null || stats == null || stats.IsDead) return;
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame ||
            Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame)
        {
            CancelSelection();
            return;
        }
        if (Mouse.current == null || !Mouse.current.leftButton.wasPressedThisFrame ||
            player.MovementGrid == null || player.MovementCamera == null ||
            (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())) return;
        Vector2 mouse = Mouse.current.position.ReadValue();
        Vector3 world = player.MovementCamera.ScreenToWorldPoint(new Vector3(mouse.x, mouse.y,
            Mathf.Abs(player.MovementCamera.transform.position.z - player.transform.position.z)));
        Vector3Int cell = player.MovementGrid.WorldToCell(world);
        if (selectingReaction)
        {
            if (TryBuildPath(cell, 5, out List<Vector3Int> reactionPath))
            {
                selectingReaction = false;
                StartCoroutine(MovePath(reactionPath, true, null));
            }
            else AbyssHUD.Notify("Last Push: choose a clear straight path, up to 5 tiles.");
            return;
        }
        if (selected == null || busy) return;
        if (!CanUse(skills, selected, out string reason) && reason != "Finish the current Athletics action first.")
        {
            AbyssHUD.Notify(reason);
            selected = null;
            return;
        }
        UISkillData chosen = selected;
        if (chosen.skillId == Prefix + "kick")
        {
            if (!TryKick(cell, chosen)) AbyssHUD.Notify("Kick: select an adjacent enemy.");
            return;
        }
        if (chosen.skillId == Prefix + "leap")
        {
            int leapRange = Mathf.Max(1, chosen.range);
            if (!TryBuildLeap(cell, leapRange))
            {
                AbyssHUD.Notify("Leap: choose an empty tile within " + leapRange + " tiles. Walls and crates block the jump.");
                return;
            }
            selected = null;
            StartCoroutine(MovePath(new List<Vector3Int> { cell }, false, chosen));
            return;
        }
        int max = DashReach;
        if (!TryBuildPath(cell, max, out List<Vector3Int> path))
        {
            AbyssHUD.Notify("Dash: choose a clear straight path within " + max + " tiles.");
            return;
        }
        selected = null;
        StartCoroutine(MovePath(path, false, chosen));
    }

    private void CancelSelection()
    {
        cancelledFrame = Time.frameCount;
        if (selectingReaction)
        {
            selectingReaction = false;
            reactionFinished = true;
            lastPushPending = false;
            AbyssHUD.Notify("Last Push skipped.");
        }
        else
        {
            selected = null;
            AbyssHUD.Notify("Athletics targeting cancelled.");
            GameSfx.PlayUi(SfxId.UiBack);
        }
    }

    // 사거리(스킬 에셋의 Range, 기본 2칸) 안의 빈 칸이면 어느 방향이든 고를 수 있다.
    // 사이에 있는 적·함정은 뛰어넘지만, 벽이나 막는 소품(통·상자)이 가로막으면 뛰지 않는다.
    private bool TryBuildLeap(Vector3Int target, int range)
    {
        Vector3Int start = player.CurrentCell;
        Vector3Int delta = target - start;
        int distance = Mathf.Max(Mathf.Abs(delta.x), Mathf.Abs(delta.y));
        if (delta.z != 0 || distance < 1 || distance > range) return false;
        if (!SkillMovement.IsFreeCell(player, target)) return false;
        if (!player.HasFireLineOfSight(start, target)) return false;

        // 출발 칸과 도착 칸 사이의 칸(직선 근사)이 모두 바닥이어야 한다. 적이 서 있는 칸은 괜찮다
        int x = start.x, y = start.y;
        int dx = Mathf.Abs(delta.x), dy = Mathf.Abs(delta.y);
        int sx = delta.x > 0 ? 1 : -1, sy = delta.y > 0 ? 1 : -1;
        int error = dx - dy;
        while (true)
        {
            int px = x, py = y;
            int doubled = 2 * error;
            if (doubled > -dy) { error -= dy; x += sx; }
            if (doubled < dx) { error += dx; y += sy; }
            Vector3Int cell = new Vector3Int(x, y, start.z);
            // 대각선으로 한 칸 넘어갈 때는 양옆 칸도 본다(대시·일반 이동과 같은 규칙). 벽 모서리 사이로 빠져나가지 못한다
            if (x != px && y != py &&
                (!player.IsWalkableCell(new Vector3Int(x, py, start.z)) || !player.IsWalkableCell(new Vector3Int(px, y, start.z))))
                return false;
            if (cell == target) return true;
            if (!player.IsWalkableCell(cell)) return false;
        }
    }

    private bool TryBuildPath(Vector3Int target, int maximum, out List<Vector3Int> path)
    {
        path = new List<Vector3Int>();
        if (player == null) return false;
        Vector3Int delta = target - player.CurrentCell;
        int dx = Mathf.Abs(delta.x), dy = Mathf.Abs(delta.y);
        int length = Mathf.Max(dx, dy);
        if (delta.z != 0 || length == 0 || length > maximum ||
            (dx != 0 && dy != 0 && dx != dy)) return false;
        Vector3Int step = new Vector3Int(Math.Sign(delta.x), Math.Sign(delta.y), 0);
        Vector3Int prev = player.CurrentCell;
        for (int i = 0; i < length; i++)
        {
            Vector3Int next = prev + step;
            if (!SkillMovement.IsFreeCell(player, next)) { path.Clear(); return false; }
            if (step.x != 0 && step.y != 0 &&
                (!player.IsWalkableCell(prev + new Vector3Int(step.x, 0, 0)) ||
                 !player.IsWalkableCell(prev + new Vector3Int(0, step.y, 0))))
            { path.Clear(); return false; }
            path.Add(next);
            prev = next;
        }
        return true;
    }

    private IEnumerator MovePath(IReadOnlyList<Vector3Int> path, bool reaction, UISkillData skill)
    {
        if (busy) yield break;
        busy = true;
        if (!reaction && skill != null)
        {
            if (!stats.TrySpendMana(skills.ManaCost(skill))) { busy = false; yield break; }
        }
        GameSfx.Play(SfxId.Dash);
        bool leap = !reaction && skill != null && skill.skillId == Prefix + "leap";
        Vector3 previous = transform.position;
        if (reaction) AthleticsEffects.LastPush(previous);
        else if (leap) AthleticsEffects.Takeoff(previous);
        int steps = 0;
        for (int i = 0; i < path.Count; i++)
        {
            if (player == null || stats == null || stats.IsDead) break;
            if (!SkillMovement.IsFreeCell(player, path[i])) break;
            player.PlaceAtCell(path[i]);
            // Leap은 뛰어넘으므로 잔상 없이 출발·착지만 보여 준다
            if (!leap) AthleticsEffects.DashStep(previous, transform.position);
            previous = transform.position;
            steps++;
            TriggerCellHazards(path[i]);
            if (stats == null || stats.IsDead) break;
            yield return new WaitForSeconds(0.065f);
        }
        busy = false;
        if (steps > 0 && player != null && stats != null && !stats.IsDead)
            AthleticsEffects.Landing(transform.position);
        if (reaction)
        {
            reactionUsed = steps > 0;
            if (reactionUsed)
            {
                lastPushCooldown = 16;
                reactionDodgePhases = 2; // Survives this and the following enemy phase.
                AbyssHUD.Notify("Last Push: escaped " + steps + " tiles!");
            }
            lastPushPending = false;
            reactionFinished = true;
        }
        else
        {
            if (steps > 0)
            {
                AbyssHUD.Notify(skill.displayName + ": moved " + steps + " tiles.");
                turns.EndPlayerTurn();
                skills.AthleticsRegisterCooldown(skill);
            }
            else if (skill != null)
            {
                // A trap or unexpected obstruction may stop an already paid action.
                AbyssHUD.Notify("Athletics movement failed after activation.");
                turns.EndPlayerTurn();
                skills.AthleticsRegisterCooldown(skill);
            }
        }
    }

    public void TriggerCellHazards(Vector3Int cell)
    {
        if (stats == null || stats.IsDead) return;
        AbyssSpikeTrapGrid grid = FindAnyObjectByType<AbyssSpikeTrapGrid>();
        if (grid != null && grid.isActiveAndEnabled)
            grid.AthleticsTriggerPlayerAtCell(cell, stats);
    }

    // Called by the regular movement coroutine only; no free attack or skill action.
    public bool TrySprintExtraCell(Vector3Int first, out Vector3Int second)
    {
        second = default;
        if (sprintTurns <= 0 || !Learned("sprint") || player == null ||
            WarriorBuffStatus.HoldsInPlace(player)) return false;
        Vector3Int step = first - actionOrigin;
        if (step.z != 0 || Mathf.Abs(step.x) + Mathf.Abs(step.y) != 1) return false;
        second = first + step;
        return CanSprintPathCell(first, second);
    }

    // Mouse paths may take a cardinal corner on the second cell.
    public bool CanSprintPathCell(Vector3Int first, Vector3Int second)
    {
        if (sprintTurns <= 0 || !Learned("sprint") || player == null ||
            WarriorBuffStatus.HoldsInPlace(player) || FrostedGround.HoldsInPlace(player, first)) return false;
        Vector3Int entered = first - actionOrigin;
        Vector3Int next = second - first;
        if (entered.z != 0 || Mathf.Abs(entered.x) + Mathf.Abs(entered.y) != 1 ||
            next.z != 0 || Mathf.Abs(next.x) + Mathf.Abs(next.y) != 1 || second == actionOrigin) return false;
        return SkillMovement.IsFreeCell(player, second);
    }

    private bool TryKick(Vector3Int cell, UISkillData skill)
    {
        if (EnemyController.GridDistance(player.CurrentCell, cell) != 1) return false;
        EnemyController enemy = EnemyController.GetEnemyAtCell(cell);
        if (enemy == null || enemy.IsDead) return false;
        UnitStats target = enemy.GetComponent<UnitStats>();
        if (target == null || target.IsDead || !stats.TrySpendMana(skills.ManaCost(skill))) return false;
        selected = null;
        GameSfx.PlayFrom(SfxId.SwingHeavy, this); // 발차기: 몸을 크게 휘두르는 소리 (맞으면 타격 소리가 따로 난다)
        float chance = Mathf.Min(85f, 55f + 2f * skills.TreePoints(SkillClass.Athletics));
        EquipmentManager equipment = GetComponent<EquipmentManager>();
        int power = equipment != null && equipment.Weapon != null ? equipment.Weapon.baseDamage : stats.Attack;
        var kick = CombatSystem.ResolvePlayerDirectSkill(stats, target, Mathf.Max(1f, power * .5f),
            magic: false, accuracy: chance, guaranteedHit: false);
        AthleticsEffects.Kick(transform.position, enemy.transform.position, kick.hit);
        target.ApplyCombatResult(kick);
        if (kick.hit)
        {
            if (!target.IsDead)
            {
                int effect = UnityEngine.Random.Range(0, 3);
                if (effect == 0)
                {
                    // 보스 등 기절 면역이면 StunnedStatus.Apply가 아무것도 하지 않는다. 실제로 기절했을 때만 별 연출을 띄운다
                    StunnedStatus.Apply(target, 1);
                    if (target.TryGetComponent(out StunnedStatus stun) && stun.TurnsLeft > 0)
                        AthleticsEffects.KickStun(enemy.transform.position);
                    else AbyssHUD.Notify("Kick: the target resists stun.");
                }
                else if (effect == 1 && enemy.ResistsKnockback)
                {
                    // 다른 밀쳐내기(EnemyController.PushAway)와 같은 저항 규칙
                    AbyssHUD.Notify("Kick: the target resists knockback.");
                }
                else if (effect == 1)
                {
                    Vector3Int direction = cell - player.CurrentCell;
                    int length = UnityEngine.Random.Range(1, 3);
                    Vector3Int dest = enemy.CurrentCell;
                    for (int i = 0; i < length; i++)
                    {
                        Vector3Int next = dest + direction;
                        if (!enemy.CanMoveTo(next)) break;
                        dest = next;
                        enemy.PlaceAtCell(dest);
                    }
                    if (dest != cell) AthleticsEffects.KickPush(enemy.transform.position);
                }
                else
                {
                    AthleticsOffBalance.Apply(target, 15);
                    AthleticsEffects.KickOffBalance(enemy.transform.position);
                }
            }
        }
        else AbyssHUD.Notify("Kick missed.");
        turns.EndPlayerTurn();
        skills.AthleticsRegisterCooldown(skill);
        return true;
    }

    // Called by UnitStats immediately after HP changes but before Died.
    public static void AfterDamage(UnitStats target, int actualDamage, bool directEnemyHit)
    {
        if (target == null || actualDamage <= 0 ||
            !target.TryGetComponent(out AthleticsRuntime runtime) || runtime.stats != target) return;
        runtime.HandleDamage(actualDamage, directEnemyHit);
    }

    private void HandleDamage(int amount, bool direct)
    {
        if (painTurns > 0 && direct && !stats.IsDead)
        {
            int remaining = Mathf.Max(0, 30 - painRecoveredMana);
            int recovered = Mathf.Min(remaining, Mathf.FloorToInt(amount * .25f));
            if (recovered > 0)
            {
                int before = stats.CurrentMana;
                stats.RestoreMana(recovered);
                painRecoveredMana += stats.CurrentMana - before;
                if (stats.CurrentMana > before) AthleticsEffects.PainMana(transform.position);
            }
        }
        if (Learned("secondwind") && !secondWindUsed && IsDungeonScene() &&
            stats.CurrentHealth * 4 <= stats.MaxHealth)
        {
            secondWindUsed = true; // Mark before healing, avoiding re-entrance.
            int healthTarget = Mathf.CeilToInt(stats.MaxHealth * .75f);
            int manaTarget = Mathf.CeilToInt(stats.MaxMana * .50f);
            // An HP value of zero has not dispatched Died yet; restore before doing so.
            stats.AthleticsRescueTo(healthTarget, manaTarget);
            AthleticsEffects.SecondWind(transform.position);
            AbyssHUD.Notify("SECOND WIND! Saved from defeat.");
        }
        if (Learned("lastpush") && lastPushCooldown <= 0 && IsDungeonScene() &&
            !stats.IsDead && stats.CurrentHealth * 100 <= stats.MaxHealth * 35)
            lastPushPending = true;
    }

    // Hook for ALL skill MP spending, including class skills.
    public static void AfterManaSpent(UnitStats source, int spent)
    {
        if (source == null || spent <= 0 || !source.TryGetComponent(out AthleticsRuntime runtime)) return;
        runtime.PainHealFromMana(spent);
    }

    private void PainHealFromMana(int spent)
    {
        if (suppressPainOnActivation || painTurns <= 0 || stats == null || stats.IsDead ||
            TurnManager.Instance == null || !TurnManager.Instance.CanPlayerAct) return;
        int room = Mathf.Max(0, 20 - painHealedThisTurn);
        int amount = Mathf.Min(room, Mathf.FloorToInt(spent * .5f));
        if (amount <= 0) return;
        int before = stats.CurrentHealth;
        stats.Heal(amount);
        painHealedThisTurn += stats.CurrentHealth - before;
    }

    // Avoid a no-op nested coroutine after every hidden enemy turn.
    // The conditions must match the original ProcessReactionAfterEnemy guard.
    public static bool NeedsReactionAfterEnemy(PlayerController controlled)
    {
        if (controlled == null || !controlled.TryGetComponent(out AthleticsRuntime runtime))
            return false;

        return runtime.lastPushPending && runtime.lastPushCooldown <= 0 &&
               runtime.stats != null && !runtime.stats.IsDead && !FrozenStatus.IsFrozenUnit(runtime.stats) &&
               runtime.Learned("lastpush") && !runtime.busy && !runtime.IsSelecting;
    }

    // Last Push is an actual interruption BETWEEN enemy actions, not an extra player turn.
    public static IEnumerator ProcessReactionAfterEnemy(PlayerController controlled)
    {
        if (controlled == null || !controlled.TryGetComponent(out AthleticsRuntime runtime)) yield break;
        // A frozen player cannot react; the reaction stays pending for a later enemy action.
        if (!runtime.lastPushPending || runtime.lastPushCooldown > 0 || runtime.stats == null ||
            runtime.stats.IsDead || FrozenStatus.IsFrozenUnit(runtime.stats) || !runtime.Learned("lastpush")) yield break;
        if (runtime.busy || runtime.IsSelecting) yield break;
        runtime.reactionFinished = false;
        runtime.reactionUsed = false;
        runtime.lastPushCooldown = 16; // Declining also consumes the reaction.
        runtime.selectingReaction = true;
        AbyssHUD.Notify("LAST PUSH: select a tile up to 5 steps away (right-click to skip).");
        while (!runtime.reactionFinished && runtime.stats != null && !runtime.stats.IsDead)
            yield return null;
        runtime.selectingReaction = false;
    }

    private static bool IsDungeonScene()
    {
        string scene = SceneManager.GetActiveScene().name;
        return scene.StartsWith("Dungeon", StringComparison.Ordinal) || scene == "SlimeForest";
    }

    // State travels with PlayerSnapshot across scenes and JSON saves. It resets when
    // transferring into a dungeon from Town (but not between dungeon floors).
    public void CaptureState(PlayerSnapshot dest)
    {
        if (dest == null) return;
        dest.AthleticsFromDungeon = IsDungeonScene();
        dest.AthleticsSecondWindUsed = secondWindUsed;
        dest.AthleticsEscapeCooldown = escapeCooldown;
        dest.AthleticsLastPushCooldown = lastPushCooldown;
        dest.AthleticsSprintTurns = sprintTurns;
        dest.AthleticsPainTurns = painTurns;
        dest.AthleticsPainRecoveredMana = painRecoveredMana;
    }

    public void RestoreState(PlayerSnapshot snapshot)
    {
        if (snapshot == null) return;
        bool sameDungeonVisit = IsDungeonScene() && snapshot.AthleticsFromDungeon;
        secondWindUsed = sameDungeonVisit && snapshot.AthleticsSecondWindUsed;
        escapeCooldown = sameDungeonVisit ? Mathf.Max(0, snapshot.AthleticsEscapeCooldown) : 0;
        lastPushCooldown = sameDungeonVisit ? Mathf.Max(0, snapshot.AthleticsLastPushCooldown) : 0;
        sprintTurns = sameDungeonVisit ? Mathf.Max(0, snapshot.AthleticsSprintTurns) : 0;
        painTurns = sameDungeonVisit ? Mathf.Max(0, snapshot.AthleticsPainTurns) : 0;
        painRecoveredMana = sameDungeonVisit ? Mathf.Clamp(snapshot.AthleticsPainRecoveredMana, 0, 30) : 0;
        selected = null;
        selectingReaction = false;
        lastPushPending = false;
        reactionFinished = false;
        reactionDodgePhases = 0;
        painHealedThisTurn = 0;
        previousActionMoved = false;
        actionOrigin = player != null ? player.CurrentCell : Vector3Int.zero;
    }
}

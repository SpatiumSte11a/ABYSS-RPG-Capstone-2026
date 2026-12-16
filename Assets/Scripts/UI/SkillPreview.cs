using System;
using System.Collections.Generic;
using Abyss.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;

// 대상 선택과 미리보기만 담당하고 실제 전투는 전용 컨트롤러에 전달한다.
[DefaultExecutionOrder(100)]
public sealed class SkillPreview : MonoBehaviour
{
    [SerializeField] private GameObject inputBlocker;
    [SerializeField] private FireballController fireballController;
    [SerializeField] private FrostController frostController;
    [SerializeField] private WeaponSkillController weaponController;
    private UISkillData pending;
    private PlayerSkills caster;
    private FogOfWar fog;
    private readonly List<RaycastResult> pointerHits = new();
    public int AreaRadius => pending != null ? pending.areaRadius : 0;
    public bool IsSelecting => pending != null;
    // 칸을 골라 쓰는 스킬(화염구·서리·무기 범위)이면 true, 몬스터를 골라 쓰는 스킬이면 false
    public bool TargetsCells => pending != null && pending.HasTargetedGameplay;
    public bool IsCasting => (fireballController != null && fireballController.IsCasting) ||
        (frostController != null && frostController.IsCasting) ||
        (weaponController != null && weaponController.IsCasting);
    public int AreaMin => pending != null && pending.frost != null ? FrostArea.Min(pending.frost.areaSize) : -AreaRadius;
    public int AreaMax => pending != null && pending.frost != null ? FrostArea.Max(pending.frost.areaSize) : AreaRadius;
    public bool BlocksMovement => IsSelecting || IsCasting;
    // 무기 스킬은 범위 표시도 실제 피해와 같은 WeaponSkillArea 칸을 쓴다.
    public bool UsesWeaponArea => pending != null && pending.IsWeaponSkill && weaponController != null;
    public List<Vector3Int> WeaponAreaCells(Vector3Int hover) => weaponController.AffectedCells(pending, caster, hover);
    public bool UsesCustomArea => UsesWeaponArea || (pending != null && pending.fireball != null && fireballController != null);
    public List<Vector3Int> HoverAreaCells(Vector3Int hover) => UsesWeaponArea
        ? WeaponAreaCells(hover) : fireballController.AffectedCells(pending, caster, hover);
    // 사거리 표시 칸. 무기 단일 대상 스킬은 빈 칸도 사거리로 보여준다.
    public bool ShowsRangeCell(Vector3Int cell) => UsesWeaponArea
        ? Visible(cell) && WeaponSkillArea.InReach(pending, Player, cell, weaponController.Visible)
        : CanTargetCell(cell);
    public int CooldownLeft(UISkillData skill) =>
        skill == null ? 0 :
        skill.IsWeaponSkill ? (weaponController != null ? weaponController.CooldownLeft(skill) : 0) :
        skill.frost != null ? (frostController != null ? frostController.CooldownLeft(skill) : 0) :
        (fireballController != null ? fireballController.CooldownLeft(skill) : 0);
    // 저장·씬 이동 데이터의 대기 턴을 CooldownLeft와 같은 기준으로 맞는 컨트롤러에 넣는다
    public void RestoreCooldown(UISkillData skill, int turns)
    {
        if (skill == null || !skill.HasTargetedGameplay) return;
        if (skill.IsWeaponSkill) { if (weaponController != null) weaponController.RestoreCooldown(skill, turns); }
        else if (skill.frost != null) { if (frostController != null) frostController.RestoreCooldown(skill, turns); }
        else if (fireballController != null) fireballController.RestoreCooldown(skill, turns);
    }
    public bool CanUseTargetedSkill(UISkillData skill, PlayerSkills owner) => UnavailableReason(skill, owner) == null;
    // 쓸 수 없는 이유. 쓸 수 있으면 null
    public string UnavailableReason(UISkillData skill, PlayerSkills owner)
    {
        string reason = SkillWeaponRules.UnavailableReason(skill, owner);
        if (reason != null) return reason;
        if (skill != null && skill.IsWeaponSkill)
            return weaponController == null ? "Weapon skills are not connected." : weaponController.CanUse(skill, owner, out reason) ? null : reason;
        if (skill != null && skill.frost != null)
            return frostController != null && frostController.CanUse(skill, owner, out reason) ? null : "Skill is unavailable: check MP, cooldown and configuration.";
        return CanUseFireball(skill, owner) ? null : "Skill is unavailable: check MP, cooldown and configuration.";
    }
    public bool CanUseFireball(UISkillData skill, PlayerSkills owner) => fireballController != null && fireballController.CanUse(skill, owner, out _);
    public bool CanTargetCell(Vector3Int cell) => IsSelecting && Player != null && Visible(cell) &&
        (pending.IsWeaponSkill ? weaponController != null && weaponController.CanTargetCell(pending, caster, cell) :
        pending.frost != null ? frostController != null && frostController.CanTargetCell(pending, caster, cell) :
        pending.fireball != null ? fireballController != null && fireballController.CanTargetCell(pending, caster, cell) :
        Player.IsFloorTile(cell) && !Player.IsWallTile(cell) && CombatSystem.IsInAttackRange(Player.CurrentCell, cell, Range));
    public PlayerController Player => caster != null ? caster.Player : null;
    public int Range => pending == null || Player == null ? 0 :
        pending.IsWeaponSkill ? WeaponSkillArea.Range(pending, Player) :
        pending.range > 0 ? pending.range : Player.GetAttackRange();
    public bool Visible(Vector3Int cell) => fog == null || fog.IsCellVisible(cell);
    public bool CanTarget(EnemyController enemy) => IsSelecting && Player != null && enemy != null &&
        enemy.isActiveAndEnabled && enemy.TryGetComponent(out UnitStats stats) && !stats.IsDead &&
        Visible(enemy.CurrentCell) && (!pending.HasTargetedGameplay || CanTargetCell(enemy.CurrentCell)) && enemy.IsVisibleToPlayer(fog) &&
        CombatSystem.IsInAttackRange(Player.CurrentCell, enemy.CurrentCell, Range);
    public event Action<UISkillData, EnemyController> PreviewRequested;

    public void Begin(UISkillData skill, PlayerSkills owner)
    {
        if (pending != null && pending == skill) { Cancel(); return; }
        // 대상 선택이 없는 실제 스킬은 PlayerSkills.TryUse가 검사·MP·턴·대기를 한 번만 처리한다. 무료 미리보기는 재생하지 않는다
        if (skill != null && !skill.previewOnly && !skill.HasTargetedGameplay)
        {
            if (!IsCasting && owner != null) owner.TryUse(skill);
            return;
        }
        if (IsCasting || skill == null || owner == null || !owner.IsLearned(skill) || !skill.IsActive || !owner.CanAct) return;
        // 미리보기 전용 스킬도 같은 무기 규칙을 쓴다. 맞지 않으면 대상 선택을 시작하지 않는다.
        string unavailable = skill.HasTargetedGameplay ? UnavailableReason(skill, owner) : SkillWeaponRules.UnavailableReason(skill, owner);
        if (unavailable != null)
        {
            GameSfx.PlayUi(SfxId.Error);
            AbyssHUD.Notify(unavailable);
            return;
        }
        Cancel();
        caster = owner;
        fog = FindAnyObjectByType<FogOfWar>();
        if (skill.effect == SkillEffect.SelfHeal)
        {
            Play(skill, null);
            return;
        }
        pending = skill;
        inputBlocker.SetActive(true);
        inputBlocker.transform.SetAsFirstSibling();
        AbyssHUD.Notify(skill.IsWeaponSkill ? skill.displayName + ": " + WeaponSkillArea.SelectionHint(skill) + " Right-click / ESC to cancel." :
            skill.HasTargetedGameplay ? "Choose a visible floor tile. Right-click / ESC to cancel." : "PREVIEW: choose an enemy. Right-click / ESC to cancel.");
    }

    private void Update()
    {
        if (pending == null) return;
        if (caster == null || !caster.CanAct || AbyssHUD.HasOpenWindow) { Cancel(); return; }
        if (Mouse.current == null) return;
        if (Mouse.current.rightButton.wasPressedThisFrame) { Cancel(); return; }
        if (!Mouse.current.leftButton.wasPressedThisFrame || PointerOverControls()) return;
        Camera camera = caster.Player.MovementCamera;
        Grid grid = caster.Player.MovementGrid;
        Vector2 mouse = Mouse.current.position.ReadValue();
        if (camera == null || grid == null || !camera.pixelRect.Contains(mouse)) return;
        Vector3 world = camera.ScreenToWorldPoint(new Vector3(mouse.x, mouse.y, -camera.transform.position.z));
        Vector3Int clicked = grid.WorldToCell(world);
        // 선택 중에 무기가 바뀌었으면 쓰지 않고 선택을 취소한다
        string wrongWeapon = SkillWeaponRules.UnavailableReason(pending, caster);
        if (wrongWeapon != null)
        {
            GameSfx.PlayUi(SfxId.Error);
            AbyssHUD.Notify(wrongWeapon);
            Cancel();
            return;
        }
        if (pending.HasTargetedGameplay)
        {
            if (!CanTargetCell(clicked))
            {
                GameSfx.PlayUi(SfxId.Error);
                AbyssHUD.Notify(pending.IsWeaponSkill ? WeaponSkillArea.SelectionHint(pending) : "Choose a floor tile in range with no wall blocking the shot.");
                return;
            }
            bool used = pending.IsWeaponSkill ? weaponController.TryCast(pending, caster, clicked) :
                pending.frost != null ? frostController.TryCast(pending, caster, clicked) : fireballController.TryCast(pending, caster, clicked);
            if (used) pending = null;
            return;
        }
        var enemy = EnemyController.GetEnemyAtCell(clicked);
        if (!CanTarget(enemy))
        {
            AbyssHUD.Notify("Choose a visible enemy in preview range.");
            return;
        }
        var skill = pending;
        Cancel();
        Play(skill, enemy);
    }

    private void Play(UISkillData skill, EnemyController target)
    {
        var positions = new List<Vector3>();
        Vector3 center = target != null ? target.transform.position : caster.transform.position;
        if (skill.areaRadius > 0 && target != null)
        {
            foreach (var enemy in EnemyController.AllEnemies)
            {
                if (enemy == null || !enemy.IsVisibleToPlayer(fog)) continue;
                Vector3Int delta = enemy.CurrentCell - target.CurrentCell;
                if (Mathf.Max(Mathf.Abs(delta.x), Mathf.Abs(delta.y)) <= skill.areaRadius)
                    positions.Add(enemy.transform.position);
            }
        }
        if (positions.Count == 0) positions.Add(center);
        StartCoroutine(Animate(skill, caster.transform.position, positions));
        PreviewRequested?.Invoke(skill, target);
        AbyssHUD.Notify("PREVIEW: " + skill.displayName + " — no damage, healing, MP or turn cost.");
    }

    private System.Collections.IEnumerator Animate(UISkillData skill, Vector3 origin, List<Vector3> positions)
    {
        for (int hit = 0; hit < skill.previewHits; hit++)
        {
            if (skill.previewEffect != null)
                foreach (Vector3 position in positions)
                {
                    var effect = Instantiate(skill.previewEffect, position, Quaternion.identity);
                    effect.Play(origin, position, skill.previewColor);
                }
            yield return new WaitForSeconds(.18f);
        }
    }

    private bool PointerOverControls()
    {
        if (EventSystem.current == null || Mouse.current == null) return false;
        pointerHits.Clear();
        EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = Mouse.current.position.ReadValue() }, pointerHits);
        foreach (var hit in pointerHits)
            if (hit.gameObject != inputBlocker && hit.module is UnityEngine.UI.GraphicRaycaster) return true;
        return false;
    }

    public bool TryGetHoverCell(out Vector3Int cell)
    {
        cell = default;
        if (!IsSelecting || Player == null || Mouse.current == null || PointerOverControls()) return false;
        var camera = Player.MovementCamera;
        var grid = Player.MovementGrid;
        var mouse = Mouse.current.position.ReadValue();
        if (camera == null || grid == null || !camera.pixelRect.Contains(mouse)) return false;
        cell = grid.WorldToCell(camera.ScreenToWorldPoint(new Vector3(mouse.x, mouse.y, -camera.transform.position.z)));
        return CanTargetCell(cell);
    }

    public bool Cancel()
    {
        bool selected = pending != null;
        pending = null;
        if (inputBlocker != null) inputBlocker.SetActive(false);
        return selected;
    }

    private void OnDisable() => Cancel();
}

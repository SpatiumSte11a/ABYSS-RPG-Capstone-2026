using System.Collections;
using System.Collections.Generic;
using Abyss.UI;
using UnityEngine;

// 불덩이 계열(Fireball, Meteor Shower)을 실제 전투에 연결한다. 다른 스킬의 미리보기 동작은 바꾸지 않는다.
// 재사용 대기는 스킬마다 따로 센다(Fireball과 Meteor Shower가 서로의 대기를 바꾸지 않는다).
public sealed class FireballController : MonoBehaviour
{
    [SerializeField] private BattlefieldFire battlefield;
    [SerializeField] private DelayedMeteorStrike delayedMeteor;
    [SerializeField] private AbyssHUD hud;
    [SerializeField] private GameObject inputBlocker;
    private TurnManager turns;
    private FogOfWar fog;
    private readonly Dictionary<UISkillData, int> cooldowns = new();
    public bool IsCasting { get; private set; }
    public FireballImpactPlan LastPlan { get; private set; }
    public int CooldownLeft(UISkillData skill) => skill != null ? cooldowns.GetValueOrDefault(skill) : 0;

    private void Start()
    {
        turns = TurnManager.Instance;
        fog = FindAnyObjectByType<FogOfWar>();
        if (turns != null) turns.PlayerTurnEnded += TickCooldown;
    }

    public bool CanUse(UISkillData skill, PlayerSkills owner, out string reason)
    {
        reason = null;
        if (skill == null || skill.fireball == null ||
            (skill.fireball.mode != FireSpellMode.Wall && skill.fireball.missilePrefab == null)) reason = "Fire spell is not configured.";
        else if (skill.fireball.mode == FireSpellMode.Meteor && delayedMeteor == null) reason = "Meteor is not connected.";
        else if (owner == null || !owner.IsLearned(skill)) reason = "Learn this skill first.";
        else if (owner.ReplacementFor(skill) is UISkillData replacement) reason = skill.displayName + " was replaced by " + replacement.displayName + ".";
        else if (SkillWeaponRules.UnavailableReason(skill, owner) is string weapon) reason = weapon;
        else if (IsCasting || !owner.CanAct) reason = "Wait until movement and the current turn finish.";
        else if (CooldownLeft(skill) > 0) reason = skill.displayName + " is on cooldown.";
        else if (owner.Stats.CurrentMana < owner.ManaCost(skill)) reason = "Not enough MP.";
        return reason == null;
    }

    public bool CanTargetCell(UISkillData skill, PlayerSkills owner, Vector3Int cell)
    {
        var player = owner != null ? owner.Player : null;
        return skill != null && player != null && player.IsFloorTile(cell) && !player.IsWallTile(cell) &&
            (fog == null || fog.IsCellVisible(cell)) &&
            CombatSystem.IsInAttackRange(player.CurrentCell, cell, skill.range > 0 ? skill.range : player.GetAttackRange()) &&
            player.HasFireLineOfSight(player.CurrentCell, cell);
    }

    public List<Vector3Int> AffectedCells(UISkillData skill, PlayerSkills owner, Vector3Int center) =>
        FireSpellArea.Cells(skill, owner != null ? owner.Player : null, center,
            cell => fog == null || !fog.isActiveAndEnabled || fog.IsCellVisible(cell));

    public bool TryCast(UISkillData skill, PlayerSkills owner, Vector3Int center)
    {
        if (!CanUse(skill, owner, out string reason)) { AbyssHUD.Notify(reason); return false; }
        var player = owner.Player;
        if (!CanTargetCell(skill, owner, center))
            return false;
        if (skill.fireball.mode != FireSpellMode.Missiles)
        {
            var cells = AffectedCells(skill, owner, center);
            if (cells.Count == 0 || !ClassBalanceTalents.SpendSkillMana(owner, skill)) return false;
            LastPlan = null;
            battlefield.Bind(player);
            IsCasting = true;
            inputBlocker.SetActive(true);
            inputBlocker.transform.SetAsLastSibling();
            if (owner.TryGetComponent(out UnitFacing specialFacing)) specialFacing.FaceDirection(center - player.CurrentCell);
            StartCoroutine(CastSpecial(skill, owner, center, cells));
            return true;
        }
        LastPlan = new FireballImpactPlan(center, skill.areaRadius, skill.fireball.missileCount,
            skill.fireball.centerHitChancePercent,
            cell => player.IsFloorTile(cell) && !player.IsWallTile(cell) &&
                player.HasFireLineOfSight(player.CurrentCell, cell) && player.HasFireLineOfSight(center, cell),
            Random.Range(0, int.MaxValue));
        if (!ClassBalanceTalents.SpendSkillMana(owner, skill)) return false;
        battlefield.Bind(player);
        IsCasting = true;
        inputBlocker.SetActive(true);
        inputBlocker.transform.SetAsLastSibling();
        if (owner.TryGetComponent(out UnitFacing facing)) facing.FaceDirection(center - player.CurrentCell);
        StartCoroutine(Cast(skill, owner, LastPlan, center - player.CurrentCell));
        return true;
    }

    private IEnumerator Cast(UISkillData skill, PlayerSkills owner, FireballImpactPlan plan, Vector3Int direction)
    {
        int remaining = plan.Cells.Count;
        var effects = owner.GetComponent<SkillCombatEffects>();
        if (effects != null) effects.BeginCast(skill);
        // 첫 발을 쏘기 전에 몸을 앞으로 기울인다. 이 스킬에서 새로 기다리는 시간은 여기뿐이다
        float prepare = plan.Cells.Count > 0 ? UnitAttackMotion.PrepareFor(owner.Player, direction) : 0f;
        if (prepare > 0f)
        {
            yield return new WaitForSeconds(prepare);
            // 준비 중에 시전자가 죽거나 꺼졌으면 첫 발을 쏘지 않는다. 이미 쓴 MP는 돌려주지 않는다
            if (owner == null || !UnitAttackMotion.CanRelease(owner.Player))
            {
                if (owner != null) UnitAttackMotion.CancelFor(owner.Player);
                IsCasting = false;
                inputBlocker.SetActive(false);
                yield break;
            }
        }
        for (int i = 0; i < plan.Cells.Count; i++)
        {
            Vector3Int cell = plan.Cells[i];
            Vector3 point = owner.Player.MovementGrid.GetCellCenterWorld(cell);
            var missile = Instantiate(skill.fireball.missilePrefab);
            GameSfx.Play(SfxId.FireballCast);
            missile.Launch(owner.transform.position, point, () =>
            {
                GameSfx.Play(SfxId.FireballImpact);
                if (battlefield != null)
                {
                    battlefield.Impact(cell, skill.fireball, owner != null ? owner.Progression : null, owner != null ? owner.Stats : null,
                        resolvedDamage: target => DirectDamage(skill, owner, effects, target));
                    if (skill.fireball.impactPrefab != null)
                    {
                        var impact = Instantiate(skill.fireball.impactPrefab, point, Quaternion.identity);
                        impact.Play(point, point, new Color(3, 1, .12f));
                    }
                }
                remaining--;
            });
            // 몸 반동은 시전마다 첫 발에서 한 번만 보여 준다. 나머지 발은 .06초 간격으로 발사만 한다
            if (i == 0) UnitAttackMotion.PlayFor(owner.Player, direction);
            yield return new WaitForSeconds(.06f);
        }
        yield return new WaitUntil(() => remaining == 0);
        IsCasting = false;
        inputBlocker.SetActive(false);
        if (owner != null && owner.Stats != null && !owner.Stats.IsDead)
        {
            if (effects != null) effects.FinishCast(skill);
            TurnManager.Instance.EndPlayerTurn();
            cooldowns[skill] = owner.CooldownTurns(skill);
            RefreshCooldown(skill);
        }
    }

    private IEnumerator CastSpecial(UISkillData skill, PlayerSkills owner, Vector3Int center, List<Vector3Int> cells)
    {
        var effects = owner.GetComponent<SkillCombatEffects>();
        if (effects != null) effects.BeginCast(skill);
        Vector3Int direction = center - owner.Player.CurrentCell;
        float prepare = UnitAttackMotion.PrepareFor(owner.Player, direction);
        if (prepare > 0) yield return new WaitForSeconds(prepare);
        if (owner == null || !UnitAttackMotion.CanRelease(owner.Player))
        {
            if (owner != null) UnitAttackMotion.CancelFor(owner.Player);
            IsCasting = false;
            inputBlocker.SetActive(false);
            yield break;
        }
        UnitAttackMotion.PlayFor(owner.Player, direction);
        GameSfx.Play(SfxId.FireballCast);
        if (skill.fireball.mode == FireSpellMode.Wall)
            foreach (Vector3Int cell in cells)
                battlefield.Impact(cell, skill.fireball, owner.Progression, owner.Stats, _ => 0);
        else
            delayedMeteor.Queue(skill, owner, center, cells);
        yield return new WaitForSeconds(.25f);
        IsCasting = false;
        inputBlocker.SetActive(false);
        if (owner != null && owner.Stats != null && !owner.Stats.IsDead && TurnManager.Instance != null)
        {
            if (effects != null) effects.FinishCast(skill);
            TurnManager.Instance.EndPlayerTurn();
            cooldowns[skill] = owner.CooldownTurns(skill);
            RefreshCooldown(skill);
        }
    }

    // 직격 한 발이 적에게 줄 피해(BattlefieldFire.Impact가 적이 있을 때만 부른다). 맞힌 적은 연계 기록에 남긴다.
    private static CombatResult DirectDamage(UISkillData skill, PlayerSkills owner, SkillCombatEffects effects, UnitStats target)
    {
        if (!SmokeScreen.PlayerSpellHits(owner, target)) return null;
        var result = WeaponSkillDamage.ResolveSpell(skill.fireball.impactDamage, skill.fireball.wisPercentPerPoint, skill, owner, target);
        if (effects != null && result.hit && result.damage > 0) effects.RecordHit(skill, target);
        return result;
    }

    // 저장·씬 이동 데이터의 남은 대기 턴을 넣는다 (SkillPreview.RestoreCooldown이 부른다)
    public void RestoreCooldown(UISkillData skill, int turns)
    {
        if (skill == null) return;
        if (turns > 0) cooldowns[skill] = turns;
        else cooldowns.Remove(skill);
        RefreshCooldown(skill);
    }

    private void TickCooldown()
    {
        foreach (UISkillData skill in new List<UISkillData>(cooldowns.Keys))
        {
            if (cooldowns[skill] <= 1) cooldowns.Remove(skill);
            else cooldowns[skill]--;
            RefreshCooldown(skill);
        }
    }

    private void RefreshCooldown(UISkillData skill)
    {
        if (skill != null && hud != null) hud.SetSkillCooldown(skill.skillId, CooldownLeft(skill),
                GetComponent<PlayerSkills>() is PlayerSkills owner ? owner.CooldownTurns(skill) : skill.cooldownTurns);
    }

    private void OnDestroy() { if (turns != null) turns.PlayerTurnEnded -= TickCooldown; }
}

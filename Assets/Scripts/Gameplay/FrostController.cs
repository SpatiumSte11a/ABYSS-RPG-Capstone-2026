using System.Collections;
using System.Collections.Generic;
using Abyss.UI;
using UnityEngine;

// 얼음 공격의 피해·동결·비용을 처리한다. 선택과 범위 표시는 기존 UI를 재사용한다.
// 재사용 대기는 스킬마다 따로 센다(Frost Field와 Frost Storm이 서로의 대기를 바꾸지 않는다).
public sealed class FrostController : MonoBehaviour
{
    [SerializeField] private AbyssHUD hud;
    [SerializeField] private GameObject inputBlocker;
    [Tooltip("얼어붙은 바닥(Frost Storm). 같은 HUD의 FrostedGround")]
    [SerializeField] private FrostedGround frostedGround;
    private TurnManager turns;
    private FogOfWar fog;
    private readonly Dictionary<UISkillData, int> cooldowns = new();
    public bool IsCasting { get; private set; }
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
        if (skill == null || skill.frost == null) reason = "Frost is not configured.";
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

    public bool TryCast(UISkillData skill, PlayerSkills owner, Vector3Int anchor)
    {
        if (!CanUse(skill, owner, out string reason)) { AbyssHUD.Notify(reason); return false; }
        if (!CanTargetCell(skill, owner, anchor) || !ClassBalanceTalents.SpendSkillMana(owner, skill)) return false;
        IsCasting = true;
        inputBlocker.SetActive(true);
        inputBlocker.transform.SetAsLastSibling();
        if (owner.TryGetComponent(out UnitFacing facing)) facing.FaceDirection(anchor - owner.Player.CurrentCell);
        StartCoroutine(Cast(skill, owner, anchor));
        return true;
    }

    private IEnumerator Cast(UISkillData skill, PlayerSkills owner, Vector3Int anchor)
    {
        // 얼음 한 번에 몸 움직임도 한 번이다(칸마다가 아니다). 원거리 무기는 몸을 앞으로 기울인 뒤 시전한다
        Vector3Int direction = anchor - owner.Player.CurrentCell;
        float prepare = UnitAttackMotion.PrepareFor(owner.Player, direction);
        if (prepare > 0f)
        {
            yield return new WaitForSeconds(prepare);
            // 준비 중에 시전자가 죽거나 꺼졌으면 시전하지 않는다. 이미 쓴 MP는 돌려주지 않는다
            if (owner == null || !UnitAttackMotion.CanRelease(owner.Player))
            {
                if (owner != null) UnitAttackMotion.CancelFor(owner.Player);
                IsCasting = false;
                inputBlocker.SetActive(false);
                yield break;
            }
        }
        UnitAttackMotion.PlayFor(owner.Player, direction);
        GameSfx.Play(SfxId.FrostCast);
        var effects = owner.GetComponent<SkillCombatEffects>();
        if (effects != null) effects.BeginCast(skill);
        ApplyArea(skill, owner, anchor);
        yield return new WaitForSeconds(skill.frost.castDuration);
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

    // 적마다 동결 확률은 한 번만 뽑는다(고정 확률, 능력치와 상관없음). 연출과 피해가 같은 칸을 사용한다.
    public void ApplyArea(UISkillData skill, PlayerSkills owner, Vector3Int anchor)
    {
        var effects = owner.GetComponent<SkillCombatEffects>();
        bool freezesGround = skill.frost.groundRounds > 0 && frostedGround != null;
        foreach (var cell in FrostArea.Cells(anchor, skill.frost.areaSize))
        {
            if (!FrostArea.CanAffect(owner.Player, anchor, cell) || (fog != null && !fog.IsCellVisible(cell))) continue;
            Vector3 point = owner.Player.MovementGrid.GetCellCenterWorld(cell);
            if (skill.frost.impactPrefab != null)
                Instantiate(skill.frost.impactPrefab, point, Quaternion.identity).Play(point, point, skill.previewColor);
            // 얼어붙은 바닥은 지형 효과라서 시전자가 선 칸도 얼린다(시전자는 다음 자기 턴 시작에 바닥 판정을 받는다)
            if (freezesGround)
                frostedGround.Add(cell, skill.frost, point);
            var enemy = EnemyController.GetEnemyAtCell(cell);
            if (enemy == null || !enemy.TryGetComponent(out UnitStats stats) || stats.IsDead) continue;
            // 직접 피해와 동결은 시전자 자신에게 주지 않는다. 바닥에 남는 효과는 BattlefieldFire가 따로 처리하며 시전자도 맞는다.
            if (stats == owner.Stats) continue;
            if (!SmokeScreen.PlayerSpellHits(owner, stats)) continue;
            var result = WeaponSkillDamage.ResolveSpell(skill.frost.damage, skill.frost.wisPercentPerPoint, skill, owner, stats);
            int applied = stats.ApplyCombatResult(result);
            if (!result.hit) continue;
            WarriorLifestealStatus.OnDirectDamage(owner.Stats, stats, applied);
            if (effects != null && result.damage > 0) effects.RecordHit(skill, stats);
            if (stats.IsDead)
            {
                UnitDeathMotion.ReportKillingBlow(owner, stats);
                var reward = enemy.GetComponent<EnemyExperienceReward>();
                if (reward != null && owner.Progression != null) owner.Progression.AddExperience(reward.Experience);
                continue;
            }
            FrozenStatus.TryFreeze(stats, skill.frost);
            // 성공·실패와 상관없이 이번 노출의 동결 판정은 끝났다. 바닥이 같은 노출에서 다시 굴리지 않는다(80%가 96%가 되지 않게)
            if (freezesGround) frostedGround.MarkExposed(stats, cell);
        }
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

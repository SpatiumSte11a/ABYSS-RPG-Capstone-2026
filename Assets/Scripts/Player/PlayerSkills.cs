using System;
using System.Collections.Generic;
using Abyss.UI;
using UnityEngine;

// 플레이어가 배운 스킬과 재사용 대기 턴을 관리하고, 스킬 습득·사용을 검증하고 실행한다.
// UI는 상태를 읽고 TryLearn / TryUse만 호출한다. Skill Point, MP, 턴 종료는 여기에서만 처리한다.
public sealed class PlayerSkills : MonoBehaviour
{
    [SerializeField] private PlayerController player;
    [SerializeField] private UnitStats stats;
    [SerializeField] private PlayerProgression progression;

    [Tooltip("시작부터 습득할 스킬. 비워 두면 기존 레벨·선행 조건으로 배운다. 포인트를 소비하지 않는다.")]
    [SerializeField] private UISkillData[] startingSkills = Array.Empty<UISkillData>();

    private readonly List<UISkillData> learned = new();
    private readonly Dictionary<UISkillData, int> cooldowns = new();
    private TurnManager turns;

    // 배운 스킬 목록이 바뀌었을 때
    public event Action LearnedChanged;
    // 재사용 대기 턴이 바뀌었을 때
    public event Action CooldownsChanged;
    // 화면 알림으로 보여줄 결과 문구
    public event Action<string> Notice;

    public IReadOnlyList<UISkillData> Learned => learned;
    public UnitStats Stats => stats;
    public PlayerProgression Progression => progression;
    public PlayerController Player => player;

    // 아이템 사용(InventoryActions.CanAct)과 같은 조건: 내 턴이고 이동·공격 중이 아니다
    // 체술 이동(대시·도약 등) 중에는 다른 스킬도 쓰지 않는다(AthleticsRuntime.IsMovingUnit)
    public bool CanAct => player != null && stats != null && !stats.IsDead &&
        !player.IsActing && !player.HasQueuedMovement && !AthleticsRuntime.IsMovingUnit(player) &&
        TurnManager.Instance != null && TurnManager.Instance.CanPlayerAct;

    private void Awake()
    {
        foreach (UISkillData skill in startingSkills)
            if (skill != null && !learned.Contains(skill)) learned.Add(skill);
        AthleticsRuntime.Ensure(this);
    }

    private void Start()
    {
        turns = TurnManager.Instance;
        if (turns != null)
            turns.PlayerTurnEnded += CountDownCooldowns;
        if (stats != null) stats.HitReported += OnAthleticsHitReported;
    }

    private void OnDestroy()
    {
        if (turns != null)
            turns.PlayerTurnEnded -= CountDownCooldowns;
        if (stats != null) stats.HitReported -= OnAthleticsHitReported;
    }

    public bool IsLearned(UISkillData skill) => skill != null && learned.Contains(skill);

    // Used by the dedicated Athletics runtime after the action is committed.
    public void AthleticsRegisterCooldown(UISkillData skill)
    {
        if (skill == null || skill.cooldownTurns <= 0) return;
        cooldowns[skill] = CooldownTurns(skill);
        CooldownsChanged?.Invoke();
    }

    // Agile Recovery: restore MP only on an actual dodge of an incoming attack.
    // An ordinary attack miss does not trigger this event.
    private void OnAthleticsHitReported(CombatResult result, int actualDamage)
    {
        if (result == null || !result.dodged || stats == null || stats.IsDead)
            return;

        foreach (UISkillData skill in learned)
        {
            if (skill == null || skill.skillClass != SkillClass.Athletics ||
                skill.skillId != "athletics.agilerecovery") continue;

            int before = stats.CurrentMana;
            stats.RestoreMana(Mathf.Max(0, skill.power));
            if (stats.CurrentMana > before) AthleticsEffects.AgileRecovery(transform.position);
            return;
        }
    }

    // Called once by the deliberate Skip Turn action, not by ordinary turn endings.
    // Return the actual recovered MP after the maximum mana cap is applied.
    public const float ExplorationManaRecoveryFraction = 0.60f;

    // Deep Breathing restores +7 MP on deliberate wait in combat.
    // Outside combat, it restores only up to 60% of Max MP.
    // No frame polling, no MP gain on attacks or movement.
    public int RecoverManaOnDeliberateWait()
    {
        if (stats == null || stats.IsDead || stats.CurrentMana >= stats.MaxMana)
            return 0;

        int limit = TurnManager.Instance != null && TurnManager.Instance.IsInCombat
            ? stats.MaxMana
            : Mathf.FloorToInt(stats.MaxMana * ExplorationManaRecoveryFraction);
        if (stats.CurrentMana >= limit) return 0;

        foreach (UISkillData skill in learned)
        {
            if (skill == null || skill.skillClass != SkillClass.Athletics ||
                skill.skillId != "athletics.deepbreathing")
                continue;

            int before = stats.CurrentMana;
            int amount = Mathf.Min(Mathf.Max(0, Mathf.RoundToInt(skill.power)), limit - before);
            stats.RestoreMana(amount);
            if (stats.CurrentMana > before) AthleticsEffects.DeepBreathing(transform.position);
            return stats.CurrentMana - before;
        }

        return 0;
    }

    public int CooldownLeft(UISkillData skill) => skill != null ? cooldowns.GetValueOrDefault(skill) : 0;

    // 실제 효과가 연결된 스킬인지. 연결되지 않은 스킬은 사용 성공으로 처리하지 않는다.
    public static bool IsConnected(UISkillData skill) =>
        skill != null && (AthleticsRuntime.Supports(skill) || skill.effect == SkillEffect.SelfHeal || skill.effect == SkillEffect.Guard ||
            skill.effect == SkillEffect.Focus || skill.effect == SkillEffect.Evasion || skill.effect == SkillEffect.PoisonCoating ||
            skill.effect == SkillEffect.Adrenaline || skill.effect == SkillEffect.IronWall || skill.effect == SkillEffect.Lifesteal ||
            (skill.skillClass == SkillClass.Athletics && skill.skillId == "athletics.evasion"));

    // 이 클래스 트리에 쓴 Skill Point 합계(지금 비용 기준). 예전 저장의 싸게 배운 스킬도 지금 비용으로 센다.
    public int TreePoints(SkillClass skillClass)
    {
        int total = 0;
        foreach (UISkillData skill in learned)
            if (skill.skillClass == skillClass) total += skill.skillPointCost;
        return total;
    }

    // skill을 대신하는 배운 변형(예: Slash → Heavy Slash). 없으면 null
    public UISkillData ReplacementFor(UISkillData skill)
    {
        if (skill == null) return null;
        foreach (UISkillData other in learned)
            if (other.replaces == skill) return other;
        return null;
    }

    // 같은 스킬을 대신하는 변형 중 이미 고른 것. 없으면 null
    public UISkillData ChosenVariant(UISkillData skill)
    {
        if (skill == null || skill.replaces == null) return null;
        UISkillData chosen = ReplacementFor(skill.replaces);
        return chosen != skill ? chosen : null;
    }

    // Every action uses the same final mana cost. Base WIS milestones and the
    // Mage Arcane Mind passive stack multiplicatively, not as additive discounts.
    public int ManaCost(UISkillData skill)
    {
        if (skill == null || skill.manaCost <= 0 || WarriorBuffStatus.FreeMana(this)) return 0;
        float passiveDiscount = 0f;
        foreach (UISkillData passive in learned)
        {
            if (passive == null || passive.IsActive || passive.passive != SkillPassive.ManaReduction) continue;
            passiveDiscount = passive.power;
            break;
        }
        CharacterAttributes attributes = GetComponent<CharacterAttributes>();
        float wisDiscount = attributes != null && attributes.Balance != null
            ? CharacterStatCalculator.Calculate(attributes).ManaCostReductionPercent : 0f;
        int cost = AbyssSkillResourceMath.PercentageManaCost(skill.manaCost, wisDiscount, passiveDiscount);
        // Preserve the authored flat item trade-off and existing special skill discounts.
        if (skill.skillClass == SkillClass.Mage && skill.IsAttack)
        {
            EquipmentManager equipment = GetComponent<EquipmentManager>();
            if (equipment != null) cost += equipment.GetMageAttackManaCostModifier();
        }
        cost = ClassBalanceTalents.DiscountMana(this, skill, AthleticsRuntime.EnduranceManaDiscount(this, skill, Mathf.Max(1, cost)));
        return AbyssSkillResourceMath.ClampPaidManaCost(skill.manaCost, cost);
    }

    // Round saved turns in favor of the player, with an actual reduction cap of 50%.
    public int CooldownTurns(UISkillData skill)
    {
        if (skill == null || skill.cooldownTurns <= 0) return 0;
        if (skill.cooldownTurns == 1) return 1;
        CharacterAttributes attributes = GetComponent<CharacterAttributes>();
        float discount = attributes != null && attributes.Balance != null
            ? CharacterStatCalculator.Calculate(attributes).CooldownReductionPercent : 0f;
        int result = AbyssCombatMath.Cooldown(skill.cooldownTurns, discount);
        if (skill.skillClass == SkillClass.Mage && skill.IsAttack)
        {
            EquipmentManager equipment = GetComponent<EquipmentManager>();
            if (equipment != null) result += equipment.GetMageAttackCooldownModifier();
        }
        result = AthleticsRuntime.EnduranceCooldownReduction(this, skill, Mathf.Max(1, result));
        return AbyssSkillResourceMath.ClampCooldown(skill.cooldownTurns, result);
    }

    public bool AnyPrerequisiteLearned(UISkillData skill)
    {
        if (skill.anyPrerequisites == null || skill.anyPrerequisites.Length == 0) return true;
        foreach (UISkillData option in skill.anyPrerequisites)
            if (option != null && IsLearned(option)) return true;
        return false;
    }

    public bool PrerequisitesLearned(UISkillData skill)
    {
        foreach (UISkillData required in skill.prerequisites)
        {
            if (required != null && !IsLearned(required))
                return false;
        }
        return true;
    }

    // 배울 수 있으면 true. 배울 수 없으면 이유를 reason에 담는다.
    public bool CanLearn(UISkillData skill, out string reason)
    {
        reason = null;
        if (skill == null) reason = "Select a skill.";
        else if (IsLearned(skill)) reason = "Already learned.";
        else if (skill.skillClass == SkillClass.Athletics && !AthleticsRuntime.Supports(skill))
            reason = "Athletics skill is not connected yet.";
        else if (progression == null) reason = "Player progression is missing.";
        else if (progression.Level < skill.requiredLevel) reason = "Requires level " + skill.requiredLevel + ".";
        else if (ChosenVariant(skill) is UISkillData chosen) reason = "Only one " + skill.replaces.displayName + " upgrade: " + chosen.displayName + " was chosen.";
        else if (!PrerequisitesLearned(skill)) reason = "Learn the linked skill first.";
        else if (!AnyPrerequisiteLearned(skill)) reason = "Learn one of the listed skills first.";
        else if (TreePoints(skill.skillClass) < skill.treePointsRequired)
            reason = "Requires " + skill.treePointsRequired + " SP spent in the " + skill.skillClass + " tree (now " + TreePoints(skill.skillClass) + ").";
        else if (progression.SkillPoints < skill.skillPointCost) reason = "Not enough skill points.";
        return reason == null;
    }

    // 조건을 다시 확인한 뒤에만 Skill Point를 차감한다. 이미 배운 스킬은 차감하지 않는다.
    public bool TryLearn(UISkillData skill)
    {
        if (!CanLearn(skill, out string reason))
            return Fail(reason);

        for (int i = 0; i < skill.skillPointCost; i++)
            progression.TrySpendSkillPoint();

        learned.Add(skill);
        LearnedChanged?.Invoke();
        Notice?.Invoke(skill.displayName + " learned");
        return true;
    }

    // 사용할 수 있으면 true. 사용할 수 없으면 이유를 reason에 담는다.
    public bool CanUse(UISkillData skill, out string reason)
    {
        if (skill != null && skill.skillClass == SkillClass.Athletics)
            return AthleticsRuntime.CanUse(this, skill, out reason);
        reason = null;
        if (skill == null || !IsLearned(skill)) reason = "Learn this skill first.";
        else if (!skill.IsActive) reason = "Passive skills cannot be used.";
        else if (ReplacementFor(skill) is UISkillData replacement) reason = skill.displayName + " was replaced by " + replacement.displayName + ".";
        else if (SkillWeaponRules.UnavailableReason(skill, this) is string weapon) reason = weapon;
        else if (skill.weaponSkill != null && skill.weaponSkill.warriorAction == WarriorSkillAction.ShieldCharge && WarriorBuffStatus.HoldsInPlace(this)) reason = "Cannot charge while Iron Wall is active.";
        else if (skill.previewOnly) reason = "Preview only: no gameplay effect is connected.";
        else if (!IsConnected(skill)) reason = skill.displayName + ": effect is not connected yet.";
        else if (!CanAct) reason = "Wait until movement and the current turn finish.";
        else if (CooldownLeft(skill) > 0) reason = skill.displayName + " is on cooldown.";
        else if (stats.CurrentMana < ManaCost(skill)) reason = "Not enough MP.";
        // 핫바 아이콘도 같은 CanUse를 쓰므로 체력이 가득 차면 사용 불가로 보인다
        else if (skill.effect == SkillEffect.SelfHeal && stats.CurrentHealth >= stats.MaxHealth) reason = "HP is already full.";
        return reason == null;
    }

    // 성공했을 때만 MP를 쓰고, 재사용 대기를 시작하고, 턴을 넘긴다.
    public bool TryUse(UISkillData skill)
    {
        if (skill != null && skill.skillClass == SkillClass.Athletics)
            return AthleticsRuntime.TryUse(this, skill);
        if (!CanUse(skill, out string reason))
            return Fail(reason);

        if (!ClassBalanceTalents.SpendSkillMana(this, skill))
            return Fail("Not enough MP.");

        if (skill.skillClass == SkillClass.Athletics && skill.skillId == "athletics.evasion")
        {
            AthleticsEvasionStatus.Apply(stats, Mathf.Max(0, skill.power), 3);
            PlayEffect(skill);
        }
        else if (skill.effect == SkillEffect.SelfHeal)
        {
            // 회복 숫자는 UnitStats.HealthRestored가 실제 회복량으로 보여준다.
            // 총 회복량은 사용한 순간의 WIS로 한 번 정하고 buffTurns 동안 나눠서 준다(턴마다 다시 곱하지 않는다)
            PlayerTimedBuffStatus.HealOverTime(stats, SkillRecovery.Scale(skill.power, gameObject), skill.weaponSkill.buffTurns);
            PlayEffect(skill);
            SkillFlourishVfx.RisingMotes(transform, new Color(0.5f, 1f, 0.6f, 1f));   // 몸에서 초록 십자가 피어오른다
        }
        else if (skill.effect == SkillEffect.Adrenaline || skill.effect == SkillEffect.IronWall)
        {
            WarriorBuffStatus.Apply(this, skill);
            PlayEffect(skill);
        }
        else if (skill.effect == SkillEffect.Lifesteal)
        {
            WarriorLifestealStatus.Apply(this, skill);
            PlayEffect(skill);
        }
        else if (skill.effect == SkillEffect.Evasion)
        {
            RogueEvasionStatus.Apply(stats, skill.weaponSkill.dodgeBonusPercent, skill.weaponSkill.buffTurns, skill.weaponSkill.buffFrames);
            PlayStatusEffect(skill);
        }
        else if (skill.effect == SkillEffect.Guard)
        {
            // 턴을 넘기기 전에 가드를 얻는다. 적 턴 동안 유지되고 적 턴이 끝나면 사라진다(SkillCombatEffects)
            if (TryGetComponent(out SkillCombatEffects effects)) effects.GrantGuard(skill.guardPercent);
            PlayEffect(skill);
        }
        else if (skill.effect == SkillEffect.Focus)
        {
            // 무기와 관계없이 지속 턴 동안 모든 공격의 명중률을 높인다.
            PlayerTimedBuffStatus.Focus(stats, skill.weaponSkill.accuracyBonus, skill.weaponSkill.buffTurns);
            PlayStatusEffect(skill);
        }
        else if (skill.effect == SkillEffect.PoisonCoating)
        {
            // 다음 성공한 단검 타격 charges번에 독을 묻힌다(SkillCombatEffects.OnDirectHit)
            if (TryGetComponent(out SkillCombatEffects effects)) effects.GrantPoisonCoating(skill);
            PlayStatusEffect(skill);
        }

        GameSfx.Play(skill.effect == SkillEffect.SelfHeal ? SfxId.Heal : SfxId.BuffUp);
        Notice?.Invoke(skill.displayName + " used");
        TurnManager.Instance.EndPlayerTurn();

        // 턴을 넘긴 뒤에 대기를 시작한다. 그래야 다음 내 턴부터 cooldownTurns 동안 막힌다.
        if (skill.cooldownTurns > 0)
        {
            cooldowns[skill] = CooldownTurns(skill);
            CooldownsChanged?.Invoke();
        }
        return true;
    }

    // 성공했을 때만 스킬 데이터의 previewEffect를 플레이어 위치에서 한 번 재생한다
    private void PlayEffect(UISkillData skill)
    {
        if (!Application.isPlaying || skill.previewEffect == null)
            return;

        Vector3 position = transform.position;
        SkillEffectView effect = Instantiate(skill.previewEffect, position, Quaternion.identity);
        effect.Play(position, position, skill.previewColor);
    }

    // 자기 강화(Focus·Poison Coating): 스킬 데이터의 weaponSkill.statusEffect(기존 Buffs/Debuffs 프리팹)를 내 위치에서 한 번 재생한다
    private void PlayStatusEffect(UISkillData skill)
    {
        GameObject prefab = skill.weaponSkill != null ? skill.weaponSkill.statusEffect : null;
        if (Application.isPlaying && prefab != null)
            Instantiate(prefab, transform.position, Quaternion.identity);
        PlayEffect(skill);
    }

    private void CountDownCooldowns()
    {
        if (cooldowns.Count == 0)
            return;

        foreach (UISkillData skill in new List<UISkillData>(cooldowns.Keys))
        {
            if (cooldowns[skill] <= 1) cooldowns.Remove(skill);
            else cooldowns[skill]--;
        }
        CooldownsChanged?.Invoke();
    }

    // 스킬 초기화 책으로 되돌릴 스킬이 있는지 (시작 스킬은 빼고 센다)
    public bool HasResettableSkills
    {
        get
        {
            foreach (UISkillData skill in learned)
                if (Array.IndexOf(startingSkills, skill) < 0) return true;
            return false;
        }
    }

    // 스킬 초기화 책: 시작 스킬을 뺀 배운 스킬을 모두 잊고, 그 스킬들의 Skill Point(지금 비용 기준, TreePoints와 같다)를 돌려준다.
    // 재사용 대기도 지운다. 핫바에 남은 칸은 '배우지 않음'으로 쓸 수 없게 보인다. 돌려준 포인트 수를 반환한다
    public int ResetLearnedSkills()
    {
        int refunded = 0;
        var keep = new List<UISkillData>();
        foreach (UISkillData skill in learned)
        {
            if (Array.IndexOf(startingSkills, skill) >= 0) keep.Add(skill);
            else refunded += Mathf.Max(0, skill.skillPointCost);
        }
        if (keep.Count == learned.Count) return 0;
        learned.Clear();
        learned.AddRange(keep);
        cooldowns.Clear();
        if (progression != null) progression.GrantSkillPoints(refunded);
        LearnedChanged?.Invoke();
        CooldownsChanged?.Invoke();
        return refunded;
    }

    // 저장·씬 이동 데이터로 배운 스킬과 재사용 대기를 그대로 맞춘다. Skill Point는 쓰지 않는다 (PlayerProgression이 따로 복원).
    // 대상 선택형 스킬(파이어볼·얼음·무기 스킬)의 대기는 각 컨트롤러가 갖고 있어서 여기서는 넣지 않는다 (SkillPreview.RestoreCooldown).
    public void Restore(IReadOnlyList<UISkillData> skills, IReadOnlyList<SkillCooldown> turnsLeft)
    {
        learned.Clear();
        foreach (UISkillData skill in skills)
        {
            if (skill != null && !learned.Contains(skill)) learned.Add(skill);
        }

        cooldowns.Clear();
        foreach (SkillCooldown cooldown in turnsLeft)
        {
            if (IsLearned(cooldown.Skill) && !cooldown.Skill.HasTargetedGameplay && cooldown.Turns > 0)
                cooldowns[cooldown.Skill] = cooldown.Turns;
        }

        LearnedChanged?.Invoke();
        CooldownsChanged?.Invoke();
    }

    private bool Fail(string message)
    {
        GameSfx.PlayUi(SfxId.Error);
        Notice?.Invoke(message);
        return false;
    }
}

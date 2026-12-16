using System.Collections.Generic;
using Abyss.UI;
using UnityEngine;

// 플레이어가 배운 전사·마법사 트리 패시브와 가드, 스킬 연계 상태. Player 프리팹 루트에 붙는다.
//  - 스킬 직접 피해(WeaponSkillDamage, 불·얼음 직접 피해)는 DamageScale을 곱한다. 기본 공격은 BasicDamageScale(PlayerController)을 곱한다. 잔불·화상·독은 건드리지 않는다.
//  - Sword Mastery(주무기 검)와 Relentless Pursuit(같은 적 연속 공격)는 기본 공격과 공격 스킬 직접 피해에 같은 값으로 붙는다(DirectBonusPercent).
//  - 적의 직접 공격(UnitStats.TakeDamage)만 ReduceDirectHit을 거친다. 바닥 효과·화상·함정(ApplyCalculatedDamage)은 줄이지 않는다.
//  - Iron Skin(직접 공격 피해 감소)과 Keen Eye(시야, FogOfWar가 읽는다)는 무기와 상관없다. 배운 플레이어에게만 붙는다.
//  - 가드는 적 턴 동안 다음 직접 공격 한 번을 줄이고, 적 턴이 모두 끝나면(RoundCompleted) 사라진다. 내 턴 종료로는 사라지지 않는다.
//  - 연계: 바로 앞 행동이 같은 클래스의 다른 공격 스킬이었고 같은 적을 맞혔으면 보너스. 다른 행동(이동·기본 공격·교체·대기·아이템 등)은 연계를 끊는다.
//  - 궁수·도적 무기 패시브(명중·사거리·회피·치명타)는 CharacterStatCalculator가 WeaponPassiveBonus로 읽는다. 주무기가 바뀌면 바로 꺼진다.
//  - Focus(다음 활 공격 행동 명중)와 Poison Coating(다음 단검 명중 독)은 기본 공격과 모든 무기 스킬에 같이 쓰인다.
public sealed class SkillCombatEffects : MonoBehaviour
{
    [SerializeField] private PlayerSkills skills;
    [Tooltip("가드를 얻을 때 플레이어 위치에서 한 번 재생 (Effects/Buffs/Def_UpEffect)")]
    [SerializeField] private GameObject guardEffect;
    [Tooltip("방어 파괴가 걸릴 때 적 위치에서 한 번 재생 (Effects/Debuffs/Def_DownEffect)")]
    [SerializeField] private GameObject armorBreakEffect;

    private TurnManager turns;
    private BattlefieldFire fire;

    // 지금 남은 가드(%). 겹치지 않고 큰 값만 남는다
    public int GuardPercent { get; private set; }
    // Holding Ground: 가드가 적 직접 공격을 실제로 줄이면 켜지고, 다음 내 행동에서 쓰이거나 사라진다
    public bool FollowUpReady { get; private set; }

    // 직전 행동이었던 공격 스킬과 그 스킬이 맞힌 적
    private UISkillData lastSkill;
    private readonly List<UnitStats> lastTargets = new();
    // 지금 시전 중인 스킬. 보너스 조건은 시전을 시작할 때 한 번 정한다(여러 번 맞혀도 스스로 연계하지 않는다)
    private UISkillData castSkill;
    private bool castChains, castFollowUp, castFinished;
    private readonly List<UnitStats> castTargets = new();

    // Focus: 다음 활 공격 행동 한 번의 명중 보너스. 공격을 시작하면(빗나가도) 이번 행동의 보너스로 옮기고, 행동이 끝나면 사라진다
    public int PendingFocus { get; private set; }
    private int actionAccuracyBonus;
    private bool attackActionStarted;

    // Poison Coating: 남은 횟수와 독 수치를 정한 스킬
    public int PoisonCharges { get; private set; }
    private UISkillData coating;

    // Relentless Pursuit: 적마다 직전까지 이어서 피해를 준 공격 행동 수. 행동이 끝날 때(OnPlayerTurnEnded)만 바뀌므로
    // 한 행동 안의 여러 타격(쌍단검 2타, 연속 베기 5타, 여러 발)은 모두 같은 보너스를 받고 스스로 쌓이지 않는다.
    public const int PursuitMaxSteps = 4;
    private readonly Dictionary<UnitStats, int> pursuitStreaks = new();
    private readonly Dictionary<UnitStats, int> nextPursuitStreaks = new();
    // 이번 공격 행동에서 직접 피해를 준 적(적마다 한 번만 센다)
    private readonly List<UnitStats> pursuitHits = new();
    // 내 차례에 시작한 공격 행동인지. 다음 턴 시작 전에 터지는 예약 공격(저격·운석)은 보너스를 받지도, 쌓지도 않는다
    private bool pursuitAction;

    private void Start()
    {
        turns = TurnManager.Instance;
        if (turns == null) return;
        turns.PlayerTurnEnded += OnPlayerTurnEnded;
        turns.RoundCompleted += OnRoundCompleted;
    }

    private void OnDestroy()
    {
        if (turns == null) return;
        turns.PlayerTurnEnded -= OnPlayerTurnEnded;
        turns.RoundCompleted -= OnRoundCompleted;
    }

    // 공격자(플레이어 UnitStats)에 붙은 효과의 피해 배율. 없으면 1
    public static float DamageScale(UnitStats attacker, UISkillData skill, UnitStats target) =>
        attacker != null && attacker.TryGetComponent(out SkillCombatEffects effects) ? effects.DamageScale(skill, target) : 1f;

    // 배운 패시브 하나(종류가 같은 첫 번째). 없으면 null
    public UISkillData LearnedPassive(SkillPassive type)
    {
        if (skills == null) return null;
        foreach (UISkillData skill in skills.Learned)
            if (!skill.IsActive && skill.passive == type) return skill;
        return null;
    }

    // ---------- 스킬 시전 (각 컨트롤러가 부른다) ----------

    public void BeginCast(UISkillData skill)
    {
        castSkill = skill;
        castTargets.Clear();
        castFinished = false;
        castChains = skill != null && skill.IsAttack && lastSkill != null && lastSkill != skill &&
            lastSkill.skillClass == skill.skillClass;
        castFollowUp = FollowUpReady && skill != null && skill.IsAttack && skill.skillClass == SkillClass.Warrior;
        FollowUpReady = false;
        if (skill != null && skill.IsAttack && (!skill.IsWeaponSkill || skill.weaponSkill.DealsDamage)) BeginAttackAction();
    }

    // ---------- 궁수·도적 (무기 패시브, Focus, Poison Coating) ----------

    // 배운 무기 패시브의 power. 그 클래스 무기를 주무기로 들고 있지 않으면 0 (CharacterStatCalculator·WeaponSkillArea가 읽는다)
    public int WeaponPassiveBonus(SkillPassive type)
    {
        UISkillData passive = LearnedPassive(type);
        return passive != null && SkillWeaponRules.Allows(passive.skillClass, SkillWeaponRules.MainHand(this)) ? passive.power : 0;
    }

    private bool HoldsBow => SkillWeaponRules.Allows(SkillClass.Archer, SkillWeaponRules.MainHand(this));
    private bool HoldsDagger => SkillWeaponRules.Allows(SkillClass.Rogue, SkillWeaponRules.MainHand(this));

    // Sword Mastery: 무기 칸의 검만(창·단검·활·지팡이·예비 무기·맨손은 아니다)
    private bool HoldsSword
    {
        get
        {
            EquipmentItemData weapon = SkillWeaponRules.MainHand(this);
            return SkillWeaponRules.Allows(SkillClass.Warrior, weapon);
        }
    }

    // Keen Eye: 배운 시야 패시브의 칸 수. 무기와 상관없다(FogOfWar가 읽는다)
    public int VisionBonusTiles
    {
        get
        {
            UISkillData passive = LearnedPassive(SkillPassive.VisionRange);
            return (passive != null ? passive.power : 0) + (ClassBalanceTalents.IsHero(this, SkillClass.Archer) ? 1 : 0);
        }
    }

    // player에 붙은 Keen Eye 칸 수. 없으면 0
    public static int VisionBonus(Component player) =>
        player != null && player.TryGetComponent(out SkillCombatEffects effects) ? effects.VisionBonusTiles : 0;

    // 방어 계산 뒤 남은 피해의 일부를 MP로 지불한다. 장비·스킬 MP 절감은 이 지불에 적용하지 않는다.
    // The ward still spends whole mana at 1:1, with no skill-cost discount.
    public float AbsorbResolvedDamageWithMana(UnitStats unit, float damage)
    {
        if (damage <= 0f || unit == null || unit.IsDead || unit.CurrentMana <= 0) return damage;
        UISkillData passive = LearnedPassive(SkillPassive.ManaShield);
        if (passive == null || !SkillWeaponRules.Allows(SkillClass.Mage, SkillWeaponRules.MainHand(this))) return damage;
        int absorbed = Mathf.Min(unit.CurrentMana, Mathf.FloorToInt(damage * (Mathf.Clamp(passive.power, 0, 100) / 100f)));
        return absorbed > 0 && unit.TrySpendMana(absorbed, false) ? Mathf.Max(0f, damage - absorbed) : damage;
    }

    public int AbsorbDamageWithMana(UnitStats unit, int damage)
    {
        if (damage <= 0 || unit == null || unit.IsDead || unit.CurrentMana <= 0) return damage;
        UISkillData passive = LearnedPassive(SkillPassive.ManaShield);
        if (passive == null || !SkillWeaponRules.Allows(SkillClass.Mage, SkillWeaponRules.MainHand(this))) return damage;
        int absorbed = Mathf.Min(unit.CurrentMana, (int)((long)damage * Mathf.Clamp(passive.power, 0, 100) / 100));
        return absorbed > 0 && unit.TrySpendMana(absorbed, false) ? damage - absorbed : damage;
    }

    public void GrantFocus(int accuracy)
    {
        if (accuracy > 0) PendingFocus = Mathf.Max(PendingFocus, accuracy);
    }

    public void GrantPoisonCoating(UISkillData skill)
    {
        if (skill == null || skill.weaponSkill.charges <= 0) return;
        coating = skill;
        PoisonCharges = skill.weaponSkill.charges;
    }

    // 공격 행동(기본 공격 판정 직전, 공격 스킬 시전 시작)마다 부른다. 한 행동에서 몇 번 불려도 Focus는 한 번만 쓴다.
    // 활을 들고 있지 않으면 Focus를 남겨 둔다.
    public void BeginAttackAction()
    {
        // Relentless Pursuit는 내 차례의 공격 행동만 센다(Focus보다 먼저 확인: 예약 공격이 attackActionStarted를 남겨도 이번 행동은 센다)
        if (!pursuitAction && IsPlayerTurn)
        {
            pursuitAction = true;
            pursuitHits.Clear();
        }
        if (attackActionStarted) return;
        attackActionStarted = true;
        if (PendingFocus <= 0 || !HoldsBow) return;
        actionAccuracyBonus = PendingFocus;
        PendingFocus = 0;
    }

    // 플레이어의 직접 타격이 명중한 뒤(기본 공격·무기 스킬). Relentless Pursuit에 기록하고,
    // 단검을 들고 있고 대상이 살아 있으면 독을 묻히고 한 번 쓴다
    public void OnDirectHit(UnitStats target)
    {
        AddPursuitHit(target);
        if (PoisonCharges <= 0 || coating == null || target == null || target.IsDead || !HoldsDagger) return;
        if (TryGetComponent(out UnitStats own) && own == target) return;
        WeaponSkillSettings settings = coating.weaponSkill;
        TryGetComponent(out PlayerProgression progression);
        SkillPoisonStatus.Apply(target, WeaponSkillDamage.PoisonDamage(coating, gameObject), settings.statusTurns, progression, settings.statusEffect);
        PoisonCharges--;
    }

    // CombatSystem이 명중에 더하는 상황 보너스: 이번 행동의 Focus + 대상 표식. 활을 들고 있을 때만
    public static float SituationalAccuracy(UnitStats attacker, UnitStats defender)
    {
        if (attacker == null || !attacker.TryGetComponent(out SkillCombatEffects effects) || !effects.HoldsBow) return 0f;
        return (PlayerTimedBuffStatus.AccuracyBonus(attacker) > 0 ? 0 : effects.actionAccuracyBonus) + SkillTargetStatus.MarkBonus(defender);
    }

    // CombatSystem이 방어력을 낮추는 노출 비율(%). 단검을 들고 있을 때만
    public static float ExposedArmorPercent(UnitStats attacker, UnitStats defender) =>
        attacker != null && attacker.TryGetComponent(out SkillCombatEffects effects) && effects.HoldsDagger
            ? SkillTargetStatus.ExposedPercent(defender) : 0f;

    // 적의 직접 공격(UnitStats.TakeDamage)을 계산된 회피율(능력치·장비·Light Foot)로 굴린다.
    // 플레이어 공격(CombatSystem)은 자기 회피 판정이 따로 있어서 여기를 거치지 않는다. 바닥·독·함정 피해도 거치지 않는다.
    public bool RollDirectHitDodge()
    {
        float baseline = TryGetComponent(out CharacterAttributes attributes) ? CharacterStatCalculator.Calculate(attributes).DodgeChancePercent : 0f;
        float dodge = Mathf.Clamp(baseline + RogueEvasionStatus.Bonus(this) + AthleticsEvasionStatus.Bonus(this) + AthleticsRuntime.ReactionDodgeBonus(this)
             , 0f, 70f);
        dodge = Mathf.Max(0f, dodge - SlimePuddles.DodgePenalty(this));   // 슬라임 군주의 점액 위에 서 있으면 회피율 감소
        return Random.Range(0f, 100f) < dodge;
    }

    // 스킬 직접 피해가 들어간 적을 기록하고(연계·Relentless Pursuit), 방어 파괴가 있는 스킬이면 명중한 적에게 건다
    public void RecordHit(UISkillData skill, UnitStats target)
    {
        if (skill == null || target == null) return;
        if (skill == castSkill && !castTargets.Contains(target)) castTargets.Add(target);
        AddPursuitHit(target);
        if (target.IsDead || skill.armorBreakPercent <= 0 || skill.armorBreakTurns <= 0) return;
        ArmorBreakStatus.Apply(target, skill.armorBreakPercent, skill.armorBreakTurns);
        Spawn(armorBreakEffect, target.transform.position);
    }

    // 시전이 끝나고 턴을 넘기기 직전에 부른다. 가드는 여기서 얻고 적 턴 동안 유지된다
    public void FinishCast(UISkillData skill)
    {
        if (skill == castSkill) castFinished = true;
        if (skill != null && skill.guardPercent > 0) GrantGuard(skill.guardPercent);
    }

    public void GrantGuard(int percent)
    {
        if (percent <= 0) return;
        GuardPercent = Mathf.Max(GuardPercent, Mathf.Min(percent, 90));
        Spawn(guardEffect, transform.position);
    }

    // ---------- 피해 계산 ----------

    // 배운 패시브 보너스(%)를 더해서 1 + 합계/100. 패시브가 없으면 1
    public float DamageScale(UISkillData skill, UnitStats target)
    {
        if (skills == null || skill == null) return 1f;
        int bonus = 0;
        foreach (UISkillData passive in skills.Learned)
        {
            if (passive.IsActive) continue;
            if (Applies(passive, skill, target)) bonus += passive.power;
            if (skill.IsAttack) bonus += DirectBonusPercent(passive, target);
        }
        return 1f + bonus / 100f;
    }

    // 기본 공격 한 타의 패시브 배율(Sword Mastery, Relentless Pursuit). PlayerController가 basicDamageMultiplier에 곱한다. 없으면 1
    public float BasicDamageScale(UnitStats target)
    {
        if (skills == null) return 1f;
        int bonus = 0;
        foreach (UISkillData passive in skills.Learned)
            if (!passive.IsActive) bonus += DirectBonusPercent(passive, target);
        return 1f + bonus / 100f;
    }

    // 기본 공격과 공격 스킬 직접 피해에 똑같이 붙는 보너스(%). 다른 패시브는 0
    private int DirectBonusPercent(UISkillData passive, UnitStats target)
    {
        switch (passive.passive)
        {
            case SkillPassive.SwordDamage:
                return HoldsSword ? passive.power : 0;
            case SkillPassive.SameTargetStreak:
                return pursuitAction ? Mathf.Min(PursuitStreak(target), PursuitMaxSteps) * passive.power : 0;
        }
        return 0;
    }

    // 이 적에게 직전까지 이어서 피해를 준 공격 행동 수(이번 행동은 세지 않는다)
    public int PursuitStreak(UnitStats target) =>
        target != null && pursuitStreaks.TryGetValue(target, out int streak) ? streak : 0;

    private bool Applies(UISkillData passive, UISkillData skill, UnitStats target)
    {
        switch (passive.passive)
        {
            case SkillPassive.ChainBonus:
                return skill == castSkill && castChains && passive.skillClass == skill.skillClass && lastTargets.Contains(target);
            case SkillPassive.GuardFollowUp:
                return skill == castSkill && castFollowUp;
            case SkillPassive.ArmorBreakBonus:
                return skill.skillClass == SkillClass.Warrior && skill.IsAttack && ArmorBreakStatus.IsBroken(target);
            case SkillPassive.BurningBonus:
                return skill.IsAttack && skill.element == passive.element && Burning(target);
            case SkillPassive.ElementBonus:
                return skill.IsAttack && skill.element == passive.element;
        }
        return false;
    }

    private bool Burning(UnitStats target)
    {
        if (target == null) return false;
        if (fire == null) fire = FindAnyObjectByType<BattlefieldFire>();
        return fire != null && fire.BurnTurns(target) > 0;
    }

    // 적의 직접 공격 피해(기존 방어 계산 뒤). Iron Skin은 무기와 상관없이 항상, 가드는 실제로 줄였을 때만 한 번 쓴다.
    // Keep all fractional damage until the HP commit. Guard remains a one-hit effect.
    public float ReduceResolvedDirectHit(float damage)
    {
        float ironScale = 1f;
        UISkillData iron = LearnedPassive(SkillPassive.DirectHitReduction);
        if (iron != null) ironScale = 1f - Mathf.Clamp(iron.power, 0, 90) / 100f;
        ironScale *= AldricInnateTalents.DirectDamageScale(this);
        float withoutGuard = Mathf.Max(0f, damage * ironScale);
        if (GuardPercent <= 0) return withoutGuard;
        float guarded = withoutGuard * (1f - Mathf.Clamp(GuardPercent, 0, 100) / 100f);
        // Retain the existing rule that an ineffective guard is not consumed.
        int saved = AbyssCombatMath.FinalDamage(withoutGuard) - AbyssCombatMath.FinalDamage(guarded);
        if (saved <= 0) return withoutGuard;
        GuardPercent = 0;
        if (LearnedPassive(SkillPassive.GuardFollowUp) != null) FollowUpReady = true;
        AbyssHUD.Notify("Guard blocked " + saved + " damage.");
        return guarded;
    }

    public int ReduceDirectHit(int damage)
    {
        float ironScale = 1f;
        UISkillData iron = LearnedPassive(SkillPassive.DirectHitReduction);
        if (iron != null)
            ironScale = 1f - Mathf.Clamp(iron.power, 0, 90) / 100f;
        ironScale *= AldricInnateTalents.DirectDamageScale(this);
        int withoutGuard = Mathf.Max(1, Mathf.RoundToInt(damage * ironScale));
        if (GuardPercent <= 0) return withoutGuard;

        int guarded = Mathf.Max(1, Mathf.RoundToInt(damage * ironScale * (1f - GuardPercent / 100f)));
        if (guarded >= withoutGuard) return withoutGuard; // 줄이지 못했으면 가드를 남긴다
        GuardPercent = 0;
        if (LearnedPassive(SkillPassive.GuardFollowUp) != null) FollowUpReady = true;
        AbyssHUD.Notify("Guard blocked " + (withoutGuard - guarded) + " damage.");
        return guarded;
    }

    // ---------- 턴 ----------

    // 내 행동이 끝날 때마다. 이번 행동이 끝까지 마친 공격 스킬이면 다음 연계의 기준이 되고, 아니면 연계가 끊긴다
    private void OnPlayerTurnEnded()
    {
        CommitPursuit();
        lastTargets.Clear();
        lastSkill = null;
        if (castSkill != null && castFinished && castSkill.IsAttack)
        {
            lastSkill = castSkill;
            lastTargets.AddRange(castTargets);
        }
        castSkill = null;
        castChains = castFollowUp = castFinished = false;
        castTargets.Clear();
        FollowUpReady = false;
        actionAccuracyBonus = 0;
        attackActionStarted = false;
    }

    // ---------- Relentless Pursuit ----------

    // 내 차례(행동 입력부터 턴을 넘기기 전까지)인지. TurnManager가 없는 편집 모드 검사는 내 차례로 본다
    private static bool IsPlayerTurn => TurnManager.Instance == null || TurnManager.Instance.CanPlayerAct;

    // 이번 공격 행동에서 직접 피해를 준 적. 같은 적은 타격 수와 상관없이 한 번만 센다
    private void AddPursuitHit(UnitStats target)
    {
        if (!pursuitAction || target == null || pursuitHits.Contains(target)) return;
        if (TryGetComponent(out UnitStats own) && own == target) return;
        pursuitHits.Add(target);
    }

    // 행동이 끝날 때 한 번. 피해를 준 공격 행동이면 맞힌 적마다 1 늘린다(직전 행동에서도 맞힌 적만 이어진다).
    // 이동·대기·아이템·무기 교체·버프·피해 없는 스킬, 전부 빗나간 공격은 모두 끊는다. 죽었거나 사라진 적은 지운다
    private void CommitPursuit()
    {
        nextPursuitStreaks.Clear();
        if (pursuitAction)
            foreach (UnitStats target in pursuitHits)
                if (target != null && !target.IsDead)
                    nextPursuitStreaks[target] = PursuitStreak(target) + 1;
        pursuitStreaks.Clear();
        foreach (KeyValuePair<UnitStats, int> entry in nextPursuitStreaks)
            pursuitStreaks[entry.Key] = entry.Value;
        nextPursuitStreaks.Clear();
        pursuitHits.Clear();
        pursuitAction = false;
    }

    // 적 턴이 모두 끝났다. 쓰지 않은 가드는 사라진다(Holding Ground 준비는 다음 내 행동까지 남는다)
    private void OnRoundCompleted() => GuardPercent = 0;

    private static void Spawn(GameObject prefab, Vector3 position)
    {
        if (prefab != null && Application.isPlaying) Instantiate(prefab, position, Quaternion.identity);
    }
}

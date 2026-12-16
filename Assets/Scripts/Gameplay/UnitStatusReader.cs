using System.Collections.Generic;
using UnityEngine;

// 한 유닛(플레이어·적·보스)에게 지금 걸린 버프/디버프를 한 목록으로 모은다. HUD 아이콘 줄(보스 체력바, 핫바 위)이 읽는다.
// 읽기만 한다: 남은 턴은 각 상태 컴포넌트(FrozenStatus, SkillPoisonStatus, WarriorBuffStatus ...)의 실제 값을 그대로 쓰고,
// 여기서 세거나 바꾸지 않는다. 새 상태를 만들면 Collect에 한 줄을 더하고 StatusIconLibrary에 아이콘을 넣는다.
public enum UnitStatusId
{
    // 디버프
    Burn = 0, Frozen = 1, Stun = 2, Root = 3, Poison = 4, Toxic = 5, Mark = 6, Exposed = 7,
    ArmorBreak = 8, Stagger = 9, RecoveryBlocked = 10,
    // 적·보스 버프
    StoneSkin = 20, Guard = 21, Rage = 22, Invulnerable = 23, Charging = 24,
    // 플레이어 버프
    Regen = 40, Focus = 41, Adrenaline = 42, IronWall = 43, Lifesteal = 44, Evasion = 45,
    AthleticsEvasion = 46, FoodHealth = 47, FoodMana = 48,
    Sprint = 49, FightingThroughPain = 50, LastPushDodge = 51,
    AldricOneAgainstAll = 52,
    HunterSlimes = 53, HunterGoblins = 54, HunterSkeletons = 55, HunterGolems = 56, HunterLizards = 57, HunterDragons = 58, EliasManaEconomy = 59,
    FortitudeTrait = 60, HunterInstinctTrait = 61, AlchemyTrait = 62, TreasureTrait = 63, MerchantTrait = 64,
    // 적 디버프 (추가)
    OffBalance = 11, Decoy = 12,
}

public struct UnitStatusEntry
{
    public UnitStatusId Id;
    public bool IsDebuff;
    // 남은 턴. 0이면 숫자를 표시하지 않는다(다음 턴까지·HP 조건 등 턴 수가 없는 상태)
    public int Turns;
    // 아직 효과가 시작되지 않은 준비 상태(예: 체술 회피는 다음 내 턴부터). 아이콘을 흐리게 그린다
    public bool Pending;
    public string Name;     // 영어 원문. 화면에서는 UITextLocalizer가 번역한다
    public string Detail;
    // Optional non-duration counter, e.g. a dynamic percentage.
    public string CounterText;
}

public static class UnitStatusReader
{
    private static BattlefieldFire fire;
    private static EnemyPoisonTracker enemyPoison;
    private static AbyssSpikeTrapGrid[] trapGrids = System.Array.Empty<AbyssSpikeTrapGrid>();
    private static float nextLookup;

    public static void Collect(UnitStats unit, List<UnitStatusEntry> into)
    {
        into.Clear();
        if (unit == null || unit.IsDead) return;
        RefreshSceneSources();

        // ── 디버프 (누구에게나 걸릴 수 있음) ──
        int burn = fire != null ? fire.BurnTurns(unit) : 0;
        if (burn > 0) Add(into, UnitStatusId.Burn, true, burn, "Burn", "Takes fire damage each turn");

        if (unit.TryGetComponent(out FrozenStatus frozen) && frozen.IsFrozen)
            Add(into, UnitStatusId.Frozen, true, frozen.TurnsLeft, "Frozen", "Cannot act");
        if (unit.TryGetComponent(out StunnedStatus stun) && stun.TurnsLeft > 0)
            Add(into, UnitStatusId.Stun, true, stun.TurnsLeft, "Stun", "Cannot act");
        if (unit.TryGetComponent(out RootedStatus root) && root.TurnsLeft > 0)
            Add(into, UnitStatusId.Root, true, root.TurnsLeft, "Rooted", "Cannot move");
        if (unit.TryGetComponent(out SkillPoisonStatus poison) && poison.TurnsLeft > 0)
            Add(into, UnitStatusId.Poison, true, poison.TurnsLeft, "Poison", poison.Damage + " damage each turn");

        // 적 스킬 독(독 구름)과 독 함정은 따로 관리되지만 화면에는 같은 '중독' 하나로 보여 준다(긴 쪽 기준)
        int toxic = enemyPoison != null ? enemyPoison.TurnsLeft(unit) : 0;
        foreach (AbyssSpikeTrapGrid grid in trapGrids)
            if (grid != null) toxic = Mathf.Max(toxic, grid.PoisonRoundsLeft(unit));
        if (toxic > 0) Add(into, UnitStatusId.Toxic, true, toxic, "Poisoned", "Takes poison damage each turn");

        if (unit.TryGetComponent(out SkillTargetStatus target))
        {
            if (target.MarkTurns > 0)
                Add(into, UnitStatusId.Mark, true, target.MarkTurns, "Marked", "Bow accuracy +" + target.MarkAccuracy);
            if (target.ExposedTurns > 0)
                Add(into, UnitStatusId.Exposed, true, target.ExposedTurns, "Exposed", "Dagger attacks ignore " + target.ExposedArmorPercent + "% armor");
        }
        if (unit.TryGetComponent(out ArmorBreakStatus armor) && armor.IsActive)
            Add(into, UnitStatusId.ArmorBreak, true, armor.TurnsLeft, "Armor Break", "Armor -" + armor.Percent + "%");
        if (unit.TryGetComponent(out ShadowDecoy decoy) && decoy.TurnsLeft > 0)
            Add(into, UnitStatusId.Decoy, true, decoy.TurnsLeft, "Decoy", "Nearby enemies attack it");
        if (unit.TryGetComponent(out AthleticsOffBalance offBalance) && offBalance.Penalty > 0)
            Add(into, UnitStatusId.OffBalance, true, 0, "Off Balance", "Next attack accuracy -" + offBalance.Penalty + "%");

        // ── 적·보스 ──
        if (unit.TryGetComponent(out EnemyController enemy))
        {
            EnemyMemory memory = enemy.Memory;
            if (memory != null && memory.StaggerTurnsRemaining > 0)
                Add(into, UnitStatusId.Stagger, true, memory.StaggerTurnsRemaining, "Staggered", "Skips its turns");
            if (unit.TryGetComponent(out StoneSkinStatus stone) && stone.Active)
                Add(into, UnitStatusId.StoneSkin, false, stone.TurnsLeft, "Stone Skin", "Takes reduced damage");
            if (memory != null && memory.IsGuarding)
                Add(into, UnitStatusId.Guard, false, 0, "Guarding", "Guarding until its next turn");
            if (enemy.TryGetSettings(out BossRageSettings rage) && enemy.HealthRatio <= rage.HealthRatio)
                Add(into, UnitStatusId.Rage, false, 0, "Enraged", "Uses special attacks more often");
            if (BossChannelGuard.IsChanneling(memory))
                Add(into, UnitStatusId.Invulnerable, false, 0, "Invulnerable", "Immune to damage while channeling");
            else if (memory != null && memory.PendingWindUp != EnemyWindUp.None)
                Add(into, UnitStatusId.Charging, false, 0, "Charging", "Preparing a special attack");
        }

        // ── 플레이어 ──
        ClassBalanceTalents.CollectDynamic(unit, into);
        int count = AldricInnateTalents.CountVisibleHostiles(unit);
        int reduction = AldricInnateTalents.ReductionPercent(count);
        if (reduction > 0)
        {
            into.Add(new UnitStatusEntry
            {
                Id = UnitStatusId.AldricOneAgainstAll,
                IsDebuff = false,
                Turns = 0,
                Name = "One Against All",
                Detail = "Visible hostile enemies within 4 tiles: " + count + "\nDirect enemy damage reduction: " + reduction + "%\nMaximum reduction: 20%",
                CounterText = reduction + "%"
            });
        }
        if (unit.TryGetComponent(out WarriorBuffStatus warrior) && warrior.isActiveAndEnabled)
        {
            if (warrior.AdrenalineTurns > 0)
                Add(into, UnitStatusId.Adrenaline, false, warrior.AdrenalineTurns, "Adrenaline", "Max HP +" + warrior.AdrenalineHealthPercent + "%, skills cost no MP");
            if (warrior.IronWallTurns > 0)
                Add(into, UnitStatusId.IronWall, false, warrior.IronWallTurns, "Iron Wall", "Damage taken -" + warrior.DamageReductionPercent + "%");
            if (warrior.RecoveryBlockedTurns > 0)
                Add(into, UnitStatusId.RecoveryBlocked, true, warrior.RecoveryBlockedTurns, "No Recovery", "Cannot recover HP\nCannot recover MP");
        }
        if (unit.TryGetComponent(out WarriorLifestealStatus leech) && leech.isActiveAndEnabled && leech.TurnsLeft > 0)
            Add(into, UnitStatusId.Lifesteal, false, leech.TurnsLeft, "Bloodthirst", "Life steal " + leech.Percent + "%");
        if (unit.TryGetComponent(out RogueEvasionStatus evasion) && evasion.isActiveAndEnabled && evasion.TurnsLeft > 0)
            Add(into, UnitStatusId.Evasion, false, evasion.TurnsLeft, "Evasive Step", "Dodge +" + evasion.DodgePercent + "%");
        if (unit.TryGetComponent(out AthleticsEvasionStatus dodge) && dodge.isActiveAndEnabled && dodge.PhasesLeft > 0)
        {
            if (dodge.Preparing)
                Add(into, UnitStatusId.AthleticsEvasion, false, dodge.PhasesLeft, "Evasion (Preparing)", "Dodge +" + dodge.DodgePercent + "% from your next turn", true);
            else
                Add(into, UnitStatusId.AthleticsEvasion, false, dodge.PhasesLeft, "Evasion", "Dodge +" + dodge.DodgePercent + "%");
        }
        if (unit.TryGetComponent(out AthleticsRuntime athletics))
        {
            if (athletics.SprintTurns > 0)
                Add(into, UnitStatusId.Sprint, false, athletics.SprintTurns, "Sprint", "Move 2 tiles per step");
            if (athletics.PainTurns > 0)
                Add(into, UnitStatusId.FightingThroughPain, false, athletics.PainTurns, "Fighting Through Pain", "Hits restore MP, spending MP restores HP");
            if (athletics.ReactionDodgePhases > 0)
                Add(into, UnitStatusId.LastPushDodge, false, athletics.ReactionDodgePhases, "Last Push", "Dodge +10%");
        }
        if (unit.TryGetComponent(out PlayerTimedBuffStatus timed) && timed.isActiveAndEnabled)
        {
            if (timed.HealingTurns > 0)
                Add(into, UnitStatusId.Regen, false, timed.HealingTurns, "Regeneration", "Restores " + timed.PendingHealing + " HP over time");
            if (timed.FocusTurns > 0)
                Add(into, UnitStatusId.Focus, false, timed.FocusTurns, "Focus", "Accuracy +" + timed.AccuracyPercent + "%");
        }
        if (unit.TryGetComponent(out PlayerFoodRecovery food))
        {
            if (food.RemainingHealthTurns > 0 && food.RemainingHealth > 0)
                Add(into, UnitStatusId.FoodHealth, false, food.RemainingHealthTurns, "Well Fed", "Restores " + food.RemainingHealth + " HP over time");
            if (food.RemainingManaTurns > 0 && food.RemainingMana > 0)
                Add(into, UnitStatusId.FoodMana, false, food.RemainingManaTurns, "Refreshed", "Restores " + food.RemainingMana + " MP over time");
        }
    }

    private static void Add(List<UnitStatusEntry> into, UnitStatusId id, bool debuff, int turns, string name, string detail, bool pending = false) =>
        into.Add(new UnitStatusEntry { Id = id, IsDebuff = debuff, Turns = Mathf.Max(0, turns), Name = name, Detail = detail, Pending = pending });

    // 플레이를 다시 시작하거나(도메인 리로드 없이) 씬이 바뀌면 이전 참조와 검색 시각을 버리고 바로 다시 찾는다.
    // (Time.unscaledTime은 플레이마다 0부터 다시 세므로, 지난 플레이의 검색 시각이 남으면 한동안 찾지 않는 문제가 있었다)
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnPlay()
    {
        ResetSceneSources();
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode) => ResetSceneSources();

    private static void ResetSceneSources()
    {
        fire = null;
        enemyPoison = null;
        trapGrids = System.Array.Empty<AbyssSpikeTrapGrid>();
        nextLookup = 0f;
    }

    // 씬마다 하나뿐인 관리자들. 매 프레임 찾지 않도록 1초에 한 번만 다시 찾는다(씬이 바뀌면 참조가 null이 된다)
    private static void RefreshSceneSources()
    {
        // 검색 시각이 지금보다 1초 넘게 뒤에 있으면 지난 플레이의 값이므로 무시하고 바로 찾는다
        float now = Time.unscaledTime;
        if (now < nextLookup && nextLookup - now <= 1f) return;
        // 처음 걸린 화상·독이 바로 보이도록, 관리자를 아직 못 찾았으면 0.25초마다 다시 찾는다
        nextLookup = now + (fire == null || enemyPoison == null ? 0.25f : 1f);
        if (fire == null) fire = Object.FindAnyObjectByType<BattlefieldFire>();
        // EnemyPoisonTracker.Instance는 없으면 새로 만들므로 쓰지 않는다. 이미 있는 것만 읽는다
        if (enemyPoison == null) enemyPoison = Object.FindAnyObjectByType<EnemyPoisonTracker>();
        trapGrids = Object.FindObjectsByType<AbyssSpikeTrapGrid>(FindObjectsSortMode.None);
    }
}

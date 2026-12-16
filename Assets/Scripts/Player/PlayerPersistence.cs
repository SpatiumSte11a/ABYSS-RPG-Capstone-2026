using System.Collections.Generic;
using Abyss.UI;
using UnityEngine;

// 플레이어 데이터를 씬 이동·저장·불러오기에 맞춰 한곳에서 초기화하고 복원한다 (Player 프리팹에 하나).
//  - Start: PlayerSession.Entry(포탈 이동·불러오기·RETRY)가 있으면 그대로 적용한다.
//           없으면 새 게임 시작값(선택한 클래스·테스트 아이템·테스트 퀘스트)을 넣고, 그 상태를 이 씬의 시작 데이터로 기억한다.
//  - Capture: 지금 상태를 사본으로 만든다. 포탈 이동(TryBeginTransfer)과 저장(TrySave)이 쓴다.
// 각 컴포넌트는 작은 Restore 함수만 갖고, 적용 순서는 여기서만 정한다. 다른 컴포넌트의 Start는 데이터를 다시 넣지 않는다.
// 플레이어의 Grid·카메라 연결은 기존처럼 EntitySpawner가 새 플레이어마다 한다. 위치는 저장하지 않는다.
public sealed class PlayerPersistence : MonoBehaviour
{
    [Header("Player data (same Player object)")]
    [SerializeField] private PlayerController player;
    [SerializeField] private UnitStats stats;
    [SerializeField] private CharacterAttributes attributes;
    [SerializeField] private PlayerProgression progression;
    [SerializeField] private EquipmentManager equipment;
    [SerializeField] private PlayerInventory inventory;
    [SerializeField] private PlayerSkills skills;
    [SerializeField] private PlayerAppearance appearance;
    [SerializeField] private PlayerClassSetup classSetup;
    [SerializeField] private PlayerFoodRecovery foodRecovery;

    [Header("New game only (test data)")]
    [Tooltip("이어받을 데이터가 없을 때만 지급한다")]
    [SerializeField] private InventoryTestItems testItems;
    [Tooltip("이어받을 데이터가 없을 때만 퀘스트를 준다")]
    [SerializeField] private QuestTestGiver testQuests;

    // 이 플레이어에 시작 데이터를 다 넣었으면 true. 그 전에는 저장·포탈 이동을 하지 않는다
    public bool IsRestored { get; private set; }

    private void Start()
    {
        PlayerSnapshot entry = PlayerSession.Entry;
        if (entry != null)
        {
            Apply(entry);
        }
        else
        {
            PlayerPropInteractor.RestoreTownChests(null);
            if (classSetup != null) classSetup.ApplySelectedClass();
            if (testItems != null) testItems.Grant();
            if (testQuests != null) testQuests.Give();
            // 이 상태가 RETRY의 시작 데이터가 된다 (테스트 아이템을 다시 주지 않는다)
            entry = Capture();
        }

        PlayerSession.CompleteArrival(entry);
        IsRestored = true;
    }

    // 저장해도 되는 순간인지. 전투·사망·이동·공격·턴 진행·스킬 시전 중이거나 데이터를 적용하기 전에는 안 된다.
    // 저장 창을 열 때와 파일을 쓰기 직전에 모두 확인한다
    public bool CanSave(out string reason)
    {
        TurnManager turns = TurnManager.Instance;
        AbyssHUD hud = AbyssHUD.Active;
        SkillPreview preview = hud != null ? hud.Preview : null;

        reason = null;
        if (!IsRestored) reason = "Player data is still loading.";
        else if (stats == null || stats.IsDead || (turns != null && turns.CurrentState == TurnState.GameOver)) reason = "Cannot save after death.";
        else if (turns != null && turns.IsInCombat) reason = "Cannot save during combat.";
        else if (player == null || player.IsActing || player.HasQueuedMovement) reason = "Stop moving before saving.";
        else if (preview != null && preview.BlocksMovement) reason = "Finish the current skill first.";
        else if (turns != null && !turns.CanPlayerAct) reason = "Wait for your turn.";
        return reason == null;
    }

    // 포탈: 대상 씬을 확인한 뒤에 부른다. 저장과 같은 조건일 때만 지금 상태를 다음 씬 플레이어에게 넘긴다
    public bool TryBeginTransfer()
    {
        if (PlayerSession.IsTransferring || !CanSave(out _))
            return false;

        PlayerSession.BeginTransfer(Capture());
        return true;
    }

    // 파일을 쓰기 바로 전에 조건을 다시 확인한다. path는 SaveSlots.GetPath(slot)
    public bool TrySave(string path, string sceneName, PlayerSaveCatalog catalog, out string error)
    {
        // Do not block CanSave itself: normal scene transfers use that method too.
        // This guard protects only the actual disk write, including Demo prologues.
        if (ShowcaseSession.IsActive || ShowcaseSession.IsShowcaseScene(sceneName))
        {
            error = "Saving is disabled in Showcase.";
            return false;
        }
        if (!CanSave(out error))
            return false;

        PlayerSnapshot data = Capture();
        data.SceneName = sceneName;
        // 포탈 도착 지점으로 들어온 씬이면 그 지점에서 다시 시작한다 (생성형 던전은 빈 값 = 기본 시작 지점)
        data.EntrySpawnId = ScenePortal.ArrivedScene == sceneName ? ScenePortal.ArrivedSpawnId : "";
        if (!PlayerSaveFile.TryWrite(path, data, catalog, out error))
            return false;
        Saved?.Invoke();
        return true;
    }

    // 저장 파일을 쓴 직후 한 번 알린다 (마을 튜토리얼의 저장 단계가 듣는다)
    public static event System.Action Saved;

    public PlayerSnapshot Capture()
    {
        var data = new PlayerSnapshot
        {
            PlayerClass = classSetup != null ? classSetup.Definition : null,
            Appearance = appearance != null ? appearance.Profile : null,
            Gold = PlayerGold.Amount,
            AttributePoints = attributes.AttributePoints,
            Level = progression.Level,
            Experience = progression.CurrentXP,
            SkillPoints = progression.SkillPoints,
            Health = stats.CurrentHealth,
            Mana = stats.CurrentMana,
            FoodHealthAmount = foodRecovery != null ? foodRecovery.RemainingHealth : 0,
            FoodHealthTurns = foodRecovery != null ? foodRecovery.RemainingHealthTurns : 0,
            FoodManaAmount = foodRecovery != null ? foodRecovery.RemainingMana : 0,
            FoodManaTurns = foodRecovery != null ? foodRecovery.RemainingManaTurns : 0,
            Inventory = inventory.CaptureSlots(),
            LearnedSkills = new List<UISkillData>(skills.Learned),
            TownChests = PlayerPropInteractor.CaptureTownChests(),
            Quests = QuestLog.Capture(),
            Stats = PlayStats.Capture()
        };

        if (skills != null && skills.TryGetComponent(out AthleticsRuntime captureAthletics))
            captureAthletics.CaptureState(data);
        ClassBalanceTalents.Capture(this, data);

        for (int i = 0; i < PlayerSnapshot.AttributeCount; i++)
        {
            data.Attributes[i] = attributes.GetAttribute((AttributeType)i);
            data.BookBonuses[i] = attributes.GetBookBonus((AttributeType)i);
        }

        for (int i = 0; i < PlayerSnapshot.EquipmentSlotCount; i++)
            data.Equipment[i] = equipment.GetItem((EquipmentSlot)i);
        data.EquipmentRolls = equipment.CaptureRolls();

        // 재사용 대기: 대상 선택형 스킬은 HUD의 컨트롤러, 나머지는 PlayerSkills가 갖고 있다 (SkillUIBridge와 같은 기준)
        AbyssHUD hud = AbyssHUD.Active;
        SkillPreview preview = hud != null ? hud.Preview : null;
        foreach (UISkillData skill in skills.Learned)
        {
            if (!skill.IsActive) continue;
            int turns = skill.HasTargetedGameplay ? (preview != null ? preview.CooldownLeft(skill) : 0) : skills.CooldownLeft(skill);
            if (turns > 0) data.Cooldowns.Add(new SkillCooldown(skill, turns));
        }

        if (hud != null)
            data.ActiveHotbarPreset = hud.CaptureHotbar(data.HotbarPresets);
        return data;
    }

    // 순서가 중요하다. 각 Restore는 값을 넣은 뒤 자기 변경 이벤트를 한 번 보낸다.
    private void Apply(PlayerSnapshot data)
    {
        // 1) 전역 값: 퀘스트를 먼저 맞춰야 가방 복원 때 수집 수량을 다시 세도 진행도가 바뀌지 않는다
        PlayerGold.Restore(data.Gold);
        if (data.FromSaveFile) PlayStats.Restore(data.Stats);
        QuestLog.Restore(data.Quests);
        PlayerPropInteractor.RestoreTownChests(data.TownChests);

        // 2) 캐릭터: 능력치 → 레벨 → 장비(빈 칸 포함) → 가방(칸 위치 그대로) → 스킬
        if (classSetup != null) classSetup.RestoreDefinition(data.PlayerClass);
        attributes.Restore(data.Attributes, data.AttributePoints);
        attributes.RestoreBookBonuses(data.BookBonuses);
        progression.Restore(data.Level, data.Experience, data.SkillPoints);
        equipment.RestoreAll(data.Equipment, data.EquipmentRolls);
        inventory.Restore(data.Inventory);
        skills.Restore(data.LearnedSkills, data.Cooldowns);
        if (appearance != null) appearance.SetAppearance(data.Appearance);

        // 3) 최대 HP·MP를 능력치·장비로 다시 계산한 뒤 현재 값을 넣는다
        stats.RestoreResources(data.Health, data.Mana);
        AthleticsRuntime.Ensure(skills)?.RestoreState(data);
        ClassBalanceTalents.Restore(this, data);
        if (foodRecovery != null) foodRecovery.Restore(data.FoodHealthAmount, data.FoodHealthTurns, data.FoodManaAmount, data.FoodManaTurns);

        // 4) 이 씬의 HUD: 대상 선택형 스킬 대기와 핫바 (스킬 목록을 먼저 복원했으므로 배운 스킬이 지워지지 않는다)
        AbyssHUD hud = AbyssHUD.Active;
        if (hud == null) return;
        if (hud.Preview != null)
        {
            foreach (SkillCooldown cooldown in data.Cooldowns)
                hud.Preview.RestoreCooldown(cooldown.Skill, cooldown.Turns);
        }
        hud.RestoreHotbar(data.HotbarPresets, data.ActiveHotbarPreset);
        // 기본 스킬의 남은 대기와 세 프리셋을 배운 변형으로 넘긴다(복원이 모두 끝난 뒤).
        if (hud.TryGetComponent(out SkillUIBridge skillBridge))
            skillBridge.RefreshRestoredSkills(skills);
    }
}

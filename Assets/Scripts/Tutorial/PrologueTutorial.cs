using System;
using System.Collections;
using System.Collections.Generic;
using Abyss.UI;
using UnityEngine;

// 클래스별 프롤로그 맵(Prologue_Warrior 등)의 튜토리얼 진행.
// Steps 목록을 위에서부터 하나씩 안내창(TutorialHint)에 보여 주고, 목표를 이루면 다음 단계로 넘어간다.
// 이동·전투·장착·스킬은 기존 시스템을 그대로 쓰고, 이 컴포넌트는 상태를 읽기만 한다.
// 문구는 Inspector의 Steps에서 고친다. {mentor} {weapon} {class} {points} {key}는 실행할 때 실제 값으로 바뀐다.
// 눌러야 할 버튼·칸·몬스터는 TutorialCallout(깜빡이는 테두리 + 마우스 그림)으로 함께 가리킨다.
public sealed class PrologueTutorial : MonoBehaviour
{
    // 씬에는 번호로 저장되므로 새 목표는 항상 맨 뒤에 붙인다
    public enum Goal
    {
        TalkToMentor,      // 스승에게 말을 걸어 장비를 받는다
        EquipWeapon,       // 가방(I)에서 무기를 장착한다 (끌어다 놓기 또는 오른쪽 클릭 > EQUIP)
        LearnSkill,        // 스킬창(K)에서 스킬을 하나 배운다
        DefeatFirstGroup,  // 첫 번째 적 무리를 처치한다
        UsePotion,         // 물약을 쓴다 (안 쓰고 몇 칸 걸어가도 넘어간다)
        DefeatSecondGroup, // 두 번째 적 무리를 처치한다
        ReachExit,         // 마을로 가는 포탈에 도착한다
        SpendStatPoint,    // 능력치 창(C)에서 능력치 포인트를 하나 이상 쓴다
        OpenBag,           // 가방(I)을 연다
        OpenSkillTree,     // 스킬 트리(K)를 연다
        AssignSkill,       // 배운 액티브 스킬을 단축바에 끌어다 놓는다
        BasicAttack,       // 첫 몬스터를 오른쪽 클릭으로 기본 공격한다 (빗나가도 된다)
        UseSkill           // 단축바 스킬을 골라(숫자 키) 몬스터를 왼쪽 클릭해 쓴다
    }

    [Serializable]
    public class Step
    {
        public Goal goal;
        public string title;
        [TextArea(2, 5)] public string body;
    }

    [Header("Scene references")]
    [SerializeField] private EntitySpawner entitySpawner;
    [SerializeField] private SceneEnemySpawner enemySpawner;
    [SerializeField] private TutorialHint hint;
    [SerializeField] private TutorialMarker marker;
    [SerializeField] private TutorialMentorNpc mentor;
    [Tooltip("눌러야 할 버튼·몬스터를 깜빡이는 테두리로 가리키는 표시 (TutorialHint 프리팹 안에 있다)")]
    [SerializeField] private TutorialCallout callout;
    [Tooltip("마을로 가는 ScenePortal (도착하면 프롤로그 완료)")]
    [SerializeField] private Transform exitPortal;

    [Header("Enemy groups (SceneEnemySpawner의 생성 칸)")]
    [SerializeField] private Vector3Int[] firstGroupCells = Array.Empty<Vector3Int>();
    [SerializeField] private Vector3Int[] secondGroupCells = Array.Empty<Vector3Int>();

    [Header("Start")]
    [Tooltip("켜면 시작 무기를 장착 해제해 두고, 스승이 같은 무기를 건네 장착법을 배우게 한다")]
    [SerializeField] private bool mentorHandsOverWeapon = true;
    [Tooltip("물약 단계에서 물약을 쓰지 않고 이만큼(칸) 걸으면 다음 단계로 넘어간다. 왔다 갔다 한 걸음도 센다")]
    [SerializeField, Min(1)] private int potionSkipDistance = 6;
    [Tooltip("물약 단계에서 HP·MP가 가득 차 있으면 (회복할 필요가 없으면) 이만큼(초) 보여 준 뒤 넘어간다")]
    [SerializeField, Min(0f)] private float fullHealthSkipSeconds = 4f;
    [Tooltip("능력치 단계에서 아직 레벨 1이면, 다음 레벨까지 남은 경험치를 '훈련 보상'으로 준다 (어느 직업이든 여기서 레벨 업을 경험하게)")]
    [SerializeField] private bool guaranteeLevelUp = true;
    [Tooltip("목표를 이룬 뒤 완료 표시(초록 제목)를 보여 주는 시간 (초)")]
    [SerializeField, Min(0f)] private float stepPause = 1f;
    [Tooltip("'Finish it off'(첫 적 처치) 안내를 최소 이만큼 보여 준 뒤 레벨 업 안내로 넘어간다 (초). 적이 금방 쓰러져도 글을 다 읽을 수 있게")]
    [SerializeField, Min(0f)] private float firstFightMinSeconds = 6f;
    [Tooltip("첫 적을 쓰러뜨린 뒤 완료 표시를 보여 주는 시간 (초). 다른 단계는 Step Pause를 쓴다")]
    [SerializeField, Min(0f)] private float firstFightPause = 2.5f;

    [SerializeField] private Step[] steps = Array.Empty<Step>();

    private readonly List<UnitStats> firstGroup = new();
    private readonly List<UnitStats> secondGroup = new();
    private int firstSpawned;
    private int secondSpawned;
    // 맵에 들어왔을 때 배운 스킬 수. 이보다 많으면 안내 전에 이미 스킬을 배운 것이다
    private int learnedAtSceneStart;

    private PlayerController player;
    private EquipmentManager equipment;
    private PlayerInventory inventory;
    private PlayerSkills skills;
    private PlayerProgression progression;
    private CharacterAttributes attributes;
    private UnitStats playerStats;

    // 강조 표시를 매 프레임 다시 그리지 않도록 지금 가리키는 대상과 글을 기억한다
    private UnityEngine.Object calloutTarget;
    private string calloutText;

    private void Awake()
    {
        if (enemySpawner != null)
            enemySpawner.EnemySpawned += OnEnemySpawned;
    }

    private void OnDestroy()
    {
        if (enemySpawner != null)
            enemySpawner.EnemySpawned -= OnEnemySpawned;
    }

    private IEnumerator Start()
    {
        if (entitySpawner == null || hint == null || marker == null)
        {
            Debug.LogError($"{name}: Entity Spawner, Hint and Marker must be assigned.", this);
            yield break;
        }

        if (callout == null) hint.TryGetComponent(out callout);

        // 플레이어가 생기고 PlayerPersistence가 클래스·장비를 다 넣을 때까지 기다린다
        PlayerPersistence persistence = null;
        while (persistence == null || !persistence.IsRestored)
        {
            player = entitySpawner.CurrentPlayer;
            if (player != null) player.TryGetComponent(out persistence);
            yield return null;
        }

        player.TryGetComponent(out equipment);
        player.TryGetComponent(out inventory);
        player.TryGetComponent(out skills);
        player.TryGetComponent(out progression);
        player.TryGetComponent(out attributes);
        player.TryGetComponent(out playerStats);
        learnedAtSceneStart = skills != null ? skills.Learned.Count : 0;

        if (mentorHandsOverWeapon && mentor != null && equipment != null && equipment.Weapon != null)
            equipment.Unequip(EquipmentSlot.Weapon);

        // 맵 이름 배너(MapNameDisplay, 약 3초)가 사라진 뒤에 첫 안내를 띄운다
        yield return new WaitForSeconds(3f);

        for (int i = 0; i < steps.Length; i++)
        {
            Step step = steps[i];
            if (IsAlreadyDone(step.goal))
                continue;

            if (step.goal == Goal.SpendStatPoint)
                GiveTrainingLevelUp();

            hint.Show($"STEP {i + 1} / {steps.Length}", Fill(step.title), Fill(step.body));
            float shownAt = Time.unscaledTime;
            yield return WaitForGoal(step.goal);
            HideCallout();
            hint.MarkDone();
            GameSfx.PlayUi(SfxId.QuestComplete);
            // 완료 표시를 잠깐 보여 주고, 안내가 너무 짧게 지나가지 않았으면 다음 단계로 넘어간다
            float wait = Mathf.Max(stepPause, hint.TimeUntilReplaceable);
            if (step.goal == Goal.DefeatFirstGroup)
                wait = Mathf.Max(wait, firstFightPause, firstFightMinSeconds - (Time.unscaledTime - shownAt));
            yield return new WaitForSeconds(wait);
        }

        marker.Hide();
        HideCallout();
        hint.Hide();
    }

    private void Update()
    {
        // 어느 단계에서든 포탈에 도착하면 프롤로그를 끝낸 것으로 기록한다 (이동은 ScenePortal이 한다)
        if (player == null || exitPortal == null || player.MovementGrid == null)
            return;

        if (player.CurrentCell == player.MovementGrid.WorldToCell(exitPortal.position))
            TutorialProgress.MarkPrologueFinished();
    }

    // 이미 이룬 목표는 건너뛴다 (스승이 없는 맵, 또는 안내가 나오기 전에 플레이어가 먼저 해 버린 경우)
    private bool IsAlreadyDone(Goal goal)
    {
        switch (goal)
        {
            case Goal.TalkToMentor: return mentor == null || mentor.HasGivenGifts;
            case Goal.EquipWeapon: return equipment == null || equipment.Weapon != null;
            case Goal.OpenBag: return equipment == null || equipment.Weapon != null || Hud == null;
            case Goal.OpenSkillTree: return skills == null || Hud == null || LearnedSkillEarly();
            case Goal.LearnSkill: return skills == null || LearnedSkillEarly();
            // 배운 스킬이 패시브뿐이면 단축바·스킬 사용 단계는 할 수 없으니 건너뛴다
            case Goal.AssignSkill: return Hud == null || !HasLearnedActiveSkill() || HotbarSkillSlot() >= 0;
            case Goal.UseSkill: return Hud == null || Hud.Preview == null || HotbarSkillSlot() < 0;
            case Goal.SpendStatPoint: return attributes == null;
            default: return false;
        }
    }

    private IEnumerator WaitForGoal(Goal goal)
    {
        switch (goal)
        {
            case Goal.TalkToMentor:
                marker.Point(mentor.transform);
                while (!mentor.HasGivenGifts) yield return null;
                break;

            case Goal.OpenBag:
                marker.Hide();
                while (!PanelOpen(InventoryPanel))
                {
                    PointAtUI(Hud.shortcuts[InventoryPanel], "Press I");
                    yield return null;
                }
                break;

            case Goal.EquipWeapon:
                marker.Hide();
                while (equipment.Weapon == null)
                {
                    // 가방이 열려 있으면 무기 칸을, 닫혀 있으면 가방 버튼을 가리킨다
                    if (PanelOpen(InventoryPanel)) PointAtUI(WeaponSlot(), "Drag your weapon here", TutorialCallout.MouseButton.Left);
                    else PointAtUI(Hud != null ? Hud.shortcuts[InventoryPanel] : null, "Press I");
                    yield return null;
                }
                break;

            case Goal.OpenSkillTree:
                marker.Hide();
                while (!PanelOpen(SkillPanel))
                {
                    PointAtUI(Hud.skillsButton, "Press K");
                    yield return null;
                }
                break;

            case Goal.LearnSkill:
            {
                marker.Hide();
                int learnedAtStart = skills.Learned.Count;
                SkillTreeWindow tree = Hud != null ? Hud.GetComponentInChildren<SkillTreeWindow>(true) : null;
                while (skills.Learned.Count <= learnedAtStart)
                {
                    if (!PanelOpen(SkillPanel)) PointAtUI(Hud != null ? Hud.skillsButton : null, "Press K");
                    else PointAtUI(tree != null ? tree.LearnButton : null, "Pick a skill, then LEARN", TutorialCallout.MouseButton.Left);
                    yield return null;
                }
                break;
            }

            case Goal.AssignSkill:
                marker.Hide();
                while (HotbarSkillSlot() < 0)
                {
                    if (PanelOpen(SkillPanel)) PointAtUI(Hud.slots[EmptyHotbarSlot()], "Drag your skill here", TutorialCallout.MouseButton.Left);
                    else PointAtUI(Hud.skillsButton, "Press K");
                    yield return null;
                }
                break;

            case Goal.BasicAttack:
                yield return WaitForBasicAttack();
                break;

            case Goal.UseSkill:
                yield return WaitForSkillUse();
                break;

            case Goal.DefeatFirstGroup:
                yield return WaitForGroup(firstGroup, () => firstSpawned, firstGroupCells.Length);
                break;

            case Goal.SpendStatPoint:
            {
                // 능력치 창에서 + 를 누르고 APPLY까지 해야 포인트가 줄어든다
                marker.Hide();
                int pointsAtStart = attributes.AttributePoints;
                if (pointsAtStart <= 0) break;
                while (attributes.AttributePoints >= pointsAtStart)
                {
                    if (PanelOpen(StatsPanel)) HideCallout();
                    else PointAtUI(Hud != null ? Hud.shortcuts[StatsPanel] : null, "Press C");
                    yield return null;
                }
                break;
            }

            case Goal.UsePotion:
                yield return WaitForPotionOrWalk();
                break;

            case Goal.DefeatSecondGroup:
                yield return WaitForGroup(secondGroup, () => secondSpawned, secondGroupCells.Length);
                break;

            case Goal.ReachExit:
                if (exitPortal == null) break;
                marker.Point(exitPortal.position);
                while (!TutorialProgress.PrologueFinished) yield return null;
                break;
        }
    }

    // 첫 몬스터를 오른쪽 클릭으로 공격할 때까지. 빗나가도 공격한 것으로 친다 (HitReported는 MISS·DODGE에도 온다)
    private IEnumerator WaitForBasicAttack()
    {
        while (firstSpawned < firstGroupCells.Length) yield return null;

        bool attacked = false;
        SkillPreview preview = Hud != null ? Hud.Preview : null;
        Action<CombatResult, int> onHit = (result, damage) =>
        {
            // 스킬로 맞힌 것은 기본 공격이 아니다
            if (preview == null || (!preview.IsCasting && !preview.IsSelecting)) attacked = true;
        };
        List<UnitStats> watched = new List<UnitStats>(firstGroup);
        foreach (UnitStats unit in watched)
            if (unit != null) unit.HitReported += onHit;

        while (!attacked)
        {
            UnitStats target = FirstAlive(firstGroup);
            if (target == null) break; // 다른 방법으로 이미 쓰러뜨렸으면 넘어간다
            marker.Point(target.transform);
            PointAtWorld(target.transform, "RIGHT-CLICK to attack", TutorialCallout.MouseButton.Right);
            yield return null;
        }

        foreach (UnitStats unit in watched)
            if (unit != null) unit.HitReported -= onHit;
        marker.Hide();
    }

    // 단축바 스킬을 숫자 키로 고르고 몬스터를 왼쪽 클릭할 때까지.
    // 시전이 시작되거나(대상 스킬) MP가 줄면(대상이 없는 스킬) 쓴 것으로 친다
    private IEnumerator WaitForSkillUse()
    {
        SkillPreview preview = Hud.Preview;
        int manaBefore = playerStats != null ? playerStats.CurrentMana : 0;
        while (true)
        {
            if (preview.IsCasting) break;
            if (playerStats != null)
            {
                if (playerStats.CurrentMana < manaBefore) break;
                manaBefore = playerStats.CurrentMana; // 자연 회복으로 늘어난 MP는 기준에 반영한다
            }

            UnitStats target = FirstAlive(firstGroup);
            if (target == null) break; // 몬스터가 이미 쓰러졌으면 두 번째 무리에서 쓰면 된다

            int slot = HotbarSkillSlot();
            if (slot < 0) break;
            if (preview.IsSelecting)
                PointAtWorld(target.transform, "LEFT-CLICK the monster", TutorialCallout.MouseButton.Left);
            else
                PointAtUI(Hud.slots[slot], "Press " + (slot + 1));
            yield return null;
        }
        // 시전 연출이 끝난 뒤에 다음 안내를 띄운다
        while (preview.IsCasting) yield return null;
    }

    // 무리가 다 생성되고 모두 죽을 때까지. 화살표는 살아 있는 적 하나를 따라간다
    private IEnumerator WaitForGroup(List<UnitStats> group, Func<int> spawned, int expected)
    {
        if (expected == 0) yield break;

        while (spawned() < expected || group.Count > 0)
        {
            group.RemoveAll(unit => unit == null || unit.IsDead);
            if (group.Count > 0) marker.Point(group[0].transform);
            else marker.Hide();
            yield return new WaitForSeconds(0.2f);
        }
        marker.Hide();
    }

    // 물약 단계는 해도 되고 안 해도 되는 단계라서, 아래 중 하나면 넘어간다:
    // 물약을 썼다 / 쓸 물약이 없다 / 몇 칸 걸었다 / HP·MP가 가득 차 있다(잠깐 보여 준 뒤) / X로 안내를 닫았다
    private IEnumerator WaitForPotionOrWalk()
    {
        marker.Hide();
        int potionsAtStart = PotionCount();
        if (potionsAtStart == 0) yield break;

        Vector3Int lastCell = player.CurrentCell;
        int cellsWalked = 0;
        float shownAt = Time.unscaledTime;
        bool closed = false;
        Action onClosed = () => closed = true;
        hint.ClosedByPlayer += onClosed;

        while (!closed)
        {
            if (PotionCount() < potionsAtStart) break;

            Vector3Int moved = player.CurrentCell - lastCell;
            cellsWalked += Mathf.Max(Mathf.Abs(moved.x), Mathf.Abs(moved.y));
            lastCell = player.CurrentCell;
            if (cellsWalked >= potionSkipDistance) break;

            if (IsFullyHealed() && Time.unscaledTime - shownAt >= fullHealthSkipSeconds) break;

            if (PanelOpen(InventoryPanel)) HideCallout();
            else PointAtUI(Hud != null ? Hud.shortcuts[InventoryPanel] : null, "Press I");
            yield return null;
        }

        hint.ClosedByPlayer -= onClosed;
    }

    private bool IsFullyHealed()
    {
        return playerStats != null &&
               playerStats.CurrentHealth >= playerStats.MaxHealth &&
               playerStats.CurrentMana >= playerStats.MaxMana;
    }

    // 스킬 트리 안내가 나오기 전에 플레이어가 먼저 스킬을 배웠는지
    private bool LearnedSkillEarly()
    {
        return skills != null && skills.Learned.Count > learnedAtSceneStart;
    }

    // 가방 안의 사용 아이템(물약·음식) 개수. 하나라도 줄면 사용한 것이다
    private int PotionCount()
    {
        int total = 0;
        if (inventory == null) return total;
        foreach (ItemStack stack in inventory.Slots)
        {
            if (stack != null && stack.Item != null && stack.Item.CanUse)
                total += stack.Count;
        }
        return total;
    }

    // 프롤로그 몬스터 경험치만으로는 레벨이 오르지 않는 직업이 있어서(궁수·마법사), 첫 전투 뒤 훈련 보상으로 레벨 2를 맞춘다.
    // 레벨 업 처리(HP·MP 회복, 능력치·스킬 포인트 +1)는 PlayerProgression이 평소처럼 한다.
    private void GiveTrainingLevelUp()
    {
        if (!guaranteeLevelUp || progression == null || progression.Level > 1) return;
        int missing = progression.RequiredXP - progression.CurrentXP;
        if (missing <= 0) return;
        progression.AddExperience(missing);
        AbyssHUD.Notify($"Training complete! +{missing} XP");
    }

    private void OnEnemySpawned(EnemyController enemy, Vector3Int cell)
    {
        if (!enemy.TryGetComponent(out UnitStats stats))
            return;

        if (Array.IndexOf(firstGroupCells, cell) >= 0)
        {
            firstGroup.Add(stats);
            firstSpawned++;
        }
        else if (Array.IndexOf(secondGroupCells, cell) >= 0)
        {
            secondGroup.Add(stats);
            secondSpawned++;
        }
    }

    // ---------------------------------------------------------------- HUD 읽기 (AbyssHUD.panels 순서: I 가방, J 퀘스트, C 능력치, K 스킬)

    private const int InventoryPanel = 0;
    private const int StatsPanel = 2;
    private const int SkillPanel = 3;

    private static AbyssHUD Hud => AbyssHUD.Active;

    private static bool PanelOpen(int index) =>
        Hud != null && index < Hud.panels.Length && Hud.panels[index] != null && Hud.panels[index].activeInHierarchy;

    // 가방 창 안의 무기 장비 칸
    private static Component WeaponSlot()
    {
        if (Hud == null) return null;
        foreach (EquipmentSlotView view in Hud.GetComponentsInChildren<EquipmentSlotView>(true))
            if (view.Slot == EquipmentSlot.Weapon) return view;
        return null;
    }

    // 지금 단축바에서 배운 액티브 스킬이 들어 있는 첫 칸 (없으면 -1)
    private int HotbarSkillSlot()
    {
        if (Hud == null || skills == null) return -1;
        for (int i = 0; i < Hud.slots.Length; i++)
        {
            UISkillData skill = Hud.GetAssignedSkill(i);
            if (skill != null && skill.IsActive && skills.IsLearned(skill)) return i;
        }
        return -1;
    }

    // 스킬을 끌어다 놓을 칸: 스킬도 물약도 없는 첫 칸 (다 찼으면 첫 칸)
    private static int EmptyHotbarSlot()
    {
        for (int i = 0; i < Hud.slots.Length; i++)
        {
            bool hasItem = Hud.itemHotbar != null && Hud.itemHotbar.HasItem(i);
            if (Hud.GetAssignedSkill(i) == null && !hasItem) return i;
        }
        return 0;
    }

    private bool HasLearnedActiveSkill()
    {
        if (skills == null) return false;
        foreach (UISkillData skill in skills.Learned)
            if (skill != null && skill.IsActive) return true;
        return false;
    }

    private static UnitStats FirstAlive(List<UnitStats> group)
    {
        group.RemoveAll(unit => unit == null || unit.IsDead);
        return group.Count > 0 ? group[0] : null;
    }

    // ---------------------------------------------------------------- 강조 표시 (같은 대상·글이면 다시 그리지 않는다)

    private void PointAtUI(Component target, string text, TutorialCallout.MouseButton button = TutorialCallout.MouseButton.None)
    {
        if (callout == null) return;
        if (target == null) { HideCallout(); return; }
        if (callout.IsShown && calloutTarget == target && calloutText == text) return;
        calloutTarget = target;
        calloutText = text;
        callout.PointAtUI((RectTransform)target.transform, text, button);
    }

    private void PointAtWorld(Transform target, string text, TutorialCallout.MouseButton button)
    {
        if (callout == null) return;
        if (callout.IsShown && calloutTarget == target && calloutText == text) return;
        calloutTarget = target;
        calloutText = text;
        callout.PointAtWorld(target, player.MovementGrid, player.MovementCamera, text, button);
    }

    private void HideCallout()
    {
        calloutTarget = null;
        calloutText = null;
        if (callout != null) callout.Hide();
    }

    private string Fill(string text)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;

        PlayerClassDefinition definition = PlayerClassSession.Selected;
        if (definition == null && player != null && player.TryGetComponent(out PlayerClassSetup setup))
            definition = setup.Definition;

        string weapon = definition != null && definition.startingWeapon != null ? definition.startingWeapon.DisplayName : "weapon";
        string className = definition != null ? definition.displayName : "Adventurer";
        string mentorName = mentor != null ? mentor.NpcName : "your mentor";

        string points = attributes != null ? attributes.AttributePoints.ToString() : "0";
        int skillSlot = HotbarSkillSlot();
        string key = skillSlot >= 0 ? (skillSlot + 1).ToString() : "1";
        return text.Replace("{mentor}", mentorName).Replace("{weapon}", weapon).Replace("{class}", className)
            .Replace("{points}", points).Replace("{key}", key);
    }
}

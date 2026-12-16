using System.Collections.Generic;
using UnityEngine;

namespace Abyss.UI
{
    // 플레이어의 PlayerSkills와 HUD(핫바, ABILITIES 창, 툴팁)를 잇는다.
    //  - 숫자키·핫바 클릭 요청(AbyssHUD.skillRequested)을 PlayerSkills.TryUse로 넘긴다.
    //    MP, 턴, 재사용 대기는 PlayerSkills가 성공했을 때만 처리한다. 여기서는 차감하지 않는다.
    //  - 배운 사용형 스킬만 핫바에 등록할 수 있게 AbyssHUD.SetAvailableSkills로 알려준다.
    //  - 핫바 아이콘 색으로 MP 부족 / 지금 사용 불가(맞지 않는 무기 포함)를 보여준다.
    //  - 핫바 스킬 칸에 마우스를 올리면 인벤토리와 같은 툴팁에 이름·MP·재사용 대기만 보여준다.
    public sealed class SkillUIBridge : MonoBehaviour
    {
        [SerializeField] private AbyssHUD hud;
        [SerializeField] private UnitStatsUIBridge statsBridge;
        [Tooltip("인벤토리와 같은 툴팁(Item Tooltip)을 쓴다")]
        [SerializeField] private InventoryUIBridge tooltipOwner;
        [SerializeField] private SkillTreeWindow treeWindow;

        [SerializeField] private SkillPreview preview;

        [Header("Hotbar icon colors")]
        [Tooltip("MP가 부족할 때")]
        [SerializeField] private Color noManaColor = new Color(0.45f, 0.6f, 1f);
        [Tooltip("이동·적 턴·재사용 대기·효과 미연결 등으로 지금 쓸 수 없을 때")]
        [SerializeField] private Color unavailableColor = new Color(1f, 1f, 1f, 0.35f);

        private PlayerSkills skills;
        // 지금 핫바 툴팁에 보여주는 내용. 바뀌었을 때만 툴팁을 다시 만든다
        private int shownSlot = -1;
        private UISkillData shownSkill;
        private int shownCooldown;

        public PlayerSkills Skills => skills;

        private void OnEnable()
        {
            hud.skillRequested.AddListener(Use);
            hud.HoveredSlotChanged += OnHoveredSlotChanged;
        }

        private void OnDisable()
        {
            hud.skillRequested.RemoveListener(Use);
            hud.HoveredSlotChanged -= OnHoveredSlotChanged;
            HideHotbarTooltip();
            Unsubscribe();
            skills = null;
        }

        private void Update()
        {
            // 씬을 다시 불러오거나 플레이어가 새로 생기면 다시 연결한다
            PlayerSkills current = null;
            UnitStats player = statsBridge != null ? statsBridge.Bound : null;
            if (player != null) player.TryGetComponent(out current);
            // HUD의 플레이어 탐색은 최대 0.5초 늦을 수 있다. 그동안 복원한 핫바를 빈 목록으로 지우지 않는다.
            if (current != null && !ReferenceEquals(current, skills)) Bind(current);

            RefreshHotbar();
            RefreshHotbarTooltip();
        }

        // 칸 이동은 바로 처리해서 다음 칸(인벤토리 등)의 툴팁을 늦게 지우지 않는다
        private void OnHoveredSlotChanged(int slot) => RefreshHotbarTooltip();

        // 마우스가 올라간 핫바 칸의 스킬 이름·MP·재사용 대기를 보여준다.
        // 아이템(물약·음식 등) 칸이면 인벤토리와 같은 아이템 설명을 보여준다. 빈 칸이면 닫는다.
        // 칸·스킬·아이템·남은 대기가 그대로면 아무것도 하지 않는다.
        public void RefreshHotbarTooltip()
        {
            int slot = hud.HoveredSlot;
            bool itemSlot = hud.itemHotbar != null && hud.itemHotbar.HasItem(slot);
            ItemData item = itemSlot ? hud.itemHotbar.ItemAt(slot) : null;
            UISkillData skill = slot >= 0 && slot < hud.slots.Length && !itemSlot ? hud.GetAssignedSkill(slot) : null;
            int left = skill != null ? Mathf.CeilToInt(hud.CooldownLeft(skill)) : 0;
            if (slot == shownSlot && skill == shownSkill && item == shownItem && left == shownCooldown) return;
            HideHotbarTooltip();
            shownSlot = slot;
            shownSkill = skill;
            shownItem = item;
            shownCooldown = left;
            if (tooltipOwner == null) return;
            if (skill != null)
                tooltipOwner.ShowTooltipText(SkillTooltipText.BuildHotbar(skill, left, skills != null ? skills.ManaCost(skill) : skill.manaCost, skills != null ? skills.CooldownTurns(skill) : skill.cooldownTurns),
                    (RectTransform)hud.slots[slot].transform);
            else if (item != null)
                tooltipOwner.ShowTooltipText(ItemTooltipText.Build(item, item.equipment), (RectTransform)hud.slots[slot].transform);
        }

        // 핫바 툴팁을 띄운 상태일 때만 닫는다. 다른 칸(인벤토리·스킬창)의 툴팁은 건드리지 않는다.
        private ItemData shownItem;

        private void HideHotbarTooltip()
        {
            if (shownSkill != null || shownItem != null) HideTooltip();
            shownSlot = -1;
            shownSkill = null;
            shownItem = null;
            shownCooldown = 0;
        }

        private void Bind(PlayerSkills next)
        {
            Unsubscribe();
            skills = next;
            if (skills != null)
            {
                skills.LearnedChanged += OnLearnedChanged;
                skills.CooldownsChanged += RefreshCooldowns;
                skills.Notice += AbyssHUD.Notify;
                if (skills.Progression != null) skills.Progression.ProgressChanged += RefreshTree;
            }
            OnLearnedChanged();
        }

        // 플레이어가 이미 파괴됐어도 구독은 해제한다 (Unity의 == null 대신 ReferenceEquals)
        private void Unsubscribe()
        {
            if (ReferenceEquals(skills, null)) return;
            skills.LearnedChanged -= OnLearnedChanged;
            skills.CooldownsChanged -= RefreshCooldowns;
            skills.Notice -= AbyssHUD.Notify;
            if (!ReferenceEquals(skills.Progression, null)) skills.Progression.ProgressChanged -= RefreshTree;
        }

        // 저장 데이터의 스킬·쿨다운·핫바를 모두 복원한 뒤 호출한다.
        // Start/Update 실행 순서와 관계없이 변형과 남은 대기를 마지막에 맞춘다.
        public void RefreshRestoredSkills(PlayerSkills owner)
        {
            if (!ReferenceEquals(owner, skills)) Bind(owner);
            else OnLearnedChanged();
        }

        private void OnLearnedChanged()
        {
            // MP 감소 패시브를 배웠으면 같은 칸의 툴팁도 새 비용으로 갱신한다.
            HideHotbarTooltip();
            // 변형(Heavy Slash 등)을 배웠으면 대신하는 스킬이 있던 핫바 칸을 먼저 변형으로 바꾼다(세 프리셋 모두, 다른 칸은 그대로)
            ApplyReplacements();
            // 배우지 않은 스킬은 핫바에서 자동으로 빠진다(기존 AbyssHUD 규칙). 대신해진 스킬도 빠진다
            hud.SetAvailableSkills(LearnedActiveSkills());
            RefreshCooldowns();
            RefreshTree();
        }

        private UISkillData[] LearnedActiveSkills()
        {
            var result = new List<UISkillData>();
            if (skills != null)
            {
                foreach (UISkillData skill in skills.Learned)
                {
                    if (skill.IsActive && skills.ReplacementFor(skill) == null) result.Add(skill);
                }
            }
            return result.ToArray();
        }

        // 배운 변형마다 핫바의 원래 스킬을 바꾸고, 원래 스킬의 남은 대기를 이어받는다(변형을 배워서 대기를 건너뛰지 않게).
        // 몇 번 불려도 결과가 같다(불러오기·다시 연결할 때도 부른다).
        private void ApplyReplacements()
        {
            if (skills == null) return;
            foreach (UISkillData variant in skills.Learned)
            {
                if (variant.replaces == null || !skills.IsLearned(variant.replaces)) continue;
                hud.ReplaceSkill(variant.replaces, variant);
                if (preview != null && variant.HasTargetedGameplay && variant.replaces.HasTargetedGameplay &&
                    preview.CooldownLeft(variant.replaces) > preview.CooldownLeft(variant))
                    preview.RestoreCooldown(variant, preview.CooldownLeft(variant.replaces));
            }
        }

        // 남은 턴은 게임 로직(PlayerSkills)이 정하고, HUD는 표시만 한다.
        private void RefreshCooldowns()
        {
            foreach (UISkillData skill in LearnedActiveSkills())
                hud.SetSkillCooldown(skill.skillId, (skill.HasTargetedGameplay ? preview.CooldownLeft(skill) : skills.CooldownLeft(skill)), skills.CooldownTurns(skill));
            RefreshTree();
        }

        private void RefreshTree()
        {
            if (treeWindow != null) treeWindow.Refresh();
        }

        // 아이콘 색만 바꾼다. 실제 사용 가능 여부는 사용할 때 PlayerSkills가 다시 확인한다.
        private void RefreshHotbar()
        {
            if (skills == null) return;
            for (int i = 0; i < hud.slots.Length; i++)
            {
                UISkillData skill = hud.GetAssignedSkill(i);
                if (skill == null || (hud.itemHotbar != null && hud.itemHotbar.HasItem(i))) continue;
                bool enoughMana = (skill.previewOnly && !skill.HasTargetedGameplay) || (skills.Stats != null && skills.Stats.CurrentMana >= skills.ManaCost(skill));
                // 무기 규칙(SkillWeaponRules)은 대상 선택형·미리보기·PlayerSkills 검사에 모두 들어 있다
                bool usable = skill.HasTargetedGameplay ? preview.CanUseTargetedSkill(skill, skills) :
                    skill.previewOnly ? skills.CanAct && SkillWeaponRules.UnavailableReason(skill, skills) == null : skills.CanUse(skill, out _);
                hud.slots[i].icon.color = !enoughMana ? noManaColor : usable ? Color.white : unavailableColor;
            }
        }

        private void Use(string skillId)
        {
            if (skills == null) return;
            foreach (UISkillData learned in skills.Learned)
            {
                if (learned.skillId == skillId)
                {
                    // 대신해진 스킬이 칸에 남아 있으면(손으로 고친 저장 등) 배운 변형을 쓴다
                    UISkillData replacement = skills.ReplacementFor(learned);
                    UISkillData skill = replacement != null ? replacement : learned;
                    // 대상 선택은 한 번에 하나만: 체술 스킬이면 직업 스킬 대상 선택을, 직업 스킬이면 체술 대상 선택을 끝낸다
                    if (skill.skillClass == SkillClass.Athletics) preview.Cancel();
                    else AthleticsRuntime.CancelTargeting(skills);
                    if (skill.previewOnly || skill.HasTargetedGameplay) preview.Begin(skill, skills);
                    else skills.TryUse(skill); // 실제 효과는 기존 스킬만 실행한다
                    return;
                }
            }
            AbyssHUD.Notify("Learn this skill first.");
        }

        public bool CanAssign(UISkillData skill, bool notify)
        {
            string reason = null;
            if (skill == null) reason = "Select a skill.";
            else if (skills == null || !skills.IsLearned(skill)) reason = "Learn this skill first.";
            else if (!skill.IsActive) reason = "Passive skills cannot be assigned.";
            else if (skills.ReplacementFor(skill) is UISkillData replacement) reason = skill.displayName + " was replaced by " + replacement.displayName + ".";
            if (reason != null && notify)
            {
                GameSfx.PlayUi(SfxId.Error);
                AbyssHUD.Notify(reason);
            }
            return reason == null;
        }

        public void AssignToHotbar(UISkillData skill, int slot)
        {
            if (!CanAssign(skill, true)) return;
            if (hud.AssignSkill(slot, skill))
            {
                GameSfx.PlayUi(SfxId.UiConfirm);
                AbyssHUD.Notify(skill.displayName + " assigned to slot " + (slot + 1) + ".");
            }
        }

        public void ShowTooltip(UISkillData skill, RectTransform target, string status)
        {
            if (tooltipOwner == null || skill == null) return;
            int weaponRange = skills != null && skills.Player != null ? skills.Player.GetAttackRange() : 0;
            // 툴팁은 스킬 정보만 보여준다. 쓸 수 없는 이유는 실제로 사용할 때 알림으로 보여준다.
            tooltipOwner.ShowTooltipText(SkillTooltipText.Build(skill, weaponRange, status, skills != null ? skills.gameObject : null), target);
        }

        public void HideTooltip()
        {
            if (tooltipOwner != null) tooltipOwner.HideTooltip();
        }
    }
}

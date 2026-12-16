using System;
using UnityEngine;
using UnityEngine.UI;

namespace Abyss.UI
{
    // ABILITIES [K] 창.
    //  - 클래스 탭은 보이는 스킬만 바꾼다. 캐릭터 클래스나 습득 상태는 바꾸지 않는다.
    //  - 노드를 클릭하면 위쪽에 정보가 나오고, 조건을 만족하면 LEARN으로 배운다(PlayerSkills.TryLearn).
    //  - 배운 사용형 스킬은 노드를 핫바로 드래그해서 등록한다.
    // 플레이어 연결은 HUD 맨 위의 SkillUIBridge가 맡는다.
    public sealed class SkillTreeWindow : MonoBehaviour
    {
        [Serializable]
        public sealed class ClassTab
        {
            public SkillClass skillClass;
            public Button button;
            [Tooltip("선택한 탭을 표시하는 테두리")]
            public Outline outline;
            [Tooltip("이 탭의 노드와 연결선을 담은 오브젝트")]
            public GameObject content;
            public SkillTreeLines lines;
        }

        [SerializeField] private SkillUIBridge bridge;
        [SerializeField] private ClassTab[] tabs = Array.Empty<ClassTab>();
        [Tooltip("모든 탭의 노드")]
        [SerializeField] private SkillNodeView[] nodes = Array.Empty<SkillNodeView>();

        [Header("Selected skill")]
        [SerializeField] private Image selectedIcon;
        [SerializeField] private Text selectedName;
        [SerializeField] private Text selectedInfo;
        [SerializeField] private ScrollRect selectedInfoScroll;
        [SerializeField] private Button learnButton;
        // 튜토리얼 강조 표시(TutorialCallout)가 LEARN 버튼을 가리킬 때 쓴다
        public Button LearnButton => learnButton;
        [SerializeField] private Text skillPointsText;
        [Tooltip("트리 영역 제목(Skill Tree Frame/Heading). 고른 탭의 클래스와 그 트리에 쓴 SP를 보여준다. 비우면 바꾸지 않는다")]
        [SerializeField] private Text treeHeading;

        [Header("Tab outline colors")]
        [SerializeField] private Color activeTab = new Color(0.73f, 0.55f, 1f);
        [SerializeField] private Color inactiveTab = new Color(0.38f, 0.34f, 0.61f);

        private int currentTab;
        private SkillNodeView selected;

        private PlayerSkills Skills => bridge != null ? bridge.Skills : null;

        private void Awake()
        {
            for (int i = 0; i < tabs.Length; i++)
            {
                int index = i;
                tabs[i].button.onClick.AddListener(() => ShowTab(index));
            }
            foreach (SkillNodeView node in nodes)
                node.Bind(this);
            learnButton.onClick.AddListener(Learn);
        }

        // 창을 열 때마다 내 직업 탭을 먼저 보여 준다 (직업을 모르면 마지막에 보던 탭)
        private void OnEnable()
        {
            int classTab = PlayerClassTabIndex();
            ShowTab(classTab >= 0 ? classTab : currentTab);
        }

        private int PlayerClassTabIndex()
        {
            PlayerSkills skills = Skills;
            PlayerController owner = skills != null ? skills.Player : null;
            PlayerClassSetup setup = owner != null ? owner.GetComponent<PlayerClassSetup>() : null;
            PlayerClassDefinition definition = setup != null ? setup.Definition : null;
            if (definition == null) return -1;
            return Array.FindIndex(tabs, tab => tab.skillClass == definition.classId);
        }

        private void OnDisable()
        {
            HideTooltip();
        }

        public void ShowTab(int index)
        {
            if (index < 0 || index >= tabs.Length) return;
            currentTab = index;
            for (int i = 0; i < tabs.Length; i++)
            {
                tabs[i].content.SetActive(i == index);
                if (tabs[i].outline != null)
                    tabs[i].outline.effectColor = i == index ? activeTab : inactiveTab;
            }
            ResetSelectedInfoScroll();
            // 다른 탭의 노드가 선택되어 있으면 선택을 푼다
            if (selected != null && !selected.transform.IsChildOf(tabs[index].content.transform))
                selected = null;
            Refresh();
        }

        public void Select(SkillNodeView node)
        {
            selected = node;
            Refresh();
            ResetSelectedInfoScroll();
        }

        // 노드 상태, 연결선, 선택한 스킬 정보, Skill Point를 다시 그린다.
        public void Refresh()
        {
            if (!isActiveAndEnabled) return;
            PlayerSkills skills = Skills;
            foreach (SkillNodeView node in nodes)
                node.Display(StateOf(node.Skill), node == selected);
            foreach (ClassTab tab in tabs)
            {
                if (tab.lines != null) tab.lines.Refresh(skills);
            }

            PlayerProgression progression = skills != null ? skills.Progression : null;
            skillPointsText.text = "Skill Point: " + (progression != null ? progression.SkillPoints.ToString() : "-");
            if (treeHeading != null && currentTab < tabs.Length)
            {
                SkillClass tree = tabs[currentTab].skillClass;
                treeHeading.text = tree.ToString().ToUpperInvariant() + "  -  " + (skills != null ? skills.TreePoints(tree) : 0) + " SP SPENT";
            }
            RefreshSelected(skills);
        }

        public SkillNodeState StateOf(UISkillData skill)
        {
            PlayerSkills skills = Skills;
            if (skills == null || skill == null) return SkillNodeState.Locked;
            if (skills.IsLearned(skill)) return SkillNodeState.Learned;
            // 같은 스킬을 대신하는 다른 변형을 이미 골랐다
            if (skills.ChosenVariant(skill) != null) return SkillNodeState.Excluded;
            return skills.CanLearn(skill, out _) ? SkillNodeState.Learnable : SkillNodeState.Locked;
        }

        private void RefreshSelected(PlayerSkills skills)
        {
            UISkillData skill = selected != null ? selected.Skill : null;
            selectedIcon.sprite = skill != null ? skill.icon : null;
            selectedIcon.enabled = selectedIcon.sprite != null;
            if (skill == null)
            {
                selectedName.text = "Select a skill";
                selectedInfo.text = "Click a skill to see how to learn it.\nDrag learned skills to the hotbar.";
                learnButton.interactable = false;
                return;
            }

            selectedName.text = skill.displayName;
            string reason = null;
            bool canLearn = skills != null && skills.CanLearn(skill, out reason);
            string status;
            UISkillData replacement = skills != null ? skills.ReplacementFor(skill) : null;
            if (replacement != null)
                status = "LEARNED  -  replaced by " + replacement.displayName;
            else if (skills != null && skills.IsLearned(skill))
                status = skill.IsActive ? "LEARNED  -  drag to the hotbar" : "LEARNED  -  passive";
            else if (canLearn)
                status = "Ready to learn";
            else
                status = reason ?? "Player not found";
            selectedInfo.text = (skill.previewOnly ? "PREVIEW ONLY\n" : "") + status + "\n" + SkillTooltipText.Requirements(skill);
            learnButton.interactable = canLearn;
        }

        private void ResetSelectedInfoScroll()
        {
            if (selectedInfoScroll == null) return;
            Canvas.ForceUpdateCanvases();
            selectedInfoScroll.StopMovement();
            selectedInfoScroll.verticalNormalizedPosition = 1f;
        }

        // 노드를 더블클릭하면 선택하고 바로 배운다. 이미 배운 스킬은 아무것도 하지 않는다(드래그하려는 더블클릭에 알림이 뜨지 않게).
        // 조건이 안 맞으면 TryLearn이 LEARN 버튼과 같은 이유를 알린다.
        public void QuickLearn(SkillNodeView node)
        {
            if (node == null) return;
            if (selected != node) Select(node);
            PlayerSkills skills = Skills;
            if (skills == null || node.Skill == null || skills.IsLearned(node.Skill)) return;
            skills.TryLearn(node.Skill);
        }

        private void Learn()
        {
            if (selected != null && Skills != null)
                Skills.TryLearn(selected.Skill); // 성공하면 PlayerSkills 이벤트로 창이 다시 그려진다
        }

        public void ShowTooltip(SkillNodeView node)
        {
            if (bridge != null) bridge.ShowTooltip(node.Skill, (RectTransform)node.transform, StatusText(node.Skill));
        }

        public void HideTooltip()
        {
            if (bridge != null) bridge.HideTooltip();
        }

        public bool CanDragToHotbar(UISkillData skill) => bridge != null && bridge.CanAssign(skill, true);

        public void AssignToHotbar(UISkillData skill, int slot)
        {
            if (bridge != null) bridge.AssignToHotbar(skill, slot);
        }

        private string StatusText(UISkillData skill)
        {
            switch (StateOf(skill))
            {
                case SkillNodeState.Learned: return skill.IsActive ? "Learned - drag to the hotbar" : "Learned";
                case SkillNodeState.Learnable: return "Double-click or LEARN";
                case SkillNodeState.Excluded: return "Other choice taken";
                default: return "Locked";
            }
        }
    }
}

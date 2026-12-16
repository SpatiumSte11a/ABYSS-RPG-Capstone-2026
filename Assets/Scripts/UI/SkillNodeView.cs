using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Abyss.UI
{
    // Excluded: 같은 스킬을 대신하는 다른 변형을 이미 배워서 이 노드는 고를 수 없다
    public enum SkillNodeState { Locked, Learnable, Learned, Excluded }

    // 스킬창의 노드 한 칸.
    // 커서를 올리면 툴팁, 클릭하면 선택, 배운 사용형 스킬은 핫바로 드래그해서 등록한다.
    // 어떤 스킬인지는 Skill 칸에 넣은 에셋으로 정하고, 위치는 프리팹에서 직접 옮긴다.
    public sealed class SkillNodeView : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
        IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        [SerializeField] private UISkillData skill;
        [SerializeField] private Image frame;
        [SerializeField] private Image icon;
        [SerializeField] private Text label;
        [Tooltip("선택한 노드에만 켜지는 테두리")]
        [SerializeField] private Outline selectedOutline;

        [Header("State colors")]
        [SerializeField] private Color lockedFrame = new Color(0.38f, 0.36f, 0.48f);
        [SerializeField] private Color learnableFrame = new Color(1f, 0.82f, 0.4f);
        [SerializeField] private Color learnedFrame = new Color(0.73f, 0.55f, 1f);
        [SerializeField] private Color lockedIcon = new Color(0.4f, 0.4f, 0.45f);
        [Tooltip("다른 변형을 골라서 배울 수 없는 노드의 테두리")]
        [SerializeField] private Color excludedFrame = new Color(0.45f, 0.2f, 0.22f);

        private SkillTreeWindow window;
        private Image dragIcon;

        public UISkillData Skill => skill;

        public void Bind(SkillTreeWindow owner)
        {
            window = owner;
        }

        public void Display(SkillNodeState state, bool selected)
        {
            if (icon != null)
            {
                icon.sprite = skill != null ? skill.icon : null;
                icon.enabled = icon.sprite != null;
                icon.color = state == SkillNodeState.Locked || state == SkillNodeState.Excluded ? lockedIcon : Color.white;
            }
            if (label != null)
                label.text = skill != null ? skill.displayName + (skill.IsActive ? "" : "\n<size=9>PASSIVE</size>") : "";
            if (frame != null)
                frame.color = state == SkillNodeState.Learned ? learnedFrame
                    : state == SkillNodeState.Learnable ? learnableFrame
                    : state == SkillNodeState.Excluded ? excludedFrame : lockedFrame;
            if (selectedOutline != null)
                selectedOutline.enabled = selected;
        }

        public void OnPointerEnter(PointerEventData data)
        {
            if (!data.dragging && window != null) window.ShowTooltip(this);
        }

        public void OnPointerExit(PointerEventData data)
        {
            if (window != null) window.HideTooltip();
        }

        public void OnPointerClick(PointerEventData data)
        {
            if (data.dragging || data.button != PointerEventData.InputButton.Left || window == null) return;
            // 더블클릭: 선택하고 바로 배운다(LEARN 버튼과 같은 PlayerSkills.TryLearn 검사)
            if (data.clickCount >= 2) window.QuickLearn(this);
            else window.Select(this);
        }

        public void OnBeginDrag(PointerEventData data)
        {
            if (data.button != PointerEventData.InputButton.Left || window == null) return;
            if (!window.CanDragToHotbar(skill)) return;
            window.HideTooltip();
            dragIcon = UIDragIcon.Create(this, skill.icon);
            OnDrag(data);
        }

        public void OnDrag(PointerEventData data)
        {
            if (dragIcon != null) UIDragIcon.Move(dragIcon, data);
        }

        // 핫바 칸(HotbarSlotView)에 놓았을 때만 등록한다. 다른 곳에 놓으면 아무것도 바뀌지 않는다.
        public void DropOnHotbar(int slot)
        {
            if (dragIcon != null && window != null) window.AssignToHotbar(skill, slot);
        }

        public void OnEndDrag(PointerEventData data) => EndDrag();

        private void EndDrag()
        {
            if (dragIcon != null) Destroy(dragIcon.gameObject);
            dragIcon = null;
        }

        private void OnDisable() => EndDrag();
    }
}

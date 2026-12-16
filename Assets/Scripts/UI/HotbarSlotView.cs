using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Abyss.UI
{
    public sealed class HotbarSlotView : MonoBehaviour, IPointerClickHandler, IDropHandler, IPointerEnterHandler, IPointerExitHandler,
        IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public Image icon;
        public Image cooldown;
        public Text skillName;
        public Text cooldownText;
        public Text itemCount;
        // 쿨타임이 끝난 순간 한 번 빛나는 테두리. 칸의 Outline(평소에는 꺼져 있음)을 잠깐 켠다.
        // 아이콘 색은 SkillUIBridge가 MP·무기 상태로 계속 바꾸므로 건드리지 않는다.
        public Outline readyGlow;
        public Color readyGlowColor = new Color(1f, 0.82f, 0.45f, 0.9f);
        [Min(0.05f)] public float readyGlowDuration = 0.4f;
        AbyssHUD hud;
        int index;
        float glowTime = -1; // 빛나기 시작한 뒤 지난 시간. 0보다 작으면 빛나는 중이 아님
        Color normalGlowColor;
        bool normalGlowEnabled;
        // 다른 핫바 칸으로 끄는 동안만 쓰는 값. 시작할 때의 등록을 기억해 두고, 놓기 전에 바뀌었으면 옮기지 않는다.
        Image dragIcon;
        UISkillData draggedSkill;
        ItemData draggedItem;

        // 다시 연결하기 전에 이전 HUD에서 끌던 것을 취소한다
        public void Bind(AbyssHUD owner, int slot) { CancelDrag(); hud = owner; index = slot; }
        // 툴팁 내용은 SkillUIBridge가 HUD의 HoveredSlot을 보고 정한다. 드래그 중에는 띄우지 않는다.
        public void OnPointerEnter(PointerEventData data) { if (hud != null && !data.dragging) hud.SetHoveredSlot(index, true); }
        public void OnPointerExit(PointerEventData data) => EndHover();
        private void OnDisable()
        {
            EndHover();
            StopReadyGlow();
            CancelDrag();
        }
        private void EndHover() { if (hud != null) hud.SetHoveredSlot(index, false); }
        // 인벤토리 아이템, 스킬창 노드, 다른 핫바 칸을 이 칸에 놓았을 때만 등록이 바뀐다
        public void OnDrop(PointerEventData data)
        {
            if (data.pointerDrag == null) return;
            if (data.pointerDrag.TryGetComponent(out InventorySlotView item)) item.DropOnHotbar(index);
            else if (data.pointerDrag.TryGetComponent(out SkillNodeView skill)) skill.DropOnHotbar(index);
            else if (data.pointerDrag.TryGetComponent(out HotbarSlotView slot)) slot.DropOnHotbar(hud, index);
        }

        // 등록된 칸을 왼쪽 버튼으로 끌어 다른 칸에 놓으면 두 칸을 맞바꾼다(빈 칸이면 이동).
        public void OnBeginDrag(PointerEventData data)
        {
            if (data.button != PointerEventData.InputButton.Left || hud == null) return;
            data.eligibleForClick = false; // 끌다가 손을 떼도 스킬·물약을 쓰지 않는다. 다음 클릭은 새로 판단한다
            UISkillData skill = hud.GetAssignedSkill(index);
            ItemData item = hud.itemHotbar != null ? hud.itemHotbar.ItemAt(index) : null;
            if (skill == null && item == null) return;
            if (!hud.CanEditHotbar(true)) return;
            draggedSkill = skill;
            draggedItem = item;
            hud.BeginHotbarDrag(this);
            // 드래그하는 동안만 보이는 아이콘 복사본. 칸의 아이콘 색과 수량은 바꾸지 않는다
            dragIcon = UIDragIcon.Create(this, icon.sprite);
            OnDrag(data);
        }
        public void OnDrag(PointerEventData data)
        {
            if (dragIcon == null) return;
            if (!SourceUnchanged() || !hud.CanEditHotbar(false)) { CancelDrag(); return; }
            UIDragIcon.Move(dragIcon, data);
        }
        // 놓은 칸이 부른다(OnEndDrag보다 먼저). 같은 칸, 다른 HUD, 시작 후 바뀐 등록은 무시한다
        public void DropOnHotbar(AbyssHUD target, int slot)
        {
            if (dragIcon == null || target != hud || slot == index) return;
            if (!SourceUnchanged() || !hud.CanEditHotbar(true)) return;
            hud.SwapSlots(index, slot);
        }
        public void OnEndDrag(PointerEventData data) => CancelDrag();
        // 아이콘 복사본만 지우고 등록은 그대로 둔다
        public void CancelDrag()
        {
            if (dragIcon != null) Destroy(dragIcon.gameObject);
            dragIcon = null;
            draggedSkill = null;
            draggedItem = null;
            if (hud != null) hud.EndHotbarDrag(this);
        }
        private bool SourceUnchanged() => hud.GetAssignedSkill(index) == draggedSkill &&
            (hud.itemHotbar != null ? hud.itemHotbar.ItemAt(index) : null) == draggedItem;

        public void OnPointerClick(PointerEventData data)
        {
            if (data.dragging || hud == null) return; // 끌기를 마친 손떼기는 클릭이 아니다
            EndHover(); // 클릭하면 인벤토리 칸처럼 툴팁을 닫는다
            if (data.button == PointerEventData.InputButton.Left && hud.itemHotbar != null && hud.itemHotbar.AssignPending(index)) return;
            if (hud.GetAssignedSkill(index) == null && !(hud.itemHotbar != null && hud.itemHotbar.HasItem(index)))
            {
                if (data.button == PointerEventData.InputButton.Left || data.button == PointerEventData.InputButton.Right)
                    hud.OpenSkillPicker(index);
                return;
            }
            if (data.button == PointerEventData.InputButton.Right) hud.OpenSkillPicker(index);
            else if (data.button == PointerEventData.InputButton.Left) hud.RequestSkill(index);
        }
        // 쿨타임이 끝난 순간 AbyssHUD가 한 번 부른다. 게임 시간이 멈춰도 연출은 끝나도록 unscaled 시간을 쓴다.
        public void PlayReadyGlow()
        {
            if (readyGlow == null || !isActiveAndEnabled) return;
            if (glowTime < 0)
            {
                normalGlowColor = readyGlow.effectColor;
                normalGlowEnabled = readyGlow.enabled;
            }
            glowTime = 0;
            readyGlow.effectColor = new Color(readyGlowColor.r, readyGlowColor.g, readyGlowColor.b, 0);
            readyGlow.enabled = true;
        }
        // 테두리를 원래 색·켜짐 상태로 되돌린다
        public void StopReadyGlow()
        {
            if (glowTime < 0) return;
            glowTime = -1;
            readyGlow.effectColor = normalGlowColor;
            readyGlow.enabled = normalGlowEnabled;
        }
        private void Update()
        {
            if (glowTime < 0) return;
            float progress = glowTime / readyGlowDuration;
            if (progress >= 1) { StopReadyGlow(); return; }
            // 0 → 가장 밝게 → 0 으로 한 번만
            Color color = readyGlowColor;
            color.a *= Mathf.Sin(progress * Mathf.PI);
            readyGlow.effectColor = color;
            glowTime += Time.unscaledDeltaTime;
        }
        public void Display(UISkillData skill)
        {
            StopReadyGlow();
            if (itemCount != null) itemCount.text = "";
            icon.color = Color.white;
            icon.sprite = skill != null ? skill.icon : null;
            icon.enabled = icon.sprite != null;
            skillName.text = skill != null ? skill.displayName : "+ Assign";
        }
        public void DisplayItem(ItemData item, int count)
        {
            StopReadyGlow();
            icon.sprite = item.icon;
            icon.enabled = item.icon != null;
            icon.color = count > 0 ? Color.white : new Color(1, 1, 1, 0.35f);
            skillName.text = item.DisplayName;
            cooldown.fillAmount = 0;
            cooldownText.text = "";
            if (itemCount != null) itemCount.text = "x" + count;
        }
    }
}

using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Abyss.UI
{
    public sealed class EquipmentSlotView : MonoBehaviour, IDropHandler, IPointerClickHandler,
        IPointerEnterHandler, IPointerExitHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        [SerializeField] private InventoryUIBridge bridge;
        [SerializeField] private EquipmentSlot slot;
        [SerializeField] private Image icon;
        [SerializeField] private Sprite emptyIcon;
        // 가방 칸으로 끄는 동안만 쓰는 값. 시작할 때 낀 장비를 기억해 두고, 놓기 전에 바뀌었으면 해제하지 않는다.
        private EquipmentItemData dragged;
        private Image dragIcon;
        public EquipmentSlot Slot => slot;
        private bool ValidDrag => dragged != null && bridge != null && bridge.CanEquip &&
            dragged == bridge.EquippedAt(slot);

        public void Display(EquipmentItemData equipped, ItemData item)
        {
            icon.sprite = item != null && item.icon != null ? item.icon : emptyIcon;
            icon.color = equipped != null ? Color.white : new Color(1, 1, 1, 0.3f);
        }
        public void OnDrop(PointerEventData data)
        {
            if (data.pointerDrag != null && data.pointerDrag.TryGetComponent(out InventorySlotView item))
                item.DropOnEquipment(bridge, slot);
        }
        public void OnPointerClick(PointerEventData data)
        {
            // 대장장이 재설정 창이 열려 있으면 우클릭한 장비를 재설정 칸에 올린다
            if (!data.dragging && data.button == PointerEventData.InputButton.Right && ReforgeWindow.IsOpen)
                ReforgeWindow.TryOfferEquipped(slot);
            else if (!data.dragging && data.button == PointerEventData.InputButton.Left && data.clickCount == 2)
                bridge.Unequip(slot);
        }
        public void OnPointerEnter(PointerEventData data)
        {
            if (!data.dragging) bridge.ShowEquipmentTooltip(slot, (RectTransform)transform);
        }
        public void OnPointerExit(PointerEventData data) => bridge.HideTooltip();

        // 낀 장비를 왼쪽 버튼으로 끌어 가방 칸에 놓으면 해제한다. 장비 상태는 놓을 때만 바뀐다.
        public void OnBeginDrag(PointerEventData data)
        {
            if (data.button != PointerEventData.InputButton.Left || bridge == null || !bridge.CanEquip) return;
            dragged = bridge.EquippedAt(slot);
            if (dragged == null) return;
            bridge.PrepareDrag();
            dragIcon = UIDragIcon.Create(this, icon.sprite);
            OnDrag(data);
        }
        public void OnDrag(PointerEventData data)
        {
            if (dragIcon == null) return;
            if (!ValidDrag) { CancelDrag(); return; }
            UIDragIcon.Move(dragIcon, data);
        }
        // 놓은 가방 칸이 부른다(OnEndDrag보다 먼저). 다른 가방, 시작 후 바뀐 장비, 행동 불가 상태는 무시한다.
        // 가방이 가득 차면 InventoryActions가 알림만 띄우고 장비는 그대로 둔다.
        public void DropOnInventory(InventoryUIBridge owner)
        {
            if (owner != bridge || dragIcon == null || !ValidDrag) return;
            // 해제에 성공하면 바로 끝내서 같은 끌기로 두 번 해제되지 않게 한다
            if (bridge.Unequip(slot)) CancelDrag();
        }
        public void OnEndDrag(PointerEventData data) => CancelDrag();
        // 아이콘 복사본만 지우고 장비는 그대로 둔다
        public void CancelDrag()
        {
            dragged = null;
            if (dragIcon != null) Destroy(dragIcon.gameObject);
            dragIcon = null;
        }
        private void OnDisable()
        {
            CancelDrag();
            if (bridge != null) bridge.HideTooltip();
        }
    }
}

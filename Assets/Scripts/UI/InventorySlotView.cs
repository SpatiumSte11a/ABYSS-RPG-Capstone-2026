using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Abyss.UI
{
    public sealed class InventorySlotView : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
        IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler, IDropHandler
    {
        [SerializeField] private InventoryUIBridge bridge;
        [SerializeField] private int slotIndex;
        private ItemStack dragged;
        private Image dragIcon;
        private bool ValidDrag => dragged != null && bridge != null && bridge.CanEquip &&
            ReferenceEquals(dragged, bridge.StackAt(slotIndex));
        public int SlotIndex => slotIndex;
        public void OnPointerEnter(PointerEventData data)
        {
            if (!data.dragging) bridge?.ShowTooltip(slotIndex);
        }
        public void OnPointerExit(PointerEventData data) => bridge?.HideTooltip();
        public void OnPointerClick(PointerEventData data)
        {
            if (data.dragging) return;
            // 대장장이 재설정 창이 열려 있으면 우클릭한 장비를 재설정 칸에 올린다
            if (data.button == PointerEventData.InputButton.Right && ReforgeWindow.IsOpen) ReforgeWindow.TryOfferBag(slotIndex);
            else if (data.button == PointerEventData.InputButton.Right) bridge?.OpenMenu(slotIndex);
            else if (data.button == PointerEventData.InputButton.Left && data.clickCount == 2 &&
                bridge != null && bridge.StackAt(slotIndex)?.Item.category == ItemCategory.Equipment)
                bridge.Equip(slotIndex);
        }
        public void OnBeginDrag(PointerEventData data)
        {
            if (data.button != PointerEventData.InputButton.Left || bridge == null || !bridge.CanEquip) return;
            dragged = bridge.StackAt(slotIndex);
            if (dragged == null) return;
            bridge.PrepareDrag();
            // 드래그하는 동안만 표시하는 복사본. 실제 슬롯과 수량은 드롭 시에만 바뀐다.
            dragIcon = UIDragIcon.Create(this, dragged.Item.icon);
            OnDrag(data);
        }
        public void OnDrag(PointerEventData data)
        {
            if (!ValidDrag) { EndDrag(); return; }
            UIDragIcon.Move(dragIcon, data);
        }
        public void OnDrop(PointerEventData data)
        {
            if (data.pointerDrag == null) return;
            if (data.pointerDrag.TryGetComponent(out InventorySlotView source))
            {
                if (source.bridge == bridge && source.ValidDrag)
                    bridge.Move(source.slotIndex, slotIndex);
            }
            // 장비 칸에서 끌어온 장비는 해제해서 가방에 넣는다 (빈 칸부터 채우는 기존 해제 규칙)
            else if (data.pointerDrag.TryGetComponent(out EquipmentSlotView equipped))
                equipped.DropOnInventory(bridge);
        }
        public void DropOnHotbar(int index)
        {
            if (ValidDrag) bridge.AssignToHotbar(slotIndex, index);
        }
        public void DropOnEquipment(InventoryUIBridge owner, EquipmentSlot slot)
        {
            if (!ValidDrag || owner != bridge) return;
            if (!EquipmentManager.Fits(dragged.Item.equipment, slot))
            {
                AbyssHUD.Notify("This item does not fit this equipment slot.");
                return;
            }
            bridge.Equip(slotIndex, slot);
        }
        public void OnEndDrag(PointerEventData data) => EndDrag();
        private void EndDrag()
        {
            dragged = null;
            if (dragIcon != null) Destroy(dragIcon.gameObject);
            dragIcon = null;
        }
        private void OnDisable() { EndDrag(); bridge?.HideTooltip(); }
    }
}

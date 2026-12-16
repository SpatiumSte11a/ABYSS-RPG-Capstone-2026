using UnityEngine;
using UnityEngine.UI;

namespace Abyss.UI
{
    // 기존 HUD의 슬롯 표시와 플레이어 탐색 결과를 재사용한다.
    public sealed class InventoryUIBridge : MonoBehaviour
    {
        [SerializeField] private AbyssHUD hud;
        [SerializeField] private UnitStatsUIBridge statsBridge;
        [SerializeField] private RectTransform tooltip;
        [SerializeField] private Text tooltipText;
        [SerializeField] private ItemContextMenu menu;
        [SerializeField] private ItemHotbar hotbar;
        [SerializeField] private EquipmentSlotView[] equipmentSlots = System.Array.Empty<EquipmentSlotView>();
        [Tooltip("가방 정리 버튼 (같은 아이템 합치기 + 종류별로 앞칸부터 정렬). 비워도 된다")]
        [SerializeField] private Button sortButton;
        [Tooltip("능력치가 모자라 장착하지 못했을 때 그 장비 칸 위에 띄우는 빨간 경고. 비워도 된다")]
        [SerializeField] private EquipRequirementWarning requirementWarning;
        private object tooltipRequestOwner;
        private RectTransform comparisonTooltip;
        private Text comparisonTooltipText;
        private UnitStats player;
        private PlayerInventory inventory;
        private InventoryActions actions;
        private EquipmentManager equipment;
        public bool CanAct => actions != null && actions.CanAct;
        // 장비 끼기·빼기·가방 칸 옮기기: 전투 밖이면 걷는 중에도 된다
        public bool CanEquip => actions != null && actions.CanEquip;
        public bool MeetsRequirements(ItemData item) => item != null && equipment != null && equipment.MeetsRequirements(item.equipment);
        public int CountOf(ItemData item) => inventory != null ? inventory.CountOf(item) : 0;

        private void Update()
        {
            if (menu != null && menu.gameObject.activeSelf &&
                (!hud.panels[0].activeInHierarchy || !CanEquip || (hud.gameMenu != null && hud.gameMenu.activeSelf))) menu.Close();
            UnitStats current = statsBridge != null ? statsBridge.Bound : null;
            if (ReferenceEquals(current, player)) return;
            Unbind();
            player = current;
            inventory = player != null ? player.GetComponent<PlayerInventory>() : null;
            actions = player != null ? player.GetComponent<InventoryActions>() : null;
            equipment = player != null ? player.GetComponent<EquipmentManager>() : null;
            if (equipment != null) equipment.EquipmentChanged += RefreshEquipment;
            if (actions != null) actions.Notice += AbyssHUD.Notify;
            if (actions != null) actions.RequirementNotMet += ShowRequirementWarning;
            if (inventory != null) inventory.Changed += Refresh;
            Refresh();
        }

        private void Awake()
        {
            if (sortButton != null) sortButton.onClick.AddListener(SortInventory);
        }

        // 정리는 턴을 쓰지 않는 가방 안 정돈이라 전투 중에도 할 수 있다. 끄는 중(드래그)에는 하지 않는다
        private void SortInventory()
        {
            if (inventory == null || UIDragIcon.IsDragging) return;
            inventory.Sort();
            GameSfx.PlayUi(SfxId.UiConfirm);
            AbyssHUD.Notify("Bag sorted.");
        }

        private void OnDisable() { Unbind(); HideTooltip(); if (menu != null) menu.Close(); hotbar?.Cancel(); }
        private void Unbind()
        {
            // 한 플레이어로 시작한 핫바 끌기가 다른 플레이어 상태로 끝나지 않게 한다
            if (hud != null) hud.CancelHotbarDrag();
            foreach (EquipmentSlotView slot in equipmentSlots)
                if (slot != null) slot.CancelDrag();
            if (!ReferenceEquals(inventory, null)) inventory.Changed -= Refresh;
            if (!ReferenceEquals(actions, null)) actions.Notice -= AbyssHUD.Notify;
            if (!ReferenceEquals(actions, null)) actions.RequirementNotMet -= ShowRequirementWarning;
            if (!ReferenceEquals(equipment, null)) equipment.EquipmentChanged -= RefreshEquipment;
            equipment = null;
            actions = null;
            inventory = null;
            player = null;
        }

        private void Refresh()
        {
            RefreshEquipment();
            HideTooltip();
            if (menu != null) menu.Close();
            if (hud == null) return;
            if (inventory == null) { hud.SetInventory(null); hotbar?.Refresh(); return; }
            int count = Mathf.Min(inventory.Slots.Count, hud.inventorySlots.Length);
            var display = new InventoryDisplayItem[count];
            for (int i = 0; i < count; i++)
            {
                ItemStack stack = inventory.Slots[i];
                if (stack == null) continue;
                display[i] = new InventoryDisplayItem
                {
                    name = stack.Item.DisplayName, icon = stack.Item.icon,
                    description = stack.Item.description, count = stack.Count
                };
            }
            hud.SetInventory(display);
            hotbar?.Refresh();
        }

        private void RefreshEquipment()
        {
            HideTooltip();
            foreach (EquipmentSlotView slot in equipmentSlots)
            {
                if (slot == null) continue;
                EquipmentItemData item = equipment != null ? equipment.GetItem(slot.Slot) : null;
                slot.Display(item, actions != null ? actions.FindEquipmentItem(item) : null);
            }
        }
        // 장착하려던 칸이 지금 보이면 그 칸 위에 경고를 띄운다 (가방 창이 닫혀 있으면 기존 알림만 보인다)
        private void ShowRequirementWarning(EquipmentSlot slot, EquipmentItemData item)
        {
            if (requirementWarning == null || item == null) return;
            foreach (EquipmentSlotView view in equipmentSlots)
            {
                if (view == null || view.Slot != slot || !view.gameObject.activeInHierarchy) continue;
                requirementWarning.Show((RectTransform)view.transform, EquipRequirementWarning.BuildMessage(item));
                return;
            }
        }

        public EquipmentItemData EquippedAt(EquipmentSlot slot) => equipment != null ? equipment.GetItem(slot) : null;
        public bool Unequip(EquipmentSlot slot) => actions != null && actions.Unequip(slot);
        public void ShowEquipmentTooltip(EquipmentSlot slot, RectTransform target)
        {
            HideTooltip();
            EquipmentItemData equipped = equipment != null ? equipment.GetItem(slot) : null;
            if (equipped == null) return;
            ItemData item = actions != null ? actions.FindEquipmentItem(equipped) : null;
            string text = ItemTooltipText.Build(item, equipped, null, equipment != null ? equipment.GetRolls(slot) : null);
            if (slot == EquipmentSlot.OffHand && equipment.HasReserveWeapon)
                text += "\n<size=12><color=#A69AC7>Reserve: no bonuses until swapped with R</color></size>";
            ShowInventoryTooltip(text, shopSlot: ShopWindow.AnyOpen ? target : null);
        }

        private ItemData ItemAt(int index) => inventory != null && index >= 0 && index < inventory.Slots.Count
            ? inventory.Slots[index]?.Item : null;
        public ItemStack StackAt(int index) => inventory != null && index >= 0 && index < inventory.Slots.Count
            ? inventory.Slots[index] : null;
        public void Move(int from, int to)
        {
            if (CanEquip) inventory.Move(from, to);
        }
        public void AssignToHotbar(int from, int to) => hotbar?.Assign(to, ItemAt(from));
        public void PrepareDrag()
        {
            HideTooltip();
            if (menu != null) menu.Close();
            hotbar?.Cancel();
        }
        public void OpenMenu(int index)
        {
            HideTooltip();
            ItemData item = ItemAt(index);
            if (item == null || menu == null) return;
            if (!CanEquip) { AbyssHUD.Notify("Wait until movement and the current turn finish."); return; }
            hud.SelectItem(index);
            menu.Open(index, item, (RectTransform)hud.inventorySlots[index].transform);
        }
        public void Use(int index) => UseItem(ItemAt(index));
        public void UseItem(ItemData item)
        {
            if (actions == null || !actions.Use(item)) return;
            if (item != null && item.IsBook)
            {
                if (menu != null) menu.Close();
                HideTooltip();
                return;
            }
            hud.CloseWindows();
        }
        public void Equip(int index, EquipmentSlot? target = null)
        {
            if (actions != null) actions.Equip(index, target);
        }
        public bool SwapWeapons() => actions != null && actions.SwapWeapons();
        public void Discard(int index)
        {
            if (actions != null) actions.Discard(index);
        }

        public void ShowTooltip(int index)
        {
            HideTooltip();
            if (menu != null && menu.gameObject.activeSelf) return;
            if (inventory == null || tooltip == null || tooltipText == null ||
                index < 0 || index >= inventory.Slots.Count) return;
            ItemStack stack = inventory.Slots[index];
            if (stack == null) return;
            // 가방 속 장비는 지금 같은 칸에 낀 장비와 비교해서 보여준다
            EquipmentItemData itemEquipment = stack.Item.equipment;
            string info = ItemTooltipText.BuildInfo(stack.Item, itemEquipment, equipment, stack.Rolls);
            if (ShopWindow.AnyOpen)
            {
                ShowInventoryTooltip(info, shopSlot: (RectTransform)hud.inventorySlots[index].transform);
                return;
            }

            ShowInventoryTooltip(info, ItemTooltipText.BuildComparison(itemEquipment, equipment));
        }

        private void ShowInventoryTooltip(string info, string comparison = null, RectTransform shopSlot = null)
        {
            if (tooltip == null || tooltipText == null || (menu != null && menu.gameObject.activeSelf)) return;
            if (hud == null || hud.panels == null || hud.panels.Length == 0 ||
                hud.panels[0] == null || hud.panels[0].transform is not RectTransform bag) return;

            RectTransform area = (RectTransform)tooltip.parent;
            SetTooltipContent(tooltip, tooltipText, info);
            if (shopSlot != null)
            {
                PlaceShopSlotTooltip(area, shopSlot);
                return;
            }

            bool hasComparison = !string.IsNullOrWhiteSpace(comparison);
            if (hasComparison)
            {
                if (comparisonTooltip == null)
                {
                    comparisonTooltip = Instantiate(tooltip, area, false);
                    comparisonTooltip.name = "Inventory Comparison Tooltip";
                    comparisonTooltipText = comparisonTooltip.GetComponentInChildren<Text>(true);
                    foreach (Graphic graphic in comparisonTooltip.GetComponentsInChildren<Graphic>(true))
                        graphic.raycastTarget = false;
                }
                SetTooltipContent(comparisonTooltip, comparisonTooltipText, comparison.Trim());
            }

            const float gap = 8f;
            const float margin = 4f;
            Rect bounds = area.rect;
            Vector3 anchor = area.InverseTransformPoint(bag.TransformPoint(new Vector3(
                bag.rect.xMin, Mathf.Lerp(bag.rect.yMin, bag.rect.yMax, 0.66f))));
            float right = Mathf.Min(anchor.x - gap, bounds.xMax - margin);
            float width = tooltip.rect.width + (hasComparison ? comparisonTooltip.rect.width : 0f);
            float height = hasComparison ? Mathf.Max(tooltip.rect.height, comparisonTooltip.rect.height) : tooltip.rect.height;
            float cardGap = hasComparison ? gap : 0f;
            float availableWidth = right - bounds.xMin - margin;
            float scale = Mathf.Min(1f, (availableWidth - cardGap) / width,
                (bounds.height - 2f * margin) / height);
            if (scale <= 0f) return;

            float top = Mathf.Clamp(anchor.y + height * scale * 0.5f,
                bounds.yMin + margin + height * scale, bounds.yMax - margin);
            float infoLeft = right - tooltip.rect.width * scale;
            float comparisonLeft = hasComparison ? infoLeft - gap - comparisonTooltip.rect.width * scale : 0f;
            PlaceInventoryCard(tooltip, infoLeft, top, scale);
            if (hasComparison)
                PlaceInventoryCard(comparisonTooltip, comparisonLeft, top, scale);
        }

        private void PlaceShopSlotTooltip(RectTransform area, RectTransform slot)
        {
            const float gap = 8f;
            const float margin = 4f;
            Rect bounds = area.rect;
            float scale = Mathf.Min(1f, (bounds.width - 2f * margin) / tooltip.rect.width,
                (bounds.height - 2f * margin) / tooltip.rect.height);
            if (scale <= 0f) return;

            Vector3 slotTop = area.InverseTransformPoint(slot.TransformPoint(
                new Vector3(slot.rect.center.x, slot.rect.yMax)));
            Vector3 slotBottom = area.InverseTransformPoint(slot.TransformPoint(
                new Vector3(slot.rect.center.x, slot.rect.yMin)));
            float width = tooltip.rect.width * scale;
            float height = tooltip.rect.height * scale;
            float left = Mathf.Clamp(slotTop.x - width * 0.5f,
                bounds.xMin + margin, bounds.xMax - margin - width);
            float above = slotTop.y + gap + height;
            float top = above <= bounds.yMax - margin ? above : slotBottom.y - gap;
            top = Mathf.Clamp(top, bounds.yMin + margin + height, bounds.yMax - margin);
            PlaceInventoryCard(tooltip, left, top, scale);
        }

        private static void PlaceInventoryCard(RectTransform card, float left, float top, float scale)
        {
            card.localScale = new Vector3(scale, scale, 1f);
            card.localPosition = new Vector3(left, top - card.rect.height * scale, 0f);
            card.SetAsLastSibling();
            card.gameObject.SetActive(true);
        }

        private static void SetTooltipContent(RectTransform card, Text label, string text)
        {
            // Measure translated text so wrapped descriptions stay inside the card.
            label.text = Abyss.Localization.Translate(text);
            card.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Mathf.Max(100, label.preferredHeight + 32));
        }

        // 스킬창(SkillUIBridge)도 같은 툴팁을 쓴다
        public void ShowTooltipText(string text, RectTransform target, object owner = null)
        {
            if (tooltip == null || tooltipText == null || (menu != null && menu.gameObject.activeSelf)) return;
            tooltipRequestOwner = owner;
            if (comparisonTooltip != null) comparisonTooltip.gameObject.SetActive(false);
            SetTooltipContent(tooltip, tooltipText, text);
            RectTransform area = (RectTransform)tooltip.parent;
            Vector3 top = target.TransformPoint(new Vector3(target.rect.center.x, target.rect.yMax, 0));
            Vector3 point = area.InverseTransformPoint(top);
            point.y += 8;
            // 커서가 아니라 칸 위에 고정한다. 화면 상단에서는 남은 공간에 맞춘다.
            float available = Mathf.Max(1, area.rect.yMax - point.y - 4);
            float scale = Mathf.Min(1, available / tooltip.rect.height);
            tooltip.localScale = new Vector3(scale, scale, 1);
            float width = tooltip.rect.width * scale;
            point.x = Mathf.Clamp(point.x - width * 0.5f, area.rect.xMin, Mathf.Max(area.rect.xMin, area.rect.xMax - width));
            tooltip.anchoredPosition = new Vector2(point.x, point.y);
            tooltip.SetAsLastSibling();
            tooltip.gameObject.SetActive(true);
        }

        public void HideTooltipFor(object owner)
        {
            if (ReferenceEquals(tooltipRequestOwner, owner)) HideTooltip();
        }

        public void HideTooltip()
        {
            tooltipRequestOwner = null;
            if (tooltip != null) tooltip.gameObject.SetActive(false);
            if (comparisonTooltip != null) comparisonTooltip.gameObject.SetActive(false);
        }
    }
}

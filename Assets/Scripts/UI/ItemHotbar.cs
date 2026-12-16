using UnityEngine;

namespace Abyss.UI
{
    // 아이템 단축키는 슬롯 위치가 아니라 아이템 종류를 기억한다.
    public sealed class ItemHotbar : MonoBehaviour
    {
        [SerializeField] private AbyssHUD hud;
        [SerializeField] private InventoryUIBridge inventory;
        // 프리셋마다 9칸을 따로 갖는다. assigned는 지금 고른 프리셋의 배열 자체이고 나머지는 others에 있다.
        private readonly ItemData[][] others = new ItemData[PlayerSnapshot.HotbarPresetCount][];
        private ItemData[] assigned = new ItemData[9];
        private int activePreset;
        private ItemData pending;
        public bool IsAssigning => pending != null;
        public bool HasItem(int index) => index >= 0 && index < assigned.Length && assigned[index] != null;
        public void Begin(ItemData item)
        {
            if (item == null || !item.CanUse || !inventory.CanAct) return;
            hud.CloseWindows();
            pending = item;
            AbyssHUD.Notify("Choose hotbar slot 1-9. ESC to cancel.");
        }
        public bool AssignPending(int index)
        {
            if (!IsAssigning) return false;
            if (index < 0 || index >= assigned.Length) return true;
            if (!inventory.CanAct) { Cancel(); return true; }
            Assign(index, pending);
            pending = null;
            return true;
        }
        public void Assign(int index, ItemData item)
        {
            if (index < 0 || index >= assigned.Length || item == null || !item.CanUse ||
                !inventory.CanAct || inventory.CountOf(item) == 0) return;
            hud.AssignSkill(index, null);
            assigned[index] = item;
            Refresh();
            GameSfx.PlayUi(SfxId.UiConfirm);
            AbyssHUD.Notify(item.DisplayName + " assigned to slot " + (index + 1) + ".");
        }
        public bool Cancel()
        {
            bool wasAssigning = IsAssigning;
            pending = null;
            return wasAssigning;
        }
        public void Clear(int index) { if (HasItem(index)) assigned[index] = null; }
        private ItemData[] Preset(int preset) => preset == activePreset ? assigned : others[preset] ??= new ItemData[9];
        // AbyssHUD가 프리셋을 바꿀 때만 부른다. 수량·인벤토리는 건드리지 않는다.
        public void ShowPreset(int preset)
        {
            ItemData[] next = Preset(preset);
            others[activePreset] = assigned;
            activePreset = preset;
            assigned = next;
        }
        public ItemData PresetItem(int preset, int index) => Preset(preset)[index];
        // 저장·씬 이동 데이터로 프리셋 하나의 9칸 등록을 그대로 되돌린다. 수량 0인 물약 칸도 남긴다 (Assign과 달리 행동 가능 여부는 보지 않는다).
        public void RestorePreset(int preset, ItemData[] items)
        {
            pending = null;
            ItemData[] target = Preset(preset);
            for (int i = 0; i < target.Length; i++)
            {
                ItemData item = items != null && i < items.Length ? items[i] : null;
                target[i] = item != null && item.CanUse ? item : null;
            }
        }
        public ItemData ItemAt(int index) => HasItem(index) ? assigned[index] : null;
        public bool CanAct => inventory != null && inventory.CanAct;
        // 핫바 칸끼리 바꿀 때 AbyssHUD.SwapSlots만 부른다. 등록만 바꾸고 수량(0개 포함)·인벤토리는 건드리지 않는다.
        public void Swap(int a, int b)
        {
            if (a < 0 || b < 0 || a >= assigned.Length || b >= assigned.Length) return;
            (assigned[a], assigned[b]) = (assigned[b], assigned[a]);
        }
        public void Use(int index) { if (HasItem(index)) inventory.UseItem(assigned[index]); }
        public void Refresh()
        {
            for (int i = 0; i < assigned.Length; i++)
                if (HasItem(i)) hud.slots[i].DisplayItem(assigned[i], inventory.CountOf(assigned[i]));
        }
    }
}

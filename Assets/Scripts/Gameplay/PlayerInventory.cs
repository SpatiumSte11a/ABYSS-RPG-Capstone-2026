using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class ItemStack
{
    public ItemData Item { get; }
    public int Count { get; internal set; }
    // 장비 한 개의 랜덤 추가 능력치 (EquipmentAffixes). 장비가 아니면 null
    public EquipmentRolls Rolls { get; internal set; }
    public ItemStack(ItemData item, int count) { Item = item; Count = count; }
    public ItemStack(ItemData item, int count, EquipmentRolls rolls) : this(item, count) { Rolls = rolls; }
}

// 보유 상태만 관리한다. 사용, 장착, 턴 진행은 여기에서 처리하지 않는다.
public sealed class PlayerInventory : MonoBehaviour
{
    [SerializeField, Min(1)] private int slotCount = 30;
    private ItemStack[] slots;
    public IReadOnlyList<ItemStack> Slots
    {
        get { EnsureSlots(); return slots; }
    }
    public int SlotCount => Mathf.Max(1, slotCount);
    public event Action Changed;

    public int CountOf(ItemData item)
    {
        EnsureSlots();
        int total = 0;
        foreach (ItemStack stack in slots)
            if (stack != null && stack.Item == item) total += stack.Count;
        return total;
    }

    public int Find(ItemData item)
    {
        EnsureSlots();
        return Array.FindIndex(slots, stack => stack != null && stack.Item == item);
    }

    // 장비 한 개를 꺼낸 자리에 이전 장비를 돌려준다. 가방이 가득 차도 교체 가능하다.
    public bool CanExchangeEquipment(int index) => index >= 0 && index < Slots.Count &&
        slots[index] != null && slots[index].Count == 1 && slots[index].Item.category == ItemCategory.Equipment;

    public void ExchangeEquipment(int index, ItemData previous, EquipmentRolls previousRolls = null)
    {
        if (!CanExchangeEquipment(index)) return;
        slots[index] = previous == null ? null : new ItemStack(previous, 1, EquipmentAffixes.Ensure(previous, previousRolls));
        Changed?.Invoke();
    }

    // 대장장이 재설정: 이 칸 장비의 추가 능력치를 바꾼다
    public bool SetRolls(int index, EquipmentRolls rolls)
    {
        EnsureSlots();
        if (index < 0 || index >= slots.Length || slots[index] == null || slots[index].Item.category != ItemCategory.Equipment)
            return false;
        slots[index].Rolls = rolls;
        Changed?.Invoke();
        return true;
    }

    // 추가 능력치를 그대로 지닌 장비 한 개를 빈 칸에 넣는다 (장비 해제, 상자에서 꺼내기). 못 넣으면 1
    public int Add(ItemData item, EquipmentRolls rolls)
    {
        if (item == null) return 1;
        if (item.StackLimit > 1 || rolls == null) return Add(item, 1);
        EnsureSlots();
        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i] != null) continue;
            slots[i] = new ItemStack(item, 1, EquipmentAffixes.Ensure(item, rolls));
            Changed?.Invoke();
            return 0;
        }
        return 1;
    }

    private void Awake() => EnsureSlots();
    private void EnsureSlots() => slots ??= new ItemStack[Mathf.Max(1, slotCount)];

    // 같은 아이템은 최대 묶음까지 합치고, 나머지는 원래 칸에 남긴다.
    public bool Move(int from, int to)
    {
        EnsureSlots();
        if (from < 0 || to < 0 || from >= slots.Length || to >= slots.Length ||
            from == to || slots[from] == null) return false;
        ItemStack source = slots[from], target = slots[to];
        // 장비(한 칸에 한 개)는 같은 장비라도 추가 능력치가 달라서 합치지 않고 자리를 바꾼다
        if (target != null && target.Item == source.Item && source.Item.StackLimit > 1)
        {
            int moved = Mathf.Min(source.Count, Mathf.Max(0, target.Item.StackLimit - target.Count));
            if (moved == 0) return false;
            target.Count += moved;
            source.Count -= moved;
            if (source.Count == 0) slots[from] = null;
        }
        else
        {
            slots[to] = source;
            slots[from] = target;
        }
        Changed?.Invoke();
        return true;
    }

    // 자리가 부족해서 넣지 못한 개수를 반환한다.
    public int Add(ItemData item, int count)
    {
        if (item == null || count <= 0) return Mathf.Max(0, count);
        EnsureSlots();
        int remaining = count;
        foreach (ItemStack stack in slots)
        {
            if (stack == null || stack.Item != item) continue;
            int added = Mathf.Min(remaining, Mathf.Max(0, item.StackLimit - stack.Count));
            stack.Count += added;
            remaining -= added;
            if (remaining == 0) break;
        }
        for (int i = 0; i < slots.Length && remaining > 0; i++)
        {
            if (slots[i] != null) continue;
            int added = Mathf.Min(remaining, item.StackLimit);
            // 새로 얻은 장비는 여기서 랜덤 추가 능력치를 굴린다
            slots[i] = new ItemStack(item, added, EquipmentAffixes.Ensure(item, null));
            remaining -= added;
        }
        if (remaining != count) Changed?.Invoke();
        return remaining;
    }

    // 여러 아이템이 모두 들어갈 자리가 있는지 Add와 같은 순서로 미리 계산한다. 가방은 바꾸지 않는다.
    // 퀘스트 보상처럼 일부만 들어가면 안 되는 지급 전에 쓴다.
    public bool CanAdd(IReadOnlyList<(ItemData item, int count)> entries)
    {
        EnsureSlots();
        var items = new ItemData[slots.Length];
        var counts = new int[slots.Length];
        for (int i = 0; i < slots.Length; i++)
        {
            items[i] = slots[i]?.Item;
            counts[i] = slots[i]?.Count ?? 0;
        }
        foreach ((ItemData item, int count) in entries)
        {
            if (item == null || count <= 0) continue;
            int remaining = count;
            for (int i = 0; i < items.Length && remaining > 0; i++)
            {
                if (items[i] != item) continue;
                int added = Mathf.Min(remaining, Mathf.Max(0, item.StackLimit - counts[i]));
                counts[i] += added;
                remaining -= added;
            }
            for (int i = 0; i < items.Length && remaining > 0; i++)
            {
                if (items[i] != null) continue;
                items[i] = item;
                counts[i] = Mathf.Min(remaining, item.StackLimit);
                remaining -= counts[i];
            }
            if (remaining > 0) return false;
        }
        return true;
    }

    // 저장·씬 이동용 사본. 칸 위치와 빈 칸(null)을 그대로 담고, 묶음 객체는 공유하지 않는다.
    public ItemStack[] CaptureSlots()
    {
        EnsureSlots();
        var copy = new ItemStack[slots.Length];
        for (int i = 0; i < slots.Length; i++)
            copy[i] = slots[i] == null ? null : new ItemStack(slots[i].Item, slots[i].Count, slots[i].Rolls?.Clone());
        return copy;
    }

    // 사본을 칸 위치 그대로 넣는다 (같은 아이템이 여러 칸에 나뉜 묶음도 합치지 않는다). 바꾼 뒤 한 번만 알린다.
    public void Restore(IReadOnlyList<ItemStack> saved)
    {
        EnsureSlots();
        for (int i = 0; i < slots.Length; i++)
        {
            ItemStack stack = saved != null && i < saved.Count ? saved[i] : null;
            // 예전 저장처럼 추가 능력치가 없는 장비는 이때 굴린다
            slots[i] = stack == null || stack.Item == null || stack.Count <= 0 ? null
                : new ItemStack(stack.Item, Mathf.Min(stack.Count, stack.Item.StackLimit),
                    EquipmentAffixes.Ensure(stack.Item, stack.Rolls?.Clone()));
        }
        Changed?.Invoke();
    }

    // 가방 정리: 같은 아이템을 최대 묶음까지 합치고, 종류 순서로 앞칸부터 채운다.
    // 순서: 물약(바로 회복) → 음식(천천히 회복) → 기타 소모품 → 장비(부위별) → 퀘스트 아이템, 같은 종류는 이름순.
    // 단축바는 칸 번호가 아니라 아이템으로 연결되어 있어서 정리해도 그대로 쓸 수 있다.
    public void Sort()
    {
        EnsureSlots();
        var totals = new Dictionary<ItemData, int>();
        var order = new List<ItemData>();
        // 장비는 한 개씩 추가 능력치가 달라서 합치지 않고 그대로 옮긴다
        var gear = new List<ItemStack>();
        foreach (ItemStack stack in slots)
        {
            if (stack == null || stack.Item == null || stack.Count <= 0) continue;
            if (stack.Item.StackLimit <= 1 && stack.Item.category == ItemCategory.Equipment)
            {
                gear.Add(stack);
                if (!totals.ContainsKey(stack.Item)) { totals.Add(stack.Item, 0); order.Add(stack.Item); }
                continue;
            }
            if (!totals.ContainsKey(stack.Item))
            {
                totals.Add(stack.Item, 0);
                order.Add(stack.Item);
            }
            totals[stack.Item] += stack.Count;
        }

        order.Sort((a, b) =>
        {
            int byGroup = SortGroup(a).CompareTo(SortGroup(b));
            return byGroup != 0 ? byGroup : string.CompareOrdinal(a.DisplayName, b.DisplayName);
        });

        Array.Clear(slots, 0, slots.Length);
        int index = 0;
        foreach (ItemData item in order)
        {
            if (item.StackLimit <= 1 && item.category == ItemCategory.Equipment)
            {
                foreach (ItemStack piece in gear)
                    if (piece.Item == item && index < slots.Length) slots[index++] = piece;
                continue;
            }
            int left = totals[item];
            while (left > 0 && index < slots.Length)
            {
                int count = Mathf.Min(left, item.StackLimit);
                slots[index++] = new ItemStack(item, count);
                left -= count;
            }
        }
        Changed?.Invoke();
    }

    private static int SortGroup(ItemData item)
    {
        switch (item.category)
        {
            case ItemCategory.Consumable:
                if (item.RecoversOverTurns) return 1;                  // 음식
                return item.healAmount > 0 || item.manaAmount > 0 ? 0 : 2; // 물약 / 기타
            case ItemCategory.Equipment:
                return 10 + (item.equipment != null ? (int)item.equipment.slot : 0);
            default:
                return 100; // 퀘스트 아이템
        }
    }

    // 여러 묶음에서 요청 수량을 한 번에 제거하고, 완료 후 한 번만 알린다.
    public bool TryRemove(ItemData item, int count)
    {
        if (item == null || count <= 0 || CountOf(item) < count) return false;
        int left = count;
        for (int i = 0; i < slots.Length && left > 0; i++)
        {
            if (slots[i] == null || slots[i].Item != item) continue;
            int removed = Mathf.Min(left, slots[i].Count);
            slots[i].Count -= removed;
            left -= removed;
            if (slots[i].Count == 0) slots[i] = null;
        }
        Changed?.Invoke();
        return true;
    }

    // 실제로 제거한 개수를 반환한다.
    public int Remove(int index, int count)
    {
        EnsureSlots();
        if (index < 0 || index >= slots.Length || count <= 0 || slots[index] == null) return 0;
        int removed = Mathf.Min(count, slots[index].Count);
        slots[index].Count -= removed;
        if (slots[index].Count == 0) slots[index] = null;
        Changed?.Invoke();
        return removed;
    }
}

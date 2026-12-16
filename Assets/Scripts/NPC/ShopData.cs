using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// 상점에서 파는 물건과 가격. Create > AbyssRPG > Shop으로 만든다.
// 가격은 아이템 에셋(ItemData)이 아니라 상점마다 따로 정한다.
[CreateAssetMenu(menuName = "AbyssRPG/Shop", fileName = "NewShop")]
public sealed class ShopData : ScriptableObject
{
    public enum EquipmentClass { Shared, Warrior, Archer, Mage, Rogue }
    [System.Serializable]
    public class Entry
    {
        public ItemData item;
        [Min(0)] public int price = 10;
        public EquipmentClass equipmentClass;
    }

    public string shopTitle = "GENERAL STORE";
    [Header("Category tabs (ShopWindow)")]
    [Tooltip("이 상점에서 보여 줄 분류 탭. 끈 탭은 숨기고 남은 탭을 왼쪽부터 붙인다 (예: 상인은 장비 탭 없음, 대장장이는 장비만)")]
    public bool showEquipment = true;
    public bool showPotions = true;
    public bool showFood = true;
    public bool showAccessories = true;
    public bool buysMaterials = true;
    [Tooltip("Showcase HUB only: all supported non-quest inventory items sell for exactly 1 G per unit.")]
    public bool showcaseFlatSalePrice;

    public bool ShowsCategory(int category) => category switch
    {
        0 => showEquipment,
        1 => showPotions,
        2 => showFood,
        3 => showAccessories,
        4 => goods.Exists(entry => entry != null && entry.item != null && entry.item.IsBook),
        5 => buysMaterials,
        _ => false
    };
    public List<Entry> goods = new();

    public EquipmentClass ClassOf(ItemData item)
    {
        foreach (Entry entry in goods)
            if (entry != null && entry.item == item) return entry.equipmentClass;
        return EquipmentClass.Shared;
    }

    // 정가가 명시된 상품만 판매한다. 퀘스트 물품과 무가 상품은 보호한다.
    public bool TryGetSalePrice(ItemData item, out int price, Component owner = null)
    {
        price = 0;
        if (item == null || item.category == ItemCategory.Quest) return false;
        // The demo flag is set on the two separate shop assets only. Never
        // alter campaign prices, even if an asset is accidentally reused there.
        if (showcaseFlatSalePrice && SceneManager.GetActiveScene().name == "Showcase")
        {
            if (item.category == ItemCategory.Material && !buysMaterials) return false;
            if (item.category != ItemCategory.Material && item.category != ItemCategory.Equipment && item.category != ItemCategory.Consumable) return false;
            price = 1;
            return true;
        }
        if (item.category == ItemCategory.Material)
        {
            if (!buysMaterials) return false;
            price = ClassBalanceTalents.SalePrice(owner, item.materialSalePrice);
            return price > 0;
        }
        int lowest = int.MaxValue;
        foreach (Entry entry in goods)
            if (entry != null && entry.item == item && entry.price >= 0)
                lowest = Mathf.Min(lowest, entry.price);
        if (lowest == int.MaxValue) return false;
        price = ClassBalanceTalents.SalePrice(owner, (int)((long)lowest * 70 / 100));
        return price > 0;
    }

    // Sell only the selected physical stack; another copy can have different affixes.
    public bool TrySellStack(PlayerInventory inventory, ItemStack expected, int count)
    {
        if (inventory == null || expected == null || count <= 0 || count > expected.Count ||
            !TryGetSalePrice(expected.Item, out int price, inventory)) return false;
        int index = -1;
        for (int i = 0; i < inventory.Slots.Count; i++)
            if (ReferenceEquals(inventory.Slots[i], expected)) { index = i; break; }
        long total = (long)price * count;
        if (index < 0 || total > int.MaxValue - PlayerGold.Amount) return false;
        if (inventory.Remove(index, count) != count) return false;
        PlayerGold.Add((int)total);
        return true;
    }

    public bool TrySell(PlayerInventory inventory, ItemData item, int count)
    {
        if (inventory == null || count <= 0 || !TryGetSalePrice(item, out int price, inventory) || inventory.CountOf(item) < count)
            return false;
        long total = (long)price * count;
        if (total > int.MaxValue - PlayerGold.Amount) return false;
        if (!inventory.TryRemove(item, count)) return false;
        PlayerGold.Add((int)total);
        return true;
    }
}

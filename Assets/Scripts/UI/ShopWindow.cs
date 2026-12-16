using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Abyss.UI
{
    // 고정된 프리팹 UI에 상품을 표시한다. 분류/페이지/선택은 UI 상태이며 상점 가격은 ShopData에서 읽는다.
    public sealed class ShopWindow : MonoBehaviour
    {
        [System.Serializable]
        private class Row
        {
            public GameObject root;
            public Image icon;
            public Image frame;
            public Text nameText;
            public Text priceText;
            [FormerlySerializedAs("buyButton")] public Button selectButton;
        }

        [SerializeField] private GameObject panel;
        [SerializeField] private Text titleText;
        [SerializeField] private Text goldText;
        [SerializeField] private Button closeButton;
        [SerializeField] private Row[] rows;
        [Header("Equipment / Potions / Food / Accessories / Scrolls / Materials")]
        [SerializeField] private Button[] categoryButtons;
        [SerializeField] private Button[] equipmentClassButtons;
        private int equipmentClass;
        [SerializeField] private Button previousPage, nextPage;
        [SerializeField] private Text pageText, emptyText;
        [Header("Selected item")]
        [SerializeField] private Image detailIcon;
        [SerializeField] private Text detailText, detailPrice;
        [SerializeField] private Button buyButton;
        [Header("Buy / Sell")]
        [SerializeField] private Button purchaseModeButton, sellModeButton;
        [SerializeField] private Button lessButton, moreButton;
        [SerializeField] private Button sellAllButton;
        [SerializeField] private Text quantityText;
        [SerializeField] private Text tradeHint;
        [Header("Compare panel (상점 옆 비교창)")]
        [Tooltip("상점 창 옆에 붙는 비교창. 오른쪽 간격, 위쪽 높이, 너비는 프리팹의 Compare Panel에서 정한다")]
        [SerializeField] private RectTransform comparePanel;
        [SerializeField] private Text compareText;
        [Tooltip("비교 글 위아래 여백. 창 높이 = 글 높이 + 여백 x 2 (Compare Text의 위아래 간격과 맞춘다)")]
        [SerializeField] private float comparePadding = 14;
        [Tooltip("화면 가장자리와 비교창 사이에 남길 최소 간격")]
        [SerializeField] private float compareScreenMargin = 8;
        private int hoveredRow = -1;
        private Vector2 compareHomePosition, compareHomeAnchorMin, compareHomeAnchorMax, compareHomePivot;
        private bool compareLayoutDirty;
        private Font compareMeasuredFont;
        private int compareMeasuredSize;
        private readonly Vector3[] compareCorners = new Vector3[4];
        private bool selling, trading;
        private int quantity = 1;
        private AbyssHUD saleHud;
        private RectTransform saleInventory;
        private bool inventoryWasOpen, saleLayoutActive;
        private Vector3 originalShopPosition, originalShopScale;
        private readonly Vector3[] inventoryCorners = new Vector3[4];

        private readonly List<ShopData.Entry> visible = new();
        private ShopData shop;
        private PlayerController player;
        private PlayerInventory inventory;
        private ShopData.Entry selected;
        private readonly Dictionary<ShopData.Entry, ItemStack> saleStacks = new();
        private static readonly EquipmentRolls HiddenSaleRolls = new(System.Array.Empty<EquipmentAffix>());
        private ItemStack SaleStack => selected != null && saleStacks.TryGetValue(selected, out var stack) ? stack : null;
        private int SelectedCount => selected == null || inventory == null ? 0 : SaleStack != null ? SaleStack.Count : inventory.CountOf(selected.item);
        private int category, page;
        // 분류 탭 줄의 원래 배치(프리팹). 상점마다 켠 탭만 이 줄 너비를 똑같이 나눠 채운다
        private Vector2[] categoryButtonHome, categoryButtonSize;
        private Vector2[] classButtonHome;
        private bool tabsHidden;   // 탭이 하나뿐이면(대장장이) 탭 줄을 숨기고 직업 버튼과 목록을 그만큼 올린다
        private ItemData lastClickedItem;
        public bool IsOpen => panel != null && panel.activeSelf;
        // 열려 있는 상점창이 하나라도 있으면 true. 상점창이 방향키로 페이지를 넘기므로 카메라 방향키 이동을 막는 데 쓴다
        private static readonly List<ShopWindow> all = new List<ShopWindow>();
        public static bool AnyOpen
        {
            get
            {
                for (int i = 0; i < all.Count; i++)
                    if (all[i] != null && all[i].IsOpen) return true;
                return false;
            }
        }
        private int PageCount => Mathf.Max(1, Mathf.CeilToInt((float)visible.Count / rows.Length));

        private void Awake()
        {
            panel.SetActive(false);
            closeButton.onClick.AddListener(Close);
            AddScrollCategory();
            categoryButtonHome = new Vector2[categoryButtons.Length];
            categoryButtonSize = new Vector2[categoryButtons.Length];
            for (int i = 0; i < categoryButtons.Length; i++)
            {
                int index = i;
                categoryButtons[i].onClick.AddListener(() => SelectCategory(index));
                var tab = (RectTransform)categoryButtons[i].transform;
                categoryButtonHome[i] = tab.anchoredPosition;
                categoryButtonSize[i] = tab.sizeDelta;
            }
            if (equipmentClassButtons != null)
            {
                classButtonHome = new Vector2[equipmentClassButtons.Length];
                for (int i = 0; i < equipmentClassButtons.Length; i++)
                    classButtonHome[i] = ((RectTransform)equipmentClassButtons[i].transform).anchoredPosition;
            }
            if (equipmentClassButtons != null)
                for (int i = 0; i < equipmentClassButtons.Length; i++)
                {
                    int index = i;
                    equipmentClassButtons[i].onClick.AddListener(() => SelectEquipmentClass(index));
                }
            for (int i = 0; i < rows.Length; i++)
            {
                int index = i;
                rows[i].selectButton.onClick.AddListener(() => SelectRow(index));
            }
            previousPage.onClick.AddListener(() => ChangePage(-1));
            nextPage.onClick.AddListener(() => ChangePage(1));
            buyButton.onClick.AddListener(BuySelected);
            if (purchaseModeButton != null) purchaseModeButton.onClick.AddListener(() => SetMode(false));
            if (sellModeButton != null) sellModeButton.onClick.AddListener(() => SetMode(true));
            if (lessButton != null) lessButton.onClick.AddListener(() => ChangeQuantity(-1));
            if (moreButton != null) moreButton.onClick.AddListener(() => ChangeQuantity(1));
            if (sellAllButton != null) sellAllButton.onClick.AddListener(SellAllSelected);
            if (comparePanel != null)
            {
                // 프리팹에 저장한 위치(상점 오른쪽)를 기억해 두고, 화면이 모자랄 때만 왼쪽으로 옮긴다
                compareHomePosition = comparePanel.anchoredPosition;
                compareHomeAnchorMin = comparePanel.anchorMin;
                compareHomeAnchorMax = comparePanel.anchorMax;
                compareHomePivot = comparePanel.pivot;
                comparePanel.gameObject.SetActive(false);
            }
        }

        // Reuse the existing tab artwork without changing scene or prefab instances.
        private void AddScrollCategory()
        {
            if (categoryButtons == null || categoryButtons.Length < 4 || categoryButtons.Length >= 6) return;
            float left = float.MaxValue, right = float.MinValue;
            foreach (Button button in categoryButtons)
            {
                var rect = (RectTransform)button.transform;
                left = Mathf.Min(left, rect.anchoredPosition.x);
                right = Mathf.Max(right, rect.anchoredPosition.x + rect.sizeDelta.x);
            }
            int originalCount = categoryButtons.Length;
            Button template = categoryButtons[3];
            System.Array.Resize(ref categoryButtons, 6);
            for (int i = originalCount; i < categoryButtons.Length; i++)
            {
                Button button = Instantiate(template, template.transform.parent);
                button.name = i == 4 ? "ScrollsCategory" : "MaterialsCategory";
                button.onClick = new Button.ButtonClickedEvent();
                button.GetComponentInChildren<Text>(true).text = i == 4 ? "SCROLLS" : "MATERIALS";
                categoryButtons[i] = button;
            }
            float width = (right - left - 50f) / 6f;
            for (int i = 0; i < categoryButtons.Length; i++)
            {
                var rect = (RectTransform)categoryButtons[i].transform;
                rect.anchoredPosition = new Vector2(left + i * (width + 10f), rect.anchoredPosition.y);
                rect.sizeDelta = new Vector2(width, rect.sizeDelta.y);
            }
        }

        private void OnEnable()
        {
            PlayerGold.Changed += RefreshGold;
            if (!all.Contains(this)) all.Add(this);
        }
        private void OnDestroy() => all.Remove(this);
        private void OnDisable()
        {
            lastClickedItem = null;
            hoveredRow = -1;
            RestoreSaleLayout();
            PlayerGold.Changed -= RefreshGold;
            UnbindInventory();
            if (IsOpen) PlayerInputLock.Unlock();
        }

        public void Open(ShopData shopData, PlayerController buyer)
        {
            RestoreSaleLayout();
            UnbindInventory();
            shop = shopData;
            player = buyer;
            inventory = buyer != null ? buyer.GetComponent<PlayerInventory>() : null;
            if (inventory != null) inventory.Changed += InventoryChanged;
            titleText.text = shop.shopTitle;
            ApplyCategoryTabs();
            GameSfx.PlayUi(SfxId.WindowOpen);
            panel.SetActive(true);
            PlayerInputLock.Lock(player);
            SetMode(false);
            RefreshGold();
        }

        public void Close()
        {
            lastClickedItem = null;
            hoveredRow = -1;
            if (comparePanel != null) comparePanel.gameObject.SetActive(false);
            RestoreSaleLayout();
            if (panel.activeSelf) GameSfx.PlayUi(SfxId.WindowClose);
            panel.SetActive(false);
            UnbindInventory();
            player = null;
            PlayerInputLock.Unlock();
        }

        private void UnbindInventory()
        {
            if (!ReferenceEquals(inventory, null)) inventory.Changed -= InventoryChanged;
            inventory = null;
        }

        // 상점이 파는 분류 탭만 보여 준다. 켠 탭들이 탭 줄 전체 너비를 같은 크기로 나눠 채운다(빈자리 없음).
        // 탭이 하나뿐이면 탭 줄을 숨긴다. 지금 분류가 꺼져 있으면 첫 탭으로 바꾼다
        private void ApplyCategoryTabs()
        {
            var shown = new List<int>();
            for (int i = 0; i < categoryButtons.Length; i++)
                if ((i != 5 || selling) && (shop == null || shop.ShowsCategory(i))) shown.Add(i);
            if (shown.Count == 0) shown.Add(0);
            tabsHidden = shown.Count == 1;

            // 탭 줄의 왼쪽 끝·오른쪽 끝·간격은 프리팹 배치에서 읽는다
            float left = float.MaxValue, right = float.MinValue, gap = 10f;
            for (int i = 0; i < categoryButtonHome.Length; i++)
            {
                left = Mathf.Min(left, categoryButtonHome[i].x);
                right = Mathf.Max(right, categoryButtonHome[i].x + categoryButtonSize[i].x);
            }
            float width = (right - left - gap * (shown.Count - 1)) / shown.Count;
            for (int i = 0; i < categoryButtons.Length; i++)
            {
                int slot = shown.IndexOf(i);
                bool on = slot >= 0 && !tabsHidden;
                categoryButtons[i].gameObject.SetActive(on);
                if (!on) continue;
                var tab = (RectTransform)categoryButtons[i].transform;
                tab.anchoredPosition = new Vector2(left + slot * (width + gap), categoryButtonHome[i].y);
                tab.sizeDelta = new Vector2(width, categoryButtonSize[i].y);
            }

            // 탭 줄이 없으면 직업 버튼 줄을 탭 줄 자리로 올린다
            if (equipmentClassButtons != null && classButtonHome != null)
                for (int i = 0; i < equipmentClassButtons.Length; i++)
                {
                    Vector2 home = classButtonHome[i];
                    if (tabsHidden) home.y = categoryButtonHome[0].y;
                    ((RectTransform)equipmentClassButtons[i].transform).anchoredPosition = home;
                }

            if (!shown.Contains(category)) category = shown[0];
        }

        // 탭 줄을 숨겼으면 목록도 그만큼(탭 줄과 직업 버튼 줄 사이) 위로 올린다
        private float ListShift => tabsHidden && classButtonHome != null && classButtonHome.Length > 0
            ? classButtonHome[0].y - categoryButtonHome[0].y : 0f;

        private void SelectCategory(int index)
        {
            lastClickedItem = null;
            category = index;
            page = 0;
            quantity = 1;
            selected = null;
            RebuildVisible();
            RefreshList();
        }

        private void SelectEquipmentClass(int index)
        {
            equipmentClass = index;
            SelectCategory(0);
        }

        private void SetMode(bool sell)
        {
            selling = sell;
            ApplyCategoryTabs();
            ShowSaleInventory();
            if (purchaseModeButton != null) purchaseModeButton.image.color = sell ? new Color(.6f,.57f,.75f) : Color.white;
            if (sellModeButton != null) sellModeButton.image.color = sell ? Color.white : new Color(.6f,.57f,.75f);
            buyButton.GetComponentInChildren<Text>().text = sell ? "SELL" : "BUY";
            if (tradeHint != null) tradeHint.text = sell ? "Select an item and quantity, then SELL." : "Double-click an item or select it and press BUY.";
            SelectCategory(category);
        }

        private void ShowSaleInventory()
        {
            if (saleLayoutActive) return;
            saleHud = AbyssHUD.Active;
            if (saleHud == null) saleHud = FindAnyObjectByType<AbyssHUD>();
            if (saleHud == null || saleHud.panels.Length == 0 || saleHud.panels[0] == null) return;
            saleInventory = saleHud.panels[0].transform as RectTransform;
            inventoryWasOpen = saleInventory.gameObject.activeSelf;
            if (!inventoryWasOpen) saleHud.TogglePanel(0);
            if (!saleInventory.gameObject.activeSelf) { saleHud = null; saleInventory = null; return; }
            RectTransform shopRect = panel.transform as RectTransform;
            originalShopPosition = shopRect.localPosition;
            originalShopScale = shopRect.localScale;
            saleLayoutActive = true;
            Canvas.ForceUpdateCanvases();
            FitSaleLayout();
        }

        private void Update()
        {
            if (!IsOpen || PageCount <= 1 || Keyboard.current == null) return;
            GameObject focused = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (focused != null && (focused.GetComponent<InputField>() != null || focused.GetComponent<TMPro.TMP_InputField>() != null)) return;
            bool left = Keyboard.current.leftArrowKey.wasPressedThisFrame || Keyboard.current.aKey.wasPressedThisFrame;
            bool right = Keyboard.current.rightArrowKey.wasPressedThisFrame || Keyboard.current.dKey.wasPressedThisFrame;
            if (left != right) ChangePage(right ? 1 : -1);
        }

        private void LateUpdate()
        {
            if (saleLayoutActive && IsOpen) FitSaleLayout();
            if (IsOpen && comparePanel != null && comparePanel.gameObject.activeSelf) LayoutCompare();
        }

        // 캔버스 배율이 서로 달라도 실제 화면 좌표를 기준으로 두 창 사이를 띄운다.
        private void FitSaleLayout()
        {
            if (saleInventory == null || !saleInventory.gameObject.activeInHierarchy) return;
            RectTransform shopRect = panel.transform as RectTransform;
            RectTransform parent = shopRect.parent as RectTransform;
            if (parent == null || parent.rect.width <= 0 || shopRect.rect.width <= 0) return;
            Canvas inventoryCanvas = saleInventory.GetComponentInParent<Canvas>().rootCanvas;
            Canvas shopCanvas = shopRect.GetComponentInParent<Canvas>().rootCanvas;
            Camera invCamera = inventoryCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : inventoryCanvas.worldCamera;
            Camera shopCamera = shopCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : shopCanvas.worldCamera;
            saleInventory.GetWorldCorners(inventoryCorners);
            Vector2 screenLeft = RectTransformUtility.WorldToScreenPoint(invCamera, inventoryCorners[0]);
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screenLeft, shopCamera, out Vector2 inventoryLeft)) return;
            float left = parent.rect.xMin + 16;
            float right = Mathf.Min(parent.rect.xMax - 16, inventoryLeft.x - 16);
            float width = Mathf.Max(1, right - left);
            // 상점 오른쪽에 붙는 비교창 자리까지 함께 비워 둔다. 비교창이 인벤토리·장비창을 가리지 않는다.
            float compareWidth = CompareReservedWidth();
            float fit = Mathf.Min(1, width / ((shopRect.rect.width + compareWidth) * originalShopScale.x));
            fit = Mathf.Min(fit, Mathf.Max(1, parent.rect.height - 32) / (shopRect.rect.height * originalShopScale.y));
            shopRect.localScale = originalShopScale * fit;
            Vector3 position = originalShopPosition;
            float blockCenter = shopRect.rect.center.x + compareWidth * .5f;
            position.x = (left + right) * .5f - blockCenter * shopRect.localScale.x;
            shopRect.localPosition = position;
        }

        // 프리팹의 Compare Panel이 상점 오른쪽 바깥으로 차지하는 너비(간격 포함, 상점 창 기준 단위).
        // 비교창이 꺼져 있어도 자리를 비워 둬서, 장비 탭과 물약 탭을 오갈 때 상점 크기가 바뀌지 않는다.
        private float CompareReservedWidth()
        {
            if (comparePanel == null || compareHomeAnchorMin.x < 1) return 0;
            float width = comparePanel.rect.width;
            return Mathf.Max(0, compareHomePosition.x + (1 - compareHomePivot.x) * width);
        }

        private void RestoreSaleLayout()
        {
            if (!saleLayoutActive) return;
            saleLayoutActive = false;
            if (panel != null)
            {
                panel.transform.localPosition = originalShopPosition;
                panel.transform.localScale = originalShopScale;
            }
            if (!inventoryWasOpen && saleHud != null && saleInventory != null && saleInventory.gameObject.activeSelf)
                saleHud.TogglePanel(0);
            saleHud = null;
            saleInventory = null;
        }

        private void InventoryChanged()
        {
            if (trading) return;
            RebuildVisible();
            RefreshList();
        }

        private void RebuildVisible()
        {
            ItemData keep = selected != null ? selected.item : null;
            ItemStack keepStack = SaleStack;
            saleStacks.Clear();
            visible.Clear();
            var entries = new List<ShopData.Entry>();
            if (!selling) entries.AddRange(shop.goods);
            else if (inventory != null)
            {
                var seen = new HashSet<ItemData>();
                foreach (ItemStack stack in inventory.Slots)
                    if (stack != null && stack.Item != null &&
                        (stack.Item.category == ItemCategory.Equipment || seen.Add(stack.Item)) && shop.TryGetSalePrice(stack.Item, out int price, inventory))
                    {
                        var entry = new ShopData.Entry { item = stack.Item, price = price, equipmentClass = shop.ClassOf(stack.Item) };
                        entries.Add(entry);
                        if (stack.Item.category == ItemCategory.Equipment) saleStacks.Add(entry, stack);
                    }
            }
            foreach (ShopData.Entry entry in entries)
            {
                if (entry == null || entry.item == null) continue;
                bool equipment = entry.item.category == ItemCategory.Equipment;
                bool accessory = equipment && IsAccessory(entry.item.equipment);
                if (!selling && equipment && !accessory && entry.equipmentClass != ShopData.EquipmentClass.Shared &&
                    (int)entry.equipmentClass != equipmentClass + 1) continue;
                bool consumable = entry.item.category == ItemCategory.Consumable;
                if ((category == 0 && equipment && !accessory) ||
                    (category == 1 && consumable && !entry.item.RecoversOverTurns && !entry.item.IsBook) ||
                    (category == 2 && consumable && entry.item.RecoversOverTurns) ||
                    (category == 3 && accessory) ||
                    (category == 4 && consumable && entry.item.IsBook) ||
                    (category == 5 && selling && entry.item.category == ItemCategory.Material)) visible.Add(entry);
            }
            selected = visible.Find(e => keepStack != null ? saleStacks.TryGetValue(e, out var stack) && ReferenceEquals(stack, keepStack) : e.item == keep);
            page = Mathf.Clamp(page, 0, PageCount - 1);
        }

        private static bool IsAccessory(EquipmentItemData equipment) => equipment != null &&
            (equipment.slot == EquipmentSlot.Ring || equipment.slot == EquipmentSlot.Ring2 ||
             equipment.slot == EquipmentSlot.Necklace);

        private void ChangeQuantity(int delta)
        {
            quantity = Mathf.Clamp(quantity + delta, 1, selected != null && inventory != null ? Mathf.Max(1, SelectedCount) : 1);
            RefreshPurchase();
        }

        private void ChangePage(int offset)
        {
            int next = Mathf.Clamp(page + offset, 0, PageCount - 1);
            if (next == page) return;
            lastClickedItem = null;
            page = next;
            selected = null;
            RefreshList();
        }

        public void HandleRowPointerClick(int index, PointerEventData data)
        {
            if (!IsOpen || selling || trading || data == null || data.dragging ||
                data.button != PointerEventData.InputButton.Left || index < 0 || index >= rows.Length) return;
            int itemIndex = page * rows.Length + index;
            if (itemIndex >= visible.Count || !rows[index].selectButton.IsInteractable()) return;
            ItemData item = visible[itemIndex].item;
            bool doubleClick = data.clickCount == 2 && lastClickedItem == item;
            lastClickedItem = doubleClick ? null : item;
            if (!doubleClick) return;
            SelectRow(index);
            if (buyButton.interactable) BuySelected();
        }

        // 마우스를 올린 줄의 아이템을 옆 비교창에 보여준다. 선택한 아이템과 구매 대상은 바꾸지 않는다.
        public void HandleRowPointerEnter(int index)
        {
            hoveredRow = index;
            if (IsOpen) RefreshCompare();
        }

        public void HandleRowPointerExit(int index)
        {
            if (hoveredRow != index) return;
            hoveredRow = -1;
            if (IsOpen) RefreshCompare();
        }

        private void SelectRow(int index)
        {
            int itemIndex = page * rows.Length + index;
            if (itemIndex >= visible.Count) return;
            selected = visible[itemIndex];
            quantity = 1;
            RefreshList();
        }

        private void RefreshList()
        {
            if (equipmentClassButtons != null)
                for (int i = 0; i < equipmentClassButtons.Length; i++)
                {
                    equipmentClassButtons[i].gameObject.SetActive(!selling && category == 0);
                    equipmentClassButtons[i].image.color = i == equipmentClass ? Color.white : new Color(.6f,.57f,.75f);
                }
            int first = page * rows.Length;
            if (selected == null && first < visible.Count) selected = visible[first];
            for (int i = 0; i < rows.Length; i++)
            {
                Row row = rows[i];
                var rowRect = (RectTransform)row.root.transform;
                rowRect.anchoredPosition = new Vector2(rowRect.anchoredPosition.x, (category == 0 && !selling ? -192 - i * 54 : -150 - i * 62) - ListShift);
                rowRect.sizeDelta = new Vector2(rowRect.sizeDelta.x, category == 0 && !selling ? 48 : 56);
                foreach (RectTransform content in new[] { row.icon.rectTransform, row.nameText.rectTransform, row.priceText.rectTransform })
                {
                    Vector2 position = content.anchoredPosition;
                    float height = content == row.icon.rectTransform ? (category == 0 && !selling ? 40 : 48) : rowRect.sizeDelta.y - 4;
                    content.sizeDelta = new Vector2(content.sizeDelta.x, height);
                    position.y = -(rowRect.sizeDelta.y - height) * .5f;
                    content.anchoredPosition = position;
                }
                row.icon.rectTransform.sizeDelta = Vector2.one * (category == 0 && !selling ? 40 : 48);
                bool used = first + i < visible.Count;
                row.root.SetActive(used);
                if (!used) continue;
                ShopData.Entry entry = visible[first + i];
                row.icon.sprite = entry.item.icon;
                row.icon.enabled = row.icon.sprite != null;
                int count = saleStacks.TryGetValue(entry, out var saleStack) ? saleStack.Count : inventory.CountOf(entry.item);
                row.nameText.text = entry.item.DisplayName + (selling ? "  x" + count : "");
                row.priceText.text = QuotedPrice(entry) + " G";
                row.frame.color = entry == selected ? Color.white : new Color(.65f, .62f, .8f);
            }
            for (int i = 0; i < categoryButtons.Length; i++)
                categoryButtons[i].image.color = i == category ? Color.white : new Color(.6f, .57f, .75f);
            previousPage.interactable = page > 0;
            nextPage.interactable = page + 1 < PageCount;
            pageText.text = (page + 1) + " / " + PageCount;
            emptyText.gameObject.SetActive(visible.Count == 0);
            emptyText.text = selling ? "No priced items to sell in this category." : "No items in this category.";
            detailIcon.sprite = selected != null ? selected.item.icon : null;
            detailIcon.enabled = detailIcon.sprite != null;
            // 상세칸에는 아이템 자체 정보만 넣는다. 장착 장비와의 비교는 옆 비교창(RefreshCompare)이 맡는다.
            detailText.text = selected != null ? ItemTooltipText.BuildInfo(selected.item, selected.item.equipment, inventory != null ? inventory.GetComponent<EquipmentManager>() : null, selling ? HiddenSaleRolls : null) : "Select an item.";
            RefreshPurchase();
            RefreshCompare();
        }

        // 마우스를 올린 아이템, 없으면 선택한 아이템을 지금 장착한 장비와 비교한다.
        // 장비일 때만 보여준다(구매·판매 모드 모두). 비교창 자리는 FitSaleLayout이 인벤토리 앞에 비워 둔다.
        private void RefreshCompare()
        {
            if (comparePanel == null || compareText == null) return;
            ItemData item = CompareItem();
            EquipmentManager worn = inventory != null ? inventory.GetComponent<EquipmentManager>() : null;
            string comparison = IsOpen && item != null ? ItemTooltipText.BuildComparison(item.equipment, worn) : "";
            int hoveredIndex = page * rows.Length + hoveredRow;
            string bonuses = selling && hoveredRow >= 0 && hoveredIndex < visible.Count &&
                saleStacks.TryGetValue(visible[hoveredIndex], out var stack) ? EquipmentAffixes.Describe(stack.Item.equipment, stack.Rolls) : "";
            bool show = comparison.Length > 0 || bonuses.Length > 0;
            comparePanel.gameObject.SetActive(show);
            if (!show) return;
            string text = "<size=20><color=#DFD6FF>" + item.DisplayName + "</color></size>\n" + comparison.TrimStart('\n') + bonuses;
            // 높이는 화면에 실제로 보일 글(번역된 글)로 잰다 (인벤토리 툴팁과 같은 방식)
            compareText.text = Abyss.Localization.Translate(text);
            compareLayoutDirty = true;
            LayoutCompare();
        }

        private ItemData CompareItem()
        {
            int index = page * rows.Length + hoveredRow;
            if (hoveredRow >= 0 && index < visible.Count) return visible[index].item;
            return selected != null ? selected.item : null;
        }

        // 글 길이에 맞춰 창 높이를 정하고, 화면 밖으로 나가지 않게 놓는다
        private void LayoutCompare()
        {
            // 번역기가 글꼴이나 글자 크기를 바꾸면 다음 프레임에 다시 잰다
            if (compareLayoutDirty || compareText.font != compareMeasuredFont || compareText.fontSize != compareMeasuredSize)
            {
                compareLayoutDirty = false;
                compareMeasuredFont = compareText.font;
                compareMeasuredSize = compareText.fontSize;
                float height = compareText.preferredHeight + comparePadding * 2;
                comparePanel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            }
            PlaceCompare();
        }

        private void PlaceCompare()
        {
            Canvas canvas = comparePanel.GetComponentInParent<Canvas>();
            if (canvas == null) return;
            RectTransform screen = (RectTransform)canvas.rootCanvas.transform;
            Rect area = screen.rect;
            float margin = compareScreenMargin;

            // 기본은 상점 오른쪽. 오른쪽이 모자라고 왼쪽에 자리가 있으면 왼쪽에 붙인다.
            SetCompareSide(true);
            if (BoundsOnScreen(screen).xMax > area.xMax - margin)
            {
                SetCompareSide(false);
                if (BoundsOnScreen(screen).xMin < area.xMin + margin) SetCompareSide(true);
            }

            // 아래로 넘치면 올리고, 위로 넘치면 내린다 (위쪽을 우선 지킨다)
            Rect bounds = BoundsOnScreen(screen);
            float shift = 0;
            if (bounds.yMin < area.yMin + margin) shift = area.yMin + margin - bounds.yMin;
            if (bounds.yMax + shift > area.yMax - margin) shift = area.yMax - margin - bounds.yMax;
            if (shift == 0 || comparePanel.rect.height <= 0) return;
            float screenUnitsPerLocal = bounds.height / comparePanel.rect.height;
            Vector2 position = comparePanel.anchoredPosition;
            position.y += shift / screenUnitsPerLocal;
            comparePanel.anchoredPosition = position;
        }

        private void SetCompareSide(bool right)
        {
            Vector2 anchorMin = compareHomeAnchorMin, anchorMax = compareHomeAnchorMax, pivot = compareHomePivot;
            Vector2 position = compareHomePosition;
            if (!right)
            {
                // 프리팹 위치를 상점 창 기준으로 좌우만 뒤집는다 (같은 간격, 같은 높이)
                anchorMin.x = 1 - anchorMin.x;
                anchorMax.x = 1 - anchorMax.x;
                pivot.x = 1 - pivot.x;
                position.x = -position.x;
            }
            comparePanel.anchorMin = anchorMin;
            comparePanel.anchorMax = anchorMax;
            comparePanel.pivot = pivot;
            comparePanel.anchoredPosition = position;
        }

        private Rect BoundsOnScreen(RectTransform screen)
        {
            comparePanel.GetWorldCorners(compareCorners);
            Vector3 min = screen.InverseTransformPoint(compareCorners[0]);
            Vector3 max = screen.InverseTransformPoint(compareCorners[2]);
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        private void RefreshGold()
        {
            if (goldText != null) goldText.text = "YOUR GOLD  " + PlayerGold.Amount;
            if (IsOpen) RefreshPurchase();
        }

        private int QuotedPrice(ShopData.Entry entry) => entry == null ? 0 : selling ? entry.price : ClassBalanceTalents.BuyPrice(inventory, entry.item, entry.price);

        private void RefreshPurchase()
        {
            int owned = SelectedCount;
            quantity = Mathf.Clamp(quantity, 1, Mathf.Max(1, owned));
            if (quantityText != null) quantityText.text = "x " + quantity;
            if (lessButton != null) lessButton.gameObject.SetActive(selling);
            if (moreButton != null) moreButton.gameObject.SetActive(selling);
            if (quantityText != null) quantityText.gameObject.SetActive(selling);
            if (sellAllButton != null)
            {
                sellAllButton.gameObject.SetActive(selling);
                long allTotal = selected != null ? (long)selected.price * owned : 0;
                sellAllButton.interactable = selling && !trading && owned > 0 && allTotal > 0
                    && allTotal <= int.MaxValue - PlayerGold.Amount;
            }
            if (lessButton != null) lessButton.interactable = quantity > 1;
            if (moreButton != null) moreButton.interactable = quantity < owned;
            long total = selected != null ? (long)selected.price * quantity : 0;
            detailPrice.text = selected != null ? (selling ? (ClassBalanceTalents.IsHero(inventory, SkillClass.Rogue) ? "SELL  " : "SELL (70%)  ") + total : "PRICE  " + QuotedPrice(selected)) + " G\nOWNED  " + owned : "";
            buyButton.interactable = selected != null && inventory != null && (selling
                ? owned >= quantity && total > 0 && total <= int.MaxValue - PlayerGold.Amount
                : PlayerGold.Amount >= QuotedPrice(selected) && inventory.CanAdd(new[] { (selected.item, 1) }));
        }

        private void SellAllSelected()
        {
            if (!selling || trading || selected == null || inventory == null) return;
            int owned = SelectedCount;
            if (owned <= 0) return;
            quantity = owned;
            SellSelected();
        }

        private void SellSelected()
        {
            if (trading || selected == null || inventory == null) return;
            ItemData item = selected.item;
            int count = quantity;
            trading = true;
            try
            {
                if (SaleStack != null) shop.TrySellStack(inventory, SaleStack, count);
                else shop.TrySell(inventory, item, count);
            }
            finally { trading = false; }
            RebuildVisible();
            RefreshList();
        }

        // 가방에 들어간 경우에만 골드를 차감한다. 기존 구매 규칙과 수량 1개 구매를 유지한다.
        private void BuySelected()
        {
            if (selling) { SellSelected(); return; }
            if (selected == null || inventory == null) return;
            if (PlayerGold.Amount < QuotedPrice(selected)) { GameSfx.PlayUi(SfxId.Error); AbyssHUD.Notify("Not enough gold."); return; }
            if (inventory.Add(selected.item, 1) > 0) { GameSfx.PlayUi(SfxId.Error); AbyssHUD.Notify("Your bag is full."); return; }
            PlayerGold.TrySpend(QuotedPrice(selected));
            AbyssHUD.Notify("Bought " + selected.item.DisplayName + ".");
            RefreshPurchase();
        }
    }
}

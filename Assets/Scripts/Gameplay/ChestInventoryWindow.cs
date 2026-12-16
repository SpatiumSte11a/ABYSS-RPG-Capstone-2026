using System;
using System.Collections.Generic;
using Abyss.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Lightweight runtime UGUI window. Reuses the project's PlayerInventory and AbyssHUD
// input/window management. No prefab, Resources folder, or editor setup is required.
// The gameplay state belongs to PlayerPropInteractor; the window is only a view.
// Frame and slot sprites are borrowed from the live HUD so the window matches its pixel style.
public sealed class ChestInventoryWindow : MonoBehaviour
{
    private static ChestInventoryWindow instance;
    public static bool IsOpen => instance != null && instance.open;

    private static readonly Color Ink = new Color(0.075f, 0.065f, 0.145f, 1f);
    private static readonly Color Panel = new Color(0.12f, 0.105f, 0.22f, 1f);
    private static readonly Color Slot = new Color(0.17f, 0.14f, 0.29f, 1f);
    private static readonly Color Border = new Color(0.48f, 0.36f, 0.64f, 1f);
    private static readonly Color Gold = new Color(0.98f, 0.80f, 0.51f, 1f);
    private static readonly Color Paper = new Color(0.89f, 0.87f, 0.96f, 1f);
    private static readonly Color Faded = new Color(0.65f, 0.61f, 0.76f, 1f);
    private static readonly Color Heading = new Color(0.78f, 0.74f, 0.92f, 1f);
    private static readonly Color Backdrop = new Color(0.02f, 0.015f, 0.05f, 0.65f);
    private static readonly Color EmptySlotTint = new Color(1f, 1f, 1f, 0.55f);

    // Layout in canvas units (reference 1600x900). Both grids use the same slot size.
    private static readonly Vector2 FrameSize = new Vector2(1180f, 750f);
    private const float ScreenMargin = 32f;
    private const float ScrollWidth = 508f;
    private const float ScrollHeight = 404f;   // 5 rows: 5*72 + 4*8 + 6+6
    private const float ScrollbarWidth = 14f;
    private const int GridColumns = 6;
    private const float SlotSize = 72f;
    private const float SlotGap = 8f;
    private const int GridPadding = 6;
    private const float SlotPadding = 10f;
    private const int MinChestCells = 30;
    private const int DetailLimit = 64;

    private PlayerPropInteractor owner;
    private PlayerInventory inventory;
    private PlayerController player;
    private bool wasPlayerEnabled;
    private AbyssHUD hud;
    private bool ownsHudInventory;
    private bool open;
    private Font uiFont;
    private ScrollRect chestScroll;
    private ScrollRect playerScroll;
    private Text chestSummary;
    private Text playerSummary;
    private Text footer;
    private Text itemDetails;
    private Button takeAllButton;
    // 칸에 마우스를 올리면 뜨는 아이템 설명 (HUD 인벤토리와 같은 글: ItemTooltipText)
    private RectTransform tooltipRect;
    private Text tooltipText;

    // Pixel-art pieces read once from the HUD when the window opens. Null means fallback colors.
    private Sprite boxSprite;
    private float boxPixelsPerUnit = 1f;
    private Sprite slotSprite;
    private float slotPixelsPerUnit = 1f;
    private Color countColor = Paper;

    private RectTransform screenRect;
    private RectTransform frameRect;
    private Canvas rootCanvas;
    private Vector2 fittedCanvasSize;

    public static bool Show(PlayerPropInteractor source, PlayerInventory targetInventory)
    {
        if (instance != null || source == null || targetInventory == null)
            return false;

        GameObject root = new GameObject("Chest Inventory Window", typeof(RectTransform));
        ChestInventoryWindow window = root.AddComponent<ChestInventoryWindow>();
        instance = window;
        try
        {
            if (!window.Initialize(source, targetInventory))
            {
                instance = null;
                Destroy(root);
                return false;
            }
            return true;
        }
        catch (Exception error)
        {
            Debug.LogError("Chest window failed to initialize: " + error);
            window.Close();
            return false;
        }
    }

    private bool Initialize(PlayerPropInteractor source, PlayerInventory targetInventory)
    {
        owner = source;
        inventory = targetInventory;
        player = owner.GetComponent<PlayerController>();
        hud = FindAnyObjectByType<AbyssHUD>();
        if (hud != null && hud.IsWindowOpen)
        {
            AbyssHUD.Notify("Close the other window before opening a chest.");
            return false;
        }

        // Reuse the existing inventory panel as the game's authoritative input
        // blocker. The custom chest canvas is drawn in front of it.
        if (hud != null && hud.panels != null && hud.panels.Length > 0 && hud.panels[0] != null)
        {
            hud.TogglePanel(0);
            ownsHudInventory = hud.panels[0].activeSelf;
        }

        if (player != null)
        {
            wasPlayerEnabled = player.enabled;
            player.enabled = false;
        }

        open = true;
        uiFont = GetFont();
        LoadTheme();
        BuildWindow();
        FitFrame();
        inventory.Changed += RefreshPlayer;
        RefreshAll();
        return true;
    }

    private Font GetFont()
    {
        if (hud != null)
        {
            if (hud.detailName != null && hud.detailName.font != null)
                return hud.detailName.font;
            Text t = hud.GetComponentInChildren<Text>(true);
            if (t != null && t.font != null) return t.font;
        }
        return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    }

    // Inventory slots use the HUDFrame sprite, close buttons use the framed panel sprite.
    private void LoadTheme()
    {
        if (hud == null) return;
        Image slotImage = FirstSpriteImage(hud.inventorySlots);
        if (slotImage != null)
        {
            slotSprite = slotImage.sprite;
            slotPixelsPerUnit = Mathf.Max(0.01f, slotImage.pixelsPerUnitMultiplier);
        }
        Image boxImage = FirstSpriteImage(hud.closeButtons);
        if (boxImage != null)
        {
            boxSprite = boxImage.sprite;
            boxPixelsPerUnit = Mathf.Max(0.01f, boxImage.pixelsPerUnitMultiplier);
        }
        if (hud.itemCounts != null && hud.itemCounts.Length > 0 && hud.itemCounts[0] != null)
            countColor = hud.itemCounts[0].color;
    }

    private static Image FirstSpriteImage(Button[] buttons)
    {
        if (buttons == null) return null;
        foreach (Button button in buttons)
        {
            if (button != null && button.image != null && button.image.sprite != null)
                return button.image;
        }
        return null;
    }

    private void Update()
    {
        if (!open) return;
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            Close();
            return;
        }
        // Pressing I or ESC on the original HUD can close its inventory panel;
        // the chest UI follows it instead of remaining on screen without input lock.
        if (ownsHudInventory && hud != null && hud.panels != null && hud.panels.Length > 0 &&
            hud.panels[0] != null && !hud.panels[0].activeSelf)
        {
            Close();
            return;
        }
        FitFrame();
    }

    // Shrinks (never enlarges) the window so it fits small or narrow screens.
    private void FitFrame()
    {
        if (screenRect == null || frameRect == null) return;
        Vector2 size = screenRect.rect.size;
        if (size.x <= 0f || size.y <= 0f)
        {
            float factor = rootCanvas != null ? Mathf.Max(0.01f, rootCanvas.scaleFactor) : 1f;
            size = new Vector2(Screen.width, Screen.height) / factor;
        }
        if (size == fittedCanvasSize) return;
        fittedCanvasSize = size;
        float scale = Mathf.Min(1f,
            (size.x - ScreenMargin) / FrameSize.x,
            (size.y - ScreenMargin) / FrameSize.y);
        frameRect.localScale = Vector3.one * Mathf.Max(0.1f, scale);
    }

    private void BuildWindow()
    {
        rootCanvas = gameObject.AddComponent<Canvas>();
        rootCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        rootCanvas.overrideSorting = true;
        rootCanvas.sortingOrder = 1200;
        CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600f, 900f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<GraphicRaycaster>();

        screenRect = GetComponent<RectTransform>();
        Stretch(screenRect);
        Image shade = MakeImage("Click Blocker", screenRect, Backdrop);
        Stretch(shade.rectTransform);

        frameRect = MakeBox("CHEST / INVENTORY", screenRect, Ink, 0, 0, FrameSize.x, FrameSize.y);
        AddText(frameRect, "CHEST INVENTORY", 26, Paper, TextAnchor.MiddleCenter, 0, 330, 860, 40);
        AddText(frameRect, "Click chest items to take them; click bag items to store them.",
            15, Faded, TextAnchor.MiddleCenter, 0, 294, 1000, 24);

        RectTransform left = MakeBox("Chest Side", frameRect, Panel, -284, 10, 548, 516);
        RectTransform right = MakeBox("Player Side", frameRect, Panel, 284, 10, 548, 516);

        AddText(left, "CHEST", 22, Heading, TextAnchor.MiddleLeft, 0, 230, 492, 32);
        chestSummary = AddText(left, "", 15, Faded, TextAnchor.MiddleLeft, 0, 196, 492, 22);
        chestScroll = MakeScrollArea(left, 0, -22);
        AddText(left, "Click an item to transfer its stack", 13, Faded,
            TextAnchor.MiddleCenter, 0, -240, 492, 18);

        AddText(right, "YOUR INVENTORY", 22, Heading, TextAnchor.MiddleLeft, 0, 230, 492, 32);
        playerSummary = AddText(right, "", 15, Faded, TextAnchor.MiddleLeft, 0, 196, 492, 22);
        playerScroll = MakeScrollArea(right, 0, -22);
        AddText(right, "Click an item to store its stack", 13, Faded,
            TextAnchor.MiddleCenter, 0, -240, 492, 18);

        // Selected item info, feedback and buttons each get their own row so they never overlap.
        RectTransform detailRow = MakeBox("Item Details", frameRect, Panel, 0, -275, 1116, 36);
        itemDetails = AddText(detailRow, "Select an item to move its stack between chest and bag.", 14, Faded,
            TextAnchor.MiddleLeft, 0, 0, 1084, 28);
        footer = AddText(frameRect, "", 13, Faded, TextAnchor.MiddleCenter, 0, -305, 1000, 20);
        takeAllButton = MakeButton(frameRect, "TAKE ALL", -120, -345, 220, 40, Gold, Ink, TakeAll);
        MakeButton(frameRect, "CLOSE  [ESC]", 120, -345, 220, 40, Slot, Paper, Close);
        BuildTooltip();
    }

    private void BuildTooltip()
    {
        Image back = MakeImage("Item Tooltip", screenRect, Ink);
        back.raycastTarget = false;
        tooltipRect = back.rectTransform;
        tooltipRect.anchorMin = tooltipRect.anchorMax = new Vector2(0.5f, 0.5f);
        tooltipRect.pivot = new Vector2(0.5f, 0f);
        tooltipRect.sizeDelta = new Vector2(340f, 100f);
        AddFrame(tooltipRect);
        tooltipText = AddText(tooltipRect, "", 15, Paper, TextAnchor.UpperLeft, 0, 0, 310, 80);
        Stretch(tooltipText.rectTransform);
        tooltipText.rectTransform.offsetMin = new Vector2(16f, 12f);
        tooltipText.rectTransform.offsetMax = new Vector2(-16f, -12f);
        tooltipText.verticalOverflow = VerticalWrapMode.Overflow;
        tooltipRect.gameObject.SetActive(false);
    }

    private void ShowTooltip(ItemData item, EquipmentRolls rolls, RectTransform slot)
    {
        if (tooltipRect == null || item == null || slot == null) return;
        EquipmentManager worn = player != null ? player.GetComponent<EquipmentManager>() : null;
        tooltipText.text = Abyss.Localization.Translate(ItemTooltipText.Build(item, item.equipment, worn, rolls));
        float height = Mathf.Max(60f, tooltipText.preferredHeight + 26f);
        tooltipRect.sizeDelta = new Vector2(340f, height);

        // 칸 위 가운데에 띄운다. 위에 자리가 없으면 칸 아래에 띄운다. 좌우는 화면 안으로 맞춘다
        Rect area = screenRect.rect;
        Vector3 top = screenRect.InverseTransformPoint(slot.TransformPoint(new Vector3(slot.rect.center.x, slot.rect.yMax, 0f)));
        Vector3 bottom = screenRect.InverseTransformPoint(slot.TransformPoint(new Vector3(slot.rect.center.x, slot.rect.yMin, 0f)));
        bool above = top.y + 8f + height <= area.yMax - 4f;
        tooltipRect.pivot = new Vector2(0.5f, above ? 0f : 1f);
        float x = Mathf.Clamp(top.x, area.xMin + 174f, area.xMax - 174f);
        tooltipRect.anchoredPosition = new Vector2(x, above ? top.y + 8f : bottom.y - 8f);
        tooltipRect.SetAsLastSibling();
        tooltipRect.gameObject.SetActive(true);
    }

    private void HideTooltip()
    {
        if (tooltipRect != null) tooltipRect.gameObject.SetActive(false);
    }

    // 칸에 마우스가 들어오고 나갈 때 알린다
    private sealed class SlotHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public Action Enter;
        public Action Exit;
        public void OnPointerEnter(PointerEventData eventData) => Enter?.Invoke();
        public void OnPointerExit(PointerEventData eventData) => Exit?.Invoke();
        private void OnDisable() => Exit?.Invoke();
    }

    private ScrollRect MakeScrollArea(Transform parent, float x, float y)
    {
        RectTransform scrollRoot = NewRect("Scroll Area", parent);
        SetRect(scrollRoot, x, y, ScrollWidth, ScrollHeight);
        ScrollRect scroll = scrollRoot.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.scrollSensitivity = 24f;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.inertia = false;

        // Transparent image so the wheel/drag also works between slots. RectMask2D clips without stencil.
        Image viewportImage = MakeImage("Viewport", scrollRoot, Color.clear);
        RectTransform viewport = viewportImage.rectTransform;
        Stretch(viewport);
        viewport.offsetMax = new Vector2(-ScrollbarWidth, 0f);
        viewport.gameObject.AddComponent<RectMask2D>();
        scroll.viewport = viewport;

        RectTransform content = NewRect("Slots", viewport);
        content.anchorMin = new Vector2(0, 1);
        content.anchorMax = new Vector2(1, 1);
        content.pivot = new Vector2(0.5f, 1f);
        content.anchoredPosition = Vector2.zero;
        content.sizeDelta = Vector2.zero;
        GridLayoutGroup grid = content.gameObject.AddComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(SlotSize, SlotSize);
        grid.spacing = new Vector2(SlotGap, SlotGap);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = GridColumns;
        grid.childAlignment = TextAnchor.UpperCenter;
        grid.padding = new RectOffset(GridPadding, GridPadding, GridPadding, GridPadding);
        ContentSizeFitter fitter = content.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        scroll.content = content;

        scroll.verticalScrollbar = MakeScrollbar(scrollRoot);
        scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
        return scroll;
    }

    // Sits in the reserved strip right of the viewport, so it never covers a slot.
    private static Scrollbar MakeScrollbar(RectTransform scrollRoot)
    {
        Image track = MakeImage("Scrollbar", scrollRoot, Ink);
        RectTransform trackRect = track.rectTransform;
        trackRect.anchorMin = new Vector2(1f, 0f);
        trackRect.anchorMax = new Vector2(1f, 1f);
        trackRect.pivot = new Vector2(1f, 0.5f);
        trackRect.anchoredPosition = Vector2.zero;
        trackRect.sizeDelta = new Vector2(ScrollbarWidth - 4f, 0f);

        RectTransform slidingArea = NewRect("Sliding Area", trackRect);
        Stretch(slidingArea);
        slidingArea.offsetMin = new Vector2(2f, 2f);
        slidingArea.offsetMax = new Vector2(-2f, -2f);
        Image handle = MakeImage("Handle", slidingArea, Border);
        Stretch(handle.rectTransform);

        Scrollbar bar = track.gameObject.AddComponent<Scrollbar>();
        bar.handleRect = handle.rectTransform;
        bar.targetGraphic = handle;
        bar.direction = Scrollbar.Direction.BottomToTop;
        Navigation navigation = new Navigation();
        navigation.mode = Navigation.Mode.None;
        bar.navigation = navigation;
        return bar;
    }

    private void RefreshAll()
    {
        RefreshChest();
        RefreshPlayer();
    }

    private void RefreshChest()
    {
        if (!open || owner == null || chestScroll == null) return;
        HideTooltip();
        RectTransform content = chestScroll.content;
        float previousY = content.anchoredPosition.y;
        ClearChildren(content);
        IReadOnlyList<PlayerPropInteractor.ChestStack> list = owner.ActiveContents;
        int count = list != null ? list.Count : 0;
        int total = 0;
        for (int i = 0; i < count; i++) total += list[i].Count;
        chestSummary.text = total == 0 ? "EMPTY" : $"{count} stacks  |  {total} items";
        if (takeAllButton != null) takeAllButton.interactable = total > 0;
        int cells = Mathf.Max(MinChestCells, count);
        for (int i = 0; i < cells; i++)
        {
            int index = i;
            var stack = i < count ? list[i] : null;
            AddItemSlot(content, stack != null ? stack.Item : null,
                stack != null ? stack.Count : 0, stack != null ? stack.Rolls : null,
                stack == null ? (Action)null : () => TakeOneStack(index));
        }
        FinishGrid(chestScroll, previousY);
    }

    private void RefreshPlayer()
    {
        if (!open || inventory == null || playerScroll == null) return;
        HideTooltip();
        RectTransform content = playerScroll.content;
        float previousY = content.anchoredPosition.y;
        ClearChildren(content);
        IReadOnlyList<ItemStack> slots = inventory.Slots;
        int filled = 0;
        for (int i = 0; i < slots.Count; i++)
        {
            int index = i;
            ItemStack slot = slots[i];
            if (slot != null) filled++;
            ItemData item = slot != null ? slot.Item : null;
            int amount = slot != null ? slot.Count : 0;
            AddItemSlot(content, item, amount, slot != null ? slot.Rolls : null,
                item == null ? (Action)null : () => StoreOneStack(index, slot));
        }
        playerSummary.text = $"{filled} / {slots.Count} slots used";
        FinishGrid(playerScroll, previousY);
    }

    // Rebuilds the grid now and keeps the old scroll position, clamped to the new content height.
    private static void FinishGrid(ScrollRect scroll, float previousY)
    {
        RectTransform content = scroll.content;
        LayoutRebuilder.ForceRebuildLayoutImmediate(content);
        float maxY = Mathf.Max(0f, content.rect.height - scroll.viewport.rect.height);
        if (scroll.verticalScrollbar != null) scroll.verticalScrollbar.gameObject.SetActive(maxY > 0.5f);
        scroll.StopMovement();
        content.anchoredPosition = new Vector2(content.anchoredPosition.x, Mathf.Clamp(previousY, 0f, maxY));
    }

    private static void ClearChildren(RectTransform target)
    {
        for (int i = target.childCount - 1; i >= 0; i--)
        {
            Transform child = target.GetChild(i);
            child.gameObject.SetActive(false); // layout must not see deferred Destroy children
            Destroy(child.gameObject);
        }
    }

    // Same look as the HUD inventory: framed slot, padded icon, count at the bottom right.
    private void AddItemSlot(Transform parent, ItemData item, int amount, EquipmentRolls rolls, Action click)
    {
        Image background = MakeImage(item != null ? item.DisplayName : "Empty", parent, Color.white);
        if (slotSprite != null)
        {
            background.sprite = slotSprite;
            background.type = Image.Type.Sliced;
            background.pixelsPerUnitMultiplier = slotPixelsPerUnit;
            background.color = item == null ? EmptySlotTint : Color.white;
        }
        else
        {
            background.color = Slot;
            background.gameObject.AddComponent<Outline>().effectColor = item == null
                ? new Color(Border.r, Border.g, Border.b, 0.3f) : Border;
        }
        if (click != null)
        {
            Button button = background.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.ColorTint;
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.18f, 1.12f, 1.22f, 1f);
            colors.pressedColor = new Color(0.9f, 0.82f, 1.1f, 1f);
            button.colors = colors;
            button.onClick.AddListener(() => click());
        }
        if (item == null) return;
        SlotHover hover = background.gameObject.AddComponent<SlotHover>();
        RectTransform slotRect = background.rectTransform;
        hover.Enter = () => ShowTooltip(item, rolls, slotRect);
        hover.Exit = HideTooltip;
        if (item.icon != null)
        {
            Image icon = MakeImage("Icon", background.transform, Color.white);
            icon.sprite = item.icon;
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            InsetInSlot(icon.rectTransform);
        }
        else
        {
            Text placeholder = AddTextStretch(background.transform, "ITEM", 11, Faded,
                TextAnchor.MiddleCenter, Vector2.zero, Vector2.one);
            InsetInSlot(placeholder.rectTransform);
        }
        if (amount > 1)
        {
            Text countText = AddTextStretch(background.transform, amount.ToString(), 14, countColor,
                TextAnchor.LowerRight, Vector2.zero, Vector2.one);
            countText.rectTransform.offsetMin = new Vector2(4f, 4f);
            countText.rectTransform.offsetMax = new Vector2(-6f, -4f);
            countText.horizontalOverflow = HorizontalWrapMode.Overflow;
            countText.verticalOverflow = VerticalWrapMode.Overflow;
            countText.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.85f);
        }
    }

    private static void InsetInSlot(RectTransform rect)
    {
        Stretch(rect);
        rect.offsetMin = new Vector2(SlotPadding, SlotPadding);
        rect.offsetMax = new Vector2(-SlotPadding, -SlotPadding);
    }

    private void ShowDetails(ItemData item, int count)
    {
        if (itemDetails == null || item == null) return;
        string text = $"{item.DisplayName}  x{count}";
        if (!string.IsNullOrWhiteSpace(item.description))
            text += "   " + item.description;
        itemDetails.text = Shorten(text, DetailLimit);
        itemDetails.color = Paper;
    }

    // The details row has room for one line; long descriptions end with "...".
    private static string Shorten(string value, int maxLength)
    {
        string line = value.Replace("\r", " ").Replace("\n", " ").Trim();
        if (line.Length <= maxLength) return line;
        return line.Substring(0, maxLength - 3).TrimEnd() + "...";
    }

    private void TakeOneStack(int index)
    {
        if (owner == null || owner.ActiveContents == null || index < 0 ||
            index >= owner.ActiveContents.Count) return;
        PlayerPropInteractor.ChestStack stack = owner.ActiveContents[index];
        string name = stack.Item != null ? stack.Item.DisplayName : "Item";
        int moved = owner.TakeChestStack(index);
        footer.text = moved == 0 ? "Inventory full. Nothing was taken." :
            $"Taken: {name} x{moved}";
        if (moved > 0)
        {
            AbyssHUD.Notify($"Received {name} x{moved}");
            GameSfx.Play(SfxId.ItemPickup);
        }
        RefreshAll();
    }

    private void StoreOneStack(int index, ItemStack expected)
    {
        if (owner == null || expected == null || expected.Item == null) return;
        ItemData item = expected.Item;
        int moved = owner.StoreInventoryStack(index, expected);
        footer.text = moved == 0 ? "Item unavailable. Nothing was stored." : $"Stored: {item.DisplayName} x{moved}";
        if (moved > 0)
        {
            ShowDetails(item, moved);
            GameSfx.Play(SfxId.ItemPickup);
        }
        RefreshAll();
    }
    private void TakeAll()
    {
        if (owner == null) return;
        int moved = owner.TakeAllChestItems();
        footer.text = moved == 0 ? "Chest empty or inventory full." :
            $"Taken {moved} items. Remaining items stay in the chest.";
        if (moved > 0)
        {
            AbyssHUD.Notify($"Collected {moved} item(s).");
            GameSfx.Play(SfxId.ItemPickup);
        }
        RefreshAll();
    }

    public void Close()
    {
        if (!open)
        {
            if (instance == this) instance = null;
            Destroy(gameObject);
            return;
        }
        open = false;
        Cleanup();
        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        if (open)
        {
            open = false;
            Cleanup();
        }
        if (instance == this) instance = null;
    }

    private void Cleanup()
    {
        if (inventory != null) inventory.Changed -= RefreshPlayer;
        if (player != null) player.enabled = wasPlayerEnabled;
        if (ownsHudInventory && hud != null && hud.panels != null &&
            hud.panels.Length > 0 && hud.panels[0] != null && hud.panels[0].activeSelf)
            hud.CloseWindows();
        if (owner != null) owner.ChestWindowClosed();
        if (instance == this) instance = null;
    }

    private static RectTransform NewRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go.GetComponent<RectTransform>();
    }

    private static Image MakeImage(string name, Transform parent, Color color)
    {
        RectTransform rect = NewRect(name, parent);
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        return image;
    }

    // Solid dark background with the HUD's sliced pixel frame drawn on top.
    private RectTransform MakeBox(string name, Transform parent, Color color,
        float x, float y, float width, float height)
    {
        Image image = MakeImage(name, parent, color);
        SetRect(image.rectTransform, x, y, width, height);
        AddFrame(image.rectTransform);
        return image.rectTransform;
    }

    private void AddFrame(RectTransform target)
    {
        if (boxSprite == null)
        {
            target.gameObject.AddComponent<Outline>().effectColor = Border;
            return;
        }
        Image frame = MakeImage("Frame", target, Color.white);
        Stretch(frame.rectTransform);
        frame.sprite = boxSprite;
        frame.type = Image.Type.Sliced;
        frame.fillCenter = false;
        frame.pixelsPerUnitMultiplier = boxPixelsPerUnit;
        frame.raycastTarget = false;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static void SetRect(RectTransform rect, float x, float y, float width, float height)
    {
        rect.anchorMin = new Vector2(.5f, .5f);
        rect.anchorMax = new Vector2(.5f, .5f);
        rect.pivot = new Vector2(.5f, .5f);
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(width, height);
    }

    private Text AddText(Transform parent, string content, int size, Color color,
        TextAnchor alignment, float x, float y, float width, float height)
    {
        RectTransform rect = NewRect("Text", parent);
        SetRect(rect, x, y, width, height);
        Text text = rect.gameObject.AddComponent<Text>();
        text.font = uiFont;
        text.fontSize = size;
        text.color = color;
        text.text = content;
        text.alignment = alignment;
        text.raycastTarget = false;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Truncate;
        return text;
    }

    private Text AddTextStretch(Transform parent, string content, int size,
        Color color, TextAnchor alignment, Vector2 min, Vector2 max)
    {
        RectTransform rect = NewRect("Label", parent);
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        Text text = rect.gameObject.AddComponent<Text>();
        text.text = content;
        text.font = uiFont;
        text.fontSize = size;
        text.color = color;
        text.alignment = alignment;
        text.raycastTarget = false;
        return text;
    }

    private Button MakeButton(Transform parent, string label, float x, float y,
        float width, float height, Color background, Color foreground, Action click)
    {
        bool primary = background == Gold;
        RectTransform rect = MakeBox(label, parent, primary ? Ink : background, x, y, width, height);
        Transform border = rect.Find("Frame");
        if (border != null)
        {
            Image frame = border.GetComponent<Image>();
            frame.pixelsPerUnitMultiplier = boxPixelsPerUnit * 3f;
            frame.color = primary ? Gold : Color.white;
        }
        Button button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = rect.GetComponent<Image>();
        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1.15f, 1.15f, 1.15f, 1f);
        colors.pressedColor = new Color(.75f, .75f, .75f, 1f);
        button.colors = colors;
        button.onClick.AddListener(() => click());
        AddTextStretch(rect, label, 18, primary ? Gold : foreground, TextAnchor.MiddleCenter,
            new Vector2(0, 0), new Vector2(1, 1));
        return button;
    }
}

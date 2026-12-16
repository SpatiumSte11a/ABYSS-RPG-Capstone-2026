using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Abyss.UI
{
    // 대장장이 재설정 창 (던전앤파이터 강화창처럼):
    //  - 창을 열면 HUD 인벤토리(I) 창이 옆에 같이 열린다
    //  - 가방 칸이나 장비 칸에서 장비를 끌어 가운데 칸에 놓거나, 우클릭하면 그 장비가 올라간다 (칸을 우클릭하면 내린다)
    //  - 올라간 장비의 추가 능력치 2개, 비용(장비 가격의 10%), 가진 돈을 보여 주고 REFORGE로 다시 굴린다
    //  - 장비 가격 = 이 대장장이 상점의 판매가 → 다른 상점의 판매가 → 기준 가격 순서로 찾는다
    // 실행 중에 만드는 창이다(프리팹 없음). 틀 그림은 층 선택 창과 같은 HUD 틀(DungeonFloorSelectSettings)을 쓴다.
    public sealed class ReforgeWindow : MonoBehaviour
    {
        private static ReforgeWindow open;
        public static bool IsOpen => open != null;

        private static readonly Color Ink = new Color(0.035f, 0.03f, 0.08f, 1f);
        private static readonly Color Paper = new Color(0.86f, 0.84f, 1f, 1f);
        private static readonly Color Faded = new Color(0.6f, 0.58f, 0.75f, 1f);
        private static readonly Color Cream = new Color(0.92f, 0.81f, 0.7f, 1f);
        private static readonly Color Green = new Color(0.62f, 0.89f, 0.63f, 1f);
        private static readonly Color Slate = new Color(0.32f, 0.36f, 0.6f, 1f);
        private const float Width = 380f, Height = 718f;
        private static readonly Vector2 ReforgeRestPosition = new Vector2(Width * .5f + 24f, 0f);

        private PlayerController player;
        private PlayerInventory inventory;
        private EquipmentManager worn;
        private InventoryActions actions;
        private ShopData shop;
        private AbyssHUD hud;
        private bool ownsHudInventory;

        // 올라간 장비: 가방 묶음(칸을 옮겨도 같은 객체) 또는 장비 칸
        private ItemStack targetStack;
        private bool targetEquipped;
        private EquipmentSlot targetSlot;
        private EquipmentItemData targetEquipment;

        private RectTransform window;
        private Image slotIcon;
        private Text slotHint, nameText, statsText, costText, goldText, resultText, reforgeLabel;
        private Button reforgeButton;

        public static void Open(PlayerController player, ShopData shop)
        {
            if (player == null || open != null) return;
            var go = new GameObject("Reforge Window", typeof(RectTransform));
            ReforgeWindow window = go.AddComponent<ReforgeWindow>();
            window.player = player;
            window.inventory = player.GetComponent<PlayerInventory>();
            window.worn = player.GetComponent<EquipmentManager>();
            window.actions = player.GetComponent<InventoryActions>();
            window.shop = shop;
            if (window.inventory == null || window.worn == null)
            {
                Destroy(go);
                return;
            }
            open = window;
            PlayerInputLock.Lock(player);
            GameSfx.PlayUi(SfxId.WindowOpen);

            // 내 인벤토리 창을 옆에 같이 연다 (이미 열려 있으면 그대로 쓴다)
            window.hud = FindAnyObjectByType<AbyssHUD>();
            if (window.hud != null && window.hud.panels != null && window.hud.panels.Length > 0 && window.hud.panels[0] != null &&
                !window.hud.panels[0].activeSelf)
            {
                window.hud.TogglePanel(0);
                window.ownsHudInventory = window.hud.panels[0].activeSelf;
            }

            window.Build();
            window.inventory.Changed += window.OnItemsChanged;
            window.worn.EquipmentChanged += window.OnItemsChanged;
            PlayerGold.Changed += window.OnItemsChanged;
            window.Refresh();
        }

        // AbyssHUD의 Esc 처리에서 부른다
        public static bool CloseOpen()
        {
            if (open == null) return false;
            open.Close();
            return true;
        }

        // 가방 칸 우클릭·끌어 놓기 (InventorySlotView)
        public static bool TryOfferBag(int index)
        {
            if (open == null) return false;
            ItemStack stack = index >= 0 && index < open.inventory.Slots.Count ? open.inventory.Slots[index] : null;
            if (stack == null || stack.Item == null || stack.Item.category != ItemCategory.Equipment ||
                !EquipmentAffixRuntimeV2.CanRoll(stack.Item.equipment))
            {
                GameSfx.PlayUi(SfxId.Error);
                AbyssHUD.Notify("This item cannot be reforged.");
                return true;
            }
            open.targetStack = stack;
            open.targetEquipped = false;
            open.targetEquipment = stack.Item.equipment;
            open.Placed();
            return true;
        }

        // 장비 칸 우클릭·끌어 놓기 (EquipmentSlotView)
        public static bool TryOfferEquipped(EquipmentSlot slot)
        {
            if (open == null) return false;
            EquipmentItemData equipment = open.worn.GetItem(slot);
            if (equipment == null) return true;
            if (!EquipmentAffixRuntimeV2.CanRoll(equipment))
            {
                GameSfx.PlayUi(SfxId.Error);
                AbyssHUD.Notify("This item cannot be reforged.");
                return true;
            }
            open.targetStack = null;
            open.targetEquipped = true;
            open.targetSlot = slot;
            open.targetEquipment = equipment;
            open.Placed();
            return true;
        }

        private void Placed()
        {
            resultText.text = "";
            GameSfx.PlayUi(SfxId.UiMove);
            Refresh();
        }

        private void ClearTarget()
        {
            targetStack = null;
            targetEquipped = false;
            targetEquipment = null;
            resultText.text = "";
            Refresh();
        }

        private void Close()
        {
            if (open != this) return;
            open = null;
            GameSfx.PlayUi(SfxId.WindowClose);
            Cleanup();
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            if (open == this)
            {
                open = null;
                Cleanup();
            }
        }

        private void Cleanup()
        {
            if (inventory != null) inventory.Changed -= OnItemsChanged;
            if (worn != null) worn.EquipmentChanged -= OnItemsChanged;
            PlayerGold.Changed -= OnItemsChanged;
            PlayerInputLock.Unlock();
            if (ownsHudInventory && hud != null && hud.panels != null && hud.panels.Length > 0 &&
                hud.panels[0] != null && hud.panels[0].activeSelf)
                hud.TogglePanel(0);
        }

        private void OnItemsChanged()
        {
            if (this != null && window != null) Refresh();
        }

        private void Update()
        {
            // 인벤토리 창을 닫으면(I) 같이 닫는다
            if (ownsHudInventory && hud != null && hud.panels != null && hud.panels.Length > 0 &&
                hud.panels[0] != null && !hud.panels[0].activeSelf)
                Close();
        }

        // 불꽃·불티 연출과 망치질 흔들림 (창은 화면 한가운데에 고정)
        private sealed class Spark
        {
            public RectTransform rect;
            public Image image;
            public Vector2 velocity;
            public float life, age;
        }

        private readonly List<Spark> sparks = new();
        private Image glow;
        private RectTransform sparkLayer;
        private float emberTimer, shakeLeft;

        private void LateUpdate()
        {
            if (window == null) return;
            float dt = Time.unscaledDeltaTime;

            // 모루 아래 불빛이 천천히 숨 쉰다
            if (glow != null) glow.color = new Color(1f, 1f, 1f, 0.55f + 0.2f * Mathf.Sin(Time.unscaledTime * 2.2f));

            // 가끔 불티가 피어오른다
            emberTimer -= dt;
            if (emberTimer <= 0f)
            {
                emberTimer = Random.Range(0.15f, 0.35f);
                SpawnSpark(new Vector2(Random.Range(-80f, 80f), -235f), new Vector2(Random.Range(-8f, 8f), Random.Range(30f, 60f)),
                    Random.Range(0.9f, 1.6f), Random.Range(2f, 4f), false);
            }

            for (int i = sparks.Count - 1; i >= 0; i--)
            {
                Spark spark = sparks[i];
                spark.age += dt;
                if (spark.age >= spark.life || spark.rect == null)
                {
                    if (spark.rect != null) Destroy(spark.rect.gameObject);
                    sparks.RemoveAt(i);
                    continue;
                }
                spark.velocity += Vector2.down * (spark.life < 0.8f ? 420f : 0f) * dt;
                spark.rect.anchoredPosition += spark.velocity * dt;
                Color c = spark.image.color;
                c.a = 1f - spark.age / spark.life;
                spark.image.color = c;
            }

            // 망치질 흔들림
            if (shakeLeft > 0f)
            {
                shakeLeft -= dt;
                float k = Mathf.Max(0f, shakeLeft) / 0.18f;
                window.anchoredPosition = ReforgeRestPosition + new Vector2(Random.Range(-1f, 1f), Random.Range(-1f, 1f)) * 5f * k;
            }
            else window.anchoredPosition = ReforgeRestPosition;
        }

        private void SpawnSpark(Vector2 at, Vector2 velocity, float life, float size, bool hot)
        {
            if (sparkLayer == null) return;
            RectTransform rect = Rect("Spark", sparkLayer);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
            rect.sizeDelta = new Vector2(size, size);
            rect.anchoredPosition = at;
            Image image = rect.gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            image.color = hot ? (Random.value < 0.35f ? new Color(1f, 0.93f, 0.7f, 1f) : new Color(1f, 0.6f, 0.2f, 1f))
                : new Color(1f, 0.5f, 0.15f, 1f);
            sparks.Add(new Spark { rect = rect, image = image, velocity = velocity, life = life });
        }

        // 재설정했을 때: 칸에서 불꽃이 사방으로 튀고 창이 살짝 흔들린다
        private void Strike()
        {
            for (int i = 0; i < 22; i++)
            {
                float angle = Random.Range(15f, 165f) * Mathf.Deg2Rad;
                float speed = Random.Range(140f, 320f);
                SpawnSpark(new Vector2(0f, -170f), new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * speed,
                    Random.Range(0.35f, 0.7f), Random.Range(3f, 6f), true);
            }
            shakeLeft = 0.18f;
        }

        // ----- 비용 -----

        private int CostOf(ItemData item, EquipmentItemData equipment)
        {
            return EquipmentAffixRuntimeV2.TryCost(equipment, PriceOf(item), out int cost) ? cost : 0;
        }

        private int PriceOf(ItemData item)
        {
            int best = PriceIn(shop, item);
            if (best <= 0)
                foreach (ShopData other in Resources.FindObjectsOfTypeAll<ShopData>())
                {
                    int price = PriceIn(other, item);
                    if (price > 0 && (best <= 0 || price < best)) best = price;
                }
            var settings = EquipmentAffixRuntimeV2.Settings;
            return best > 0 ? best : settings != null ? settings.fallbackPrice : 100;
        }

        private static int PriceIn(ShopData data, ItemData item)
        {
            if (data == null || item == null) return 0;
            int best = 0;
            foreach (ShopData.Entry entry in data.goods)
                if (entry != null && entry.item == item && entry.price > 0 && (best == 0 || entry.price < best)) best = entry.price;
            return best;
        }

        // ----- 상태 -----

        private ItemData TargetItem => targetStack != null ? targetStack.Item :
            targetEquipped && actions != null ? actions.FindEquipmentItem(targetEquipment) : null;

        private EquipmentRolls TargetRolls => targetStack != null ? targetStack.Rolls :
            targetEquipped ? worn.GetRolls(targetSlot) : null;

        // 올라간 장비가 아직 그대로 있는지 (팔았거나 버렸거나 바꿔 꼈으면 내린다)
        private bool TargetStillThere()
        {
            if (targetStack != null) return IndexOf(targetStack) >= 0;
            if (targetEquipped) return worn.GetItem(targetSlot) == targetEquipment && targetEquipment != null;
            return false;
        }

        private int IndexOf(ItemStack stack)
        {
            for (int i = 0; i < inventory.Slots.Count; i++)
                if (ReferenceEquals(inventory.Slots[i], stack)) return i;
            return -1;
        }

        private void Refresh()
        {
            if ((targetStack != null || targetEquipped) && !TargetStillThere())
            {
                targetStack = null;
                targetEquipped = false;
                targetEquipment = null;
            }

            goldText.text = "Gold  " + PlayerGold.Amount + " G";
            bool has = targetStack != null || targetEquipped;
            ItemData item = TargetItem;
            slotIcon.enabled = has && item != null && item.icon != null;
            if (slotIcon.enabled) slotIcon.sprite = item.icon;
            slotHint.gameObject.SetActive(!has);

            if (!has)
            {
                nameText.text = "";
                statsText.text = "";
                resultText.text = "";
                costText.text = "";
                reforgeButton.interactable = false;
                reforgeLabel.text = "REFORGE";
                return;
            }

            nameText.text = (item != null ? item.DisplayName : targetEquipment.itemName) + (targetEquipped ? "  (Equipped)" : "");
            statsText.text = Lines(TargetRolls);
            int cost = CostOf(item, targetEquipment);
            costText.text = "Cost  " + cost + " G";
            bool affordable = cost > 0 && EquipmentAffixRuntimeV2.CanRoll(targetEquipment) && PlayerGold.Amount >= cost;
            costText.color = affordable ? Cream : new Color(1f, 0.45f, 0.45f, 1f);
            reforgeButton.interactable = affordable;
            reforgeLabel.text = "REFORGE  (" + cost + " G)";
        }

        private string Lines(EquipmentRolls rolls)
        {
            string lines = EquipmentAffixRuntimeV2.Lines(targetEquipment, rolls);
            return string.IsNullOrEmpty(lines) ? "No bonus stats." : lines;
        }

        private void Reforge()
        {
            if (!TargetStillThere() || !EquipmentAffixRuntimeV2.CanRoll(targetEquipment)) { Refresh(); return; }
            int cost = CostOf(TargetItem, targetEquipment);
            if (cost <= 0 || PlayerGold.Amount < cost)
            {
                GameSfx.PlayUi(SfxId.Error);
                AbyssHUD.Notify("Not enough gold.");
                return;
            }
            // Generate before charging so an unavailable roll never consumes gold
            EquipmentRolls before = TargetRolls;
            EquipmentRolls next = EquipmentAffixes.Roll(targetEquipment);
            if (next == null || next.affixes.Length == 0) { Refresh(); return; }
            if (!PlayerGold.TrySpend(cost))
            {
                GameSfx.PlayUi(SfxId.Error);
                AbyssHUD.Notify("Not enough gold.");
                return;
            }
            bool done = targetEquipped ? worn.SetRolls(targetSlot, next) : inventory.SetRolls(IndexOf(targetStack), next);
            if (!done)
            {
                PlayerGold.Add(cost);
                GameSfx.PlayUi(SfxId.Error);
                return;
            }
            GameSfx.PlayUi(SfxId.Coin);
            GameSfx.PlayUi(SfxId.UiConfirm);
            Strike();
            resultText.text = "Before\n" + Lines(before);
            Refresh();
        }

        // ----- 화면 -----

        // 가운데 장비 칸: 끌어 놓기·우클릭으로 내리기
        private sealed class DropSlot : MonoBehaviour, IDropHandler, IPointerClickHandler
        {
            public void OnDrop(PointerEventData data)
            {
                if (open == null || data.pointerDrag == null) return;
                if (data.pointerDrag.TryGetComponent(out InventorySlotView bagSlot)) TryOfferBag(bagSlot.SlotIndex);
                else if (data.pointerDrag.TryGetComponent(out EquipmentSlotView equipSlot)) TryOfferEquipped(equipSlot.Slot);
            }

            public void OnPointerClick(PointerEventData data)
            {
                if (open != null && data.button == PointerEventData.InputButton.Right) open.ClearTarget();
            }
        }

        private void Build()
        {
            DungeonFloorSelectSettings look = DungeonFloorSelectSettings.Current;
            Canvas canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 60;
            CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600f, 900f);
            scaler.matchWidthOrHeight = 0f;
            gameObject.AddComponent<GraphicRaycaster>();
            RectTransform root = (RectTransform)transform;

            // 바깥은 막지 않는다 (옆의 인벤토리 창을 그대로 쓴다)
            window = Rect("Window", root);
            window.anchorMin = window.anchorMax = new Vector2(0f, 0.5f);
            window.pivot = new Vector2(0.5f, 0.5f);
            window.anchoredPosition = ReforgeRestPosition;
            window.sizeDelta = new Vector2(Width, Height);
            Frame(window.gameObject, look != null ? look.windowFrame : null, new Color(0.086f, 0.078f, 0.176f, 0.98f), look);

            Text title = NewText("Title", window, 24, TextAnchor.MiddleCenter, Cream);
            title.text = "Reforge Equipment";
            title.fontStyle = FontStyle.Bold;
            Place(title.rectTransform, 0f, -28f, Width - 60f, 32f);
            Outline(title.gameObject);
            Text subtitle = NewText("Subtitle", window, 12, TextAnchor.MiddleCenter, Faded);
            subtitle.text = "Drag equipment here, or right-click it in your inventory.";
            subtitle.horizontalOverflow = HorizontalWrapMode.Wrap;
            Place(subtitle.rectTransform, 0f, -58f, Width - 40f, 32f);

            RectTransform close = Rect("Close", window);
            close.anchorMin = close.anchorMax = close.pivot = new Vector2(1f, 1f);
            close.sizeDelta = new Vector2(30f, 30f);
            close.anchoredPosition = new Vector2(-12f, -12f);
            Image closeImage = Frame(close.gameObject, look != null ? look.bannerFrame : null, Slate, look);
            Button closeButton = close.gameObject.AddComponent<Button>();
            closeButton.targetGraphic = closeImage;
            closeButton.onClick.AddListener(Close);
            Text x = NewText("X", close, 16, TextAnchor.MiddleCenter, Paper);
            x.text = "X";
            Stretch(x.rectTransform, 0f);

            // 모루: 뒤에 불빛, 위에 장비 칸이 올라간다
            Sprite glowSprite = Resources.Load<Sprite>("ReforgeGlow");
            if (glowSprite != null)
            {
                RectTransform glowRect = Rect("Forge Glow", window);
                Place(glowRect, 0f, -290f, 360f, 300f);
                glow = glowRect.gameObject.AddComponent<Image>();
                glow.sprite = glowSprite;
                glow.raycastTarget = false;
            }
            Sprite anvilSprite = Resources.Load<Sprite>("ReforgeAnvil");
            if (anvilSprite != null)
            {
                RectTransform anvilRect = Rect("Anvil", window);
                // 100x66 그림. 장비 칸(바닥 -212) 아래에 겹치지 않게 놓는다
                Place(anvilRect, -21f, -320f, 100f * 3f, 66f * 3f);
                Image anvil = anvilRect.gameObject.AddComponent<Image>();
                anvil.sprite = anvilSprite;
                anvil.raycastTarget = false;
            }

            // 모루 위 장비 칸
            RectTransform slot = Rect("Item Slot", window);
            Place(slot, 0f, -170f, 84f, 84f);
            Frame(slot.gameObject, look != null ? look.bannerFrame : null, Slate, look);
            slot.gameObject.AddComponent<DropSlot>();
            RectTransform iconRect = Rect("Icon", slot);
            Stretch(iconRect, 16f);
            iconRect.offsetMin = new Vector2(16f, 20f);
            slotIcon = iconRect.gameObject.AddComponent<Image>();
            slotIcon.preserveAspect = true;
            slotIcon.raycastTarget = false;
            slotIcon.enabled = false;
            slotHint = NewText("Hint", slot, 26, TextAnchor.MiddleCenter, Faded);
            slotHint.text = "+";
            Stretch(slotHint.rectTransform, 0f);

            sparkLayer = Rect("Sparks", window);
            Stretch(sparkLayer, 0f);

            nameText = NewText("Name", window, 17, TextAnchor.MiddleCenter, Paper);
            nameText.fontStyle = FontStyle.Bold;
            nameText.horizontalOverflow = HorizontalWrapMode.Wrap;
            Place(nameText.rectTransform, 0f, -440f, Width - 40f, 26f);

            statsText = NewText("Stats", window, 16, TextAnchor.UpperCenter, Green);
            statsText.lineSpacing = 1.15f;
            statsText.supportRichText = true;
            Place(statsText.rectTransform, 0f, -491f, Width - 40f, 66f);
            resultText = NewText("Before", window, 12, TextAnchor.UpperCenter, Faded);
            resultText.supportRichText = true;
            Place(resultText.rectTransform, 0f, -561f, Width - 40f, 64f);

            costText = NewText("Cost", window, 16, TextAnchor.MiddleCenter, Cream);
            Place(costText.rectTransform, 0f, -608f, Width - 40f, 22f);
            goldText = NewText("Gold", window, 13, TextAnchor.MiddleCenter, Faded);
            Place(goldText.rectTransform, 0f, -632f, Width - 40f, 20f);

            RectTransform buttonRect = Rect("Reforge", window);
            Place(buttonRect, 0f, -676f, 240f, 46f);
            Image buttonImage = Frame(buttonRect.gameObject, look != null ? look.bannerFrame : null, Slate, look);
            reforgeButton = buttonRect.gameObject.AddComponent<Button>();
            reforgeButton.targetGraphic = buttonImage;
            if (look != null && look.bannerFrame != null)
            {
                reforgeButton.transition = Selectable.Transition.SpriteSwap;
                SpriteState state = reforgeButton.spriteState;
                state.highlightedSprite = look.bannerHoverFrame;
                state.pressedSprite = look.bannerPressedFrame != null ? look.bannerPressedFrame : look.bannerHoverFrame;
                reforgeButton.spriteState = state;
            }
            reforgeButton.onClick.AddListener(Reforge);
            reforgeLabel = NewText("Label", buttonRect, 16, TextAnchor.MiddleCenter, Cream);
            reforgeLabel.fontStyle = FontStyle.Bold;
            reforgeLabel.alignment = TextAnchor.MiddleCenter;
            // 긴 번역(러시아어 등)도 한 줄로: 줄바꿈 대신 글자를 줄인다
            reforgeLabel.horizontalOverflow = HorizontalWrapMode.Wrap;
            reforgeLabel.verticalOverflow = VerticalWrapMode.Truncate;
            reforgeLabel.resizeTextForBestFit = true;
            reforgeLabel.resizeTextMinSize = 10;
            reforgeLabel.resizeTextMaxSize = 16;
            Stretch(reforgeLabel.rectTransform, 0f);
            // 높이를 한 줄만 들어가게 잡아서 두 줄로 넘어가지 않게 한다
            reforgeLabel.rectTransform.offsetMin = new Vector2(14f, 13f);
            reforgeLabel.rectTransform.offsetMax = new Vector2(-14f, -13f);
            reforgeLabel.rectTransform.offsetMin = new Vector2(0f, 6f);
        }

        // ----- 작은 도구 -----

        private static Image Frame(GameObject go, Sprite sprite, Color fallback, DungeonFloorSelectSettings look)
        {
            Image image = go.AddComponent<Image>();
            if (sprite != null)
            {
                image.sprite = sprite;
                image.type = Image.Type.Sliced;
                image.pixelsPerUnitMultiplier = look != null ? look.framePixelMultiplier : 0.5f;
                image.color = Color.white;
            }
            else image.color = fallback;
            return image;
        }

        private static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        private static void Stretch(RectTransform rect, float inset)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = new Vector2(inset, inset);
            rect.offsetMax = new Vector2(-inset, -inset);
        }

        private static void Place(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
        }

        private static void TopLeft(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
        }

        // 글꼴은 기본 글꼴로 두고, UITextLocalizer가 게임 UI 글꼴(한글)로 바꾸고 번역한다
        private static Text NewText(string name, Transform parent, int size, TextAnchor anchor, Color color)
        {
            RectTransform rect = Rect(name, parent);
            Text text = rect.gameObject.AddComponent<Text>();
            text.font = UIFontTheme.BuiltinFont;
            text.fontSize = size;
            text.alignment = anchor;
            text.color = color;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        private static void Outline(GameObject go)
        {
            UnityEngine.UI.Outline outline = go.AddComponent<UnityEngine.UI.Outline>();
            outline.effectColor = Ink;
            outline.effectDistance = new Vector2(1f, -1f);
        }
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Abyss.UI
{
    // Builds pause submenu visuals with the same measurements and art as MainMenuSceneBuilder.
    public static class PauseMenuViewFactory
    {
        internal struct Theme
        {
            public Sprite frame, sliderTrack;
            public Sprite[] sliderThumbs, toggles;
        }

        [Serializable]
        public struct SettingsView
        {
            public GameObject panel;
            public Slider master, music, sfx;
            public Text masterValue, musicValue, sfxValue;
            public Toggle fullscreen, vsync;
            public Button back;
        }

        // 저장 슬롯 창. ESC 메뉴의 SAVE GAME(저장 모드)와 ESC 메뉴·게임 오버의 LOAD GAME(불러오기 모드)이 같이 쓴다.
        [Serializable]
        public struct LoadView
        {
            public GameObject panel;
            public Text title;
            public Button[] slots;
            public Text[] details;
            [Tooltip("슬롯 버튼마다 붙은 맵 아이콘·이름·날짜 표시. 비어 있으면 details 글자만 쓴다")]
            public SaveSlotView[] slotViews;
            public Text hint;
            public Button back;
            [Header("Overwrite confirmation")]
            public GameObject confirmPanel;
            public Text confirmText;
            public Button confirmButton;
            public Button cancelButton;
        }


        private static readonly Color Peach = new Color(.92f, .81f, .70f);
        private static readonly Color Blue = new Color(.32f, .36f, .60f);
        private static readonly Color Muted = new Color(.55f, .58f, .76f);

        // ABYSS V23 S5: keep both prefab and generated settings centered on the actual canvas.
        internal static void PrepareSettingsPanel(GameObject panel, Toggle legacyVSync)
        {
            if (panel == null) return;
            // Serialized references remain valid, but obsolete settings rows are never displayed.
            if (legacyVSync != null && legacyVSync.transform.IsChildOf(panel.transform))
                legacyVSync.gameObject.SetActive(false);
            foreach (Transform child in panel.GetComponentsInChildren<Transform>(true))
            {
                if (child != panel.transform && IsVSyncLabel(child.name))
                    child.gameObject.SetActive(false);
            }
            foreach (Text label in panel.GetComponentsInChildren<Text>(true))
                if (label.transform != panel.transform && IsVSyncLabel(label.text))
                    label.gameObject.SetActive(false);

            if (panel.transform is not RectTransform rect) return;
            Canvas canvas = rect.GetComponentInParent<Canvas>(true);
            if (canvas == null || canvas.rootCanvas.transform is not RectTransform canvasRect) return;
            Canvas.ForceUpdateCanvases();
            Vector3 panelCenter = canvasRect.InverseTransformPoint(rect.TransformPoint(rect.rect.center));
            Vector3 canvasCenter = canvasRect.rect.center;
            Vector3 delta = canvasCenter - panelCenter;
            delta.z = 0f;
            rect.position += canvasRect.TransformVector(delta);
        }

        private static bool IsVSyncLabel(string value)
        {
            if (string.IsNullOrEmpty(value)) return false;
            string key = value.Replace(" ", "").Replace("-", "").Replace("_", "");
            return string.Equals(key, "vsync", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(key, "vsyncrow", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(key, "vsynctoggle", StringComparison.OrdinalIgnoreCase);
        }

        internal static SettingsView CreateSettings(Transform parent, Button style, Theme theme, UnityEngine.Events.UnityAction onBack)
        {
            var view = new SettingsView { panel = CreatePanel("Settings Panel", parent, theme.frame, Vector2.zero, new Vector2(680, 420)) };
            GetStyle(style, out var font, out var color);
            AddTitle(view.panel.transform, font, "SETTINGS", 168f);
            view.master = AddSlider(view.panel.transform, font, color, theme, "MASTER VOLUME", 110, out view.masterValue);
            view.music = AddSlider(view.panel.transform, font, color, theme, "MUSIC VOLUME", 58, out view.musicValue);
            view.sfx = AddSlider(view.panel.transform, font, color, theme, "SOUND EFFECTS", 6, out view.sfxValue);
            view.fullscreen = AddToggle(view.panel.transform, font, color, theme, "FULLSCREEN", -46);
            // VSync is managed by the existing saved graphics preference; no settings row.
            view.back = AddButton(style, view.panel.transform, "BACK", new Vector2(0, -160), new Vector2(220, 52), onBack);
            view.panel.SetActive(false);
            return view;
        }

        internal static LoadView CreateLoad(Transform parent, Button style, Theme theme, UnityEngine.Events.UnityAction onBack, Action<int> onLoad)
        {
            var view = new LoadView
            {
                panel = CreatePanel("Load Panel", parent, theme.frame, new Vector2(0, -82), new Vector2(580, 392)),
                slots = new Button[SaveSlots.SlotCount], details = new Text[SaveSlots.SlotCount]
            };
            GetStyle(style, out var font, out _);
            AddTitle(view.panel.transform, font, "LOAD GAME", 154f);
            view.hint = AddText("Hint", view.panel.transform, font, Muted, "", 15, new Vector2(0, 112), new Vector2(500, 26), TextAnchor.MiddleCenter);
            for (int i = 0; i < view.slots.Length; i++)
            {
                int slot = i;
                view.slots[i] = AddButton(style, view.panel.transform, "SLOT " + (i + 1), new Vector2(0, 52 - i * 64), new Vector2(480, 56), () => onLoad(slot), TextAnchor.MiddleLeft);
                view.details[i] = AddText("Detail", view.slots[i].transform, font, Muted, "EMPTY", 18, Vector2.zero, new Vector2(424, 54), TextAnchor.MiddleRight);
            }
            view.back = AddButton(style, view.panel.transform, "BACK", new Vector2(0, -150), new Vector2(220, 52), onBack);
            view.panel.SetActive(false);
            return view;
        }

        private static GameObject CreatePanel(string name, Transform parent, Sprite sprite, Vector2 position, Vector2 size)
        {
            var panel = Create(name, parent, typeof(Image), typeof(CanvasGroup));
            Place(panel.GetComponent<RectTransform>(), position, size);
            var image = panel.GetComponent<Image>();
            image.sprite = sprite;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 1f / 3f;
            image.color = sprite != null ? Color.white : new Color(.04f, .025f, .08f, .98f);
            return panel;
        }

        private static void AddTitle(Transform parent, Font font, string title, float y)
        {
            AddText("Title", parent, font, Peach, title, 28, new Vector2(0, y), new Vector2(500, 40), TextAnchor.MiddleCenter);
            var divider = Create("Divider", parent, typeof(Image));
            Place(divider.GetComponent<RectTransform>(), new Vector2(0, y - 26), new Vector2(180, 3));
            divider.GetComponent<Image>().color = Blue;
        }

        private static Slider AddSlider(Transform parent, Font font, Color color, Theme theme, string label, float y, out Text value)
        {
            var row = Create(label + " Row", parent);
            Place(row.GetComponent<RectTransform>(), new Vector2(0, y), new Vector2(540, 46));
            var labelText = AddText("Label", row.transform, font, color, label, 20, new Vector2(-126, 0), new Vector2(252, 46), TextAnchor.MiddleLeft);
            value = AddText("Value", row.transform, font, color, "0%", 20, new Vector2(222, 0), new Vector2(70, 32), TextAnchor.MiddleRight);

            var sliderObject = Create("Slider", row.transform, typeof(Image), typeof(Slider));
            Place(sliderObject.GetComponent<RectTransform>(), new Vector2(70, 0), new Vector2(230, 30));
            var track = sliderObject.GetComponent<Image>();
            track.sprite = theme.sliderTrack;
            track.type = Image.Type.Sliced;
            track.pixelsPerUnitMultiplier = .5f;
            track.color = theme.sliderTrack != null ? Color.white : new Color(.13f, .09f, .23f);

            var fillArea = Create("Fill Area", sliderObject.transform);
            var fillAreaRect = fillArea.GetComponent<RectTransform>();
            fillAreaRect.anchorMin = new Vector2(0, .5f);
            fillAreaRect.anchorMax = new Vector2(1, .5f);
            fillAreaRect.sizeDelta = new Vector2(-20, 6);
            var fill = Create("Fill", fillArea.transform, typeof(Image));
            Stretch(fill.GetComponent<RectTransform>());
            fill.GetComponent<Image>().color = Peach;

            var handleArea = Create("Handle Area", sliderObject.transform);
            Stretch(handleArea.GetComponent<RectTransform>(), 10, 10);
            var handle = Create("Handle", handleArea.transform, typeof(Image));
            Place(handle.GetComponent<RectTransform>(), Vector2.zero, new Vector2(48, 48));
            var handleImage = handle.GetComponent<Image>();
            handleImage.sprite = At(theme.sliderThumbs, 2);

            var slider = sliderObject.GetComponent<Slider>();
            slider.minValue = 0; slider.maxValue = 1;
            slider.fillRect = fill.GetComponent<RectTransform>();
            slider.handleRect = handle.GetComponent<RectTransform>();
            slider.targetGraphic = handleImage;
            var selectedThumb = At(theme.sliderThumbs, 3);
            slider.spriteState = new SpriteState { highlightedSprite = selectedThumb, selectedSprite = selectedThumb, pressedSprite = selectedThumb };
            var selectable = sliderObject.AddComponent<MainMenuSelectable>();
            selectable.labels = new[] { labelText, value };
            selectable.cursorTarget = row.GetComponent<RectTransform>();
            return slider;
        }

        private static Toggle AddToggle(Transform parent, Font font, Color color, Theme theme, string label, float y)
        {
            var row = Create(label + " Row", parent, typeof(Image), typeof(Toggle));
            Place(row.GetComponent<RectTransform>(), new Vector2(0, y), new Vector2(540, 46));
            row.GetComponent<Image>().color = Color.clear;
            var labelText = AddText("Label", row.transform, font, color, label, 20, new Vector2(-126, 0), new Vector2(252, 46), TextAnchor.MiddleLeft);
            var box = Create("Box", row.transform, typeof(Image));
            Place(box.GetComponent<RectTransform>(), new Vector2(240, 0), new Vector2(42, 42));
            var boxImage = box.GetComponent<Image>();
            boxImage.sprite = At(theme.toggles, 1);
            var check = Create("Checkmark", box.transform, typeof(Image));
            Stretch(check.GetComponent<RectTransform>());
            var checkImage = check.GetComponent<Image>();
            checkImage.sprite = At(theme.toggles, 0);
            var toggle = row.GetComponent<Toggle>();
            toggle.targetGraphic = boxImage;
            toggle.graphic = checkImage;
            row.AddComponent<MainMenuSelectable>().labels = new[] { labelText };
            return toggle;
        }

        private static Button AddButton(Button source, Transform parent, string label, Vector2 position, Vector2 size, UnityEngine.Events.UnityAction action, TextAnchor alignment = TextAnchor.MiddleCenter)
        {
            var button = UnityEngine.Object.Instantiate(source, parent);
            button.name = label;
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener(action);
            Place(button.GetComponent<RectTransform>(), position, size);
            var text = button.GetComponentInChildren<Text>(true);
            if (text != null) { text.text = label; text.alignment = alignment; }
            return button;
        }

        private static Text AddText(string name, Transform parent, Font font, Color color, string content, int size, Vector2 position, Vector2 dimensions, TextAnchor alignment)
        {
            var obj = Create(name, parent, typeof(Text));
            Place(obj.GetComponent<RectTransform>(), position, dimensions);
            var text = obj.GetComponent<Text>();
            text.font = font; text.color = color; text.text = content; text.fontSize = size;
            text.fontStyle = FontStyle.Bold; text.alignment = alignment;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            var shadow = obj.AddComponent<Shadow>();
            shadow.effectColor = new Color(.086f, .078f, .176f, .9f);
            shadow.effectDistance = new Vector2(2, -2);
            return text;
        }

        private static void GetStyle(Button source, out Font font, out Color color)
        {
            var text = source.GetComponentInChildren<Text>(true);
            font = text != null ? text.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            color = text != null ? text.color : Color.white;
        }

        private static Sprite At(Sprite[] sprites, int index) => sprites != null && index < sprites.Length ? sprites[index] : null;

        private static GameObject Create(string name, Transform parent, params Type[] components)
        {
            var types = new List<Type> { typeof(RectTransform), typeof(CanvasRenderer) };
            types.AddRange(components);
            var obj = new GameObject(name, types.ToArray());
            obj.transform.SetParent(parent, false);
            return obj;
        }

        internal static void Place(RectTransform rect, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        private static void Stretch(RectTransform rect, float horizontal = 0, float vertical = 0)
        {
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(horizontal, vertical);
            rect.offsetMax = new Vector2(-horizontal, -vertical);
        }
    }
}

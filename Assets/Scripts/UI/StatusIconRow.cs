using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Abyss.UI
{
    // 버프/디버프 아이콘 한 줄 (BossHealthDisplay, PlayerStatusIcons가 함께 쓴다).
    // 칸 하나 = 네모 테두리(버프 초록 / 디버프 빨강) + 아이콘 + 왼쪽 아래 남은 턴 숫자.
    // 마우스를 올리면 이름·효과·남은 턴을 작은 창(StatusTooltip)에 보여 준다.
    // 칸 오브젝트는 실행 중에 만들고 다시 쓴다. 값이 바뀐 칸만 글자를 고친다.
    public sealed class StatusIconRow
    {
        public enum Align { Left, Center, Right }

        private sealed class Slot
        {
            public RectTransform Rect;
            public Image Border;
            public Image Fill;
            public Image Icon;
            public Text Letter;
            public Text Turns;
            public StatusIconHover Hover;
            public UnitStatusId Id = (UnitStatusId)(-1);
            public bool Debuff;
            public bool Pending;
            public int ShownTurns = -1;
        }

        private readonly RectTransform parent;
        private readonly List<Slot> slots = new();
        private int shownCount = -1;

        public StatusIconLibrary Icons;
        public Align Alignment = Align.Left;
        public float Size = 34f;
        public float Spacing = 6f;
        public int TurnFontSize = 15;
        public Color BuffColor = new Color(0.36f, 0.85f, 0.55f, 1f);
        public Color DebuffColor = new Color(0.95f, 0.32f, 0.32f, 1f);
        public Color SlotBackground = new Color(0.06f, 0.06f, 0.09f, 0.92f);

        public StatusIconRow(RectTransform parent) => this.parent = parent;

        public float Width => shownCount <= 0 ? 0f : shownCount * Size + (shownCount - 1) * Spacing;

        public void Show(IReadOnlyList<UnitStatusEntry> entries)
        {
            int count = entries != null ? entries.Count : 0;
            while (slots.Count < count) slots.Add(CreateSlot(slots.Count));
            for (int i = 0; i < slots.Count; i++)
            {
                Slot slot = slots[i];
                bool on = i < count;
                if (slot.Rect.gameObject.activeSelf != on) slot.Rect.gameObject.SetActive(on);
                if (on) Apply(slot, entries[i]);
            }
            if (count != shownCount) { shownCount = count; Layout(); }
        }

        public void Clear() => Show(null);

        private void Apply(Slot slot, UnitStatusEntry entry)
        {
            slot.Hover.Entry = entry;
            if (slot.Id != entry.Id || slot.Debuff != entry.IsDebuff || slot.Pending != entry.Pending)
            {
                slot.Id = entry.Id;
                slot.Debuff = entry.IsDebuff;
                slot.Pending = entry.Pending;
                Color border = entry.IsDebuff ? DebuffColor : BuffColor;
                slot.Border.color = border;
                slot.Fill.color = Color.Lerp(SlotBackground, border, 0.18f);
                Sprite sprite = Icons != null ? Icons.Get(entry.Id) : null;
                slot.Icon.sprite = sprite;
                slot.Icon.enabled = sprite != null;
                // 준비 중(아직 효과 없음)이면 아이콘과 테두리를 흐리게 그린다
                slot.Icon.color = new Color(1f, 1f, 1f, entry.Pending ? 0.4f : 1f);
                if (entry.Pending) slot.Border.color = new Color(border.r, border.g, border.b, 0.45f);
                slot.Letter.text = sprite == null && !string.IsNullOrEmpty(entry.Name) ? entry.Name.Substring(0, 1) : "";
            }
            string counter = entry.CounterText ?? (entry.Turns > 0 ? entry.Turns.ToString() : "");
            if (slot.Turns.text != counter) slot.Turns.text = counter;
            slot.ShownTurns = entry.Turns;
        }

        private void Layout()
        {
            float start = Alignment == Align.Right ? -Width : Alignment == Align.Center ? -Width * 0.5f : 0f;
            for (int i = 0; i < shownCount; i++)
            {
                RectTransform rect = slots[i].Rect;
                rect.anchorMin = rect.anchorMax = new Vector2(Alignment == Align.Right ? 1f : Alignment == Align.Center ? 0.5f : 0f, 1f);
                rect.pivot = new Vector2(0f, 1f);
                rect.sizeDelta = new Vector2(Size, Size);
                rect.anchoredPosition = new Vector2(start + i * (Size + Spacing), 0f);
            }
        }

        private Slot CreateSlot(int index)
        {
            var slot = new Slot();
            slot.Rect = NewRect("Status " + (index + 1), parent);
            slot.Border = slot.Rect.gameObject.AddComponent<Image>();
            slot.Border.raycastTarget = true; // 마우스 올림을 받는 칸

            RectTransform fill = NewRect("Fill", slot.Rect);
            Stretch(fill, 2f);
            slot.Fill = fill.gameObject.AddComponent<Image>();
            slot.Fill.raycastTarget = false;

            RectTransform icon = NewRect("Icon", slot.Rect);
            Stretch(icon, 4f);
            slot.Icon = icon.gameObject.AddComponent<Image>();
            slot.Icon.preserveAspect = true;
            slot.Icon.raycastTarget = false;

            slot.Letter = NewText("Letter", slot.Rect, Mathf.RoundToInt(Size * 0.5f), TextAnchor.MiddleCenter);
            Stretch(slot.Letter.rectTransform, 0f);

            // 남은 턴: 왼쪽 아래, 검은 외곽선
            slot.Turns = NewText("Turns", slot.Rect, TurnFontSize, TextAnchor.LowerLeft);
            Stretch(slot.Turns.rectTransform, 0f);
            slot.Turns.rectTransform.offsetMin = new Vector2(3f, 0f);
            slot.Turns.fontStyle = FontStyle.Bold;
            var outline = slot.Turns.gameObject.AddComponent<Outline>();
            outline.effectColor = Color.black;
            outline.effectDistance = new Vector2(1.5f, -1.5f);

            slot.Hover = slot.Rect.gameObject.AddComponent<StatusIconHover>();
            slot.Hover.Row = this;
            return slot;
        }

        internal static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            return rect;
        }

        internal static void Stretch(RectTransform rect, float inset)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = new Vector2(inset, inset);
            rect.offsetMax = new Vector2(-inset, -inset);
        }

        // 글꼴은 처음에 기본 글꼴로 두고, UITextLocalizer가 게임 UI 글꼴(한글 지원)로 바꾸고 번역한다.
        internal static Text NewText(string name, Transform parent, int size, TextAnchor anchor)
        {
            RectTransform rect = NewRect(name, parent);
            var text = rect.gameObject.AddComponent<Text>();
            text.font = UIFontTheme.BuiltinFont;
            text.fontSize = size;
            text.alignment = anchor;
            text.color = Color.white;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }
    }

    // 상태 아이콘 툴팁. 캔버스 맨 위에 하나만 만들어 같이 쓴다. 화면 위쪽 아이콘이면 아래에, 아래쪽 아이콘이면 위에 뜬다.
    public static class StatusTooltip
    {
        private static RectTransform panel;
        private static Text title, detail, turns;
        private static Object owner;

        public static void Show(Object who, RectTransform anchor, UnitStatusEntry entry, StatusIconRow row)
        {
            Canvas canvas = anchor.GetComponentInParent<Canvas>();
            if (canvas == null) return;
            canvas = canvas.rootCanvas;
            if (panel == null || panel.parent != canvas.transform) Build((RectTransform)canvas.transform);
            owner = who;

            title.text = entry.Name;
            title.color = entry.IsDebuff ? row.DebuffColor : row.BuffColor;
            detail.text = entry.Detail;
            turns.text = entry.Turns > 0 ? entry.Turns + " turns left" : "";
            turns.gameObject.SetActive(entry.Turns > 0);
            panel.gameObject.SetActive(true);
            panel.SetAsLastSibling();

            // 아이콘의 위/아래 가운데를 캔버스 좌표로 바꿔 붙인다
            var corners = new Vector3[4];
            anchor.GetWorldCorners(corners);
            var root = (RectTransform)panel.parent;
            Vector3 bottom = root.InverseTransformPoint((corners[0] + corners[3]) * 0.5f);
            Vector3 top = root.InverseTransformPoint((corners[1] + corners[2]) * 0.5f);
            bool below = top.y > 0f; // 캔버스 가운데보다 위면 아래쪽에 띄운다
            panel.pivot = new Vector2(0.5f, below ? 1f : 0f);
            Vector2 position = below ? (Vector2)bottom + new Vector2(0f, -8f) : (Vector2)top + new Vector2(0f, 8f);

            // 화면 밖으로 나가지 않게 좌우를 맞춘다
            LayoutRebuilder.ForceRebuildLayoutImmediate(panel);
            float half = panel.rect.width * 0.5f, limit = root.rect.width * 0.5f - 8f;
            position.x = Mathf.Clamp(position.x, -limit + half, limit - half);
            panel.anchoredPosition = position;
        }

        public static void Hide(Object who)
        {
            if (panel == null || owner != who) return;
            panel.gameObject.SetActive(false);
            owner = null;
        }

        private static void Build(RectTransform canvas)
        {
            if (panel != null) Object.Destroy(panel.gameObject);
            panel = StatusIconRow.NewRect("Status Tooltip", canvas);
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f);
            var background = panel.gameObject.AddComponent<Image>();
            background.color = new Color(0.04f, 0.04f, 0.06f, 0.94f);
            background.raycastTarget = false;
            var outline = panel.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(1f, 1f, 1f, 0.25f);
            var layout = panel.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(12, 12, 8, 8);
            layout.spacing = 2f;
            layout.childAlignment = TextAnchor.UpperLeft;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            var fitter = panel.gameObject.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            title = Line("Name", 17, FontStyle.Bold);
            detail = Line("Detail", 14, FontStyle.Normal);
            turns = Line("Turns", 14, FontStyle.Normal);
            turns.color = new Color(1f, 0.86f, 0.5f);
            panel.gameObject.SetActive(false);
        }

        private static Text Line(string name, int size, FontStyle style)
        {
            Text text = StatusIconRow.NewText(name, panel, size, TextAnchor.UpperLeft);
            text.fontStyle = style;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            return text;
        }
    }
}

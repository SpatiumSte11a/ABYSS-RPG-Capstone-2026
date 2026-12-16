using System;
using System.Collections.Generic;
using Abyss;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Abyss.UI
{
    // Retains the existing prefab, font, portrait, keyboard controls and input lock.
    public sealed class DialogueBox : MonoBehaviour
    {
        public readonly struct Option
        {
            public readonly string Label;
            public readonly Action OnChosen;
            public Option(string label, Action onChosen) { Label = label; OnChosen = onChosen; }
        }
        [SerializeField] private GameObject panel;
        [SerializeField] private Image portrait;
        [SerializeField] private Text speakerText;
        [SerializeField] private Text bodyText;
        [SerializeField] private Button[] optionButtons;
        public bool IsOpen => panel != null && panel.activeSelf;
        private int shownFrame = -1;
        public static int LastClosedFrame { get; private set; } = -1;
        private bool warnedLayout;
        private int bodyBaseFontSize;
        private LocalizationSettings localizationSettings;

        private void Update()
        {
            if (!IsOpen || Time.frameCount <= shownFrame || Keyboard.current == null) return;
            Keyboard keyboard = Keyboard.current;
            if (!keyboard.eKey.wasPressedThisFrame && !keyboard.enterKey.wasPressedThisFrame &&
                !keyboard.numpadEnterKey.wasPressedThisFrame) return;
            foreach (Button button in optionButtons)
            {
                if (button == null || !button.gameObject.activeInHierarchy || !button.interactable) continue;
                shownFrame = Time.frameCount;
                button.onClick.Invoke();
                return;
            }
        }
        private void Awake()
        {
            bodyBaseFontSize = bodyText.fontSize;
            localizationSettings = Resources.Load<LocalizationSettings>(LocalizationSettings.ResourcePath);
            // The clone is created before the scene localization scan, so it has the same original font size.
            EnsureSlots(4);
            panel.SetActive(false);
        }

        public void Show(string speaker, Sprite face, string text, PlayerController player, params Option[] options)
        {
            bool wasOpen = panel.activeSelf;
            if (!wasOpen) AbyssHUD.Active?.CloseWindows();
            GameSfx.PlayUi(wasOpen ? SfxId.UiMove : SfxId.WindowOpen);
            speakerText.text = speaker;
            portrait.sprite = face;
            portrait.enabled = face != null;
            panel.SetActive(true);
            PlayerInputLock.Lock(player);
            Canvas.ForceUpdateCanvases();
            // Measure the actual language's text, not the English source length.
            string translated = Localization.Translate(text ?? "");
            List<string> pages = Paginate(translated);
            // Retain the original localization key whenever there is no need to split it.
            if (pages.Count == 1) pages[0] = text ?? "";
            ShowPage(pages, 0, options ?? Array.Empty<Option>());
        }
        private void ShowPage(List<string> pages, int index, Option[] finalOptions)
        {
            bodyText.text = pages[index];
            Option[] options = index == pages.Count - 1 ? finalOptions : new[]
            {
                new Option("Next", () =>
                {
                    GameSfx.PlayUi(SfxId.UiMove);
                    ShowPage(pages, index + 1, finalOptions);
                })
            };
            EnsureSlots(options.Length);
            int count = Mathf.Min(optionButtons.Length, options.Length);
            for (int i = 0; i < optionButtons.Length; i++)
            {
                Button button = optionButtons[i];
                if (button == null) continue;
                bool used = i < count;
                button.gameObject.SetActive(used);
                button.onClick.RemoveAllListeners();
                if (!used) continue;
                Option option = options[i];
                Text label = button.GetComponentInChildren<Text>(true);
                if (label != null) label.text = ButtonSource(option.Label);
                button.onClick.AddListener(() => option.OnChosen?.Invoke());
            }
            LayoutOptions(count);
            shownFrame = Time.frameCount;
        }
        private void EnsureSlots(int count)
        {
            if (optionButtons == null || optionButtons.Length == 0 || optionButtons[0] == null) return;
            if (count <= optionButtons.Length) return;
            int old = optionButtons.Length;
            Array.Resize(ref optionButtons, count);
            for (int i = old; i < count; i++)
            {
                Button copy = Instantiate(optionButtons[0], optionButtons[0].transform.parent, false);
                copy.name = "Option " + (i + 1);
                copy.onClick = new Button.ButtonClickedEvent();
                copy.gameObject.SetActive(false);
                optionButtons[i] = copy;
            }
        }
        private void LayoutOptions(int count)
        {
            if (count == 0 || !(optionButtons[0].transform.parent is RectTransform row)) return;
            float available = row.rect.width;
            if (available < 1) available = 640f;
            const float gap = 10f;
            float total = 0f;
            float[] widths = new float[count];
            for (int i = 0; i < count; i++)
            {
                Text label = optionButtons[i].GetComponentInChildren<Text>(true);
                float preferred = 0;
                if (label != null)
                {
                    var settings = label.GetGenerationSettings(Vector2.zero);
                    settings.horizontalOverflow = HorizontalWrapMode.Overflow;
                    settings.resizeTextForBestFit = false;
                    preferred = new TextGenerator().GetPreferredWidth(Localization.Translate(label.text), settings) / Mathf.Max(.001f, label.pixelsPerUnit);
                }
                widths[i] = Mathf.Max(count <= 3 ? 200f : 94f, preferred + 24f);
                total += widths[i];
            }
            float usable = available - gap * (count - 1);
            if (total > usable)
            {
                // Preserve the font face and use the available width proportionally.
                // The existing global localization fitter remains in charge of font sizing.
                for (int i = 0; i < count; i++) widths[i] *= usable / total;
                total = usable;
            }
            else if (count >= 4)
            {
                float extra = (usable - total) / count;
                for (int i = 0; i < count; i++) widths[i] += extra;
                total = usable;
            }
            float x = -(total + gap * (count - 1));
            for (int i = 0; i < count; i++)
            {
                RectTransform rt = (RectTransform)optionButtons[i].transform;
                rt.anchorMin = rt.anchorMax = new Vector2(1f, .5f);
                rt.pivot = new Vector2(1f, .5f);
                rt.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, widths[i]);
                x += widths[i];
                rt.anchoredPosition = new Vector2(x, 0f);
                x += gap;
            }
        }
        private static string ButtonSource(string label)
        {
            // The jester has its own already-localized close label.
            return label == "Завершить разговор" ? "Уйти" : label;
        }
        private List<string> Paginate(string value)
        {
            var result = new List<string>();
            if (string.IsNullOrEmpty(value)) { result.Add(""); return result; }
            float width = bodyText.rectTransform.rect.width;
            float height = bodyText.rectTransform.rect.height;
            if (width <= 1f || height <= 1f || bodyText.font == null)
            {
                if (!warnedLayout) { warnedLayout = true; Debug.LogWarning("[Dialogue] Text bounds are not ready; keeping the complete text.", this); }
                result.Add(value);
                return result;
            }
            var generator = new TextGenerator();
            var settings = bodyText.GetGenerationSettings(new Vector2(width, height));
            settings.verticalOverflow = VerticalWrapMode.Overflow;
            settings.horizontalOverflow = HorizontalWrapMode.Wrap;
            settings.resizeTextForBestFit = false;
            if (localizationSettings != null && localizationSettings.uiFont != null)
                settings.fontSize = Mathf.Max(1, Mathf.RoundToInt(bodyBaseFontSize * localizationSettings.fontSizeScale));
            else settings.fontSize = bodyBaseFontSize;
            float scale = Mathf.Max(.001f, bodyText.pixelsPerUnit);
            bool Fits(string s) => generator.GetPreferredHeight(s, settings) / scale <= height + .01f;
            // Rich text is deliberately kept intact rather than splitting markup.
            if (Fits(value) || (bodyText.supportRichText && value.IndexOf('<') >= 0))
            { result.Add(value); return result; }
            string rest = value;
            while (rest.Length > 0)
            {
                if (Fits(rest)) { result.Add(rest); break; }
                int lo = 1, hi = rest.Length, best = 0;
                while (lo <= hi)
                {
                    int mid = (lo + hi) / 2;
                    if (Fits(rest.Substring(0, mid))) { best = mid; lo = mid + 1; }
                    else hi = mid - 1;
                }
                if (best == 0) { result.Add(rest); break; }
                int cut = best;
                for (int i = best - 1; i > 0; i--)
                    if (char.IsWhiteSpace(rest[i])) { cut = i + 1; break; }
                if (cut < rest.Length && char.IsHighSurrogate(rest[cut - 1])) cut--;
                if (cut <= 0) { result.Add(rest); break; }
                result.Add(rest.Substring(0, cut).TrimEnd());
                rest = rest.Substring(cut).TrimStart();
            }
            return result;
        }
        public void Close()
        {
            if (panel.activeSelf)
            {
                GameSfx.PlayUi(SfxId.WindowClose);
                LastClosedFrame = Time.frameCount;
            }
            panel.SetActive(false);
            PlayerInputLock.Unlock();
        }
        private void OnDisable() { if (IsOpen) PlayerInputLock.Unlock(); }
    }
}

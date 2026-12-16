
using System.Collections.Generic;
using System.Reflection;
using Abyss.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Abyss
{
    // 게임 내내 살아 있는 번역기 (씬에 놓지 않는다. 게임 시작 전에 스스로 만들어진다).
    // 화면의 모든 UI Text를 찾아서:
    //  - 글꼴을 LocalizationSettings.uiFont(한글 지원)로 바꾸고
    //  - 다른 코드가 글을 바꾸면, 그려지기 직전에 지금 언어로 번역해서 보여 준다
    //  - 번역한 글이 글자 상자보다 길면 글자 크기를 줄여서 상자 안에 맞춘다 (LocalizationSettings의 Fit 항목)
    // 각 화면 코드(HUD, 상점, 퀘스트...)는 지금처럼 영어 글을 넣기만 하면 된다.
    // 번역하지 않을 글자(사용자가 입력한 이름, 언어 이름 등)에는 LocalizationIgnore를 붙인다.
    public sealed class UITextLocalizer : MonoBehaviour
    {
        private sealed class Entry
        {
            public string source;   // 코드가 마지막으로 넣은 원래 글 (영어)
            public string shown;    // 지금 화면에 보이는 글
            public int baseFontSize;
            public int baseMinSize;  // Best Fit 최소 크기 (원래 값)
            public float baseLineSpacing;
            public bool ignore;
            public Vector2 fitBox;   // 마지막으로 크기를 맞출 때의 글자 상자 크기
        }

        private static UITextLocalizer instance;

        private readonly Dictionary<Text, Entry> entries = new();
        private readonly List<Text> texts = new();
        private readonly List<Text> removed = new();
        private LocalizationSettings settings;
        private float nextScan;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Create()
        {
            var settings = Resources.Load<LocalizationSettings>(LocalizationSettings.ResourcePath);
            Localization.Load(settings);
            if (settings == null)
            {
                Debug.LogWarning("LocalizationSettings asset is missing from Assets/Resources. UI text will not be translated.");
                return;
            }

            var go = new GameObject("UI Text Localizer");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<UITextLocalizer>();
            instance.settings = settings;
            // preWillRenderCanvases는 UI가 글자 모양을 다시 만드는 처리(willRenderCanvases)보다 항상 먼저 불린다.
            // 그래서 바꾼 글이 같은 프레임에 바로 그려지고, 영어가 한 번이라도 보이지 않는다.
            Canvas.preWillRenderCanvases += instance.BeforeCanvasRender;
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
            Localization.Changed += ApplyAll;
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            Localization.Changed -= ApplyAll;
        }

        private void OnDestroy()
        {
            Canvas.preWillRenderCanvases -= BeforeCanvasRender;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Scan();

        private void Update()
        {
            if (Time.unscaledTime < nextScan) return;
            nextScan = Time.unscaledTime + settings.scanInterval;
            Scan();
        }

        // 씬의 모든 Text를 목록에 넣는다 (꺼진 창의 글자도 미리 넣어 둔다). 혹시 놓친 글자를 위한 예비 검사다
        private void Scan()
        {
            texts.Clear();
            texts.AddRange(FindObjectsByType<Text>(FindObjectsInactive.Include));
            foreach (Text text in texts)
                Register(text);
        }

        private void Register(Text text)
        {
            if (text == null || entries.ContainsKey(text)) return;
            // 게임 화면의 글자만 바꾼다. 프리팹 편집 화면(Prefab Mode)이나 프리팹 파일 자체의 글자를 바꾸면
            // 저장할 때 한국어·갈무리 글꼴·줄인 글자 크기가 프리팹에 그대로 굳어 버린다 (저장할수록 글자가 작아진다)
            if (!text.gameObject.scene.IsValid()) return;
#if UNITY_EDITOR
            if (UnityEditor.SceneManagement.EditorSceneManager.IsPreviewScene(text.gameObject.scene)) return;
#endif
            var entry = new Entry
            {
                baseFontSize = text.fontSize,
                baseMinSize = text.resizeTextMinSize,
                baseLineSpacing = text.lineSpacing,
                ignore = text.GetComponentInParent<LocalizationIgnore>(true) != null || IsInputText(text)
            };
            entries.Add(text, entry);
            ApplyFont(text, entry);
            Refresh(text, entry, true);
            Fit(text, entry);
        }

        // 이번 프레임에 다시 그려질 UI 목록(CanvasUpdateRegistry의 그래픽 재구성 대기열)에서
        // 처음 보는 Text를 바로 등록한다. 실행 중에 새로 만든 창·알림·목록 줄도 첫 프레임부터 한국어로 보인다.
        private static FieldInfo rebuildQueueField;
        private readonly List<Text> newTexts = new();

        private void RegisterQueuedTexts()
        {
            rebuildQueueField ??= typeof(CanvasUpdateRegistry).GetField("m_GraphicRebuildQueue", BindingFlags.NonPublic | BindingFlags.Instance);
            // IndexedSet은 foreach를 지원하지 않으므로(NotImplementedException) 번호로 읽는다
            if (rebuildQueueField?.GetValue(CanvasUpdateRegistry.instance) is not IList<ICanvasElement> queue) return;

            newTexts.Clear();
            for (int i = 0; i < queue.Count; i++)
                if (queue[i] is Text text && !entries.ContainsKey(text)) newTexts.Add(text);
            foreach (Text text in newTexts)
                Register(text);
        }

        // 그려지기 직전: 새 Text를 등록하고, 코드가 글을 바꾼 Text만 다시 번역한다 (같은 글이면 문자열 비교만 한다)
        private void BeforeCanvasRender()
        {
            RegisterQueuedTexts();
            removed.Clear();
            foreach (KeyValuePair<Text, Entry> pair in entries)
            {
                Text text = pair.Key;
                if (text == null) { removed.Add(text); continue; }
                if (!text.isActiveAndEnabled) continue;
                bool changed = Refresh(text, pair.Value, false);
                // 글이 바뀌었거나 창 크기가 바뀌어 글자 상자 크기가 달라졌으면 다시 맞춘다
                if (changed || text.rectTransform.rect.size != pair.Value.fitBox)
                    Fit(text, pair.Value);
            }
            foreach (Text text in removed) entries.Remove(text);
        }

        private void ApplyAll()
        {
            foreach (KeyValuePair<Text, Entry> pair in entries)
            {
                if (pair.Key == null) continue;
                Refresh(pair.Key, pair.Value, true);
                Fit(pair.Key, pair.Value);
            }
        }

        // 글을 다시 번역했으면 true
        private static bool Refresh(Text text, Entry entry, bool force)
        {
            string current = text.text;
            bool changedByCode = !ReferenceEquals(current, entry.shown) && current != entry.shown;
            if (!changedByCode && !force) return false;
            if (changedByCode) entry.source = current;

            string shown = entry.ignore ? entry.source : Localization.Translate(entry.source);
            entry.shown = shown;
            if (current != shown) text.text = shown;
            return true;
        }

        // 번역한 글이 상자보다 길면 글자를 줄인다. 영어이거나 번역하지 않은 글은 원래 크기로 둔다
        private void Fit(Text text, Entry entry)
        {
            entry.fitBox = text.rectTransform.rect.size;
            int fullSize = ScaledSize(entry.baseFontSize);
            int minSize = Mathf.Min(fullSize, Mathf.Max(settings.minFontSize, Mathf.RoundToInt(fullSize * settings.minFontScale)));
            // Scrollable descriptions grow vertically instead of shrinking per skill.
            var scroll = text.GetComponentInParent<ScrollRect>(true);
            bool scrollsVertically = scroll != null && scroll.vertical && scroll.content != null
                && text.transform.IsChildOf(scroll.content);
            bool translated = !scrollsVertically && settings.shrinkToFit
                && !entry.ignore
                && Localization.Language != GameLanguage.English
                && entry.shown != entry.source;

            // Best Fit을 켠 글은 Unity가 직접 줄이므로 최소 크기만 낮춰 준다
            if (text.resizeTextForBestFit)
            {
                text.resizeTextMinSize = translated ? Mathf.Min(entry.baseMinSize, minSize) : entry.baseMinSize;
                return;
            }

            bool fits = true;
            int size = translated ? TextFit.FindSize(text, entry.shown, entry.source, fullSize, minSize, out fits) : fullSize;
            if (text.fontSize != size) text.fontSize = size;
#if UNITY_EDITOR
            // 번역 점검 녹화 중이면, 가장 작게 줄여도 넘치는 글을 모은다 (에디터에서만)
            if (!fits && Localization.RecordMissing)
                OverflowTexts.Add(PathOf(text.transform) + " | " + entry.shown.Replace("\n", "\\n"));
#endif
        }

#if UNITY_EDITOR
        public static readonly HashSet<string> OverflowTexts = new();

        private static string PathOf(Transform transform)
        {
            string path = transform.name;
            for (Transform parent = transform.parent; parent != null; parent = parent.parent)
                path = parent.name + "/" + path;
            return path;
        }
#endif

        private int ScaledSize(int baseSize)
        {
            if (settings.uiFont == null) return baseSize;
            return Mathf.Max(1, Mathf.RoundToInt(baseSize * settings.fontSizeScale));
        }

        private void ApplyFont(Text text, Entry entry)
        {
            if (settings.uiFont == null) return;
            text.font = settings.uiFont;
            text.fontSize = ScaledSize(entry.baseFontSize);
            text.lineSpacing = entry.baseLineSpacing * settings.lineSpacingScale;
        }

        private static bool IsInputText(Text text)
        {
            InputField field = text.GetComponentInParent<InputField>(true);
            return field != null && field.textComponent == text;
        }
    }
}

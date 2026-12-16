using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Abyss.UI
{
    // 새 게임 시작 때 보여 주는 스토리 트레일러 (StoryTrailer 씬).
    // 큰 그림 + 아래 글자 한 장씩 넘긴다. 큰 줄기(공통 장면)는 같고, 고른 클래스마다 가운데 장면이 다르다.
    //   공통 시작 장면 → 클래스 장면 → 공통 끝 장면 → 클래스의 프롤로그 맵으로 이동
    // 조작: SPACE / ENTER / 클릭 = 다음 (글자가 나오는 중이면 한 번에 다 보여 줌), ESC = 건너뛰기.
    // 그림과 글은 Inspector에서 바꾼다. 글의 {class}는 고른 클래스 이름으로 바뀐다.
    public sealed class StoryTrailer : MonoBehaviour
    {
        [Serializable]
        public class Page
        {
            public Sprite image;
            [TextArea(3, 6)] public string text;
        }

        [Serializable]
        public class ClassStory
        {
            public SkillClass classId;
            [Tooltip("트레일러가 끝나면 열 프롤로그 씬 (Build Settings에 있어야 한다)")]
            public string prologueScene;
            public Page[] pages = Array.Empty<Page>();
        }

        [Header("Story")]
        [SerializeField] private Page[] openingPages = Array.Empty<Page>();
        [SerializeField] private ClassStory[] classStories = Array.Empty<ClassStory>();
        [SerializeField] private Page[] closingPages = Array.Empty<Page>();
        [Tooltip("클래스를 고르지 않고 씬을 바로 실행했을 때 쓸 클래스")]
        [SerializeField] private SkillClass fallbackClass = SkillClass.Warrior;
        [Tooltip("클래스 이야기를 찾지 못했을 때 갈 씬")]
        [SerializeField] private string fallbackScene = "Town";

        [Header("Skip tutorials")]
        [Tooltip("새 게임에서 튜토리얼을 보지 않기로 했을 때 프롤로그 맵 대신 갈 씬")]
        [SerializeField] private string skipTutorialScene = "Town";
        [Tooltip("튜토리얼을 건너뛸 때 ESC > SETTINGS > TUTORIAL에 미리 넣어 둘 모든 안내 (Data/Tutorial/TutorialCatalog)")]
        [SerializeField] private TutorialCatalog tutorialCatalog;

        [Header("View")]
        [Tooltip("큰 그림. 부모(Picture Frame)의 RectMask2D가 확대된 가장자리를 잘라 준다")]
        [SerializeField] private Image picture;
        [SerializeField] private Text storyText;
        [SerializeField] private Text pageText;
        [SerializeField] private Text continueText;
        [SerializeField] private CanvasGroup pageGroup;
        [SerializeField] private CanvasGroup fadeOverlay;

        [Header("Timing")]
        [SerializeField, Min(1f)] private float charactersPerSecond = 40f;
        [SerializeField, Min(0.05f)] private float pageFadeDuration = 0.45f;
        [Tooltip("그림이 한 장 동안 천천히 커지는 정도 (1 = 그대로)")]
        [SerializeField, Min(1f)] private float pictureZoom = 1.06f;
        [SerializeField, Min(1f)] private float pictureZoomSeconds = 12f;

        private Page[] pages;
        private string nextScene;
        private string className;
        private bool typing;
        private bool leaving;
        private float pageStartTime;

        private void Awake()
        {
            // 새 게임은 항상 이 트레일러를 지나간다. 튜토리얼 진행도를 처음으로 돌린다
            BuildPageList();
            if (TutorialProgress.SkipRequested)
                StartWithoutTutorials();
            else
                TutorialProgress.Begin();
        }

        // 튜토리얼을 보지 않기로 한 새 게임: 프롤로그 맵을 건너뛰고, 모든 안내를 튜토리얼 카드에 미리 넣어 둔다.
        // 카드에 들어간 던전 안내(함정·박스)는 이미 본 것으로 처리되어 나오지 않는다
        private void StartWithoutTutorials()
        {
            TutorialProgress.BeginWithoutTutorials();
            PlayerClassDefinition chosen = PlayerClassSession.Selected;
            SkillClass classId = chosen != null ? chosen.classId : fallbackClass;
            if (tutorialCatalog != null)
                tutorialCatalog.RecordAll(classId);
            else
                Debug.LogWarning("Story trailer: Tutorial Catalog is not assigned, so the TUTORIAL cards stay empty.", this);
            nextScene = string.IsNullOrEmpty(skipTutorialScene) ? fallbackScene : skipTutorialScene;
        }

        private void BuildPageList()
        {
            PlayerClassDefinition chosen = PlayerClassSession.Selected;
            SkillClass classId = chosen != null ? chosen.classId : fallbackClass;
            className = chosen != null ? chosen.displayName : classId.ToString();

            ClassStory story = Array.Find(classStories, s => s.classId == classId);
            nextScene = story != null && !string.IsNullOrEmpty(story.prologueScene) ? story.prologueScene : fallbackScene;

            Page[] middle = story != null ? story.pages : Array.Empty<Page>();
            pages = new Page[openingPages.Length + middle.Length + closingPages.Length];
            openingPages.CopyTo(pages, 0);
            middle.CopyTo(pages, openingPages.Length);
            closingPages.CopyTo(pages, openingPages.Length + middle.Length);
        }

        private IEnumerator Start()
        {
            fadeOverlay.alpha = 1f;
            pageGroup.alpha = 0f;
            yield return Fade(fadeOverlay, 1f, 0f, 1f);

            for (int i = 0; i < pages.Length && !leaving; i++)
            {
                yield return ShowPage(i);
                yield return WaitForNext();
                if (leaving) break;
                GameSfx.PlayUi(SfxId.UiConfirm);
                yield return Fade(pageGroup, 1f, 0f, pageFadeDuration);
            }

            Leave();
        }

        private void Update()
        {
            if (leaving) return;

            // 그림을 천천히 확대해서 정지 화면이 아닌 '트레일러' 느낌을 준다
            float t = Mathf.Clamp01((Time.unscaledTime - pageStartTime) / pictureZoomSeconds);
            picture.rectTransform.localScale = Vector3.one * Mathf.Lerp(1f, pictureZoom, t);

            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                Leave();
        }

        private IEnumerator ShowPage(int index)
        {
            Page page = pages[index];
            picture.sprite = page.image;
            picture.enabled = page.image != null;
            picture.rectTransform.localScale = Vector3.one;
            pageStartTime = Time.unscaledTime;
            pageText.text = $"{index + 1} / {pages.Length}";
            storyText.text = string.Empty;
            continueText.enabled = false;

            yield return Fade(pageGroup, 0f, 1f, pageFadeDuration);
            // 한 글자씩 보여 주기 전에 문장 전체를 먼저 번역한다.
            // (영어 일부만 보이는 동안에는 번역표와 맞지 않아서, 영어가 다 나온 뒤에야 한국어로 바뀌었다)
            yield return TypeText(Abyss.Localization.Translate(Fill(page.text)));
            continueText.enabled = true;
        }

        // 한 글자씩 보여 준다. 다음 키를 누르면 바로 전부 보여 준다
        private IEnumerator TypeText(string text)
        {
            typing = true;
            float shown = 0f;
            while (shown < text.Length)
            {
                if (NextPressed() || leaving) break;
                shown += charactersPerSecond * Time.unscaledDeltaTime;
                storyText.text = text.Substring(0, Mathf.Min(text.Length, Mathf.FloorToInt(shown)));
                yield return null;
            }
            storyText.text = text;
            typing = false;
            yield return null; // 같은 입력으로 다음 장까지 넘어가지 않게 한 프레임 쉰다
        }

        private IEnumerator WaitForNext()
        {
            while (!leaving && (typing || !NextPressed()))
                yield return null;
        }

        private static bool NextPressed()
        {
            Keyboard keyboard = Keyboard.current;
            Mouse mouse = Mouse.current;
            return (keyboard != null && (keyboard.spaceKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame))
                || (mouse != null && mouse.leftButton.wasPressedThisFrame);
        }

        private void Leave()
        {
            if (leaving) return;
            leaving = true;
            StopAllCoroutines();
            StartCoroutine(LeaveRoutine());
        }

        private IEnumerator LeaveRoutine()
        {
            continueText.enabled = false;
            yield return Fade(fadeOverlay, fadeOverlay.alpha, 1f, 0.8f);

            if (!Application.CanStreamedLevelBeLoaded(nextScene))
            {
                Debug.LogError($"Story trailer: scene '{nextScene}' is missing from the build scene list.", this);
                nextScene = fallbackScene;
            }
            SceneManager.LoadScene(nextScene);
        }

        private string Fill(string text) => string.IsNullOrEmpty(text) ? string.Empty : text.Replace("{class}", className);

        private static IEnumerator Fade(CanvasGroup group, float from, float to, float duration)
        {
            for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
            {
                group.alpha = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / duration));
                yield return null;
            }
            group.alpha = to;
        }
    }
}

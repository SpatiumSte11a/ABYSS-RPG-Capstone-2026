using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Abyss.UI
{
    // Main menu flow: Start Game, Load Game (save slots), Settings, Quit.
    // Built by AbyssRPG > Build Main Menu Scene; every reference below is assigned by that builder.
    public sealed class MainMenuUI : MonoBehaviour
    {
        [Tooltip("Destination for a NEW game after class selection (the story trailer, which then opens the class prologue map). Must be in Build Settings.")]
        [SerializeField] private string newGameSceneName = "StoryTrailer";

        [Header("Panels")]
        [SerializeField] private CanvasGroup mainPanel;
        [SerializeField] private CanvasGroup loadPanel;
        [SerializeField] private CanvasGroup settingsPanel;

        [Header("Main")]
        [SerializeField] private Button startButton;
        [SerializeField] private Button loadButton;
        [SerializeField] private Button settingsButton;
        [SerializeField] private Button quitButton;

        [Header("Load Game")]
        [SerializeField] private Button[] slotButtons;
        [SerializeField] private Text[] slotDetailLabels;
        [Tooltip("슬롯 버튼마다 붙은 맵 아이콘·이름·날짜 표시. 비어 있으면 Slot Detail Labels 글자만 쓴다")]
        [SerializeField] private SaveSlotView[] slotViews;
        [SerializeField] private Text loadHint;
        [SerializeField] private Button loadBackButton;
        [Tooltip("저장 파일의 에셋 ID 목록 (GameData/PlayerSaveCatalog). 불러오기 전에 파일을 검사한다")]
        [SerializeField] private PlayerSaveCatalog saveCatalog;

        [Header("Settings")]
        [SerializeField] private Slider masterSlider;
        [SerializeField] private Slider musicSlider;
        [SerializeField] private Slider sfxSlider;
        [SerializeField] private Text masterValue;
        [SerializeField] private Text musicValue;
        [SerializeField] private Text sfxValue;
        [SerializeField] private Toggle fullscreenToggle;
        [SerializeField] private Toggle vsyncToggle;
        [SerializeField] private Button settingsBackButton;

        [Header("Class Selection")]
        [Tooltip("Opened by Start Game. A missing panel is an error, not a test-player fallback.")]
        [SerializeField] private CanvasGroup classPanel;
        [SerializeField] private ClassSelectionWindow classSelection;
        [Tooltip("직업을 고른 뒤 \"튜토리얼을 보시겠습니까?\"를 묻는 창. 비우면 묻지 않고 튜토리얼과 함께 시작한다")]
        [SerializeField] private TutorialChoiceDialog tutorialChoice;
        [Tooltip("튜토리얼 창에서 ESC로 돌아왔을 때 다시 고를 버튼 (직업 선택의 시작 버튼)")]
        [SerializeField] private Selectable classConfirmButton;

        [Header("Demo")]
        [Tooltip("직업 선택의 START DEMO 버튼이 여는 직업별 프롤로그 씬. 프롤로그 끝 포탈은 Showcase로 이어진다")]
        [SerializeField] private DemoPrologue[] demoPrologues =
        {
            new DemoPrologue { classId = SkillClass.Warrior, sceneName = "Prologue_Warrior" },
            new DemoPrologue { classId = SkillClass.Archer, sceneName = "Prologue_Archer" },
            new DemoPrologue { classId = SkillClass.Mage, sceneName = "Prologue_Mage" },
            new DemoPrologue { classId = SkillClass.Rogue, sceneName = "Prologue_Rogue" },
        };

        [System.Serializable]
        private struct DemoPrologue
        {
            public SkillClass classId;
            public string sceneName;
        }

        [Header("Feedback")]
        [SerializeField] private RectTransform cursorLeft;
        [SerializeField] private RectTransform cursorRight;
        [SerializeField] private float cursorPadding = 14f;
        [SerializeField] private CanvasGroup fadeOverlay;
        [SerializeField] private Text statusText;

        private const float FadeInDuration = 1.2f;
        private const float FadeOutDuration = 0.7f;
        private const float PanelFadeDuration = 0.18f;

        private CanvasGroup activePanel;
        private GameObject lastSelected;
        private RectTransform cursorTarget;
        private bool busy;

        private void Awake()
        {
            startButton.onClick.AddListener(OpenClassSelection);
            loadButton.onClick.AddListener(() => OpenPanel(loadPanel));
            settingsButton.onClick.AddListener(() => OpenPanel(settingsPanel));
            quitButton.onClick.AddListener(QuitGame);
            loadBackButton.onClick.AddListener(CloseSubPanel);
            settingsBackButton.onClick.AddListener(CloseSubPanel);

            for (int i = 0; i < slotButtons.Length; i++)
            {
                int slot = i;
                slotButtons[i].onClick.AddListener(() => LoadSlot(slot));
            }

            masterSlider.onValueChanged.AddListener(v => { GameSettings.MasterVolume = v; OnSettingChanged(); });
            musicSlider.onValueChanged.AddListener(v => { GameSettings.MusicVolume = v; OnSettingChanged(); });
            sfxSlider.onValueChanged.AddListener(v => { GameSettings.SfxVolume = v; OnSettingChanged(); });
            fullscreenToggle.onValueChanged.AddListener(v => { GameSettings.Fullscreen = v; OnSettingChanged(); });
            if (vsyncToggle != null) vsyncToggle.gameObject.SetActive(false);

            SetPanelVisible(mainPanel, true);
            SetPanelVisible(loadPanel, false);
            SetPanelVisible(settingsPanel, false);
            if (HasClassSelection)
            {
                classSelection.Initialize(ConfirmClass, CloseSubPanel, StartDemo);
                SetPanelVisible(classPanel, false);
            }
            activePanel = mainPanel;
            statusText.text = string.Empty;
            SetCursorVisible(false);
        }

        private void OnEnable() => MainMenuSelectable.Selected += OnSelectableSelected;

        private void OnDisable() => MainMenuSelectable.Selected -= OnSelectableSelected;

        private IEnumerator Start()
        {
            fadeOverlay.alpha = 1f;
            fadeOverlay.blocksRaycasts = true;
            Select(startButton);
            yield return Fade(fadeOverlay, 1f, 0f, FadeInDuration);
            fadeOverlay.blocksRaycasts = false;
        }

        private void Update()
        {
            UpdateCursor();
            if (busy) return;
            if (tutorialChoice != null && tutorialChoice.BlocksMenuInput) return;

            if (CancelPressed() && activePanel != mainPanel)
            {
                CloseSubPanel();
                return;
            }

            // Clicking empty space clears the selection; restore it so keyboard input keeps working.
            var eventSystem = EventSystem.current;
            if (eventSystem != null && eventSystem.currentSelectedGameObject == null
                && lastSelected != null && lastSelected.activeInHierarchy)
                eventSystem.SetSelectedGameObject(lastSelected);
        }

        private static bool CancelPressed()
        {
            var keyboard = Keyboard.current;
            var gamepad = Gamepad.current;
            return (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
                || (gamepad != null && gamepad.buttonEast.wasPressedThisFrame);
        }

        private bool HasClassSelection => classPanel != null && classSelection != null;

        private void OpenClassSelection()
        {
            if (!HasClassSelection)
            {
                statusText.text = "CLASS SELECTION IS NOT CONFIGURED.";
                Debug.LogError(statusText.text, this);
                return;
            }
            OpenPanel(classPanel);
        }

        // BEGIN ADVENTURE: the class and the fresh session are committed only once the scene transition has actually started.
        // (BACK on the class screen clears nothing.) Save slots on disk are never deleted.
        // PlayerSession.StartNewGame also clears any old portal destination, so new games use the Town default spawn.
        private void ConfirmClass(PlayerClassDefinition chosen)
        {
            if (busy || chosen == null || !chosen.IsComplete) return;
            if (tutorialChoice == null)
            {
                StartNewGame(chosen, false);
                return;
            }
            if (!tutorialChoice.IsOpen)
                tutorialChoice.Ask(classConfirmButton, skip => StartNewGame(chosen, skip));
        }

        // skipTutorials: 튜토리얼 창에서 아니요를 골랐으면 true (스토리 트레일러가 프롤로그 맵을 건너뛴다)
        private void StartNewGame(PlayerClassDefinition chosen, bool skipTutorials)
        {
            string destination = string.IsNullOrWhiteSpace(newGameSceneName) ? "StoryTrailer" : newGameSceneName;
            if (!BeginSceneTransition(destination, "YOUR STORY BEGINS...")) return;
            PlayerSession.StartNewGame();
            PlayerClassSession.Select(chosen);
            TutorialProgress.RequestSkip(skipTutorials);
        }

        // START DEMO: skips the story trailer and opens the chosen class's prologue directly.
        // ShowcaseSession marks the run as a demo, so the prologue's exit portal leads to the Showcase hub.
        private void StartDemo(PlayerClassDefinition chosen)
        {
            if (busy || chosen == null || !chosen.IsComplete) return;
            string prologue = FindDemoPrologue(chosen.classId);
            if (!BeginSceneTransition(prologue, "STARTING DEMO...")) return;
            PlayerSession.StartNewGame();
            PlayerClassSession.Select(chosen);
            // The trailer normally starts tutorial progress; do the same here because the demo skips it.
            TutorialProgress.RequestSkip(false);
            TutorialProgress.Begin();
            ShowcaseSession.BeginDemo();
        }

        private string FindDemoPrologue(SkillClass classId)
        {
            foreach (DemoPrologue entry in demoPrologues)
            {
                if (entry.classId == classId)
                    return entry.sceneName;
            }
            return null;
        }

        // The whole file (catalog IDs, version, values) and the saved scene are checked first.
        // On failure nothing changes: the menu stays here and shows why.
        private void LoadSlot(int slot)
        {
            if (busy) return;
            if (!PlayerSaveFile.TryLoadSlot(slot, saveCatalog, out PlayerSnapshot loaded, out string error))
            {
                // 슬롯 창 안의 안내 줄에 보여 준다 (아래쪽 상태 줄은 큰 슬롯 창에 가려진다)
                loadHint.text = error.ToUpperInvariant();
                GameSfx.PlayUi(SfxId.Error);
                Debug.LogWarning($"Load slot {slot + 1} failed: {error}", this);
                return;
            }
            if (BeginSceneTransition(loaded.SceneName, $"LOADING SLOT {slot + 1}..."))
                PlayerSession.BeginLoad(loaded);
        }

        private bool BeginSceneTransition(string sceneName, string message)
        {
            if (busy) return false;
            if (string.IsNullOrEmpty(sceneName) || !Application.CanStreamedLevelBeLoaded(sceneName))
            {
                statusText.text = $"'{sceneName}' is missing from the build scene list.";
                Debug.LogError(statusText.text);
                return false;
            }
            statusText.text = message;
            StartCoroutine(TransitionRoutine(() => SceneManager.LoadSceneAsync(sceneName)));
            return true;
        }

        private void QuitGame()
        {
            if (busy) return;
            statusText.text = "FAREWELL, ADVENTURER";
            StartCoroutine(TransitionRoutine(() =>
            {
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
            }));
        }

        private IEnumerator TransitionRoutine(System.Action onFaded)
        {
            busy = true;
            activePanel.interactable = false;
            SetCursorVisible(false);
            fadeOverlay.blocksRaycasts = true;
            yield return Fade(fadeOverlay, fadeOverlay.alpha, 1f, FadeOutDuration);
            onFaded();
        }

        private void OpenPanel(CanvasGroup panel)
        {
            if (busy || panel == activePanel) return;
            if (panel == loadPanel) RefreshSlots();
            if (panel == settingsPanel) RefreshSettings();
            if (panel == classPanel) classSelection.Open(PlayerClassSession.Selected);
            StartCoroutine(SwitchPanel(panel, FirstSelectableIn(panel)));
        }

        private void CloseSubPanel()
        {
            if (busy || activePanel == mainPanel) return;
            var returnTo = activePanel == loadPanel ? loadButton
                : activePanel == classPanel ? startButton
                : settingsButton;
            if (activePanel == settingsPanel) GameSettings.Save();
            StartCoroutine(SwitchPanel(mainPanel, returnTo));
        }

        private IEnumerator SwitchPanel(CanvasGroup next, Selectable focus)
        {
            busy = true;
            SetCursorVisible(false);
            var previous = activePanel;
            previous.interactable = false;
            yield return Fade(previous, previous.alpha, 0f, PanelFadeDuration);
            SetPanelVisible(previous, false);

            activePanel = next;
            next.gameObject.SetActive(true);
            next.alpha = 0f;
            if (next == settingsPanel)
                PauseMenuViewFactory.PrepareSettingsPanel(next.gameObject, vsyncToggle);
            next.interactable = true;
            next.blocksRaycasts = true;
            Select(focus);
            yield return Fade(next, 0f, 1f, PanelFadeDuration);
            busy = false;
        }

        private Selectable FirstSelectableIn(CanvasGroup panel)
        {
            if (panel == settingsPanel) return masterSlider;
            if (panel == classPanel) return classSelection.SelectedCard;
            if (panel == loadPanel)
            {
                foreach (var slot in slotButtons)
                    if (slot.interactable) return slot;
                return loadBackButton;
            }
            return startButton;
        }

        private void RefreshSlots()
        {
            bool anySave = false;
            for (int i = 0; i < slotButtons.Length && i < SaveSlots.SlotCount; i++)
            {
                bool readable = ShowSlot(i);
                anySave |= readable;
                slotButtons[i].interactable = readable;
            }
            loadHint.text = anySave ? "CHOOSE AN ADVENTURE TO CONTINUE" : "NO SAVED ADVENTURES YET";
        }

        // 슬롯 하나의 표시를 갱신한다. 읽을 수 있는 저장이면 true
        private bool ShowSlot(int slot)
        {
            bool exists = SaveSlots.Exists(slot);
            string path = SaveSlots.GetPath(slot);
            SaveSlotView view = slotViews != null && slot < slotViews.Length ? slotViews[slot] : null;

            if (view != null)
                return view.Refresh(slot, saveCatalog);

            string summary = null;
            bool described = exists && PlayerSaveFile.TryDescribe(path, saveCatalog, out summary);
            slotDetailLabels[slot].text = !exists ? "EMPTY" : described ? summary : "DAMAGED SAVE";
            return described;
        }

        private void RefreshSettings()
        {
            masterSlider.SetValueWithoutNotify(GameSettings.MasterVolume);
            musicSlider.SetValueWithoutNotify(GameSettings.MusicVolume);
            sfxSlider.SetValueWithoutNotify(GameSettings.SfxVolume);
            fullscreenToggle.SetIsOnWithoutNotify(GameSettings.Fullscreen);
            UpdateValueLabels();
        }

        private void OnSettingChanged()
        {
            GameSettings.Apply();
            UpdateValueLabels();
        }

        private void UpdateValueLabels()
        {
            masterValue.text = Percent(GameSettings.MasterVolume);
            musicValue.text = Percent(GameSettings.MusicVolume);
            sfxValue.text = Percent(GameSettings.SfxVolume);
        }

        private static string Percent(float value) => Mathf.RoundToInt(value * 100f) + "%";

        private void OnSelectableSelected(MainMenuSelectable selectable)
        {
            lastSelected = selectable.gameObject;
            bool snap = cursorTarget == null;
            cursorTarget = selectable.CursorTarget;
            SetCursorVisible(true);
            if (!snap) return;
            Canvas.ForceUpdateCanvases();
            UpdateCursor(true);
        }

        private void Select(Selectable selectable)
        {
            if (selectable == null || EventSystem.current == null) return;
            EventSystem.current.SetSelectedGameObject(null);
            EventSystem.current.SetSelectedGameObject(selectable.gameObject);
        }

        private void UpdateCursor(bool snap = false)
        {
            if (cursorTarget == null || !cursorTarget.gameObject.activeInHierarchy) return;
            var parent = (RectTransform)cursorLeft.parent;
            var corners = new Vector3[4];
            cursorTarget.GetWorldCorners(corners);
            Vector2 min = parent.InverseTransformPoint(corners[0]);
            Vector2 max = parent.InverseTransformPoint(corners[2]);
            float centerY = (min.y + max.y) * 0.5f;
            float bob = Mathf.Round(Mathf.Sin(Time.unscaledTime * 6f) * 3f);

            var left = new Vector2(min.x - cursorPadding - bob, centerY);
            var right = new Vector2(max.x + cursorPadding + bob, centerY);
            float t = snap ? 1f : 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime);
            cursorLeft.anchoredPosition = Vector2.Lerp(cursorLeft.anchoredPosition, left, t);
            cursorRight.anchoredPosition = Vector2.Lerp(cursorRight.anchoredPosition, right, t);
        }

        private void SetCursorVisible(bool visible)
        {
            cursorLeft.gameObject.SetActive(visible);
            cursorRight.gameObject.SetActive(visible);
            if (!visible) cursorTarget = null;
        }

        private static void SetPanelVisible(CanvasGroup panel, bool visible)
        {
            panel.alpha = visible ? 1f : 0f;
            panel.interactable = visible;
            panel.blocksRaycasts = visible;
            panel.gameObject.SetActive(visible);
        }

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

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Abyss.UI
{
    // Uses editable, serialized submenu objects stored in the HUD prefab.
    // 화면 전체를 덮는 슬롯 창(Load Panel) 하나를 두 가지로 쓴다:
    //  - SAVE GAME: 빈 슬롯은 바로, 저장된 슬롯은 OVERWRITE 확인 뒤 저장한다. 저장 뒤에도 게임은 계속된다
    //  - LOAD GAME: ESC 메뉴와 게임 오버 화면(GameOverScreen)에서 연다. 저장된 씬으로 불러온다
    // EXIT: 저장하지 않은 진행이 사라진다는 확인 창(Exit Confirm)을 띄우고, YES를 누를 때만 메인 메뉴로 나간다.
    // 전투·사망·이동·시전 중에는 저장하지 않는다 (창을 열 때와 파일을 쓰기 직전에 PlayerPersistence.CanSave로 확인).
    public sealed class PauseSettingsMenu : MonoBehaviour
    {
        private enum SlotMode { Load, Save }

        [Header("Main menu art")]
        [SerializeField] private Sprite frameSprite;
        [SerializeField] private Sprite sliderTrackSprite;
        [SerializeField] private Sprite[] sliderThumbSprites;
        [SerializeField] private Sprite[] toggleSprites;
        [SerializeField] private Sprite cursorLeftSprite;
        [SerializeField] private Sprite cursorRightSprite;

        private readonly List<GameObject> pauseItems = new List<GameObject>();
        private readonly List<bool> pauseItemStates = new List<bool>();
        [SerializeField] private PauseMenuViewFactory.SettingsView settings;
        [SerializeField] private PauseMenuViewFactory.LoadView load;
        [SerializeField] private PauseMenuCursor cursor;

        [Header("Save / Load")]
        [Tooltip("저장 파일의 에셋 ID 목록 (GameData/PlayerSaveCatalog)")]
        [SerializeField] private PlayerSaveCatalog saveCatalog;
        [Tooltip("저장할 플레이어를 알려 주는 HUD의 UnitStatsUIBridge")]
        [SerializeField] private UnitStatsUIBridge playerBridge;

        [Header("Exit confirmation")]
        [Tooltip("EXIT을 누르면 뜨는 경고 창. Game Menu의 'Exit Confirm'")]
        [SerializeField] private GameObject exitConfirmPanel;
        [SerializeField] private Button exitYesButton;
        [SerializeField] private Button exitNoButton;

        [Header("Tutorial cards")]
        [Tooltip("설정 창의 TUTORIAL 줄 (누르면 카드 창을 연다)")]
        [SerializeField] private Button tutorialButton;
        [Tooltip("Game Menu의 'Tutorial Panel'. BACK·ESC를 누르면 설정 창으로 돌아간다")]
        [SerializeField] private TutorialCardViewer tutorialCards;

        private bool initialized;
        private SlotMode mode;
        private int overwriteSlot = -1;
        private Button exitButton;
        private System.Action exitToMainMenu;
        private System.Action afterExitSave;
        private System.Action cancelExitSave;

        public bool IsOpen => IsActive(settings.panel) || IsActive(load.panel) || IsActive(exitConfirmPanel) || TutorialCardsOpen;

        private bool TutorialCardsOpen => tutorialCards != null && tutorialCards.gameObject.activeSelf;

        public void SetTheme(Sprite frame, Sprite track, Sprite[] thumbs, Sprite[] toggles, Sprite leftCursor, Sprite rightCursor)
        {
            frameSprite = frame;
            sliderTrackSprite = track;
            sliderThumbSprites = thumbs;
            toggleSprites = toggles;
            cursorLeftSprite = leftCursor;
            cursorRightSprite = rightCursor;
        }

        // onExit: EXIT 확인 창에서 YES를 눌렀을 때 부른다 (AbyssHUD.ExitToMainMenu)
        // saveButton: 게임을 끝내지 않고 저장만 하는 SAVE GAME 버튼 (없으면 null)
        public void Initialize(Button settingsButton, Button loadButton, Button exitGameButton, System.Action onExit, Button saveButton = null)
        {
            if (initialized || settingsButton == null || loadButton == null || exitGameButton == null) return;
            if (settings.panel == null || load.panel == null || cursor == null || load.title == null ||
                load.confirmPanel == null || load.confirmText == null || load.confirmButton == null || load.cancelButton == null ||
                exitConfirmPanel == null || exitYesButton == null || exitNoButton == null)
            {
                Debug.LogError("Pause submenu prefab references are missing.", this);
                return;
            }
            initialized = true;
            exitButton = exitGameButton;
            exitToMainMenu = onExit;
            RememberPauseItems();
            settings.panel.SetActive(false);
            load.panel.SetActive(false);
            load.confirmPanel.SetActive(false);
            exitConfirmPanel.SetActive(false);
            exitYesButton.onClick.AddListener(ConfirmExit);
            exitNoButton.onClick.AddListener(ReturnToPauseMenu);
            settings.back.onClick.AddListener(ReturnToPauseMenu);
            load.back.onClick.AddListener(ReturnToPauseMenu);
            load.confirmButton.onClick.AddListener(ConfirmOverwrite);
            load.cancelButton.onClick.AddListener(CancelOverwrite);
            for (int i = 0; i < load.slots.Length; i++)
            {
                int slot = i;
                load.slots[i].onClick.AddListener(() => ChooseSlot(slot));
            }
            BindSettings();
            cursor.Hide();
            settingsButton.onClick.AddListener(OpenSettings);
            loadButton.onClick.AddListener(OpenLoad);
            exitGameButton.onClick.AddListener(OpenExitConfirm);
            if (saveButton != null) saveButton.onClick.AddListener(() => OpenSlots(SlotMode.Save));
            if (tutorialButton != null && tutorialCards != null)
            {
                tutorialCards.gameObject.SetActive(false);
                tutorialButton.onClick.AddListener(OpenTutorialCards);
                tutorialCards.BackButton.onClick.AddListener(CloseTutorialCards);
            }
        }

        // SETTINGS > TUTORIAL: 설정 창 대신 카드 창을 보여 준다
        private void OpenTutorialCards()
        {
            if (!IsActive(settings.panel)) return;
            GameSettings.Save();
            settings.panel.SetActive(false);
            ShowPanel(tutorialCards.gameObject);
            Select(tutorialCards.Open());
        }

        // 카드 창의 BACK·ESC: 설정 창으로 돌아가 TUTORIAL 줄을 다시 고른다
        private void CloseTutorialCards()
        {
            if (!TutorialCardsOpen) return;
            tutorialCards.gameObject.SetActive(false);
            RefreshSettings();
            ShowPanel(settings.panel);
            Select(tutorialButton);
        }

        // EXIT: 저장하지 않은 진행이 사라진다고 한 번 묻는다. 처음 선택은 NO
        private void OpenExitConfirm()
        {
            if (!initialized || IsOpen) return;
            HidePauseItems();
            ShowPanel(exitConfirmPanel);
            Select(exitNoButton);
        }

        private void ConfirmExit()
        {
            exitConfirmPanel.SetActive(false);
            cursor.Hide();
            ClearSelection();
            exitToMainMenu?.Invoke();
        }

#if UNITY_EDITOR
        // One-time editor migration; never rebuilds existing, hand-edited panels.
        public void CreateEditorViews(Button style)
        {
            var theme = new PauseMenuViewFactory.Theme
            {
                frame = frameSprite, sliderTrack = sliderTrackSprite,
                sliderThumbs = sliderThumbSprites, toggles = toggleSprites
            };
            if (settings.panel == null)
                settings = PauseMenuViewFactory.CreateSettings(transform, style, theme, ReturnToPauseMenu);
            if (load.panel == null)
                load = PauseMenuViewFactory.CreateLoad(transform, style, theme, ReturnToPauseMenu, LoadSlot);
            if (cursor == null) cursor = GetComponent<PauseMenuCursor>() ?? gameObject.AddComponent<PauseMenuCursor>();
            cursor.Initialize(cursorLeftSprite, cursorRightSprite);
        }
#endif

        // ESC: 덮어쓰기 확인 중이면 확인만 닫고, 아니면 일시정지 메뉴로 돌아간다
        public bool HandleCancel()
        {
            if (!IsOpen) return false;
            if (IsActive(load.confirmPanel)) CancelOverwrite();
            else if (TutorialCardsOpen) CloseTutorialCards();
            else ReturnToPauseMenu();
            return true;
        }

        public void ReturnToPauseMenu()
        {
            if (!IsOpen) return;
            var cancelled = cancelExitSave;
            afterExitSave = null;
            cancelExitSave = null;
            if (IsActive(settings.panel)) GameSettings.Save();
            bool fromExit = IsActive(exitConfirmPanel);
            CloseConfirm();
            settings.panel.SetActive(false);
            load.panel.SetActive(false);
            exitConfirmPanel.SetActive(false);
            if (tutorialCards != null) tutorialCards.gameObject.SetActive(false);
            RestorePauseItems();
            cursor.Hide();
            ClearSelection();
            // NO를 누르면 EXIT 버튼에 커서를 돌려준다
            if (fromExit) Select(exitButton);
            cancelled?.Invoke();
        }

        private void OpenSettings()
        {
            if (IsOpen) return;
            HidePauseItems();
            RefreshSettings();
            ShowPanel(settings.panel);
            Select(settings.master);
        }

        // ESC 메뉴와 게임 오버 화면(GameOverScreen)의 LOAD GAME 버튼이 불러오기 모드로 연다
        public void OpenLoad() => OpenSlots(SlotMode.Load);

        // Use the normal slot picker and overwrite confirmation before leaving.
        public bool OpenSaveBeforeExit(System.Action onSaved, System.Action onCancel = null)
        {
            if (!initialized || IsOpen) return false;
            if (!CanSaveNow(out string reason))
            {
                AbyssHUD.Notify(reason);
                return false;
            }
            afterExitSave = onSaved;
            cancelExitSave = onCancel;
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            OpenSlots(SlotMode.Save);
            return true;
        }

        private void OpenSlots(SlotMode slotMode)
        {
            if (!initialized || IsOpen) return;
            mode = slotMode;
            HidePauseItems();
            RefreshSlots();
            ShowPanel(load.panel);
            Select(FirstAvailableSlot());
        }

        private void BindSettings()
        {
            settings.master.onValueChanged.AddListener(v => ChangeSetting(() => GameSettings.MasterVolume = v));
            settings.music.onValueChanged.AddListener(v => ChangeSetting(() => GameSettings.MusicVolume = v));
            settings.sfx.onValueChanged.AddListener(v => ChangeSetting(() => GameSettings.SfxVolume = v));
            settings.fullscreen.onValueChanged.AddListener(v => ChangeSetting(() => GameSettings.Fullscreen = v));
        }

        private void RefreshSettings()
        {
            settings.master.SetValueWithoutNotify(GameSettings.MasterVolume);
            settings.music.SetValueWithoutNotify(GameSettings.MusicVolume);
            settings.sfx.SetValueWithoutNotify(GameSettings.SfxVolume);
            settings.fullscreen.SetIsOnWithoutNotify(GameSettings.Fullscreen);
            UpdateValueLabels();
        }

        private void ChangeSetting(System.Action change)
        {
            change();
            GameSettings.Apply();
            UpdateValueLabels();
        }

        private void UpdateValueLabels()
        {
            settings.masterValue.text = Percent(GameSettings.MasterVolume);
            settings.musicValue.text = Percent(GameSettings.MusicVolume);
            settings.sfxValue.text = Percent(GameSettings.SfxVolume);
        }

        // 슬롯 설명(저장 시각·클래스·레벨)과 버튼 상태를 다시 그린다. 저장 모드에서는 저장할 수 없는 이유를 안내문에 보여 준다
        private void RefreshSlots()
        {
            bool saving = mode != SlotMode.Load;
            string blocked = null;
            if (saving) CanSaveNow(out blocked);

            load.title.text = saving ? "SAVE GAME" : "LOAD GAME";
            bool anySave = false;
            for (int i = 0; i < load.slots.Length && i < SaveSlots.SlotCount; i++)
            {
                bool readable = ShowSlot(i);
                load.slots[i].interactable = saving ? blocked == null : readable;
                anySave |= readable;
            }

            if (saving) load.hint.text = blocked != null ? blocked.ToUpperInvariant() : "CHOOSE A SLOT TO SAVE";
            else load.hint.text = anySave ? "CHOOSE AN ADVENTURE TO CONTINUE" : "NO SAVED ADVENTURES YET";
        }

        // 슬롯 하나의 표시를 갱신한다. 읽을 수 있는 저장이면 true
        private bool ShowSlot(int slot)
        {
            bool exists = SaveSlots.Exists(slot);
            string path = SaveSlots.GetPath(slot);
            SaveSlotView view = load.slotViews != null && slot < load.slotViews.Length ? load.slotViews[slot] : null;

            if (view != null)
                return view.Refresh(slot, saveCatalog);

            string summary = null;
            bool described = exists && PlayerSaveFile.TryDescribe(path, saveCatalog, out summary);
            load.details[slot].text = !exists ? "EMPTY" : described ? summary : "DAMAGED SAVE";
            return described;
        }

        private string SlotDescription(int slot)
        {
            SaveSlotView view = load.slotViews != null && slot < load.slotViews.Length ? load.slotViews[slot] : null;
            return view != null ? view.Description : load.details[slot].text;
        }

        private void ChooseSlot(int slot)
        {
            if (!SaveSlots.IsValidSlot(slot) || IsActive(load.confirmPanel)) return;
            if (mode == SlotMode.Load) LoadSlot(slot);
            else if (SaveSlots.Exists(slot)) OpenConfirm(slot);
            else WriteSave(slot);
        }

        // 저장된 슬롯은 OVERWRITE를 누를 때만 덮어쓴다. 처음 선택은 CANCEL
        private void OpenConfirm(int slot)
        {
            if (!CanSaveNow(out string reason))
            {
                RefreshSlots();
                load.hint.text = reason.ToUpperInvariant();
                return;
            }
            overwriteSlot = slot;
            load.confirmText.text = "OVERWRITE SLOT " + (slot + 1) + "?\n" + SlotDescription(slot);
            SetSlotButtonsInteractable(false);
            load.confirmPanel.SetActive(true);
            load.confirmPanel.transform.SetAsLastSibling();
            cursor.BringForward();
            Select(load.cancelButton);
        }

        private void ConfirmOverwrite()
        {
            int slot = overwriteSlot;
            CloseConfirm();
            if (SaveSlots.IsValidSlot(slot)) WriteSave(slot);
        }

        private void CancelOverwrite()
        {
            int slot = overwriteSlot;
            CloseConfirm();
            RefreshSlots();
            Select(SaveSlots.IsValidSlot(slot) && load.slots[slot].interactable ? load.slots[slot] : load.back);
        }

        private void CloseConfirm()
        {
            overwriteSlot = -1;
            if (load.confirmPanel != null) load.confirmPanel.SetActive(false);
            if (load.back != null) load.back.interactable = true;
        }

        private void SetSlotButtonsInteractable(bool interactable)
        {
            foreach (Button slot in load.slots) slot.interactable = interactable;
            load.back.interactable = interactable;
        }

        // PlayerPersistence.TrySave가 쓰기 직전에 다시 확인한다 (창을 연 뒤 전투가 시작돼도 쓰지 않는다)
        private void WriteSave(int slot)
        {
            PlayerPersistence player = CurrentPlayer();
            string error = "No player to save.";
            bool saved = player != null &&
                player.TrySave(SaveSlots.GetPath(slot), SceneManager.GetActiveScene().name, saveCatalog, out error);

            RefreshSlots();
            if (!saved)
            {
                GameSfx.PlayUi(SfxId.Error);
                Debug.LogWarning("Save to slot " + (slot + 1) + " failed: " + error, this);
                load.hint.text = ("Save failed: " + error).ToUpperInvariant();
                Select(load.back);
                return;
            }

            GameSfx.PlayUi(SfxId.GameSaved);
            load.hint.text = "SAVED TO SLOT " + (slot + 1);
            Select(load.slots[slot]);
            var completed = afterExitSave;
            afterExitSave = null;
            cancelExitSave = null;
            completed?.Invoke();
        }

        // LOAD GAME (ESC 메뉴·게임 오버). 파일·씬 검사를 모두 통과했을 때만 세션을 바꾸고 저장된 씬을 연다
        private void LoadSlot(int slot)
        {
            if (!PlayerSaveFile.TryLoadSlot(slot, saveCatalog, out PlayerSnapshot loaded, out string error))
            {
                GameSfx.PlayUi(SfxId.Error);
                Debug.LogWarning("Load slot " + (slot + 1) + " failed: " + error, this);
                load.hint.text = error.ToUpperInvariant();
                return;
            }
            PlayerSession.BeginLoad(loaded);
            SceneFader.LoadScene(loaded.SceneName);
        }

        private bool CanSaveNow(out string reason)
        {
            PlayerPersistence player = CurrentPlayer();
            if (player != null) return player.CanSave(out reason);
            reason = "No player to save.";
            return false;
        }

        private PlayerPersistence CurrentPlayer()
        {
            UnitStats bound = playerBridge != null ? playerBridge.Bound : null;
            return bound != null && bound.TryGetComponent(out PlayerPersistence persistence) ? persistence : null;
        }

        private void RememberPauseItems()
        {
            foreach (Transform child in transform)
            {
                if (child.gameObject == settings.panel || child.gameObject == load.panel || child.gameObject == exitConfirmPanel ||
                    (tutorialCards != null && child == tutorialCards.transform) || cursor.IsArrow(child)) continue;
                pauseItems.Add(child.gameObject);
                pauseItemStates.Add(child.gameObject.activeSelf);
            }
        }

        private void HidePauseItems()
        {
            for (int i = 0; i < pauseItems.Count; i++)
            {
                pauseItemStates[i] = pauseItems[i].activeSelf;
                pauseItems[i].SetActive(false);
            }
        }

        private void RestorePauseItems()
        {
            for (int i = 0; i < pauseItems.Count; i++) pauseItems[i].SetActive(pauseItemStates[i]);
        }

        private void ShowPanel(GameObject panel)
        {
            panel.SetActive(true);
            if (panel == settings.panel)
                PauseMenuViewFactory.PrepareSettingsPanel(panel, settings.vsync);
            panel.transform.SetAsLastSibling();
            cursor.BringForward();
        }

        private Button FirstAvailableSlot()
        {
            foreach (var slot in load.slots) if (slot.interactable) return slot;
            return load.back;
        }

        private static bool IsActive(GameObject target) => target != null && target.activeSelf;
        private static string Percent(float value) => Mathf.RoundToInt(value * 100f) + "%";
        private static void ClearSelection() => EventSystem.current?.SetSelectedGameObject(null);

        private static void Select(Selectable selectable)
        {
            if (selectable == null || EventSystem.current == null) return;
            ClearSelection();
            EventSystem.current.SetSelectedGameObject(selectable.gameObject);
        }
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Serialization;

namespace Abyss.UI
{
    [Serializable]
    public sealed class InventoryDisplayItem
    {
        public string name;
        [TextArea] public string description;
        public Sprite icon;
        public int count = 1;
    }

    [DefaultExecutionOrder(-100)]
    public sealed class AbyssHUD : MonoBehaviour
    {
        [Header("Player status")]
        public Image hpFill;
        [FormerlySerializedAs("expFill")] public Image manaFill;
        public Text hpText;
        [FormerlySerializedAs("expText")] public Text manaText;
        public Text levelText, statusText, statsText;
        public StatusNotifications notifications;
        [Header("Hotbar")]
        public HotbarSlotView[] slots;
        public ItemHotbar itemHotbar;
        [Tooltip("프리셋 1~3 버튼. F1~F3과 같은 조건으로 바꾼다")]
        public Button[] presetButtons = Array.Empty<Button>();
        [Tooltip("예전 선택 테두리. 이미지 전체를 복제해 상자처럼 보여서 항상 꺼 둔다")]
        public Outline[] presetOutlines = Array.Empty<Outline>();
        [Header("Windows and shortcuts")]
        public GameObject[] panels; // I inventory, J quests, C stats, K skills.
        public Button[] shortcuts, closeButtons;
        public Button skillsButton;
        public GameObject questBackdrop;
        public GameObject gameMenu;
        public Button menuButton, continueButton;
        [SerializeField] private string mainMenuSceneName = "MainMenu";
        [Header("Inventory")]
        public Button[] inventorySlots;
        public Image[] itemIcons;
        public Text[] itemCounts;
        public Image detailIcon;
        public Text detailName, detailText;
        [Header("Skill picker")]
        public GameObject picker;
        public Text pickerTitle;
        public RectTransform choices;
        public Button choiceTemplate, pickerClose, clearSlot;
        [Header("Input and game integration")]
        public GraphicRaycaster raycaster;
        public UISkillData[] availableSkills = Array.Empty<UISkillData>();
        public UnityEvent<string> skillRequested = new UnityEvent<string>();
        public UnityEvent<bool> windowVisibilityChanged = new UnityEvent<bool>();
        [Header("Preview only; disabled on the reusable prefab")]
        public bool showSampleData;
        public InventoryDisplayItem[] previewItems = Array.Empty<InventoryDisplayItem>();

        // 프리셋마다 9칸을 따로 갖는다. assigned는 지금 고른 프리셋의 배열 자체다 (복사본이 아니다).
        private readonly UISkillData[][] skillPresets = { new UISkillData[9], new UISkillData[9], new UISkillData[9] };
        private UISkillData[] assigned => skillPresets[ActivePreset];
        public int ActivePreset { get; private set; }
        private readonly Dictionary<string, (float remaining, float duration)> cooldowns = new();
        private readonly List<RaycastResult> hits = new List<RaycastResult>();
        private readonly List<int> panelOpenOrder = new List<int>();
        private InventoryDisplayItem[] items = Array.Empty<InventoryDisplayItem>();
        private int editingSlot = -1;
        private bool initialized;
        private PauseSettingsMenu pauseSettings;
        [SerializeField] private SkillPreview skillPreview;
        [Tooltip("R 무기 교체를 플레이어의 InventoryActions로 넘긴다")]
        [SerializeField] private InventoryUIBridge inventoryBridge;
        // 무기를 바꾼 프레임. 같은 프레임의 이동·공격 입력을 받지 않는다
        private int weaponSwapFrame = -1;
        private bool exitingToMainMenu;
        // 핫바 칸끼리 끌어서 옮기는 중인 칸(없으면 null). 끄는 동안 이동·스킬 사용·창 단축키를 막는다.
        private HotbarSlotView draggingSlot;
        private static AbyssHUD activeHUD;
        static readonly Key[] NumberKeys = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9 };
        static readonly Key[] PanelKeys = { Key.I, Key.J, Key.C, Key.K };
        static readonly Key[] PresetKeys = { Key.F1, Key.F2, Key.F3 };
        public bool IsWindowOpen => (skillPreview != null && skillPreview.IsCasting) || editingSlot >= 0 || (itemHotbar != null && itemHotbar.IsAssigning) ||
            (gameMenu != null && gameMenu.activeSelf) || Array.Exists(panels, panel => panel.activeSelf);
        public static bool HasOpenWindow => activeHUD != null && activeHUD.IsWindowOpen;
        // NPC에게 말을 못 거는 상태. 가방·능력치/장비·스킬 창은 열려 있어도 말을 걸 수 있다(대화창이 뜨면서 닫힌다)
        public static bool BlocksTalking => activeHUD != null &&
            (activeHUD.HasMovementBlockingWindow || (activeHUD.skillPreview != null && activeHUD.skillPreview.IsCasting));
        // 지금 씬의 HUD. 플레이어 저장·복원(PlayerPersistence)이 핫바와 대상 선택형 스킬 대기를 읽고 쓸 때만 쓴다
        public static AbyssHUD Active => activeHUD;
        public SkillPreview Preview => skillPreview;
        // 인벤토리를 포함해 창이 열려 있거나 할당 중이면 이동 입력을 막는다.
        public static bool BlocksMovement => activeHUD != null &&
            (activeHUD.HasMovementBlockingWindow || activeHUD.weaponSwapFrame == Time.frameCount);
        private bool HasMovementBlockingWindow
        {
            get
            {
                if ((skillPreview != null && skillPreview.BlocksMovement) || editingSlot >= 0 || (itemHotbar != null && itemHotbar.IsAssigning) ||
                    (gameMenu != null && gameMenu.activeSelf) || draggingSlot != null) return true;
                // 인벤토리(I)·능력치/장비(C)·스킬(K) 창은 열어 둔 채로도 WASD와 바닥 클릭으로 움직일 수 있다.
                // 창 위를 클릭한 것은 PointerOverUI가 따로 막는다. 퀘스트(J) 창은 그대로 막는다. 창 안 입력칸에 글을 쓰는 중이면 막는다
                for (int i = 0; i < panels.Length; i++)
                    if (panels[i].activeSelf && !AllowsMovement(i)) return true;
                return IsTypingText();
            }
        }
        private static bool AllowsMovement(int panelIndex) => panelIndex == 0 || panelIndex == 2 || panelIndex == 3;
        public static void Notify(string message) => activeHUD?.notifications?.Show(message);

        // 마우스 입력 차단용입니다. 자동 이동이나 턴 진행을 멈추는 조건이 아닙니다.
        public static bool BlocksGameplayInput => activeHUD != null &&
            (activeHUD.HasMovementBlockingWindow || activeHUD.PointerOverUI());

        private void Awake()
        {
            InitializeView();
        }
        private void OnEnable()
        {
            activeHUD = this;
        }

        private void OnDisable()
        {
            if (activeHUD == this)
                activeHUD = null;
            if (HoveredSlot >= 0) SetHoveredSlot(HoveredSlot, false);
            CancelHotbarDrag();
        }

        private void Start()
        {
            if (!showSampleData) return;
            SetMana(75, 100);
            SetInventory(previewItems);
            statusText.text = "UI PREVIEW / sample items & skills";
        }

        public void InitializeView()
        {
            if (initialized) return;
            initialized = true;
            for (int i = 0; i < slots.Length; i++)
            {
                slots[i].Bind(this, i);
                slots[i].Display(null);
            }
            for (int i = 0; i < presetButtons.Length; i++)
            {
                int index = i;
                presetButtons[i].onClick.AddListener(() => SelectHotbarPreset(index));
            }
            RefreshPresetHighlight();
            for (int i = 0; i < panels.Length; i++)
            {
                int index = i;
                panels[i].SetActive(false);
                var button = i == 3 ? skillsButton : shortcuts[i];
                if (button != null) button.onClick.AddListener(() => TogglePanel(index));
                closeButtons[i].onClick.AddListener(() => ClosePanel(index));
            }
            shortcuts[3].onClick.AddListener(SkipTurn);
            if (gameMenu != null) gameMenu.SetActive(false);
            if (menuButton != null) menuButton.onClick.AddListener(HandleMenuButton);
            if (continueButton != null) continueButton.onClick.AddListener(ToggleGameMenu);
            if (gameMenu != null)
            {
                // SAVE GAME·LOAD GAME은 같은 슬롯 창을 저장·불러오기 모드로 연다.
                // EXIT은 저장하지 않은 진행이 사라진다는 확인 창을 띄우고, YES일 때만 메인 메뉴로 나간다.
                var buttons = gameMenu.GetComponentsInChildren<Button>(true);
                var settings = Array.Find(buttons, button => button.name == "SETTINGS");
                var loadGame = Array.Find(buttons, button => button.name == "LOAD GAME");
                var exitGame = Array.Find(buttons, button => button.name == "EXIT");
                // SAVE GAME: 게임을 끝내지 않고 저장만 한다 (없어도 나머지 메뉴는 동작한다)
                var saveGame = Array.Find(buttons, button => button.name == "SAVE GAME");
                if (settings != null && loadGame != null && exitGame != null)
                {
                    pauseSettings = gameMenu.GetComponent<PauseSettingsMenu>();
                    if (pauseSettings == null) pauseSettings = gameMenu.AddComponent<PauseSettingsMenu>();
                    pauseSettings.Initialize(settings, loadGame, exitGame, ExitToMainMenu, saveGame);
                }
                else Debug.LogWarning("SETTINGS, LOAD GAME or EXIT button was not found in the game menu.", this);
            }
            for (int i = 0; i < inventorySlots.Length; i++)
            {
                int index = i;
                inventorySlots[i].onClick.AddListener(() => SelectItem(index));
            }
            picker.SetActive(false);
            if (questBackdrop != null)
            {
                questBackdrop.SetActive(false);
                if (menuButton != null)
                {
                    var filter = questBackdrop.GetComponent<QuestMenuRaycastFilter>();
                    if (filter == null) filter = questBackdrop.AddComponent<QuestMenuRaycastFilter>();
                    filter.Bind(menuButton, gameMenu);
                }
            }
            pickerClose.onClick.AddListener(CloseWindows);
            clearSlot.onClick.AddListener(() => SelectSkill(null));
            SetInventory(Array.Empty<InventoryDisplayItem>());
            SetAvailableSkills(availableSkills);
        }

        // Escape backs out of one layer; the gear opens the actual pause menu.
        private void HandleEscape()
        {
            if (gameMenu != null && gameMenu.activeSelf)
            {
                if (pauseSettings != null && pauseSettings.HandleCancel()) return;
                ToggleGameMenu();
                return;
            }
            if (CloseExternalWindow()) return;
            if (skillPreview != null && skillPreview.IsCasting) return;
            if (skillPreview != null && skillPreview.Cancel()) return;
            var athletics = FindAnyObjectByType<AthleticsRuntime>();
            if (athletics != null && athletics.HandleEscape()) return;
            if (itemHotbar != null && itemHotbar.Cancel()) return;
            if (editingSlot >= 0 || (picker != null && picker.activeSelf))
            {
                CloseWindows();
                return;
            }
            if (questOpenPending)
            {
                questOpenPending = false;
                return;
            }
            if (CloseTopPanel()) return;
            if (IsAutoMoving()) Notify("Stop");
            else ToggleGameMenu();
        }

        private static bool CloseExternalWindow()
        {
            if (DungeonFloorSelect.CloseOpenWindow()) return true;
            if (ReforgeWindow.CloseOpen()) return true;
            foreach (var shop in FindObjectsByType<ShopWindow>(FindObjectsSortMode.None))
            {
                if (!shop.IsOpen) continue;
                shop.Close();
                return true;
            }
            foreach (var dialogue in FindObjectsByType<DialogueBox>(FindObjectsSortMode.None))
            {
                if (!dialogue.IsOpen) continue;
                dialogue.Close();
                return true;
            }
            return false;
        }

        private bool CloseTopPanel()
        {
            // The quest journal has a modal backdrop, so it closes before ordinary panels.
            if (panels.Length > 1 && panels[1].activeSelf)
            {
                ClosePanel(1);
                return true;
            }
            while (panelOpenOrder.Count > 0)
            {
                int index = panelOpenOrder[panelOpenOrder.Count - 1];
                panelOpenOrder.RemoveAt(panelOpenOrder.Count - 1);
                if (index < 0 || index >= panels.Length || !panels[index].activeSelf) continue;
                ClosePanel(index);
                return true;
            }
            // Preserve compatibility with panels opened directly by another component.
            for (int i = panels.Length - 1; i >= 0; i--)
            {
                if (!panels[i].activeSelf) continue;
                ClosePanel(i);
                return true;
            }
            return false;
        }

        private void HandleMenuButton()
        {
            if (exitingToMainMenu || QuestEndingScreen.IsOpen || gameMenu == null) return;
            if (TurnManager.Instance != null && TurnManager.Instance.CurrentState == TurnState.GameOver) return;
            if (gameMenu.activeSelf)
            {
                if (pauseSettings != null && pauseSettings.HandleCancel()) return;
                ToggleGameMenu();
                return;
            }
            ToggleGameMenu();
        }

        private void Update()
        {
            if (exitingToMainMenu || QuestEndingScreen.IsOpen) return;
            // 끄는 도중 사망·게임 오버·턴 종료가 되면 등록은 그대로 두고 끌기만 취소한다
            if (draggingSlot != null && !CanEditHotbar(false)) CancelHotbarDrag();
            // 게임 오버 중에는 GameOverScreen의 버튼만 쓰고 단축키는 받지 않는다.
            if (TurnManager.Instance != null && TurnManager.Instance.CurrentState == TurnState.GameOver) return;
            // J로 멈춰 세운 뒤 걷던 한 칸이 끝나면 퀘스트 창을 연다
            if (questOpenPending) TryOpenPendingQuest();
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (IsTypingText()) return;
            bool cancelPressed = keyboard.escapeKey.wasPressedThisFrame;
#if UNITY_WEBGL && !UNITY_EDITOR
            cancelPressed |= keyboard.pKey.wasPressedThisFrame;
#endif
            if (draggingSlot != null)
            {
                // 끄는 중에는 Esc로 취소만 하고 다른 단축키(창 열기, 1~9 스킬·물약)는 받지 않는다
                if (cancelPressed) CancelHotbarDrag();
                return;
            }
            if (cancelPressed)
            {
                HandleEscape();
                return;
            }
            if (gameMenu != null && gameMenu.activeSelf) return;
            if (itemHotbar != null && itemHotbar.IsAssigning)
            {
                for (int i = 0; i < NumberKeys.Length; i++)
                    if (keyboard[NumberKeys[i]].wasPressedThisFrame) itemHotbar.AssignPending(i);
                return;
            }
            for (int i = 0; i < panels.Length && i < PanelKeys.Length; i++)
            {
                if (!keyboard[PanelKeys[i]].wasPressedThisFrame) continue;
                TogglePanel(i);
                return;
            }
            // 프리셋은 턴을 쓰지 않는 UI 동작이라 인벤토리·스킬창을 열어 둔 채로도 바꿔서 등록할 수 있다
            for (int i = 0; i < PresetKeys.Length; i++)
            {
                if (!keyboard[PresetKeys[i]].wasPressedThisFrame) continue;
                SelectHotbarPreset(i);
                return;
            }
            if (IsWindowOpen) return;
            // R과 1~9를 함께 눌러도 한 프레임에 행동은 하나만 한다
            if (keyboard.rKey.wasPressedThisFrame)
            {
                TrySwapWeapons();
                return;
            }
            for (int i = 0; i < NumberKeys.Length; i++)
                if (keyboard[NumberKeys[i]].wasPressedThisFrame) RequestSkill(i);
        }

        private static bool IsTypingText() => EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null &&
            EventSystem.current.currentSelectedGameObject.GetComponent<InputField>() != null;

        // HUD 창이 열려 있으면 Update에서 이미 걸러진다. NPC 대화·상점·끌기·대상 선택·시전 중에는 바꾸지 않고, 턴·이동·사망은 InventoryActions가 확인한다.
        private void TrySwapWeapons()
        {
            if (inventoryBridge == null || PlayerInputLock.IsLocked || UIDragIcon.IsDragging || (skillPreview != null && skillPreview.BlocksMovement)) return;
            if (inventoryBridge.SwapWeapons()) weaponSwapFrame = Time.frameCount;
        }

        // 탐험 중 자동 이동하고 있으면 Esc는 메뉴를 열지 않는다. 이동은 PlayerController가 Esc로 멈춘다.
        private static bool IsAutoMoving()
        {
            if (TurnManager.Instance == null || TurnManager.Instance.CurrentMode != GameMode.Exploration) return false;
            var player = FindAnyObjectByType<PlayerController>();
            return player != null && (player.HasQueuedMovement || player.IsActing);
        }

        // HUD 밖 캔버스의 작은 버튼(튜토리얼 안내창의 X 등)도 클릭이 땅으로 새지 않게 여기에 등록한다
        private static readonly List<GraphicRaycaster> extraRaycasters = new List<GraphicRaycaster>();
        public static void AddPointerBlocker(GraphicRaycaster blocker)
        {
            if (blocker != null && !extraRaycasters.Contains(blocker)) extraRaycasters.Add(blocker);
        }
        public static void RemovePointerBlocker(GraphicRaycaster blocker) => extraRaycasters.Remove(blocker);

        private bool PointerOverUI()
        {
            if (Mouse.current == null || EventSystem.current == null) return false;
            hits.Clear();
            var pointer = new PointerEventData(EventSystem.current) { position = Mouse.current.position.ReadValue() };
            raycaster.Raycast(pointer, hits);
            foreach (var blocker in extraRaycasters)
                if (blocker != null && blocker.isActiveAndEnabled) blocker.Raycast(pointer, hits);
            return hits.Count > 0;
        }

        public void SetHealth(int current, int maximum)
        {
            hpFill.fillAmount = maximum > 0 ? Mathf.Clamp01((float)current / maximum) : 0;
            hpText.text = "HP  " + current + " / " + maximum;
        }
        public void SetMana(int current, int maximum)
        {
            manaFill.fillAmount = maximum > 0 ? Mathf.Clamp01((float)current / maximum) : 0;
            manaText.text = maximum > 0 ? "MP  " + current + " / " + maximum : "MP  -- / --";
        }
        public void SetStats(int hp, int attack, int defense)
        {
            statsText.text = "MAX HP          " + hp +
                "\n\nATTACK          " + attack +
                "\n\nDEFENSE         " + defense;
        }

        public UISkillData GetAssignedSkill(int index) => assigned[index];
        public float CooldownLeft(UISkillData skill) => skill != null ? cooldowns.GetValueOrDefault(skill.skillId).remaining : 0;

        // 마우스가 올라간 핫바 칸(-1: 없음). 툴팁 표시만 쓰고 이동·턴 입력은 막지 않는다.
        public int HoveredSlot { get; private set; } = -1;
        public event Action<int> HoveredSlotChanged;
        public void SetHoveredSlot(int index, bool hovered)
        {
            if (hovered) HoveredSlot = index;
            else if (HoveredSlot == index) HoveredSlot = -1;
            else return;
            HoveredSlotChanged?.Invoke(HoveredSlot);
        }
        public bool AssignSkill(int index, UISkillData skill)
        {
            if (index < 0 || index >= assigned.Length) return false;
            if (skill != null && (string.IsNullOrEmpty(skill.skillId) || Array.IndexOf(availableSkills, skill) < 0)) return false;
            assigned[index] = skill;
            if (itemHotbar != null) itemHotbar.Clear(index);
            slots[index].Display(skill);
            RefreshCooldown(index);
            return true;
        }

        // 핫바 칸끼리 옮기기. 인벤토리·능력치·스킬창이 열려 있어도 되지만(IsWindowOpen은 보지 않는다),
        // 이동 중·다른 턴·사망·시전/대상 선택·스킬 고르기·물약 등록 중에는 막는다.
        public bool CanEditHotbar(bool notify)
        {
            bool ready = !exitingToMainMenu && itemHotbar != null && itemHotbar.CanAct && !itemHotbar.IsAssigning &&
                editingSlot < 0 && !(skillPreview != null && skillPreview.BlocksMovement) && !(gameMenu != null && gameMenu.activeSelf);
            if (!ready && notify) Notify("Wait until movement and the current turn finish.");
            return ready;
        }
        public void BeginHotbarDrag(HotbarSlotView slot)
        {
            draggingSlot = slot;
            if (HoveredSlot >= 0) SetHoveredSlot(HoveredSlot, false); // 끄는 동안 핫바 툴팁을 닫는다
        }
        public void EndHotbarDrag(HotbarSlotView slot)
        {
            if (draggingSlot == slot) draggingSlot = null;
        }
        // Esc, HUD 꺼짐, 플레이어 재연결(InventoryUIBridge) 때 부른다. 등록은 그대로 두고 끌기만 취소한다.
        public void CancelHotbarDrag()
        {
            if (draggingSlot != null) draggingSlot.CancelDrag();
            draggingSlot = null;
        }

        // 두 칸의 스킬·아이템 등록을 한 번에 맞바꾼다(빈 칸이면 이동). AssignSkill/ItemHotbar.Assign을 이어 부르면
        // 서로 지우고 수량 0인 물약은 등록이 거부되므로 쓰지 않는다. 쿨타임은 skillId를 따라가고, 마나·턴·수량은 그대로다.
        public bool SwapSlots(int a, int b)
        {
            if (a == b || a < 0 || b < 0 || a >= assigned.Length || b >= assigned.Length || a >= slots.Length || b >= slots.Length) return false;
            (assigned[a], assigned[b]) = (assigned[b], assigned[a]);
            if (itemHotbar != null) itemHotbar.Swap(a, b);
            RefreshSlot(a);
            RefreshSlot(b);
            if (itemHotbar != null) itemHotbar.Refresh();
            return true;
        }
        // 프리셋 버튼과 F1~F3이 같이 쓴다. 등록 표시만 바꾸는 UI 동작이라 턴·MP·수량·재사용 대기는 그대로다.
        // NPC 대화·상점·끌기·물약 등록·스킬 고르기·대상 선택·시전·이동·적 턴·사망·메뉴 중이면 아무것도 바꾸지 않는다.
        public bool SelectHotbarPreset(int preset)
        {
            if (preset < 0 || preset >= skillPresets.Length || IsTypingText() || PlayerInputLock.IsLocked || UIDragIcon.IsDragging || !CanEditHotbar(true)) return false;
            if (preset != ActivePreset) ShowPreset(preset);
            return true;
        }
        private void ShowPreset(int preset)
        {
            ActivePreset = preset;
            if (itemHotbar != null) itemHotbar.ShowPreset(preset);
            for (int i = 0; i < assigned.Length && i < slots.Length; i++)
            {
                slots[i].Display(assigned[i]);
                RefreshCooldown(i);
            }
            if (itemHotbar != null) itemHotbar.Refresh();
            RefreshPresetHighlight();
        }
        private void RefreshPresetHighlight()
        {
            for (int i = 0; i < presetOutlines.Length; i++)
                if (presetOutlines[i] != null) presetOutlines[i].enabled = false;
            for (int i = 0; i < presetButtons.Length; i++)
                if (presetButtons[i] != null && presetButtons[i].TryGetComponent(out ButtonPressOffset press))
                    press.SetLatched(i == ActivePreset);
        }
        // 저장·씬 이동용: 프리셋 3개의 스킬·아이템 등록을 그대로 복사하고 고른 프리셋 번호를 돌려준다 (빈 칸은 null, 한 칸에는 하나만)
        public int CaptureHotbar(HotbarPreset[] presets)
        {
            for (int p = 0; p < skillPresets.Length && p < presets.Length; p++)
            {
                for (int i = 0; i < assigned.Length; i++)
                {
                    presets[p].Items[i] = itemHotbar != null ? itemHotbar.PresetItem(p, i) : null;
                    presets[p].Skills[i] = presets[p].Items[i] != null ? null : skillPresets[p][i];
                }
            }
            return ActivePreset;
        }
        // 저장·씬 이동 데이터로 프리셋 3개와 고른 번호를 되돌린다 (빈 칸 포함). 배운 스킬·사용 아이템인지는 불러오기 검사가 이미 확인했다.
        // 나중에 SkillUIBridge가 배운 스킬 목록을 다시 알려 줘도(SetAvailableSkills) 배운 스킬은 그대로 남는다.
        public void RestoreHotbar(HotbarPreset[] presets, int active)
        {
            CancelHotbarDrag();
            for (int p = 0; p < skillPresets.Length; p++)
            {
                HotbarPreset preset = presets != null && p < presets.Length ? presets[p] : null;
                for (int i = 0; i < assigned.Length; i++)
                {
                    bool hasItem = preset != null && preset.Items[i] != null;
                    skillPresets[p][i] = !hasItem && preset != null ? preset.Skills[i] : null;
                }
                if (itemHotbar != null) itemHotbar.RestorePreset(p, preset?.Items);
            }
            ShowPreset(Mathf.Clamp(active, 0, skillPresets.Length - 1));
        }
        // 아이템 칸은 ItemHotbar.Refresh가 수량과 함께 그린다. Display는 빛나는 테두리도 끈다.
        private void RefreshSlot(int index)
        {
            if (itemHotbar != null && itemHotbar.HasItem(index)) return;
            slots[index].Display(assigned[index]);
            RefreshCooldown(index);
        }
        // 배운 변형(예: Heavy Slash)이 대신하는 스킬(Slash)을 세 프리셋 모두에서 바꾼다. 다른 칸·아이템·프리셋 번호는 그대로다.
        public void ReplaceSkill(UISkillData from, UISkillData to)
        {
            if (from == null || to == null || from == to) return;
            for (int p = 0; p < skillPresets.Length; p++)
            {
                for (int i = 0; i < skillPresets[p].Length; i++)
                {
                    if (skillPresets[p][i] != from) continue;
                    skillPresets[p][i] = to;
                    if (p == ActivePreset && i < slots.Length) RefreshSlot(i);
                }
            }
        }
        public void SetAvailableSkills(UISkillData[] skills)
        {
            availableSkills = skills == null ? Array.Empty<UISkillData>() : (UISkillData[])skills.Clone();
            for (int i = 0; i < assigned.Length; i++)
                if (assigned[i] != null && Array.IndexOf(availableSkills, assigned[i]) < 0) AssignSkill(i, null);
            // 고르지 않은 프리셋에서도 같은 규칙으로 뺀다 (화면에 없으므로 값만 지운다)
            foreach (UISkillData[] preset in skillPresets)
                for (int i = 0; i < preset.Length; i++)
                    if (preset[i] != null && Array.IndexOf(availableSkills, preset[i]) < 0) preset[i] = null;
            foreach (Transform child in choices)
            {
                if (child.gameObject == choiceTemplate.gameObject) continue;
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }
            int count = 0;
            foreach (var skill in availableSkills)
            {
                if (skill == null || string.IsNullOrEmpty(skill.skillId)) continue;
                var button = Instantiate(choiceTemplate, choices);
                button.gameObject.SetActive(true);
                button.transform.Find("Icon").GetComponent<Image>().sprite = skill.icon;
                button.transform.Find("Name").GetComponent<Text>().text = skill.displayName;
                button.onClick.AddListener(() => SelectSkill(skill));
                count++;
            }
            choices.sizeDelta = new Vector2(choices.sizeDelta.x, Mathf.Max(112, Mathf.CeilToInt(count / 3f) * 112));
        }
        private void SelectSkill(UISkillData skill)
        {
            GameSfx.PlayUi(skill != null ? SfxId.UiConfirm : SfxId.UiBack);
            AssignSkill(editingSlot, skill);
            CloseWindows();
        }

        // 남은 시간은 게임 코드가 전달합니다. UI에서 쿨타임을 진행시키지 않습니다.
        public void SetSkillCooldown(string skillId, float remaining, float duration)
        {
            // 남아 있던 쿨타임이 이번에 0이 됐을 때만 칸을 한 번 빛낸다. 처음 0이나 계속 0인 경우는 빛나지 않는다.
            bool becameReady = cooldowns.GetValueOrDefault(skillId).remaining > 0 && remaining <= 0;
            cooldowns[skillId] = (Mathf.Max(0, remaining), Mathf.Max(0, duration));
            for (int i = 0; i < assigned.Length; i++)
            {
                RefreshCooldown(i);
                bool itemSlot = itemHotbar != null && itemHotbar.HasItem(i);
                if (itemSlot || assigned[i] == null || assigned[i].skillId != skillId) continue;
                // 빛나는 중에 바로 다시 써서 쿨타임이 생기면 빛을 끈다
                if (remaining > 0) slots[i].StopReadyGlow();
                else if (becameReady) slots[i].PlayReadyGlow();
            }
        }
        private void RefreshCooldown(int index)
        {
            if (itemHotbar != null && itemHotbar.HasItem(index)) return;
            var skill = assigned[index];
            var cooldown = skill != null ? cooldowns.GetValueOrDefault(skill.skillId) : default;
            slots[index].cooldown.fillAmount = cooldown.duration > 0 ? Mathf.Clamp01(cooldown.remaining / cooldown.duration) : 0;
            // 스킬 대기는 턴 단위라 정수로 보인다(예: 2)
            slots[index].cooldownText.text = cooldown.remaining > 0 ? cooldown.remaining.ToString("0.#") : "";
        }
        public void RequestSkill(int index)
        {
            if (IsWindowOpen || draggingSlot != null || index < 0 || index >= assigned.Length) return;
            if (itemHotbar != null && itemHotbar.HasItem(index)) { itemHotbar.Use(index); return; }
            var skill = assigned[index];
            if (skill == null) return;
            if (cooldowns.GetValueOrDefault(skill.skillId).remaining > 0)
            {
                GameSfx.PlayUi(SfxId.Error);
                Notify(skill.displayName + " is on cooldown.");
                return;
            }
            // 실제 사용 가능 여부와 스킬 효과는 게임 코드(SkillUIBridge → PlayerSkills)에서 처리하고 결과를 알립니다.
            skillRequested.Invoke(skill.skillId);
        }

        private bool CanOpenWindow()
        {
            if (skillPreview != null && skillPreview.IsCasting) return false;
            var player = FindAnyObjectByType<PlayerController>();
            if (player == null) return true; // Standalone UI preview.
            if (!player.IsActing && !player.HasQueuedMovement) return true;
            GameSfx.PlayUi(SfxId.Error);
            Notify("Stop moving before opening this window.");
            return false;
        }

        public void OpenSkillPicker(int slot)
        {
            if (slot < 0 || slot >= assigned.Length) return;
            if (draggingSlot != null || UIDragIcon.IsDragging) return;
            if (!CanOpenWindow()) return;
            if (itemHotbar != null) itemHotbar.Cancel();
            CloseWindows();
            editingSlot = slot;
            pickerTitle.text = "ASSIGN SLOT " + (slot + 1);
            picker.SetActive(true);
            choices.anchoredPosition = Vector2.zero;
            windowVisibilityChanged.Invoke(true);
        }
        public void SkipTurn()
        {
            if (IsWindowOpen || draggingSlot != null) return;
            FindAnyObjectByType<PlayerController>()?.SkipTurn();
        }
        // 퀘스트 창(J): 전투 중에는 열 수 없다. 이동 중이면 바로 멈추고, 걷던 한 칸이 끝나면 연다
        private bool questOpenPending;

        private bool PrepareQuestWindow()
        {
            if (TurnManager.Instance != null && TurnManager.Instance.IsInCombat)
            {
                questOpenPending = false;
                GameSfx.PlayUi(SfxId.Error);
                Notify("You cannot open quests during combat.");
                return false;
            }
            var player = FindAnyObjectByType<PlayerController>();
            if (player == null) return true;
            player.CancelAutoMovement();
            if (!player.IsActing) return true;
            questOpenPending = true;   // 한 칸 걷는 중: 끝나면 Update에서 연다
            return false;
        }

        private void TryOpenPendingQuest()
        {
            if (gameMenu != null && gameMenu.activeSelf)
            {
                questOpenPending = false;
                return;
            }
            var player = FindAnyObjectByType<PlayerController>();
            if (player != null && player.IsActing) return;
            questOpenPending = false;
            if (panels.Length > 1 && !panels[1].activeSelf) TogglePanel(1);
        }

        public void TogglePanel(int index)
        {
            if (gameMenu != null && gameMenu.activeSelf) return;
            if (panels[index].activeSelf)
            {
                ClosePanel(index);
                return;
            }
            if (index == 1 && !PrepareQuestWindow()) return;
            // 인벤토리·능력치/장비·스킬 창은 이동 중에도 연다 (열어 둔 채로 움직일 수 있는 창). 시전 중에는 열지 않는다
            if (AllowsMovement(index) ? (skillPreview != null && skillPreview.IsCasting) : !CanOpenWindow()) return;
            bool wasOpen = IsWindowOpen;
            picker.SetActive(false);
            editingSlot = -1;
            // Inventory and skills share the same side panel; stats stay open.
            if (index == 0 && panels.Length > 3)
            {
                panels[3].SetActive(false);
                panelOpenOrder.Remove(3);
            }
            if (index == 3)
            {
                panels[0].SetActive(false);
                panelOpenOrder.Remove(0);
            }
            panels[index].SetActive(true);
            panelOpenOrder.Remove(index);
            panelOpenOrder.Add(index);
            if (index == 1)
            {
                if (questBackdrop != null)
                {
                    questBackdrop.transform.SetAsLastSibling();
                    questBackdrop.SetActive(true);
                }
                panels[index].transform.SetAsLastSibling();
            }
            if (!wasOpen) windowVisibilityChanged.Invoke(true);
        }
        private void ClosePanel(int index)
        {
            bool wasOpen = IsWindowOpen;
            panels[index].SetActive(false);
            panelOpenOrder.Remove(index);
            if (index == 1 && questBackdrop != null) questBackdrop.SetActive(false);
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            if (wasOpen && !IsWindowOpen) windowVisibilityChanged.Invoke(false);
        }
        public void CloseWindows()
        {
            if (exitingToMainMenu || QuestEndingScreen.IsOpen) return;
            bool wasOpen = IsWindowOpen;
            if (itemHotbar != null) itemHotbar.Cancel();
            pauseSettings?.ReturnToPauseMenu();
            if (gameMenu != null) gameMenu.SetActive(false);
            foreach (var panel in panels) panel.SetActive(false);
            panelOpenOrder.Clear();
            questOpenPending = false;
            if (questBackdrop != null) questBackdrop.SetActive(false);
            picker.SetActive(false);
            editingSlot = -1;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            if (wasOpen) windowVisibilityChanged.Invoke(false);
        }
        public void ToggleGameMenu()
        {
            if (exitingToMainMenu || QuestEndingScreen.IsOpen) return;
            if (gameMenu == null) return;
            bool opening = !gameMenu.activeSelf;
            if (opening && !CanOpenWindow()) return;
            if (opening)
            {
                // Use the original close methods before opening the menu, so input locks,
                // event subscriptions and automatically opened inventories are restored.
                while (CloseExternalWindow()) { }
                questOpenPending = false;
                CancelHotbarDrag();
                if (skillPreview != null) skillPreview.Cancel();
                var athletics = FindAnyObjectByType<AthleticsRuntime>();
                if (athletics != null) athletics.HandleEscape();
                if (itemHotbar != null) itemHotbar.Cancel();
                if (editingSlot >= 0 || (picker != null && picker.activeSelf)) CloseWindows();
            }
            bool wasOpen = IsWindowOpen;
            if (!opening) pauseSettings?.ReturnToPauseMenu();
            gameMenu.SetActive(opening);
            if (opening) gameMenu.transform.SetAsLastSibling();
            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(null);
                if (opening && continueButton != null)
                    EventSystem.current.SetSelectedGameObject(continueButton.gameObject);
            }
            if (wasOpen != IsWindowOpen) windowVisibilityChanged.Invoke(IsWindowOpen);
        }
        public void ExitToMainMenu()
        {
            if (exitingToMainMenu || QuestEndingScreen.IsOpen) return;
            if (!Application.CanStreamedLevelBeLoaded(mainMenuSceneName))
            {
                Debug.LogError($"Scene '{mainMenuSceneName}' is missing from the build scene list.", this);
                Notify("MAIN MENU SCENE NOT FOUND");
                return;
            }
            // The EXIT confirm panel already warned that unsaved progress is lost,
            // so YES returns to the main menu right away (no save slot picker).
            StartCoroutine(FadeOutAndExit());
        }
        private System.Collections.IEnumerator FadeOutAndExit()
        {
            var input = gameMenu.GetComponent<CanvasGroup>();
            if (input == null) input = gameMenu.AddComponent<CanvasGroup>();
            exitingToMainMenu = true;
            input.interactable = false;
            input.blocksRaycasts = true;
            EventSystem.current?.SetSelectedGameObject(null);
            var cursor = gameMenu.GetComponent<PauseMenuCursor>();
            if (cursor != null)
            {
                cursor.Hide();
                cursor.enabled = false;
            }
            var fadeObject = new GameObject("Exit Fade", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            fadeObject.transform.SetParent(gameMenu.transform, false);
            var rect = fadeObject.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var image = fadeObject.GetComponent<Image>();
            image.color = new Color(0f, 0f, 0f, 0f);
            image.raycastTarget = true;
            fadeObject.transform.SetAsLastSibling();
            const float duration = 0.7f;
            for (float time = 0f; time < duration; time += Time.unscaledDeltaTime)
            {
                float alpha = Mathf.SmoothStep(0f, 1f, time / duration);
                image.color = new Color(0f, 0f, 0f, alpha);
                yield return null;
            }
            image.color = Color.black;
            Time.timeScale = 1f;
            SceneManager.LoadScene(mainMenuSceneName);
        }
        public void SetInventory(InventoryDisplayItem[] content)
        {
            if (content != null && content.Length > inventorySlots.Length)
                throw new ArgumentException($"This inventory view has {inventorySlots.Length} slots.", nameof(content));
            items = content == null ? Array.Empty<InventoryDisplayItem>() : (InventoryDisplayItem[])content.Clone();
            for (int i = 0; i < inventorySlots.Length; i++)
            {
                var item = i < items.Length ? items[i] : null;
                itemIcons[i].sprite = item?.icon;
                itemIcons[i].enabled = item?.icon != null;
                itemCounts[i].text = item != null && item.count > 1 ? item.count.ToString() : "";
            }
            SelectItem(-1);
        }
        public void SelectItem(int index)
        {
            var item = index >= 0 && index < items.Length ? items[index] : null;
            detailIcon.sprite = item?.icon;
            detailIcon.enabled = item?.icon != null;
            detailName.text = item != null ? item.name : "Select an item";
            detailText.text = item != null ? item.description : "";
            for (int i = 0; i < inventorySlots.Length; i++)
                inventorySlots[i].GetComponent<Outline>().effectColor = i == index && item != null
                    ? new Color(.73f, .55f, 1) : new Color(.38f, .34f, .61f);
        }
    }
}

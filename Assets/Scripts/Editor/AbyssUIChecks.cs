using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Abyss.UI.Editor
{
    [InitializeOnLoad]
    public static class AbyssUIChecks
    {
        static double readyAt;
        static AbyssUIChecks()
        {
            if (!SessionState.GetBool("AbyssUI.Validate", false)) return;
            readyAt = EditorApplication.timeSinceStartup + 2;
            EditorApplication.update += WhenReady;
        }
        static void WhenReady()
        {
            if (!EditorApplication.isPlaying || EditorApplication.timeSinceStartup < readyAt) return;
            EditorApplication.update -= WhenReady; SessionState.SetBool("AbyssUI.Validate", false);
            try { Validate(); if (Application.isBatchMode) EditorApplication.Exit(0); }
            catch (Exception error) { Debug.LogException(error); if (Application.isBatchMode) EditorApplication.Exit(1); }
        }
        [MenuItem("Abyss UI/Validate UI")]
        public static void Run()
        {
            if (Application.isPlaying) { SessionState.SetBool("AbyssUI.Validate", false); Validate(); return; }
            SessionState.SetBool("AbyssUI.Validate", true);
            readyAt = EditorApplication.timeSinceStartup + 2;
            EditorApplication.update -= WhenReady;
            EditorApplication.update += WhenReady;
            EditorApplication.EnterPlaymode();
        }
        static void Validate()
        {
            var scenePlayer = UnityEngine.Object.FindAnyObjectByType<PlayerController>();
            if ((scenePlayer != null && (scenePlayer.IsActing || scenePlayer.HasQueuedMovement)) ||
                (TurnManager.Instance != null && !TurnManager.Instance.CanPlayerAct))
                throw new InvalidOperationException("Run UI validation while the player is idle on their turn.");
            int count = 0;
            Action<bool, string> check = (ok, message) => { if (!ok) throw new Exception(message); count++; };
            var oldBackground = InputSystem.settings.backgroundBehavior;
            var oldEditorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AbyssUIBuilder.PrefabPath);
            var activeField = typeof(AbyssHUD).GetField("activeHUD", BindingFlags.Static | BindingFlags.NonPublic);
            var previousHUD = activeField.GetValue(null);
            var holder = UnityEngine.Object.Instantiate(prefab);
            var player = new GameObject("UI check player");
            try
            {
                var ui = holder.GetComponent<AbyssHUD>();
                var bridge = holder.GetComponent<UnitStatsUIBridge>();
                var slash = AssetDatabase.LoadAssetAtPath<UISkillData>(AbyssUIBuilder.SkillsPath + "/Slash.asset");
                var heal = AssetDatabase.LoadAssetAtPath<UISkillData>(AbyssUIBuilder.SkillsPath + "/Heal.asset");
                check(ui.slots.Length == 9 && ui.panels.Length == 4 && ui.closeButtons.Length == 4 &&
                    ui.inventorySlots.Length == 30 && ui.itemIcons.Length == 30 && ui.itemCounts.Length == 30 &&
                    ui.shortcuts.Length >= 4 && ui.skillsButton != null,
                    "Prefab references: nine hotbar slots, thirty inventory slots, four panels and separate skill button");
                check(slash != null && heal != null, "Validation skill assets exist");
                check(ui.availableSkills.Length == 0 && !ui.showSampleData, "Reusable prefab has no sample catalog");
                var hotbar = (RectTransform)holder.transform.Find("Hotbar");
                check(hotbar != null, "Editable hotbar exists");
                for (int i = 0; i < 4; i++)
                {
                    // shortcuts[3]은 턴 넘기기다. 검증 중 실제 게임 턴을 진행시키지 않는다.
                    var shortcut = i == 3 ? ui.skillsButton : ui.shortcuts[i];
                    check(shortcut != null && ui.panels[i] != null && ui.closeButtons[i] != null, "Window references");
                    var hover = shortcut.GetComponent<ShortcutTooltip>();
                    check(hover != null && hover.tooltip != null, "Shortcut tooltip references");
                    hover.OnPointerEnter(null); check(hover.tooltip.activeSelf, "Hover shows shortcut tooltip");
                    hover.OnPointerExit(null); check(!hover.tooltip.activeSelf, "Exit hides tooltip");
                    shortcut.onClick.Invoke(); check(ui.panels[i].activeSelf, "Click opens shortcut panel");
                    ui.closeButtons[i].onClick.Invoke(); check(!ui.panels[i].activeSelf, "Close button hides panel");
                    ui.CloseWindows();
                }
                ui.SetAvailableSkills(new[] { slash, heal });
                int requested = 0; string lastId = "";
                ui.skillRequested.AddListener(id => { requested++; lastId = id; });
                var update = typeof(AbyssHUD).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic);
                var inputUpdate = typeof(InputSystem).GetMethod("Update", BindingFlags.Static | BindingFlags.NonPublic, null, new[] { typeof(InputUpdateType) }, null);
                Action<Key> press = key => {
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState()); inputUpdate.Invoke(null, new object[] { InputUpdateType.Dynamic }); update.Invoke(ui, null);
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(key)); inputUpdate.Invoke(null, new object[] { InputUpdateType.Dynamic }); update.Invoke(ui, null);
                };
                Key[] numbers = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9 };
                for (int i = 0; i < 9; i++)
                {
                    check(ui.GetAssignedSkill(i) == null, "Hotbar starts empty");
                    check(ui.AssignSkill(i, heal), "Assign chosen skill");
                    press(numbers[i]); check(requested == i + 1 && lastId == heal.skillId, "Number key dispatches assigned skill");
                }
                ui.AssignSkill(0, slash); press(Key.Digit1);
                check(lastId == slash.skillId && requested == 10, "Replace skill without hard-coded slot mapping");
                ui.SetSkillCooldown(heal.skillId, 3, 6); press(Key.Digit2);
                check(requested == 10 && Mathf.Approximately(ui.slots[8].cooldown.fillAmount, .5f), "Shared skill cooldown and blocked cast");
                ui.AssignSkill(1, null); press(Key.Digit2);
                check(ui.picker.activeSelf && ui.IsWindowOpen && AbyssHUD.BlocksGameplayInput, "Empty slot opens selector and blocks world");
                ui.clearSlot.onClick.Invoke(); check(!ui.IsWindowOpen && ui.GetAssignedSkill(1) == null, "Clear slot action");
                Key[] keys = { Key.I, Key.J, Key.C, Key.K };
                for (int i = 0; i < keys.Length; i++)
                {
                    press(keys[i]); check(ui.panels[i].activeSelf && AbyssHUD.BlocksMovement == (i != 0), "Inventory allows movement; other windows block it");
                    press(Key.Digit1); check(requested == 10, "Modal blocks skill requests");
                    press(keys[i]); check(!ui.IsWindowOpen, "Same key closes its window");
                }
                press(Key.C); press(Key.I);
                check(ui.panels[2].activeSelf && ui.panels[0].activeSelf, "Stats and inventory coexist");
                press(Key.K);
                check(ui.panels[2].activeSelf && ui.panels[3].activeSelf && !ui.panels[0].activeSelf,
                    "Skills replace inventory and preserve stats");
                press(Key.I);
                check(ui.panels[0].activeSelf && !ui.panels[3].activeSelf, "Inventory replaces skills");
                press(Key.J);
                check(ui.panels[0].activeSelf && ui.panels[2].activeSelf && ui.panels[1].activeSelf &&
                    ui.questBackdrop != null && ui.questBackdrop.activeSelf, "Quest preserves side panels and dims background");
                check(ui.panels[1].transform.GetSiblingIndex() > ui.questBackdrop.transform.GetSiblingIndex() &&
                    ui.questBackdrop.transform.GetSiblingIndex() > ui.panels[0].transform.GetSiblingIndex() &&
                    ui.questBackdrop.transform.GetSiblingIndex() > ui.panels[2].transform.GetSiblingIndex(), "Quest is in front of side panels");
                ui.CloseWindows();
                press(Key.I); press(Key.Escape); check(!ui.IsWindowOpen, "Escape closes");
                press(Key.Escape); check(ui.gameMenu.activeSelf, "Escape opens game menu");
                ui.continueButton.onClick.Invoke(); check(!ui.gameMenu.activeSelf, "Continue closes game menu");
                ui.SetMana(25, 100); check(ui.manaFill.fillAmount == .25f && ui.manaText.text == "MP  25 / 100", "Mana UI API");
                ui.SetMana(0, 0); check(ui.manaFill.fillAmount == 0 && ui.manaText.text == "MP  -- / --", "Unbound mana UI");
                var stats = player.AddComponent<UnitStats>(); bridge.Bind(stats); stats.TakeDamage(12);
                check(ui.hpText.text == "HP  90 / 100" && Mathf.Approximately(ui.hpFill.fillAmount, .9f), "Real UnitStats health event");
                ui.SetInventory(new[] { new InventoryDisplayItem { name = "Test item", count = 5, icon = slash.icon, description = "Details" } });
                ui.inventorySlots[0].onClick.Invoke(); check(ui.detailName.text == "Test item" && ui.itemCounts[0].text == "5", "Inventory selection and stack count without prefix");
                ui.SetInventory(Array.Empty<InventoryDisplayItem>()); check(!ui.itemIcons[0].enabled && !ui.detailIcon.enabled, "Inventory clear");
                ui.SetAvailableSkills(new[] { slash }); check(ui.GetAssignedSkill(8) == null, "Unavailable skills removed from hotbar");
                ui.AssignSkill(1, slash);
                ui.SetSkillCooldown(slash.skillId, 4, 2);
                check(ui.slots[0].cooldown.fillAmount == 1 && ui.slots[1].cooldown.fillAmount == 1, "Cooldown clamps and updates duplicate slots");
                ui.SetSkillCooldown(slash.skillId, 4, 0);
                ui.RequestSkill(0);
                check(requested == 10 && ui.slots[0].cooldown.fillAmount == 0, "Zero duration hides fill but remaining time blocks cast");
                ui.AssignSkill(1, null);
                check(ui.slots[1].cooldown.fillAmount == 0 && ui.slots[1].cooldownText.text == "", "Cleared slot has no cooldown");
                ui.SetSkillCooldown(slash.skillId, -1, -1);
                ui.RequestSkill(0);
                check(requested == 11 && ui.slots[0].cooldownText.text == "", "Negative cooldown clamps to zero and allows cast");
                Directory.CreateDirectory("Logs");
                File.WriteAllText("Logs/abyss-ui-checks.txt", "PASS: " + count + " UI integration checks.");
                Debug.Log("ABYSS_UI_CHECKS_PASS: " + count);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(holder); UnityEngine.Object.DestroyImmediate(player);
                activeField.SetValue(null, previousHUD);
                InputSystem.RemoveDevice(keyboard);
                InputSystem.settings.backgroundBehavior = oldBackground;
                InputSystem.settings.editorInputBehaviorInPlayMode = oldEditorInput;
            }
        }
    }
}

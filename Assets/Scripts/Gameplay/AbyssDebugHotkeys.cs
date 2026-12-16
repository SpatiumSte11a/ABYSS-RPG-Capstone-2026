
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Abyss.UI;

public sealed class AbyssDebugHotkeys : MonoBehaviour
{
    private static AbyssDebugHotkeys instance;

    private bool hudHidden;

    private sealed class CanvasState
    {
        public Canvas canvas;
        public bool enabled;
        public CanvasGroup group;
        public bool blocksRaycasts;
        public bool interactable;
        public bool addedGroup;
    }

    private readonly List<CanvasState> hiddenCanvases = new();

    private readonly Dictionary<Renderer, bool> hiddenMarkers = new();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        instance = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        if (instance != null)
            return;

        GameObject helper = new GameObject("ABYSS Debug Hotkeys");
        instance = helper.AddComponent<AbyssDebugHotkeys>();

        DontDestroyOnLoad(helper);

        Debug.Log("ABYSS Debug Hotkeys ready: F7-F11");
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        RestoreHUD();
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        RestoreHUD();
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;

        if (keyboard == null)
            return;

        if (keyboard.f7Key.wasPressedThisFrame)
        {
            Debug.Log("DEBUG F7: Key detected");

            if (keyboard.leftShiftKey.isPressed ||
                keyboard.rightShiftKey.isPressed)
            {
                ClearBag();
            }
            else
            {
                try
                {
                    ToggleHUD();
                }
                catch (System.Exception exception)
                {
                    Debug.LogException(exception);
                    RestoreHUD();
                }
            }

            return;
        }

        if (keyboard.f8Key.wasPressedThisFrame)
        {
            ToggleFog();
            return;
        }

        if (keyboard.f9Key.wasPressedThisFrame)
        {
            RegenerateDungeon();
            return;
        }

        if (keyboard.f10Key.wasPressedThisFrame)
        {
            bool fullTest =
                keyboard.leftCtrlKey.isPressed ||
                keyboard.rightCtrlKey.isPressed;

            SetLevelOrFullTest(fullTest);
            return;
        }

        if (keyboard.f11Key.wasPressedThisFrame)
        {
            RestoreHealthAndMana();
            return;
        }
    }

    private void LateUpdate()
    {
        if (!hudHidden)
            return;

        Keyboard keyboard = Keyboard.current;

        if (PlayerInputLock.IsLocked ||
            AbyssHUD.HasOpenWindow ||
            (TurnManager.Instance != null &&
             TurnManager.Instance.CurrentState == TurnState.GameOver))
        {
            RestoreHUD();
            return;
        }

        if (keyboard == null)
            return;

        if (keyboard.escapeKey.wasPressedThisFrame ||
            keyboard.iKey.wasPressedThisFrame ||
            keyboard.jKey.wasPressedThisFrame ||
            keyboard.cKey.wasPressedThisFrame ||
            keyboard.kKey.wasPressedThisFrame ||
            keyboard.mKey.wasPressedThisFrame)
        {
            RestoreHUD();
        }
    }

    private void ToggleHUD()
    {
        if (hudHidden)
        {
            RestoreHUD();
            return;
        }

        if (FindFirstObjectByType<PlayerController>() == null)
        {
            Debug.LogWarning("F7: No active player");
            return;
        }

        hudHidden = true;

        foreach (Canvas canvas in
                 FindObjectsByType<Canvas>(FindObjectsSortMode.None))
        {
            if (canvas == null)
                continue;

            if (canvas.rootCanvas.renderMode == RenderMode.WorldSpace)
                continue;

            string objectName = canvas.gameObject.name.ToLowerInvariant();

            if (objectName.Contains("fade") ||
                objectName.Contains("transition") ||
                objectName.Contains("loading"))
                continue;

            CanvasGroup group = canvas.GetComponent<CanvasGroup>();

            bool addedGroup = group == null;

            if (addedGroup)
                group = canvas.gameObject.AddComponent<CanvasGroup>();

            hiddenCanvases.Add(new CanvasState
            {
                canvas = canvas,
                enabled = canvas.enabled,
                group = group,
                blocksRaycasts = group.blocksRaycasts,
                interactable = group.interactable,
                addedGroup = addedGroup
            });

            group.blocksRaycasts = false;
            group.interactable = false;

            canvas.enabled = false;

            Debug.Log("F7 hidden: " + canvas.gameObject.name);
        }

        foreach (TutorialMarker marker in
                 FindObjectsByType<TutorialMarker>(FindObjectsSortMode.None))
        {
            SpriteRenderer renderer = marker.GetComponent<SpriteRenderer>();

            if (renderer == null)
                continue;

            if (!hiddenMarkers.ContainsKey(renderer))
                hiddenMarkers.Add(renderer, renderer.forceRenderingOff);

            renderer.forceRenderingOff = true;
        }

        Debug.Log("DEBUG F7: HUD hidden | Canvases: " +
                  hiddenCanvases.Count);
    }

    private void RestoreHUD()
    {
        bool wasHidden = hudHidden;

        hudHidden = false;

        foreach (CanvasState state in hiddenCanvases)
        {
            if (state.canvas != null)
                state.canvas.enabled = state.enabled;

            if (state.group == null)
                continue;

            state.group.blocksRaycasts = state.blocksRaycasts;
            state.group.interactable = state.interactable;

            if (state.addedGroup)
                Destroy(state.group);
        }

        hiddenCanvases.Clear();

        foreach (var marker in hiddenMarkers)
        {
            if (marker.Key != null)
                marker.Key.forceRenderingOff = marker.Value;
        }

        hiddenMarkers.Clear();

        if (wasHidden)
            Debug.Log("DEBUG F7: HUD restored");
    }

    private static void ClearBag()
    {
        PlayerProgression progression =
            GetReadyProgression("Shift+F7");

        if (progression == null)
            return;

        PlayerInventory inventory =
            progression.GetComponent<PlayerInventory>();

        if (inventory == null)
            return;

        int removed = 0;

        for (int i = 0; i < inventory.Slots.Count; i++)
        {
            ItemStack stack = inventory.Slots[i];

            if (stack == null || stack.Item == null)
                continue;

            if (stack.Item.category == ItemCategory.Quest)
                continue;

            if (inventory.Remove(i, stack.Count) > 0)
                removed++;
        }

        Notify("DEBUG Shift+F7: Bag cleared (" +
               removed + " stacks)");
    }

    private static void ToggleFog()
    {
        FogOfWar fog = FindFirstObjectByType<FogOfWar>();

        if (fog == null)
        {
            Debug.LogWarning("F8: No active FogOfWar");
            return;
        }

        fog.ToggleDebugRevealAll();

        Notify("DEBUG F8: Fog " +
               (fog.DebugRevealAll ? "revealed" : "normal"));
    }

    private static void RegenerateDungeon()
    {
        DungeonTestReloader reloader =
            FindFirstObjectByType<DungeonTestReloader>();

        if (reloader != null)
        {
            reloader.RegenerateDungeon();
            return;
        }

        if (FindFirstObjectByType<DungeonBuilder>() == null)
        {
            Debug.LogWarning("F9: No procedural dungeon in this scene");
            return;
        }

        Scene scene = SceneManager.GetActiveScene();

        if (scene.buildIndex < 0)
        {
            Debug.LogWarning("F9: Scene is not in Build Settings");
            return;
        }

        Debug.Log("DEBUG F9: Regenerating dungeon");

        Time.timeScale = 1f;
        SceneManager.LoadScene(scene.buildIndex);
    }

    private static PlayerProgression GetReadyProgression(string shortcut)
    {
        PlayerProgression progression =
            FindFirstObjectByType<PlayerProgression>();

        if (progression == null)
        {
            Debug.LogWarning(shortcut + ": No active player");
            return null;
        }

        PlayerPersistence persistence =
            progression.GetComponent<PlayerPersistence>();

        if (persistence != null && !persistence.IsRestored)
        {
            Debug.LogWarning(shortcut + ": Player data is loading");
            return null;
        }

        return progression;
    }

    private static void SetLevelOrFullTest(bool fullTest)
    {
        string shortcut = fullTest ? "Ctrl+F10" : "F10";

        PlayerProgression progression =
            GetReadyProgression(shortcut);

        if (progression == null)
            return;

        int previousLevel = progression.Level;

        if (previousLevel < PlayerProgression.MaxLevel)
        {
            long remainingXP = -(long)progression.CurrentXP;

            for (int level = previousLevel;
                 level < PlayerProgression.MaxLevel;
                 level++)
            {
                remainingXP += PlayerProgression.RequiredXPFor(level);
            }

            if (remainingXP <= 0 || remainingXP > int.MaxValue)
            {
                Debug.LogError(shortcut + ": Invalid XP calculation");
                return;
            }

            progression.AddExperience((int)remainingXP);
        }

        if (fullTest)
        {
            CharacterAttributes attributes =
                progression.GetComponent<CharacterAttributes>();

            if (attributes != null)
            {
                int[] maximums =
                {
                    CharacterAttributes.MaxValue,
                    CharacterAttributes.MaxValue,
                    CharacterAttributes.MaxValue,
                    CharacterAttributes.MaxValue,
                    CharacterAttributes.MaxValue
                };

                attributes.Restore(maximums, 0);
            }

            progression.GrantSkillPoints(
                Mathf.Max(0, 100 - progression.SkillPoints));

            PlayerGold.Add(
                Mathf.Max(0, 100000 - PlayerGold.Amount));
        }
        else
        {
            PlayerGold.Add(10000);
        }

        Notify(
            "DEBUG " + shortcut +
            ": Level " + previousLevel +
            " -> " + progression.Level +
            " | SP: " + progression.SkillPoints +
            " | AP: " + progression.AttributePoints +
            " | Gold: " + PlayerGold.Amount);
    }

    private static void RestoreHealthAndMana()
    {
        PlayerProgression progression =
            GetReadyProgression("F11");

        if (progression == null)
            return;

        UnitStats stats = progression.GetComponent<UnitStats>();

        if (stats == null || stats.IsDead)
        {
            Debug.LogWarning("F11: Player is missing or dead");
            return;
        }

        stats.Heal(
            Mathf.Max(0, stats.MaxHealth - stats.CurrentHealth));

        stats.RestoreMana(
            Mathf.Max(0, stats.MaxMana - stats.CurrentMana));

        Notify(
            "DEBUG F11: HP " +
            stats.CurrentHealth + "/" + stats.MaxHealth +
            " | MP " +
            stats.CurrentMana + "/" + stats.MaxMana);
    }

    private static void Notify(string message)
    {
        Debug.Log(message);
        AbyssHUD.Notify(message);
    }
}

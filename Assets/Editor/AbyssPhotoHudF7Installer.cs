
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public sealed class AbyssPhotoHudF7 : MonoBehaviour
{
    private static AbyssPhotoHudF7 instance;

    private sealed class CanvasState
    {
        public Canvas canvas;
        public bool enabled;
        public CanvasGroup group;
        public float alpha;
        public bool blocksRaycasts;
        public bool interactable;
        public bool addedGroup;
    }

    private readonly Dictionary<Canvas, CanvasState> canvases =
        new Dictionary<Canvas, CanvasState>();

    private readonly Dictionary<Renderer, bool> markers =
        new Dictionary<Renderer, bool>();

    private bool hidden;

    [RuntimeInitializeOnLoadMethod(
        RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        instance = null;
    }

    [RuntimeInitializeOnLoadMethod(
        RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        if (instance != null)
            return;

        GameObject helper =
            new GameObject("ABYSS Photo Mode F7");

        instance = helper.AddComponent<AbyssPhotoHudF7>();

        DontDestroyOnLoad(helper);

        Debug.Log("[F7] Photo mode ready");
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

        if (keyboard.f7Key.wasPressedThisFrame &&
            !keyboard.leftShiftKey.isPressed &&
            !keyboard.rightShiftKey.isPressed &&
            !keyboard.leftCtrlKey.isPressed &&
            !keyboard.rightCtrlKey.isPressed &&
            !keyboard.leftAltKey.isPressed &&
            !keyboard.rightAltKey.isPressed)
        {
            Debug.Log("[F7] Key pressed");

            if (hidden)
                RestoreHUD();
            else
                HideHUD();

            return;
        }

        if (!hidden)
            return;

        if (keyboard.escapeKey.wasPressedThisFrame ||
            keyboard.iKey.wasPressedThisFrame ||
            keyboard.jKey.wasPressedThisFrame ||
            keyboard.cKey.wasPressedThisFrame ||
            keyboard.kKey.wasPressedThisFrame ||
            keyboard.mKey.wasPressedThisFrame ||
            keyboard.eKey.wasPressedThisFrame ||
            (TurnManager.Instance != null &&
             TurnManager.Instance.CurrentState == TurnState.GameOver))
        {
            RestoreHUD();
        }
    }

    private void HideHUD()
    {
        if (FindFirstObjectByType<PlayerController>() == null)
        {
            Debug.Log("[F7] No player in the current scene");
            return;
        }

        hidden = true;

        foreach (Canvas canvas in
                 FindObjectsByType<Canvas>(
                     FindObjectsSortMode.None))
        {
            if (canvas.renderMode == RenderMode.WorldSpace)
                continue;

            HideCanvas(canvas);
        }

        foreach (TutorialMarker marker in
                 FindObjectsByType<TutorialMarker>(
                     FindObjectsSortMode.None))
        {
            SpriteRenderer renderer =
                marker.GetComponent<SpriteRenderer>();

            if (renderer == null)
                continue;

            if (!markers.ContainsKey(renderer))
                markers.Add(renderer, renderer.forceRenderingOff);

            renderer.forceRenderingOff = true;
        }

        Debug.Log(
            "[F7] HUD hidden | Canvases: " +
            canvases.Count +
            " | Markers: " + markers.Count);
    }

    private void HideCanvas(Canvas canvas)
    {
        if (canvas == null || canvases.ContainsKey(canvas))
            return;

        CanvasGroup group = canvas.GetComponent<CanvasGroup>();

        bool addedGroup = group == null;

        if (addedGroup)
            group = canvas.gameObject.AddComponent<CanvasGroup>();

        CanvasState state = new CanvasState
        {
            canvas = canvas,
            enabled = canvas.enabled,
            group = group,
            alpha = group.alpha,
            blocksRaycasts = group.blocksRaycasts,
            interactable = group.interactable,
            addedGroup = addedGroup
        };

        canvases.Add(canvas, state);

        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;

        canvas.enabled = false;

        Debug.Log("[F7] Hidden: " + canvas.gameObject.name);
    }

    private void RestoreHUD()
    {
        bool wasHidden = hidden;

        foreach (CanvasState state in canvases.Values)
        {
            if (state.canvas != null)
                state.canvas.enabled = state.enabled;

            if (state.group == null)
                continue;

            state.group.alpha = state.alpha;
            state.group.blocksRaycasts = state.blocksRaycasts;
            state.group.interactable = state.interactable;

            if (state.addedGroup)
                Destroy(state.group);
        }

        canvases.Clear();

        foreach (var pair in markers)
        {
            if (pair.Key != null)
                pair.Key.forceRenderingOff = pair.Value;
        }

        markers.Clear();

        hidden = false;

        if (wasHidden)
            Debug.Log("[F7] HUD restored");
    }
}

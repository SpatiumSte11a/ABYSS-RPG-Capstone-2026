using System;
using System.IO;
using System.Linq;
using Abyss.UI;
using Abyss.UI.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// Keeps the in-game ESC menu and its selection cursors visually aligned with the main menu scene.
public static class PauseMenuThemeApplier
{
    private const string RequestPath = "Library/apply-pause-menu-theme.request";
    private const string ButtonPath = "Assets/Art/MainMenu/Source/MM_Button.png";
    private const string FramePath = "Assets/Art/MainMenu/Source/MM_Frame.png";
    private const string SliderTrackPath = "Assets/Art/MainMenu/Source/MM_SliderTrack.png";
    private const string SliderThumbPath = "Assets/Art/MainMenu/Source/MM_SliderThumb.png";
    private const string TogglePath = "Assets/Art/MainMenu/Source/MM_Toggle.png";
    private const string ArrowRightPath = "Assets/Art/MainMenu/Source/MM_ArrowRight.png";
    private const string ArrowLeftPath = "Assets/Art/MainMenu/Source/MM_ArrowLeft.png";
    private static readonly Color Ink = Hex(0x16142D);
    private static readonly Color NormalText = new Color(0.72f, 0.75f, 0.90f);
    private static readonly Color SelectedText = new Color(0.92f, 0.81f, 0.70f);

    [InitializeOnLoadMethod]
    private static void QueueRequestedApply()
    {
        if (!File.Exists(RequestPath)) return;
        EditorApplication.delayCall += ApplyRequested;
    }

    private static void ApplyRequested()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            EditorApplication.delayCall += ApplyRequested;
            return;
        }
        File.Delete(RequestPath);
        Apply();
    }

    [MenuItem("AbyssRPG/UI/Apply Main Menu Theme to ESC Menu")]
    public static void Apply()
    {
        AssetDatabase.Refresh();
        var root = PrefabUtility.LoadPrefabContents(AbyssUIBuilder.PrefabPath);
        try
        {
            var hud = root.GetComponentInChildren<AbyssHUD>(true);
            if (hud == null || hud.gameMenu == null)
                throw new InvalidOperationException("AbyssHUD or its Game Menu reference is missing.");

            var font = UIFontTools.LoadOrCreateTheme().Resolve();
            foreach (var label in root.GetComponentsInChildren<Text>(true)) label.font = font;

            var menu = hud.gameMenu;
            var settingsMenu = menu.GetComponent<PauseSettingsMenu>() ?? menu.AddComponent<PauseSettingsMenu>();
            settingsMenu.SetTheme(
                SpriteAt(FramePath, "MM_Frame_0"),
                SpriteAt(SliderTrackPath, "MM_SliderTrack_0"),
                SpritesAt(SliderThumbPath),
                SpritesAt(TogglePath),
                SpriteAt(ArrowRightPath, "MM_ArrowRight_2"),
                SpriteAt(ArrowLeftPath, "MM_ArrowLeft_2"));
            var overlay = menu.GetComponent<Image>();
            overlay.sprite = null;
            overlay.type = Image.Type.Simple;
            overlay.color = new Color(0.025f, 0.02f, 0.07f, 0.82f);

            var frame = menu.transform.Find("Panel")?.GetComponent<Image>();
            if (frame != null)
            {
                frame.sprite = SpriteAt(FramePath, "MM_Frame_0");
                frame.type = Image.Type.Sliced;
                frame.color = Color.white;
                frame.pixelsPerUnitMultiplier = 1f / 3f;
                var rect = (RectTransform)frame.transform;
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.anchoredPosition = new Vector2(0f, -34f);
                rect.sizeDelta = new Vector2(390f, 520f);
            }

            foreach (Transform child in menu.transform)
                if (child.name == "LOG" || child.name == "Label") child.gameObject.SetActive(false);

            var buttons = new[] { FindButton(menu, "CONTINUE"), FindButton(menu, "SAVE GAME"), FindButton(menu, "LOAD GAME"), FindButton(menu, "SETTINGS"), FindButton(menu, "EXIT") };
            float[] y = { 70f, 8f, -54f, -116f, -178f };
            for (int i = 0; i < buttons.Length; i++) ThemeButton(buttons[i], y[i]);

            var logo = menu.transform.Find("ABYSS RPG Logo") as RectTransform;
            if (logo != null) { logo.anchoredPosition = new Vector2(0f, 182f); logo.sizeDelta = new Vector2(360f, 144f); }

            PrefabUtility.SaveAsPrefabAsset(root, AbyssUIBuilder.PrefabPath);
            AssetDatabase.SaveAssets();
            Debug.Log($"ESC menu now uses the Main Menu frame/button theme and '{font.name}' on all HUD text.");
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    private static Button FindButton(GameObject menu, string name)
    {
        var button = menu.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.name == name);
        if (button == null) throw new InvalidOperationException($"Pause menu button '{name}' is missing.");
        return button;
    }

    private static void ThemeButton(Button button, float y)
    {
        var image = button.GetComponent<Image>();
        image.sprite = SpriteAt(ButtonPath, "MM_Button_0");
        image.type = Image.Type.Sliced;
        image.color = Color.white;
        image.pixelsPerUnitMultiplier = 1f / 3f;
        button.transition = Selectable.Transition.SpriteSwap;
        button.spriteState = new SpriteState
        {
            highlightedSprite = SpriteAt(ButtonPath, "MM_Button_1"), selectedSprite = SpriteAt(ButtonPath, "MM_Button_1"),
            pressedSprite = SpriteAt(ButtonPath, "MM_Button_2"), disabledSprite = SpriteAt(ButtonPath, "MM_Button_4")
        };

        var rect = (RectTransform)button.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(0f, y);
        rect.sizeDelta = new Vector2(300f, 56f);

        var labels = button.GetComponentsInChildren<Text>(true);
        foreach (var label in labels)
        {
            label.color = NormalText;
            label.fontSize = Mathf.Max(label.fontSize, 20);
            label.fontStyle = FontStyle.Bold;
            var shadow = label.GetComponent<Shadow>() ?? label.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(Ink.r, Ink.g, Ink.b, 0.9f);
            shadow.effectDistance = new Vector2(2f, -2f);
        }

        var selectable = button.GetComponent<MainMenuSelectable>() ?? button.gameObject.AddComponent<MainMenuSelectable>();
        selectable.labels = labels;
        selectable.normalColor = NormalText;
        selectable.selectedColor = SelectedText;
        selectable.disabledColor = new Color(0.36f, 0.38f, 0.5f);
        selectable.cursorTarget = rect;

        var press = button.GetComponent<ButtonPressOffset>() ?? button.gameObject.AddComponent<ButtonPressOffset>();
        press.content = labels.Length > 0 ? labels[0].rectTransform : rect;
        press.distance = 2f;
    }

    private static Sprite SpriteAt(string path, string name) => AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().First(s => s.name == name);
    private static Sprite[] SpritesAt(string path) => AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().OrderBy(s => s.name).ToArray();
    private static Color Hex(int value) => new Color(((value >> 16) & 255) / 255f, ((value >> 8) & 255) / 255f, (value & 255) / 255f);
}

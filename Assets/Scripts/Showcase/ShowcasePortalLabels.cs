using System;
using System.Collections.Generic;
using System.Reflection;
using Abyss;
using Abyss.UI;
using UnityEngine;
using UnityEngine.UI;

// Scene-local presentation only. Existing portal destinations, entry guards,
// boss signals, and campaign signs are not modified.
[DisallowMultipleComponent]
public sealed class ShowcasePortalLabels : MonoBehaviour
{
    public FloatingText signPrefab;
    [Min(0.1f)] public float height = 1.05f;
    private const string LabelName = "Showcase Portal Label";
    private static readonly FieldInfo TargetField = typeof(ScenePortal).GetField("targetScene", BindingFlags.Instance | BindingFlags.NonPublic);
    private readonly Dictionary<ScenePortal, FloatingText> labels = new();
    private readonly List<ScenePortal> remove = new();
    private float nextScan;
    private GameLanguage language;
    private bool languageReady;

    private void OnEnable()
    {
        if (!ShowcaseSession.IsShowcaseScene(gameObject.scene.name)) { enabled = false; return; }
        if (signPrefab == null || TargetField == null || TargetField.FieldType != typeof(string))
        { Debug.LogError("[Showcase labels] Missing FloatingText prefab or ScenePortal targetScene field.", this); enabled = false; return; }
        nextScan = 0f;
        languageReady = false;
        Localization.Changed += OnLanguageChanged;
    }
    private void OnDisable() { Localization.Changed -= OnLanguageChanged; }
    private void OnLanguageChanged() { nextScan = 0f; languageReady = false; }

    private void LateUpdate()
    {
        if (Time.unscaledTime < nextScan && languageReady && language == Localization.Language) return;
        nextScan = Time.unscaledTime + 0.15f;
        language = Localization.Language;
        languageReady = true;
        var hub = gameObject.scene.name == "Showcase" ? FindFirstObjectByType<ShowcaseLayout>() : null;
        foreach (var portal in FindObjectsByType<ScenePortal>(FindObjectsSortMode.None))
        {
            if (portal == null || portal.gameObject.scene != gameObject.scene) continue;
            bool isSelector = hub != null && hub.dungeonPortal == portal;
            // The HUB selector intentionally disables ScenePortal. Other disabled
            // portals may still be in the middle of the original boss animation.
            if (!isSelector && !portal.isActiveAndEnabled) { Hide(portal); continue; }
            string target = (string)TargetField.GetValue(portal);
            string caption = Caption(isSelector, target);
            if (string.IsNullOrEmpty(caption)) { Hide(portal); continue; }
            if (!labels.TryGetValue(portal, out var sign) || sign == null)
            {
                sign = Instantiate(signPrefab, portal.transform.position + Vector3.up * height, Quaternion.identity);
                sign.transform.SetParent(portal.transform, true);
                sign.name = LabelName;
                if (!sign.TryGetComponent(out LocalizationIgnore ignore)) sign.gameObject.AddComponent<LocalizationIgnore>();
                if (sign.transform is RectTransform rect) rect.sizeDelta = new Vector2(200f, 24f);
                var label = sign.GetComponentInChildren<Text>(true);
                if (label != null)
                {
                    label.fontSize = 11;
                    label.alignment = TextAnchor.MiddleCenter;
                    label.horizontalOverflow = HorizontalWrapMode.Overflow;
                    label.verticalOverflow = VerticalWrapMode.Overflow;
                    label.raycastTarget = false;
                    var outline = label.GetComponent<Outline>();
                    if (outline == null) outline = label.gameObject.AddComponent<Outline>();
                    outline.effectColor = new Color(0.04f, 0.03f, 0.08f, 0.95f);
                    outline.effectDistance = new Vector2(1f, -1f);
                    var settings = Resources.Load<LocalizationSettings>(LocalizationSettings.ResourcePath);
                    if (settings != null && settings.uiFont != null) label.font = settings.uiFont;
                }
                labels[portal] = sign;
            }
            // The original exit code can create a sign after the portal opens.
            // Hide only those known legacy sign objects on this demo portal.
            foreach (var old in portal.GetComponentsInChildren<FloatingText>(true))
                if (old != sign && old.name.StartsWith("ExitSign_", StringComparison.Ordinal)) old.gameObject.SetActive(false);
            sign.transform.position = portal.transform.position + Vector3.up * height;
            sign.gameObject.SetActive(true);
            var text = sign.GetComponentInChildren<Text>(true);
            if (text != null && text.text != caption) sign.ShowPersistent(caption, new Color(1f, .92f, .55f));
            // Force world label above canopy/fog without altering portal sprite ordering.
            var canvas = sign.GetComponentInChildren<Canvas>(true);
            if (canvas != null)
            {
                canvas.overrideSorting = true;
                var layers = SortingLayer.layers;
                if (layers.Length > 0) canvas.sortingLayerID = layers[layers.Length - 1].id;
                canvas.sortingOrder = 32760;
            }
        }
        remove.Clear();
        foreach (var entry in labels) if (entry.Key == null || entry.Value == null) remove.Add(entry.Key);
        foreach (var portal in remove) labels.Remove(portal);
    }
    private void Hide(ScenePortal portal)
    {
        if (labels.TryGetValue(portal, out var label) && label != null) label.gameObject.SetActive(false);
    }
    public static string Localized(string en, string ko, string ru) => Localization.Language switch
    {
        GameLanguage.Korean => ko,
        GameLanguage.Russian => ru,
        _ => en
    };
    private static string Caption(bool selector, string destination)
    {
        if (selector) return Localized("Dungeon Select", "던전 선택", "Выбор подземелья");
        switch (destination)
        {
            case "Showcase": return Localized("Return to HUB", "거점으로 돌아가기", "Вернуться в хаб");
            case "Showcase_Goblins": return Localized("To Floor 1", "지하 1층으로", "На 1-й этаж");
            case "Showcase_Skeletons": return Localized("To Floor 2", "지하 2층으로", "На 2-й этаж");
            case "Showcase_Golems": return Localized("To Floor 3", "지하 3층으로", "На 3-й этаж");
            case "Showcase_Desert": return Localized("To Floor 4", "지하 4층으로", "На 4-й этаж");
            case "Showcase_SlimeForest": return Localized("Slime Forest", "슬라임 숲", "Лес слаймов");
            default: return null;
        }
    }
}

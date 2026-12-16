using System.Collections.Generic;
using System.IO;
using System.Text;
using Abyss;
using Abyss.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 번역한 글이 글자 상자에 들어가는지 검사한다 (AbyssRPG > Localization > Check Text Fit ...).
// Assets/Prefabs의 프리팹과 빌드 씬에 놓인 모든 UI Text를 게임과 같은 글꼴·크기로 재 본다. 아무것도 저장하지 않는다.
//  - 줄어듦: 실행 중 UITextLocalizer가 글자를 줄여서 맞춘다 (괜찮지만 많이 줄면 읽기 어렵다)
//  - 넘침:   가장 작게 줄여도 넘친다 → 번역을 짧게 고치거나 상자를 키운다
//  - 번역 없음: 표에 없어서 영어로 보인다
// 코드가 실행 중에 넣는 글(퀘스트, 대화, 상점 목록)은 프리팹에 적힌 임시 글만 검사되므로 실제 화면에서도 확인한다.
public static class LocalizationFitChecks
{
    [MenuItem("AbyssRPG/Localization/Check Text Fit (Russian)")]
    private static void CheckRussian() => Debug.Log(Run(GameLanguage.Russian));

    [MenuItem("AbyssRPG/Localization/Check Text Fit (Korean)")]
    private static void CheckKorean() => Debug.Log(Run(GameLanguage.Korean));

    public static string Run(GameLanguage language)
    {
        var settings = Resources.Load<LocalizationSettings>(LocalizationSettings.ResourcePath);
        if (settings == null) return "LocalizationSettings asset is missing from Assets/Resources.";

        var report = new Report(settings);
        GameLanguage previous = GameSettings.Language;
        try
        {
            // 저장(PlayerPrefs)하지 않고 검사하는 동안만 언어를 바꾼다
            GameSettings.Language = language;
            Localization.Load(settings);
            CheckPrefabs(report);
            CheckScenes(report);
        }
        finally
        {
            GameSettings.Language = previous;
            Localization.Load(settings);
        }
        return report.Build(language);
    }

    private static void CheckPrefabs(Report report)
    {
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefabs" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null || asset.GetComponentInChildren<Text>(true) == null) continue;

            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try { report.CheckAll(root, Path.GetFileNameWithoutExtension(path)); }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }

    // 이미 열린 씬은 그대로 읽고, 닫혀 있는 씬은 잠깐 추가로 열었다가 저장하지 않고 닫는다
    private static void CheckScenes(Report report)
    {
        foreach (EditorBuildSettingsScene buildScene in EditorBuildSettings.scenes)
        {
            Scene scene = SceneManager.GetSceneByPath(buildScene.path);
            bool wasOpen = scene.IsValid() && scene.isLoaded;
            if (!wasOpen) scene = EditorSceneManager.OpenScene(buildScene.path, OpenSceneMode.Additive);
            try
            {
                foreach (GameObject root in scene.GetRootGameObjects())
                    report.CheckAll(root, Path.GetFileNameWithoutExtension(buildScene.path));
            }
            finally
            {
                if (!wasOpen) EditorSceneManager.CloseScene(scene, true);
            }
        }
    }

    private sealed class Report
    {
        private readonly LocalizationSettings settings;
        private readonly HashSet<string> seen = new();
        private readonly StringBuilder overflow = new();
        private readonly StringBuilder shrunk = new();
        private readonly StringBuilder missing = new();
        private int checkedCount, overflowCount, shrunkCount, missingCount;

        public Report(LocalizationSettings settings) => this.settings = settings;

        public void CheckAll(GameObject root, string owner)
        {
            foreach (Text text in root.GetComponentsInChildren<Text>(true))
                Check(text, owner);
        }

        private void Check(Text text, string owner)
        {
            string english = text.text;
            if (!HasLetter(english)) return;
            if (text.GetComponentInParent<LocalizationIgnore>(true) != null) return;

            // 프리팹 인스턴스(AbyssHUD 등)가 여러 씬에 있어도 한 번만 적는다
            string path = PathOf(text.transform);
            if (!seen.Add(path + "|" + english)) return;
            string where = owner + " / " + path;
            checkedCount++;

            string shown = Localization.Translate(english);
            if (shown == english)
            {
                missingCount++;
                missing.AppendLine($"  {where}: \"{OneLine(english)}\"");
                return;
            }

            int baseSize = text.resizeTextForBestFit ? text.resizeTextMaxSize : text.fontSize;
            int fullSize = settings.uiFont != null ? Mathf.Max(1, Mathf.RoundToInt(baseSize * settings.fontSizeScale)) : baseSize;
            int minSize = Mathf.Min(fullSize, Mathf.Max(settings.minFontSize, Mathf.RoundToInt(fullSize * settings.minFontScale)));
            if (text.resizeTextForBestFit) minSize = Mathf.Min(minSize, text.resizeTextMinSize);

            // 게임 중에는 UITextLocalizer가 글꼴을 바꾸므로 같은 글꼴로 잰다
            Font original = text.font;
            if (settings.uiFont != null) text.font = settings.uiFont;
            int size = TextFit.FindSize(text, shown, english, fullSize, minSize, out bool fits);
            text.font = original;

            string line = $"  {where}: \"{OneLine(english)}\" → \"{OneLine(shown)}\" ({size}/{fullSize}px)";
            if (!fits)
            {
                overflowCount++;
                overflow.AppendLine(line);
            }
            else if (size < fullSize)
            {
                shrunkCount++;
                shrunk.AppendLine(line);
            }
        }

        public string Build(GameLanguage language)
        {
            var text = new StringBuilder();
            text.AppendLine($"[Localization Fit] {language}: checked {checkedCount} texts, overflow {overflowCount}, shrunk {shrunkCount}, untranslated {missingCount}");
            if (overflowCount > 0) text.AppendLine("Overflow even at the smallest size (shorten the translation or enlarge the box):").Append(overflow);
            if (shrunkCount > 0) text.AppendLine("Shrunk to fit at runtime:").Append(shrunk);
            if (missingCount > 0) text.AppendLine("Untranslated (shown in English):").Append(missing);
            return text.ToString();
        }

        // 영어 글자가 두 개 이상 있는 글만 검사한다 (닫기 버튼 "X", 버전 "v1.0" 같은 기호는 번역하지 않는다)
        private static bool HasLetter(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return false;
            int letters = 0;
            foreach (char c in value)
            {
                if (c < 128 && char.IsLetter(c)) letters++;
            }
            return letters >= 2;
        }

        private static string PathOf(Transform transform)
        {
            string path = transform.name;
            for (Transform parent = transform.parent; parent != null; parent = parent.parent)
                path = parent.name + "/" + path;
            return path;
        }

        private static string OneLine(string value) => value.Replace("\n", "\\n");
    }
}

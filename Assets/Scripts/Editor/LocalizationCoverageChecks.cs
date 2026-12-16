using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Abyss;
using Abyss.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 번역표에 빠진 글을 찾는다 (AbyssRPG > Localization > Check Missing Translations). 아무것도 저장하지 않는다.
// Check Text Fit이 보는 UI Text 말고, 실행 중에 화면에 들어가는 글을 본다.
//  1) 데이터 에셋(Assets/Data, Resources): 아이템·스킬·퀘스트·직업 이름과 설명 등 문자열 칸
//  2) 빌드 씬과 프리팹의 컴포넌트 문자열 칸: NPC 이름·대사, 튜토리얼 안내, 지도 이름 등
//  3) 코드의 문자열: AbyssHUD.Notify, Fail, Show 처럼 화면에 띄우는 글 (중괄호 {값}은 예시 값으로 채워 본다)
//     "Bought " + 이름 처럼 값을 이어 붙이는 글은 완성된 모양을 알 수 없어서 건너뛴다 → 아래 녹화 기능으로 확인한다
// 녹화 (Play 중): AbyssRPG > Localization > Record Missing Text > Start 를 누르고 창·툴팁을 열어 본 뒤 Stop.
//   화면에 영어로 남은 줄과, 가장 작게 줄여도 넘친 글을 Temp/LocalizationRecording.txt에 적는다.
// 아이디·씬 이름·경로처럼 화면에 나오지 않는 칸은 이름으로 걸러 낸다. 그래도 섞여 나오면 보고서에서 무시한다.
public static class LocalizationCoverageChecks
{
    // 화면에 나오지 않는 칸 이름 (소문자로 비교, 일부만 같아도 거른다)
    private static readonly string[] SkipFields =
    {
        "id", "scene", "path", "guid", "key", "tag", "layer", "animation", "anim", "trigger", "state",
        "parameter", "prefs", "url", "file", "folder", "sorting", "shader", "property", "input", "action",
        "binding", "m_name", "m_editorclassidentifier", "classname", "assetname", "spawn", "portal", "target",
        "sound", "clip", "music", "font", "material", "texture", "sprite", "mixer", "group", "address"
    };

    // 화면에 띄우는 코드 호출 (첫 번째 문자열 인자만 본다)
    private static readonly Regex UiCall = new Regex(
        @"(?:Notify|Fail|ShowHint|\.Show|SetText|Finish|Warn|Message|Toast|Notice)\s*\(\s*(\$?)""((?:[^""\\]|\\.)*)""",
        RegexOptions.Compiled);
    private static readonly Regex TextAssign = new Regex(
        @"\.text\s*=\s*(\$?)""((?:[^""\\]|\\.)*)""", RegexOptions.Compiled);
    private static readonly Regex Interpolation = new Regex(@"\{[^{}]*\}", RegexOptions.Compiled);

    // 개발·테스트 전용 화면이라 번역하지 않는 코드 파일
    private static readonly string[] SkipCodeFiles = { "AbyssDebugHotkeys", "FootstepTestDisplay", "SoundTestDirector" };

    // 실행할 때 실제 값으로 바뀌는 자리 ({class}, {gold} 등). 검사할 때는 예시 값을 넣는다
    private static readonly Dictionary<string, string> SampleValues = new Dictionary<string, string>
    {
        { "{class}", "Warrior" }, { "{gold}", "100" }, { "{points}", "1" }, { "{key}", "1" },
        { "{mentor}", "Ranger Sylwen" }, { "{weapon}", "Bronze Sword" }, { "{quest}", "Slime Cleanup" },
        { "{giver}", "Elder Bram" }, { "{shop}", "Merchant" }
    };

    [MenuItem("AbyssRPG/Localization/Check Missing Translations")]
    private static void RunFromMenu()
    {
        string report = Run();
        string path = Path.Combine(Application.dataPath, "../Temp/LocalizationCoverage.txt");
        File.WriteAllText(path, report);
        Debug.Log(report.Split('\n')[0] + "\nFull report: " + Path.GetFullPath(path));
    }

    public static string Run()
    {
        var settings = Resources.Load<LocalizationSettings>(LocalizationSettings.ResourcePath);
        if (settings == null) return "LocalizationSettings asset is missing from Assets/Resources.";

        var found = new SortedDictionary<string, SortedSet<string>>(); // 글 → 나온 곳
        CollectAssets(found);
        CollectScenesAndPrefabs(found);
        CollectCode(found);

        var report = new StringBuilder();
        GameLanguage previous = GameSettings.Language;
        try
        {
            foreach (GameLanguage language in new[] { GameLanguage.Korean, GameLanguage.Russian })
            {
                GameSettings.Language = language;
                Localization.Load(settings);
                var missing = new StringBuilder();
                int count = 0;
                foreach (KeyValuePair<string, SortedSet<string>> entry in found)
                {
                    if (Localization.Translate(entry.Key) != entry.Key) continue;
                    count++;
                    missing.AppendLine($"  \"{OneLine(entry.Key)}\"  ← {string.Join(", ", entry.Value)}");
                }
                report.AppendLine($"[Missing Translations] {language}: {count} of {found.Count} texts are not translated");
                report.Append(missing);
            }
        }
        finally
        {
            GameSettings.Language = previous;
            Localization.Load(settings);
        }
        return report.ToString();
    }

    // ── 1) 데이터 에셋 ─────────────────────────────────────────

    private static void CollectAssets(SortedDictionary<string, SortedSet<string>> found)
    {
        foreach (string guid in AssetDatabase.FindAssets("t:ScriptableObject", new[] { "Assets/Data", "Assets/Resources", "Assets/GameData" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (asset is ScriptableObject scriptable && !(asset is LocalizationSettings))
                    CollectStrings(new SerializedObject(scriptable), Path.GetFileNameWithoutExtension(path), found);
            }
        }
    }

    // ── 2) 씬과 프리팹의 컴포넌트 ──────────────────────────────

    private static void CollectScenesAndPrefabs(SortedDictionary<string, SortedSet<string>> found)
    {
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefabs" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab != null) CollectObject(prefab, Path.GetFileNameWithoutExtension(path), found);
        }

        foreach (EditorBuildSettingsScene buildScene in EditorBuildSettings.scenes)
        {
            Scene scene = SceneManager.GetSceneByPath(buildScene.path);
            bool wasOpen = scene.IsValid() && scene.isLoaded;
            if (!wasOpen) scene = EditorSceneManager.OpenScene(buildScene.path, OpenSceneMode.Additive);
            try
            {
                foreach (GameObject root in scene.GetRootGameObjects())
                    CollectObject(root, Path.GetFileNameWithoutExtension(buildScene.path), found);
            }
            finally
            {
                if (!wasOpen) EditorSceneManager.CloseScene(scene, true);
            }
        }
    }

    private static void CollectObject(GameObject root, string owner, SortedDictionary<string, SortedSet<string>> found)
    {
        foreach (MonoBehaviour behaviour in root.GetComponentsInChildren<MonoBehaviour>(true))
        {
            // UI Text는 Check Text Fit이 본다. 번역하지 않는 글자는 건너뛴다
            if (behaviour == null || behaviour is Graphic || behaviour.GetComponentInParent<LocalizationIgnore>(true) != null) continue;
            CollectStrings(new SerializedObject(behaviour), owner + "/" + behaviour.GetType().Name, found);
        }
    }

    private static void CollectStrings(SerializedObject so, string owner, SortedDictionary<string, SortedSet<string>> found)
    {
        SerializedProperty property = so.GetIterator();
        while (property.Next(true))
        {
            if (property.propertyType != SerializedPropertyType.String || IsSkipped(property.propertyPath)) continue;
            Add(found, property.stringValue, owner + "." + FieldName(property.propertyPath));
        }
    }

    // ── 3) 코드 ───────────────────────────────────────────────

    private static void CollectCode(SortedDictionary<string, SortedSet<string>> found)
    {
        foreach (string file in Directory.GetFiles(Path.Combine(Application.dataPath, "Scripts"), "*.cs", SearchOption.AllDirectories))
        {
            if (file.Replace('\\', '/').Contains("/Editor/")) continue;
            string owner = Path.GetFileNameWithoutExtension(file);
            if (System.Array.IndexOf(SkipCodeFiles, owner) >= 0) continue;
            string code = File.ReadAllText(file);
            foreach (Regex pattern in new[] { UiCall, TextAssign })
            {
                foreach (Match match in pattern.Matches(code))
                {
                    string literal = Regex.Unescape(match.Groups[2].Value);
                    bool interpolated = match.Groups[1].Value == "$";
                    // "Bought " + 이름 처럼 뒤에 값을 이어 붙이는 조각은 완성된 문장이 아니라서 여기서는 보지 않는다
                    if (IsFragment(code, match)) continue;
                    // {값}은 예시 숫자로 채운다. 숫자 자리가 아닌 곳(이름)은 보고서에 나오므로 표를 보고 판단한다
                    if (interpolated) literal = Interpolation.Replace(literal, "7");
                    Add(found, literal, owner + ".cs");
                }
            }
        }
    }

    // ── 공통 ──────────────────────────────────────────────────

    private static bool IsFragment(string code, Match match)
    {
        int after = match.Index + match.Length;
        while (after < code.Length && char.IsWhiteSpace(code[after])) after++;
        return after < code.Length && code[after] == '+';
    }

    private static void Add(SortedDictionary<string, SortedSet<string>> found, string value, string where)
    {
        if (!LooksLikeUiText(value)) return;
        foreach (KeyValuePair<string, string> sample in SampleValues)
            value = value.Replace(sample.Key, sample.Value);
        if (!found.TryGetValue(value, out SortedSet<string> places))
            found[value] = places = new SortedSet<string>();
        if (places.Count < 4) places.Add(where);
    }

    // 영어 글자가 세 개 이상이고, 코드 이름처럼 생기지 않은 글 (Snake_Case, 점·슬래시 경로, 공백 없는 소문자 단어는 뺀다)
    private static bool LooksLikeUiText(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return false;
        string trimmed = value.Trim();
        int letters = 0;
        foreach (char c in trimmed)
            if (c < 128 && char.IsLetter(c)) letters++;
        if (letters < 3) return false;
        if (trimmed.Contains("_") || trimmed.Contains("/") || trimmed.EndsWith(".asset") || trimmed.EndsWith(".png")) return false;
        bool hasSpace = trimmed.IndexOf(' ') >= 0;
        if (!hasSpace && char.IsLower(trimmed[0])) return false; // camelCase 이름, 소문자 아이디
        return true;
    }

    private static bool IsSkipped(string propertyPath)
    {
        string field = FieldName(propertyPath).ToLowerInvariant();
        foreach (string skip in SkipFields)
        {
            if (field == skip || field.EndsWith(skip) && skip.Length >= 4 || field.StartsWith(skip + "_"))
                return true;
        }
        if (field.Contains("scene") || field.Contains("room") || field.Contains("sorting")) return true;
        return field.EndsWith("id") || field.EndsWith("ids");
    }

    // "steps.Array.data[2].title" → "title"
    private static string FieldName(string propertyPath)
    {
        string path = Regex.Replace(propertyPath, @"\.Array\.data\[\d+\]", "");
        int dot = path.LastIndexOf('.');
        return dot >= 0 ? path.Substring(dot + 1) : path;
    }

    private static string OneLine(string value) => value.Replace("\n", "\\n");

    // ── 녹화 (Play 중) ────────────────────────────────────────

    [MenuItem("AbyssRPG/Localization/Record Missing Text/Start (Play Mode)")]
    private static void StartRecording()
    {
        if (!EditorApplication.isPlaying)
        {
            Debug.LogWarning("Enter Play Mode with Korean or Russian selected, then start recording.");
            return;
        }
        Localization.StartRecordingMissing();
        UITextLocalizer.OverflowTexts.Clear();
        // 지금 열린 글자도 다시 번역되게 언어를 한 번 바꿨다가 돌려놓는다
        GameLanguage language = GameSettings.Language;
        Localization.SetLanguage(GameLanguage.English);
        Localization.SetLanguage(language);
        Debug.Log("Recording missing translations. Open windows and tooltips, then choose Stop.");
    }

    [MenuItem("AbyssRPG/Localization/Record Missing Text/Stop and Save Report")]
    private static void StopRecording()
    {
        Localization.StopRecordingMissing();
        var report = new StringBuilder();
        var lines = new List<string>();
        foreach (string line in Localization.MissingLines)
            if (IsEnglishOnly(line)) lines.Add(line); // 이미 번역된 글이 한 번 더 지나간 것은 뺀다
        lines.Sort();
        report.AppendLine($"[Recorded] {GameSettings.Language}: {lines.Count} lines shown in English");
        foreach (string line in lines) report.AppendLine("  " + line);
        var overflow = new List<string>(UITextLocalizer.OverflowTexts);
        overflow.Sort();
        report.AppendLine($"Overflow even at the smallest size: {overflow.Count}");
        foreach (string line in overflow) report.AppendLine("  " + line);

        string path = Path.Combine(Application.dataPath, "../Temp/LocalizationRecording.txt");
        File.WriteAllText(path, report.ToString());
        Debug.Log(report.ToString().Split('\n')[0] + "\nFull report: " + Path.GetFullPath(path));
    }

    private static bool IsEnglishOnly(string line)
    {
        int letters = 0;
        foreach (char c in line)
        {
            if (!char.IsLetter(c)) continue;
            if (c > 0x2FF) return false;
            letters++;
        }
        return letters >= 2;
    }
}

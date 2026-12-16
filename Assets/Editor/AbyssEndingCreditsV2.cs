#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;
using Abyss;
using Abyss.UI;

// Installs credits only. The original quest flow, character letters and play statistics are preserved.
public static class AbyssEndingCreditsV2
{
    const string Menu = "AbyssRPG/Tools/Ending Credits V2/";
    const string SourcePath = "Assets/Scripts/UI/EndingSequence.cs";
    const string AssetPath = "Assets/Resources/EndingCredits.asset";
    const string KoPath = "Assets/Localization/Korean/ko_story.txt";
    const string RuPath = "Assets/Localization/Russian/ru_story.txt";
    const string Url = "https://spatiumstella.itch.io/abyss-rpg";
    const string Thanks = "A heartfelt thank you to everyone who supported us throughout development.";
    const string Marker = "// ABYSS_CREDITS_V2";
    static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);
    static readonly string[] Developers = { "Pak Denis", "Cho Hyeongwoo", "Heo Jongin", "Yoon Taehoon" };
    static readonly string[] Advisors = { "Song Minseok — Professor", "Lee Sunwoo — Mentor" };
    static readonly string[] Testers = { "Wi-Fi4ik", "willywonka", "ArthasEdit", "Беззубый Артишок", "limlishk.", "Nesh", "talialik", "CherrySweetPie", "linxhaze", "arql1s", "Padevilla Patrick" };
    static readonly string[][] Translations = {
        new[] { "A game by", "제작", "Игра от команды" },
        new[] { "DEVELOPMENT TEAM", "개발팀", "КОМАНДА РАЗРАБОТКИ" },
        new[] { "ADVISORS", "지도 및 멘토링", "РУКОВОДИТЕЛИ ПРОЕКТА" },
        new[] { "PLAYTESTERS", "플레이테스터", "ТЕСТИРОВЩИКИ" },
        new[] { "SPECIAL THANKS", "특별 감사", "ОСОБАЯ БЛАГОДАРНОСТЬ" },
        new[] { "A heartfelt thank you to everyone who supported us throughout development.", "개발 과정에서 저희를 응원하고 도와주신 모든 분께 진심으로 감사드립니다.", "Огромное спасибо всем, кто поддерживал нас на протяжении разработки." },
        new[] { "Pak Denis", "박데니스", "Пак Денис" },
        new[] { "Cho Hyeongwoo", "조형우", "Чо Хёну" },
        new[] { "Heo Jongin", "허종인", "Хо Чонин" },
        new[] { "Yoon Taehoon", "윤태훈", "Юн Тэхун" },
        new[] { "Song Minseok — Professor", "송민석 교수님", "Сон Минсок — профессор" },
        new[] { "Lee Sunwoo — Mentor", "이선우 멘토님", "Ли Сону — ментор" }
    };

    static readonly string CreditsSource = @"        private IEnumerator Credits()
        {
            // ABYSS_CREDITS_V2
            RectTransform screen = FullScreen(""Credits"");
            Image back = screen.gameObject.AddComponent<Image>();
            back.color = new Color(0.01f, 0f, 0.03f, 1f);
            screen.gameObject.AddComponent<RectMask2D>();

            RectTransform column = Rect(""Column"", screen);
            column.anchorMin = column.anchorMax = new Vector2(0.5f, 0f);
            column.pivot = new Vector2(0.5f, 1f);
            float y = 0f;
            y = CreditLine(column, settings.gameTitle, 72, Gold, y, 1200f, 16f, true, true);
            y = CreditLine(column, ""A game by"", 27, Faded, y, 1200f, 4f, false, false);
            y = CreditLine(column, ""whois.json"", 46, Cream, y, 1200f, 80f, true, true);

            if (settings.sections != null)
                foreach (EndingCreditsSettings.Section section in settings.sections)
                {
                    if (section == null || string.IsNullOrWhiteSpace(section.heading)) continue;
                    y = CreditLine(column, section.heading, 29, Gold, y, 1200f, 20f, true, false);
                    var names = new List<string>();
                    if (section.names != null)
                        foreach (string name in section.names)
                            if (!string.IsNullOrWhiteSpace(name)) names.Add(name);
                    bool testers = section.heading == ""PLAYTESTERS"";
                    if (testers)
                    {
                        for (int i = 0; i < names.Count; i += 2)
                        {
                            if (i + 1 < names.Count)
                            {
                                CreditLabel(column, names[i], 32, Cream, -300f, y, 560f, 52f, false, true);
                                CreditLabel(column, names[i + 1], 32, Cream, 300f, y, 560f, 52f, false, true);
                            }
                            else CreditLabel(column, names[i], 32, Cream, 0f, y, 1120f, 52f, false, true);
                            y -= 64f;
                        }
                    }
                    else
                        foreach (string name in names)
                            y = CreditLine(column, name, 34, Cream, y, 1200f, 10f, false, false);
                    y -= 70f;
                }

            if (!string.IsNullOrWhiteSpace(settings.thanksMessage))
            {
                y = CreditLine(column, ""SPECIAL THANKS"", 29, Gold, y, 1200f, 16f, true, false);
                // A separate taller box allows long localized sentences to wrap.
                Text thanks = CreditLabel(column, settings.thanksMessage, 32, Cream, 0f, y, 1120f, 100f, false, false);
                thanks.horizontalOverflow = HorizontalWrapMode.Wrap;
                y -= 165f;
            }
            if (!string.IsNullOrWhiteSpace(settings.winMessage))
                y = CreditLine(column, settings.winMessage, 48, Gold, y, 1200f, 24f, true, false);
            if (settings.footerLines != null)
                foreach (string line in settings.footerLines)
                    if (!string.IsNullOrWhiteSpace(line) && !line.Contains(""(link)""))
                        y = CreditLine(column, line, 25, Faded, y, 1200f, 12f, false, true);
            y = CreditLine(column, ""whois.json · 2026"", 24, Faded, y, 1200f, 36f, false, true);

            float contentHeight = -y;
            column.sizeDelta = new Vector2(1200f, contentHeight);
            Text hint = AnyKeyHint(screen, ""Press any key to continue"");
            float end = Height + contentHeight;
            float pos = 0f, opened = Time.unscaledTime;
            while (pos < end)
            {
                pos = Mathf.Min(end, pos + Mathf.Max(1f, settings.creditsScrollSpeed) * Time.unscaledDeltaTime);
                Blink(hint);
                if (Time.unscaledTime - opened > InputDelay && AnyKeyPressed())
                {
                    column.anchoredPosition = new Vector2(0f, end);
                    yield return null;
                    break;
                }
                column.anchoredPosition = new Vector2(0f, pos);
                yield return null;
            }
            Destroy(screen.gameObject);
        }

        private static float CreditLine(RectTransform column, string value, int size, Color color,
            float y, float width, float gap, bool bold, bool raw)
        {
            float height = size * 1.55f;
            CreditLabel(column, value, size, color, 0f, y, width, height, bold, raw);
            return y - height - gap;
        }

        private static Text CreditLabel(RectTransform column, string value, int size, Color color,
            float x, float y, float width, float height, bool bold, bool raw)
        {
            Text text = NewText(""Credit Line"", column, size, TextAnchor.MiddleCenter, color);
            text.text = value ?? """";
            text.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            text.supportRichText = false;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = Mathf.Max(14, size / 2);
            text.resizeTextMaxSize = size;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            RectTransform rect = text.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = new Vector2(x, y);
            // Ignore translation, not the project's shared font, for exact nicknames and URLs.
            if (raw) text.gameObject.AddComponent<LocalizationIgnore>();
            AddShadow(text.gameObject, 2f);
            return text;
        }

        private static float AddEndingFooter(RectTransform column, string line, float y)
        {
            if (string.IsNullOrWhiteSpace(line) || line.Contains(""(link)"")) return y;
            if (!line.StartsWith(""https://"", System.StringComparison.Ordinal))
                return AddLineText(column, line, 20, Faded, y, FontStyle.Normal, 8f);
            Text text = CreditLabel(column, line, 22, Gold, 0f, y, 720f, 38f, false, true);
            text.raycastTarget = true;
            Button link = text.gameObject.AddComponent<Button>();
            link.targetGraphic = text;
            link.onClick.AddListener(() => Application.OpenURL(line));
            return y - 46f;
        }

#if UNITY_EDITOR
        // Preview only the real credits from the main menu. No quest, save or player state is touched.
        public static void PreviewCreditsOnly()
        {
            if (FindAnyObjectByType<EndingSequence>() != null)
            {
                Debug.LogWarning(""[Credits] An ending or credits preview is already open."");
                return;
            }
            var go = new GameObject(""Ending Credits Preview"", typeof(RectTransform));
            var preview = go.AddComponent<EndingSequence>();
            preview.settings = EndingCreditsSettings.Current;
            preview.BuildCanvas();
            preview.StartCoroutine(preview.PreviewCreditsRoutine());
        }

        private IEnumerator PreviewCreditsRoutine()
        {
            yield return Credits();
            Destroy(gameObject);
        }
#endif

";
    static readonly string OldFooter = @"            foreach (string line in settings.footerLines)
                if (!string.IsNullOrWhiteSpace(line) && !line.Contains(""(link)""))
                    y = AddLineText(column, line, 20, Faded, y, FontStyle.Normal, 8f);";
    static readonly string NewFooter = @"            if (settings.footerLines != null)
                foreach (string line in settings.footerLines)
                    y = AddEndingFooter(column, line, y);";

    static void Require(bool condition, string message)
    { if (!condition) throw new InvalidOperationException(message); }

    static string Normalize(string text) => text.Replace("\r\n", "\n");
    static string PreserveNewlines(string text, string original) =>
        original.Contains("\r\n") ? text.Replace("\n", "\r\n") : text;

    static string PatchSource(string original)
    {
        string source = Normalize(original);
        Require(!source.Contains(Marker), "Credits source already patched.");
        string start = "        private IEnumerator Credits()";
        string end = "        // ---------- 5) 플레이 기록 ----------";
        int a = source.IndexOf(start, StringComparison.Ordinal);
        int b = source.IndexOf(end, StringComparison.Ordinal);
        Require(a >= 0 && b > a && source.IndexOf(start, a + start.Length, StringComparison.Ordinal) < 0,
            "EndingSequence.cs has changed. Credits method boundary not found; no files changed.");
        Require(source.Substring(a, b - a).Contains("settings.creditsScrollSpeed") &&
            source.Substring(a, b - a).Contains("settings.sections"), "Unexpected credits implementation.");
        source = source.Substring(0, a) + CreditsSource + source.Substring(b);
        int footer = source.IndexOf(OldFooter, StringComparison.Ordinal);
        Require(footer >= 0 && source.IndexOf(OldFooter, footer + OldFooter.Length, StringComparison.Ordinal) < 0,
            "Unexpected PlayLog footer; no files changed.");
        source = source.Substring(0, footer) + NewFooter + source.Substring(footer + OldFooter.Length);
        return PreserveNewlines(source, original);
    }

    static string PatchTable(string path, TextAsset[] linked, int language)
    {
        Require(linked != null && linked.Any(f => f != null && AssetDatabase.GetAssetPath(f) == path),
            "Translation table not linked: " + path);
        string original = File.ReadAllText(path);
        var lines = Normalize(original).TrimEnd('\n').Split('\n').ToList();
        lines.Add("");
        lines.Add("# Ending credits V2");
        foreach (string[] row in Translations)
        {
            string key = row[0], value = row[language], prefix = key + "\t";
            bool alreadyCovered = false;
            foreach (TextAsset file in linked)
            {
                if (file == null) continue;
                string filePath = AssetDatabase.GetAssetPath(file);
                Require(File.Exists(filePath), "Cannot read linked localization table: " + filePath);
                foreach (string existing in File.ReadAllLines(filePath))
                    if (existing.StartsWith(prefix, StringComparison.Ordinal))
                    {
                        Require(existing == prefix + value,
                            "Conflicting existing translation for '" + key + "' in " + filePath + ". Review before applying.");
                        alreadyCovered = true;
                    }
            }
            if (!alreadyCovered) lines.Add(prefix + value);
        }
        return PreserveNewlines(string.Join("\n", lines) + "\n", original);
    }

    static EndingCreditsSettings.Section Section(string heading, string[] names) =>
        new EndingCreditsSettings.Section { heading = heading, names = (string[])names.Clone() };

    static bool IsOriginal(EndingCreditsSettings s)
    {
        return s.gameTitle == "ABYSS" && s.sections != null && s.sections.Length == 3 &&
            s.sections[0] != null && s.sections[0].heading == "DEVELOPMENT" &&
            s.sections[0].names != null && s.sections[0].names.SequenceEqual(new[] { "(Team member 1)", "(Team member 2)", "(Team member 3)", "(Team member 4)" }) &&
            s.sections[1] != null && s.sections[1].heading == "ADVISOR" &&
            s.sections[1].names != null && s.sections[1].names.SequenceEqual(new[] { "(Professor)" }) &&
            s.sections[2] != null && s.sections[2].heading == "SPECIAL THANKS TO OUR TESTERS" &&
            s.sections[2].names != null && s.sections[2].names.SequenceEqual(new[] { "(Tester 1)", "(Tester 2)" }) &&
            s.winMessage == "Thank you for playing!" && s.thanksMessage == "Thank you to everyone who helped make this game." &&
            s.footerLines != null && s.footerLines.SequenceEqual(new[] { "Steam: (link)", "Discord: (link)" });
    }

    [MenuItem(Menu + "1 - Install Credits V2")]
    public static void Apply()
    {
        try
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling,
                "Exit Play Mode and finish compilation first.");
            var settings = AssetDatabase.LoadAssetAtPath<EndingCreditsSettings>(AssetPath);
            var localization = AssetDatabase.LoadAssetAtPath<LocalizationSettings>("Assets/Resources/LocalizationSettings.asset");
            Require(settings != null && localization != null, "EndingCredits or LocalizationSettings asset missing.");
            string oldSource = File.ReadAllText(SourcePath);
            if (oldSource.Contains(Marker))
            {
                Require(settings.gameTitle == "ABYSS RPG", "Source is patched but credits asset is not. Review manually.");
                Debug.Log("[Credits V2] Already installed. Existing tester edits preserved.");
                return;
            }
            Require(IsOriginal(settings), "EndingCredits.asset has been edited since the checked snapshot. No files changed.");
            var changes = new Dictionary<string, string> {
                { SourcePath, PatchSource(oldSource) },
                { KoPath, PatchTable(KoPath, localization.koreanTables, 1) },
                { RuPath, PatchTable(RuPath, localization.russianTables, 2) }
            };
            if (!EditorUtility.DisplayDialog("ABYSS Credits V2",
                "Install 4 developers, 2 advisors and " + Testers.Length + " testers; add two-column credits and translations. Existing quest flow stays unchanged.", "Install", "Cancel")) return;

            // Back up exact bytes outside Assets before the first write.
            var originals = changes.Keys.Concat(new[] { AssetPath }).ToDictionary(p => p, File.ReadAllBytes);
            string backup = Path.Combine("Library", "AbyssCreditsBackup", DateTime.Now.ToString("yyyyMMdd_HHmmss_fff"));
            foreach (var entry in originals)
            {
                string dest = Path.Combine(backup, entry.Key);
                Directory.CreateDirectory(Path.GetDirectoryName(dest));
                File.WriteAllBytes(dest, entry.Value);
            }
            string assetSnapshot = EditorJsonUtility.ToJson(settings);
            try
            {
                foreach (var entry in changes) File.WriteAllText(entry.Key, entry.Value, Utf8);
                settings.gameTitle = "ABYSS RPG";
                settings.sections = new[] { Section("DEVELOPMENT TEAM", Developers), Section("ADVISORS", Advisors), Section("PLAYTESTERS", Testers) };
                settings.thanksMessage = Thanks;
                settings.winMessage = "Thank you for playing!";
                settings.footerLines = new[] { Url };
                EditorUtility.SetDirty(settings);
                AssetDatabase.SaveAssetIfDirty(settings);
            }
            catch
            {
                EditorJsonUtility.FromJsonOverwrite(assetSnapshot, settings);
                EditorUtility.ClearDirty(settings);
                foreach (var entry in originals) File.WriteAllBytes(entry.Key, entry.Value);
                AssetDatabase.Refresh();
                throw;
            }
            AssetDatabase.Refresh();
            Debug.Log("[Credits V2] Installed. Developers: 4 | Advisors: 2 | Testers: " + Testers.Length +
                " | Team: whois.json | Backup: " + backup + "\nWait for compilation, then preview in Play Mode from MainMenu.");
        }
        catch (Exception ex) { Debug.LogError("[Credits V2] " + ex); }
    }

    [MenuItem(Menu + "2 - Audit Credits V2")]
    public static void Audit()
    {
        try
        {
            var s = AssetDatabase.LoadAssetAtPath<EndingCreditsSettings>(AssetPath);
            var loc = AssetDatabase.LoadAssetAtPath<LocalizationSettings>("Assets/Resources/LocalizationSettings.asset");
            Require(s != null && loc != null, "Credits or localization asset missing.");
            string source = File.ReadAllText(SourcePath);
            Require(source.Contains(Marker) && source.Contains("whois.json") && source.Contains("AddEndingFooter"), "Credits source not installed.");
            Require(s.gameTitle == "ABYSS RPG" && s.sections != null && s.sections.Length == 3, "Credits structure mismatch.");
            Require(s.sections[0].heading == "DEVELOPMENT TEAM" && s.sections[0].names.SequenceEqual(Developers), "Developer names/order mismatch.");
            Require(s.sections[1].heading == "ADVISORS" && s.sections[1].names.SequenceEqual(Advisors), "Advisor names/order mismatch.");
            Require(s.sections[2].heading == "PLAYTESTERS" && s.sections[2].names != null && s.sections[2].names.Length >= Testers.Length &&
                s.sections[2].names.Take(Testers.Length).SequenceEqual(Testers), "Original tester names/order mismatch.");
            Require(s.sections[2].names.All(n => !string.IsNullOrWhiteSpace(n)), "Empty tester name.");
            Require(s.thanksMessage == Thanks && s.winMessage == "Thank you for playing!", "Thank-you text mismatch.");
            Require(s.footerLines != null && s.footerLines.SequenceEqual(new[] { Url }), "Footer URL mismatch.");
            for (int language = 1; language <= 2; language++)
            {
                TextAsset[] tables = language == 1 ? loc.koreanTables : loc.russianTables;
                Require(tables != null, "Missing linked translation tables.");
                foreach (var row in Translations)
                {
                    string prefix = row[0] + "\t";
                    var matches = tables.Where(f => f != null).SelectMany(f => Normalize(f.text).Split('\n'))
                        .Where(l => l.StartsWith(prefix, StringComparison.Ordinal)).ToArray();
                    Require(matches.Length > 0 && matches.All(l => l == prefix + row[language]), "Missing or conflicting translation: " + row[0]);
                }
            }
            Debug.Log("=== ABYSS ENDING CREDITS V2 PASS ===\nTeam: whois.json\nDevelopers: 4\nAdvisors: 2\nTesters: " +
                s.sections[2].names.Length + "\nEN/KR/RU credits text checked\nFAILED: 0\nStatic audit only. Preview each language in Play Mode.");
        }
        catch (Exception ex) { Debug.LogError("[Credits V2] AUDIT FAIL: " + ex); }
    }

    // Update an existing V2 installation without resetting its tester list or touching runtime code.
    static string RenameDeveloperKey(string original, string translated)
    {
        string oldPrefix = "Denis Pak\t", newPrefix = "Pak Denis\t";
        var lines = Normalize(original).Split('\n');
        int oldCount = lines.Count(l => l.StartsWith(oldPrefix, StringComparison.Ordinal));
        int newCount = lines.Count(l => l.StartsWith(newPrefix, StringComparison.Ordinal));
        Require(oldCount + newCount == 1, "Expected exactly one developer translation key in the story table.");
        for (int i = 0; i < lines.Length; i++)
        {
            if (lines[i].StartsWith(oldPrefix, StringComparison.Ordinal)) lines[i] = newPrefix + translated;
            else if (lines[i].StartsWith(newPrefix, StringComparison.Ordinal))
                Require(lines[i] == newPrefix + translated, "Existing Pak Denis translation differs; review it first.");
        }
        return PreserveNewlines(string.Join("\n", lines), original);
    }

    [MenuItem(Menu + "4 - Correct Pak Denis name")]
    public static void CorrectDeveloperName()
    {
        try
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling,
                "Exit Play Mode and finish compilation first.");
            var settings = AssetDatabase.LoadAssetAtPath<EndingCreditsSettings>(AssetPath);
            Require(settings != null && File.ReadAllText(SourcePath).Contains(Marker), "Install Credits V2 first.");
            Require(settings.sections != null && settings.sections.Length == 3 && settings.sections[0] != null &&
                settings.sections[0].heading == "DEVELOPMENT TEAM" && settings.sections[0].names != null &&
                settings.sections[0].names.Length == Developers.Length &&
                (settings.sections[0].names[0] == "Denis Pak" || settings.sections[0].names[0] == "Pak Denis") &&
                settings.sections[0].names.Skip(1).SequenceEqual(Developers.Skip(1)), "Unexpected developer list. No files changed.");
            string oldKo = File.ReadAllText(KoPath), oldRu = File.ReadAllText(RuPath);
            string newKo = RenameDeveloperKey(oldKo, "박데니스"), newRu = RenameDeveloperKey(oldRu, "Пак Денис");
            if (settings.sections[0].names[0] == "Pak Denis" && newKo == oldKo && newRu == oldRu)
            { Debug.Log("[Credits V2] Pak Denis name already correct."); return; }
            if (!EditorUtility.DisplayDialog("Correct developer name", "Change the first developer to Pak Denis / 박데니스 / Пак Денис. All testers and other settings are preserved.", "Apply", "Cancel")) return;
            var originals = new[] { AssetPath, KoPath, RuPath }.ToDictionary(p => p, File.ReadAllBytes);
            string backup = Path.Combine("Library", "AbyssCreditsBackup", DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + "_NameFix");
            foreach (var entry in originals)
            {
                string dest = Path.Combine(backup, entry.Key);
                Directory.CreateDirectory(Path.GetDirectoryName(dest));
                File.WriteAllBytes(dest, entry.Value);
            }
            string snapshot = EditorJsonUtility.ToJson(settings);
            try
            {
                if (newKo != oldKo) File.WriteAllText(KoPath, newKo, Utf8);
                if (newRu != oldRu) File.WriteAllText(RuPath, newRu, Utf8);
                settings.sections[0].names[0] = "Pak Denis";
                EditorUtility.SetDirty(settings);
                AssetDatabase.SaveAssetIfDirty(settings);
            }
            catch
            {
                EditorJsonUtility.FromJsonOverwrite(snapshot, settings);
                EditorUtility.ClearDirty(settings);
                foreach (var entry in originals) File.WriteAllBytes(entry.Key, entry.Value);
                AssetDatabase.Refresh();
                throw;
            }
            AssetDatabase.Refresh();
            Debug.Log("[Credits V2] Pak Denis name corrected in EN/KR/RU. All tester names preserved. Backup: " + backup);
        }
        catch (Exception ex) { Debug.LogError("[Credits V2] Name correction failed: " + ex); }
    }

    [MenuItem(Menu + "3 - Preview Credits (Play Mode)")]
    public static void Preview()
    {
        if (!EditorApplication.isPlaying || UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "MainMenu")
        { Debug.LogError("[Credits V2] Enter Play Mode in MainMenu and select the language first."); return; }
        MethodInfo method = typeof(EndingSequence).GetMethod("PreviewCreditsOnly", BindingFlags.Public | BindingFlags.Static);
        if (method == null) { Debug.LogError("[Credits V2] Install credits and finish compilation first."); return; }
        try { method.Invoke(null, null); }
        catch (Exception ex) { Debug.LogError("[Credits V2] Preview failed: " + ex); }
    }
}
#endif

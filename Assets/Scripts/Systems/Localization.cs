using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Abyss
{
    // Legacy catalog aliases are display-only; item names, asset GUIDs and save data remain unchanged.
    public static class Localization
    {
        private static readonly Regex TagWrap = new Regex(@"^((?:<[^>]+>)*)(.*?)((?:<[^>]+>)*)$", RegexOptions.Singleline);
        private sealed class Table
        {
            public readonly Dictionary<string, string> exact = new();
            public readonly Dictionary<string, string> exactUpper = new();
            public readonly List<(Regex pattern, string replacement)> patterns = new();
        }
        private static readonly Dictionary<GameLanguage, Table> tables = new();
        private static readonly Dictionary<string, string> cache = new();
        private static Table current;
        private static bool loaded;
        public static GameLanguage Language => GameSettings.Language;
        public static bool IsKorean => GameSettings.Language == GameLanguage.Korean;
        public static event Action Changed;

#if UNITY_EDITOR
        public static readonly HashSet<string> MissingLines = new();
        public static bool RecordMissing { get; private set; }
        public static void StartRecordingMissing()
        {
            MissingLines.Clear();
            cache.Clear();
            RecordMissing = true;
        }
        public static void StopRecordingMissing() => RecordMissing = false;

        private static readonly Regex AuditTags = new Regex(@"<[^>]*>", RegexOptions.CultureInvariant);
        private static readonly Regex AuditLatinWords = new Regex(@"[A-Za-z]+", RegexOptions.CultureInvariant);
        private static readonly Regex AuditFormula = new Regex(@"^(?:\d+\s*)?x\s*\(1\s*\+\s*\((?:STR|AGI|VIT|WIS|PER)\s*-\s*\d+\)\s*x\s*\d+(?:[.,]\d+)?%\)$", RegexOptions.CultureInvariant);
        private static readonly HashSet<string> AuditTokens = new(StringComparer.OrdinalIgnoreCase)
        {
            "HP", "MP", "XP", "SP", "STR", "AGI", "VIT", "WIS", "PER", "CD", "G", "x", "Q", "R", "ESC", "WASD"
        };
        private static bool IsMissingCandidate(string input)
        {
            string value = AuditTags.Replace(input, "").Trim();
            if (value.Length == 0 || value == "ABYSS" || value == "[Q]" || value == "[R]" ||
                value.StartsWith("DEBUG F12:", StringComparison.Ordinal) || AuditFormula.IsMatch(value)) return false;
            // A translated line with only known Latin stat/key tokens is not a missing translation.
            bool localized = false;
            foreach (char c in value)
                if ((Language == GameLanguage.Russian && c >= '\u0400' && c <= '\u052f') ||
                    (Language == GameLanguage.Korean && c >= '\uac00' && c <= '\ud7a3')) { localized = true; break; }
            MatchCollection words = AuditLatinWords.Matches(value);
            if (words.Count == 0) return false;
            if (localized)
            {
                foreach (Match word in words) if (!AuditTokens.Contains(word.Value)) return true;
                return false;
            }
            return true;
        }
#endif

        public static void SetLanguage(GameLanguage language)
        {
            if (GameSettings.Language == language) return;
            GameSettings.Language = language;
            GameSettings.Save();
            cache.Clear();
            Changed?.Invoke();
        }
        public static void Load(LocalizationSettings settings)
        {
            tables.Clear();
            cache.Clear();
            loaded = true;
            if (settings == null) return;
            tables[GameLanguage.Korean] = LoadTable(settings.koreanTables, false);
            tables[GameLanguage.Russian] = LoadTable(settings.russianTables, true);
        }
        private static Table LoadTable(TextAsset[] files, bool russian)
        {
            var table = new Table();
            if (files == null) return table;
            foreach (TextAsset file in files)
            {
                if (file == null) continue;
                foreach (string raw in file.text.Split('\n'))
                    AddLine(table, raw.TrimEnd('\r'), file.name, russian);
            }
            return table;
        }
        private static void AddLine(Table table, string line, string tableName, bool russian)
        {
            if (line.Length == 0 || line.StartsWith("#")) return;
            int tab = line.IndexOf('\t');
            if (tab <= 0) return;
            string source = line.Substring(0, tab);
            string target = line.Substring(tab + 1).Replace("\\n", "\n");
            if (russian) target = RussianDisplay.Punctuation(target);
            if (source.StartsWith("re:"))
            {
                try { table.patterns.Add((new Regex("^" + source.Substring(3) + "$", RegexOptions.CultureInvariant), target)); }
                catch (ArgumentException error) { Debug.LogWarning($"Localization ({tableName}): bad pattern '{source}': {error.Message}"); }
                return;
            }
            source = source.Replace("\\n", "\n");
            if (!table.exact.ContainsKey(source)) table.exact.Add(source, target);
            string upper = source.ToUpperInvariant();
            if (!table.exactUpper.ContainsKey(upper)) table.exactUpper.Add(upper, target);
        }
        public static string Translate(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            // Before the existing tables are loaded, only English can safely be normalized.
            if (Language != GameLanguage.English && !loaded) return text;
            if (cache.TryGetValue(text, out string cached)) return cached;
            string canonical = LegacyDisplay.Normalize(text);
            string result = canonical;
            if (Language == GameLanguage.English && canonical == "SCROLLS") result = "BOOKS";
            if (Language != GameLanguage.English)
            {
                if (tables.TryGetValue(Language, out current))
                    result = TryLine(canonical, out string whole) ? whole : TranslateLines(canonical, text);
                else
                    return text;
            }
            if (cache.Count > 4000) cache.Clear();
            cache[text] = result;
            return result;
        }
        private static string TranslateLines(string text, string original)
        {
            if (text.IndexOf('\n') < 0) return LegacyDisplay.ReplaceSources(original, Language);
            string[] lines = text.Split('\n');
            string[] sourceLines = original.Split('\n');
            for (int i = 0; i < lines.Length; i++)
                if (TryLine(lines[i], out string translated)) lines[i] = translated;
                else if (sourceLines.Length == lines.Length) lines[i] = LegacyDisplay.ReplaceSources(sourceLines[i], Language);
            return string.Join("\n", lines);
        }
        private static bool TryLine(string line, out string result)
        {
            result = line;
            string core = line.Trim();
            if (core.Length == 0 || !HasLetter(core)) return false;
            int lead = line.IndexOf(core, StringComparison.Ordinal);
            string before = line.Substring(0, lead);
            string after = line.Substring(lead + core.Length);
            Match wrap = TagWrap.Match(core);
            string open = wrap.Groups[1].Value;
            string inner = wrap.Groups[2].Value;
            string close = wrap.Groups[3].Value;
            if (!TryInner(inner, out string translated))
            {
#if UNITY_EDITOR
                if (RecordMissing && inner.IndexOf('\n') < 0 && IsMissingCandidate(inner)) MissingLines.Add(inner.Trim());
#endif
                return false;
            }
            result = before + open + translated + close + after;
            return true;
        }
        private static bool TryInner(string inner, out string result)
        {
            result = inner;
            string key = inner.Trim();
            if (key.Length == 0) return false;
            if (TryEquipmentLevelOrBase(key, Language, out result)) return true;
            if (UiPolish.TryTranslate(key, Language, out result)) return true;
            if (EquipmentAffixQualityV2.TryTranslate(key, Language, out result)) return true;
            // Russian item names use an inflected material adjective, never a tier in parentheses.
            if (Language == GameLanguage.Russian)
            {
                if (RussianDisplay.TryClassEquipment(key, out result)) return true;
                if (LegacyDisplay.TryTranslate(key, Language, out result)) return true;
            }
            if (current.exact.TryGetValue(key, out result)) return true;
            if (IsUpper(key) && current.exactUpper.TryGetValue(key, out result)) return true;
            // Existing tables take precedence for Korean; Russian catalog aliases were checked above.
            if (LegacyDisplay.TryTranslate(key, Language, out result)) return true;
            foreach ((Regex pattern, string replacement) in current.patterns)
            {
                Match match = pattern.Match(key);
                if (!match.Success) continue;
                result = Fill(replacement, match);
                return true;
            }
            result = inner;
            return false;
        }
        // Translate the full alternative requirement before generic stat patterns.
        private static readonly Regex EquipmentLevelOrBasePattern = new Regex(
            @"^Requires BASE (STR|AGI|VIT|WIS|PER) (\d+) OR Level (\d+)(\.)?$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        public static bool TryEquipmentLevelOrBase(string key, GameLanguage language, out string result)
        {
            result = key;
            if (language != GameLanguage.Russian && language != GameLanguage.Korean) return false;
            Match m = EquipmentLevelOrBasePattern.Match(key ?? "");
            if (!m.Success) return false;
            bool ru = language == GameLanguage.Russian;
            string stat;
            switch (m.Groups[1].Value.ToUpperInvariant())
            {
                case "STR": stat = ru ? "базовая сила" : "기본 힘"; break;
                case "AGI": stat = ru ? "базовая ловкость" : "기본 민첩"; break;
                case "VIT": stat = ru ? "базовая выносливость" : "기본 체력"; break;
                case "WIS": stat = ru ? "базовая мудрость" : "기본 지혜"; break;
                default: stat = ru ? "базовое восприятие" : "기본 통찰"; break;
            }
            result = ru ? "Требуется " + stat + " " + m.Groups[2].Value + " или уровень " + m.Groups[3].Value
                : stat + " " + m.Groups[2].Value + " 또는 레벨 " + m.Groups[3].Value + " 필요";
            result += m.Groups[4].Value;
            return true;
        }

        private static string Fill(string replacement, Match match)
        {
            var text = new StringBuilder(replacement.Length + 16);
            for (int i = 0; i < replacement.Length; i++)
            {
                char c = replacement[i];
                if (c == '$' && i + 1 < replacement.Length && char.IsDigit(replacement[i + 1]))
                {
                    int group = replacement[i + 1] - '0';
                    string value = group < match.Groups.Count ? match.Groups[group].Value : "";
                    text.Append(TryLine(value, out string translated) ? translated : value);
                    i++;
                    continue;
                }
                text.Append(c);
            }
            return text.ToString();
        }
        private static bool HasLetter(string text)
        {
            foreach (char c in text)
                if (c < 128 && char.IsLetter(c)) return true;
            return false;
        }
        private static bool IsUpper(string text)
        {
            foreach (char c in text)
                if (char.IsLower(c)) return false;
            return true;
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetForPlay()
        {
            loaded = false;
            cache.Clear();
            current = null;
            Changed = null;
#if UNITY_EDITOR
            MissingLines.Clear();
            RecordMissing = false;
#endif
        }

        // Narrow display overrides for the confirmed Play Mode issues.
        // These do not change item stats, skill identifiers, or existing localization assets.
        private static class UiPolish
        {
            private static readonly Dictionary<string, string> RussianLabels = new(StringComparer.OrdinalIgnoreCase)
            {
                { "Physical attack", "Физическая атака" },
                { "Magic attack", "Магическая атака" },
                { "Physical damage", "Физический урон" },
                { "Magic damage", "Магический урон" },
                { "Magic power", "Магическая сила" },
                { "Accuracy", "Меткость" },
                { "Evasion", "Уклонение" },
                { "Dodge", "Уклонение" },
                { "Critical chance", "Шанс критического удара" },
                { "Critical damage", "Критический урон" },
                { "Armor", "Броня" },
                { "Block chance", "Шанс блока" },
                { "Block absorption", "Поглощение урона при блоке" },
                { "Block reduction", "Поглощение урона при блоке" },
                { "Magic resistance", "Магическое сопротивление" },
                { "Magic resist", "Магическое сопротивление" },
                { "Armor penetration", "Пробивание брони" },
                { "Magic penetration", "Магическое пробивание" },
                { "Attack range", "Дальность атаки" },
                { "MP cost reduction", "Снижение расхода маны" },
                { "Cooldown reduction", "Сокращение перезарядки" },
                { "Mage attack cooldown", "Перезарядка магической атаки" },
                { "Mage attack MP cost", "Расход ОМ магической атаки" },
                { "STR", "СИЛ" },
                { "AGI", "ЛОВ" },
                { "VIT", "ВЫН" },
                { "WIS", "МДР" },
                { "PER", "ВОС" },
            };
            private static readonly Regex StatLine = new Regex(
                @"^(?<label>[A-Za-z]+(?:[ \t]+[A-Za-z]+)*)(?:[ \t]*:[ \t]*|[ \t]+)(?<value>[+\-−]?[ \t]*\d+(?:[.,]\d+)?[ \t]*%?|—|–|--)$",
                RegexOptions.CultureInvariant);
            private static readonly Regex RequiredLevel = new Regex(
                @"^(?:Requires?|Required)[ \t]+level[ \t]*:?[ \t]*(?<level>\d+)(?<period>\.)?$",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            private static readonly Dictionary<string, string> RussianSkillNames = new(StringComparer.Ordinal)
            {
                { "Smoke", "Ядовитый дым" },
                { "Blinding Dust", "Ядовитый дым" },
                { "Shadow Approach", "Шаг из тени" },
                { "Evasive Step", "Шаг уклонения" },
                { "Shadow Swap", "Теневая подмена" },
                { "Smoke Leap", "Дымовой прыжок" },
                { "Fighting Through Pain", "Сквозь боль" },
                { "Fight Through the Pain", "Сквозь боль" },
                { "Necklace", "Ожерелье" },
                { "Need a sharper blade or sturdier armor? Have a look at my forge.", "Нужен клинок поострее или броня покрепче? Загляни в мою кузницу." },
                { "Cursed Perfection: 2 properties", "Проклятое совершенство: 2 свойства" },
                { "+25% ore drop chance.", "Шанс добычи руды +25%" },
                { "Items sell for 15% more.", "Цена продажи +15%" },
                { "+25% к вероятности выпадения руды.", "Шанс добычи руды +25%" },
                { "Цена продажи предметов выше на 15%.", "Цена продажи +15%" },
            };

            private static readonly Regex SaveSummary = new Regex(@"^(WARRIOR|ARCHER|MAGE|ROGUE)\s+LV\s+(\d+)\s+(\d+)\s+G$", RegexOptions.CultureInvariant);
            private static readonly Dictionary<string, string> SaveClasses = new(StringComparer.Ordinal)
            {
                { "WARRIOR", "ВОИН" }, { "ARCHER", "ЛУЧНИК" },
                { "MAGE", "МАГ" }, { "ROGUE", "РАЗБОЙНИК" }
            };
            private static readonly (Regex pattern, string replacement)[] RuntimeRules =
            {
                (new Regex(@"^Lv\.\s*(\d+)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), "Ур. $1"),
                (new Regex(@"^Armor\s+([+\-−]?\d+(?:[.,]\d+)?)% on hit, for your next (\d+) turns?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), "Броня $1% при попадании, на $2 следующих хода"),
                (new Regex(@"^Decoy\s+stunned (\d+) turns?; nearby enemies attack it \(not bosses\)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), "Приманка: оглушение на $1 хода; ближайшие враги атакуют её, кроме боссов"),
                (new Regex(@"^Exposed\s+on hit, next (\d+) actions?: dagger attacks ignore (\d+(?:[.,]\d+)?)% armor$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), "Уязвимость при попадании: следующие $1 действия кинжалом игнорируют $2% брони"),
                (new Regex(@"^Freeze\s+(\d+(?:[.,]\d+)?)% chance: no actions for (\d+) turns?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), "Заморозка: шанс $1%, цель пропускает $2 хода"),
                (new Regex(@"^Ground\s+icy (\d+) rounds?: anyone who steps on it rolls the same freeze once$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), "Лёд на земле: $1 раунда; при входе на лёд один раз проверяется тот же шанс заморозки"),
                (new Regex(@"^Move\s+(\d+)[x×](\d+) around you$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), "Перемещение в области $1×$2 вокруг героя"),
                (new Regex(@"^Restore\s+\+?(\d+(?:[.,]\d+)?) MP per damaging hit$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), "Восстановление $1 ОМ за попадание с уроном"),
                (new Regex(@"^base (\d+(?:[.,]\d+)?%?), \+(\d+(?:[.,]\d+)?)% per WIS above (\d+)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), "База $1, +$2% за каждое очко мудрости свыше $3"),
                (new Regex(@"^Smoke\s+(\d+)[x×](\d+), (\d+) turns?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), "Ядовитый дым: $1×$2, ходов: $3"),
            };

            public static bool TryTranslate(string key, GameLanguage language, out string result)
            {
                result = key;
                // The current SCROLLS shop category contains books, not spell scrolls.
                if (key == "SCROLLS" || key == "BOOKS")
                {
                    result = language == GameLanguage.Korean ? "서적" : language == GameLanguage.Russian ? "КНИГИ" : "BOOKS";
                    return true;
                }
                if (language != GameLanguage.Russian) return false;
                if (RussianSkillNames.TryGetValue(key, out result)) return true;
                if (RussianLabels.TryGetValue(key, out result)) return true;
                Match save = SaveSummary.Match(key);
                if (save.Success)
                {
                    result = SaveClasses[save.Groups[1].Value] + "   УР. " + save.Groups[2].Value + "   " + save.Groups[3].Value + " G";
                    return true;
                }
                foreach (var rule in RuntimeRules)
                {
                    Match match = rule.pattern.Match(key);
                    if (!match.Success) continue;
                    result = match.Result(rule.replacement);
                    return true;
                }
                Match level = RequiredLevel.Match(key);
                if (level.Success)
                {
                    result = "Требуется уровень " + level.Groups["level"].Value + level.Groups["period"].Value;
                    return true;
                }
                Match stat = StatLine.Match(key);
                if (stat.Success && RussianLabels.TryGetValue(Regex.Replace(stat.Groups["label"].Value, @"[ \t]+", " "), out string label))
                {
                    result = label + "  " + stat.Groups["value"].Value;
                    return true;
                }
                result = key;
                return false;
            }
        }

        private static class RussianDisplay
        {
            private static readonly Regex ClassEquipment = new Regex(
                @"^(Bronze|Silver|Gold|Emerald|Diamond|Adamantite|Arcanite) (Warrior|Archer|Mage|Rogue) (Armor|Boots|Helmet|Robe)$",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            private static readonly Dictionary<string, string[]> Materials = new(StringComparer.OrdinalIgnoreCase)
            {
                { "Bronze", new[] { "Бронзовый", "Бронзовая", "Бронзовое", "Бронзовые" } },
                { "Silver", new[] { "Серебряный", "Серебряная", "Серебряное", "Серебряные" } },
                { "Gold", new[] { "Золотой", "Золотая", "Золотое", "Золотые" } },
                { "Emerald", new[] { "Изумрудный", "Изумрудная", "Изумрудное", "Изумрудные" } },
                { "Diamond", new[] { "Алмазный", "Алмазная", "Алмазное", "Алмазные" } },
                { "Adamantite", new[] { "Адамантитовый", "Адамантитовая", "Адамантитовое", "Адамантитовые" } },
                { "Arcanite", new[] { "Арканитовый", "Арканитовая", "Арканитовое", "Арканитовые" } },
            };
            public static bool TryClassEquipment(string key, out string result)
            {
                result = key;
                if (string.Equals(key, "Bronze Shortsword", StringComparison.OrdinalIgnoreCase))
                {
                    result = "Короткий бронзовый меч";
                    return true;
                }
                Match m = ClassEquipment.Match(key);
                if (!m.Success) return false;
                string[] adjective = Materials[m.Groups[1].Value];
                string hero;
                switch (m.Groups[2].Value.ToLowerInvariant())
                {
                    case "warrior": hero = "воина"; break;
                    case "archer": hero = "лучника"; break;
                    case "mage": hero = "мага"; break;
                    default: hero = "разбойника"; break;
                }
                switch (m.Groups[3].Value.ToLowerInvariant())
                {
                    case "armor": result = adjective[0] + " доспех " + hero; break;
                    case "boots": result = adjective[3] + " сапоги " + hero; break;
                    case "helmet": result = adjective[0] + " шлем " + hero; break;
                    default: result = adjective[1] + " мантия " + hero; break;
                }
                return true;
            }

            // Only translated table values are passed here, never regex keys or input names.
            // Preserve all text inside parentheses; convert explanatory asides to punctuation.
            public static string Punctuation(string value)
            {
                if (value.IndexOf('(') < 0 || value.IndexOf(')') < 0) return value;
                var output = new StringBuilder(value.Length + 16);
                int depth = 0;
                bool inTag = false;
                for (int i = 0; i < value.Length; i++)
                {
                    char c = value[i];
                    if (c == '<') inTag = true;
                    if (inTag)
                    {
                        output.Append(c);
                        if (c == '>') inTag = false;
                        continue;
                    }
                    if (c == '(')
                    {
                        // A standalone qualifier starts directly with its text.
                        while (output.Length > 0 && output[output.Length - 1] == ' ') output.Length--;
                        if (output.Length > 0 && output[output.Length - 1] != '\n') output.Append(depth == 0 ? " — " : ", ");
                        depth++;
                    }
                    else if (c == ')' && depth > 0)
                    {
                        depth--;
                        int next = i + 1;
                        while (next < value.Length && value[next] == ' ') next++;
                        // A parenthetical in the middle of a sentence needs a closing comma.
                        if (next < value.Length && char.IsLetterOrDigit(value[next])) output.Append(',');
                    }
                    else output.Append(c);
                }
                return output.ToString();
            }
        }

        private static class LegacyDisplay
        {
            private sealed class Entry
            {
                public string Source, English, Korean, Russian;
            }
            private static readonly Dictionary<string, Entry> bySource = new(StringComparer.Ordinal);
            private static readonly Dictionary<string, Entry> byEnglish = new(StringComparer.Ordinal);
            private static readonly Dictionary<string, Entry> byUpper = new(StringComparer.Ordinal);
            private static readonly Dictionary<char, List<Entry>> byFirst = new();
            static LegacyDisplay()
            {
                int lineNumber = 0;
                foreach (string raw in Data.Split('\n'))
                {
                    lineNumber++;
                    string line = raw.TrimEnd('\r');
                    // Windows CRLF leaves a carriage return on otherwise empty lines.
                    if (string.IsNullOrWhiteSpace(line)) continue;
                    string[] v = line.Split('\t');
                    if (v.Length != 4 || Array.Exists(v, string.IsNullOrWhiteSpace))
                        throw new InvalidOperationException($"Invalid legacy display alias at data line {lineNumber}: expected 4 non-empty fields, got {v.Length}. Text: {line}");
                    var e = new Entry { Source = v[0], English = v[1], Korean = v[2], Russian = v[3] };
                    bySource.Add(e.Source, e);
                    byEnglish.Add(e.English, e);
                    byUpper.Add(e.English.ToUpperInvariant(), e);
                    // The source list is explicit: catalog Korean strings and three Russian prefab labels.
                    // Match longest aliases first, including inside notifications and rich text.
                    if (!byFirst.TryGetValue(e.Source[0], out var list))
                    {
                        list = new List<Entry>();
                        byFirst.Add(e.Source[0], list);
                    }
                    list.Add(e);
                }
                foreach (var list in byFirst.Values)
                    list.Sort((a, b) => b.Source.Length.CompareTo(a.Source.Length));
            }
            private static bool IsHangul(char c) => (c >= '\uAC00' && c <= '\uD7A3') || (c >= '\u1100' && c <= '\u11FF') || (c >= '\u3130' && c <= '\u318F');
            private static bool IsCyrillic(char c) => c >= '\u0400' && c <= '\u052F';
            private static bool Boundary(char c) => !IsHangul(c) && !IsCyrillic(c) && !char.IsLetterOrDigit(c) && c != '_';
            private static bool HasLegacyScript(string s)
            {
                foreach (char c in s) if (IsHangul(c) || IsCyrillic(c)) return true;
                return false;
            }
            private static string Target(Entry e, GameLanguage language) => language == GameLanguage.Korean ? e.Korean : language == GameLanguage.Russian ? e.Russian : e.English;
            public static string Normalize(string s) => ReplaceSources(s, GameLanguage.English);
            public static string ReplaceSources(string s, GameLanguage language)
            {
                if (!HasLegacyScript(s)) return s;
                if (bySource.TryGetValue(s, out var exact)) return Target(exact, language);
                // Preserve formatting, whitespace, and all unrelated text; do not recursively replace output.
                StringBuilder output = null;
                for (int i = 0; i < s.Length;)
                {
                    Entry found = null;
                    if ((i == 0 || Boundary(s[i - 1])) && byFirst.TryGetValue(s[i], out var list))
                    {
                        foreach (var e in list)
                        {
                            int end = i + e.Source.Length;
                            if (end > s.Length || (end < s.Length && !Boundary(s[end]))) continue;
                            if (string.CompareOrdinal(s, i, e.Source, 0, e.Source.Length) == 0) { found = e; break; }
                        }
                    }
                    if (found == null)
                    {
                        if (output != null) output.Append(s[i]);
                        i++;
                    }
                    else
                    {
                        if (output == null) { output = new StringBuilder(s.Length + 24); output.Append(s, 0, i); }
                        output.Append(Target(found, language));
                        i += found.Source.Length;
                    }
                }
                return output == null ? s : output.ToString();
            }
            public static bool TryTranslate(string key, GameLanguage language, out string result)
            {
                if (!byEnglish.TryGetValue(key, out var e) && !(IsUpper(key) && byUpper.TryGetValue(key, out e)))
                { result = key; return false; }
                result = Target(e, language);
                return true;
            }
#if UNITY_EDITOR
            public static void Audit()
            {
                int failed = 0;
                foreach (var e in bySource.Values)
                {
                    bool ok = Normalize(e.Source) == e.English && TryTranslate(e.English, GameLanguage.Korean, out string ko) && ko == e.Korean && TryTranslate(e.English, GameLanguage.Russian, out string ru) && ru == e.Russian;
                    if (!ok) { failed++; Debug.LogError("[LEGACY ALIAS] " + e.Source); }
                    if (IsHangul(e.Source[0]) && Normalize("Bought " + e.Source + ".") != "Bought " + e.English + ".") { failed++; Debug.LogError("[LEGACY ALIAS EMBEDDED] " + e.Source); }
                }
                if (bySource.Count != 2211) failed++;
                foreach (var e in bySource.Values)
                    if (e.Russian.Contains("(") || e.Russian.Contains(")")) { failed++; Debug.LogError("[RU PARENTHESES] " + e.English); }
                if (!RussianDisplay.TryClassEquipment("Bronze Mage Helmet", out string helmet) || helmet != "Бронзовый шлем мага") failed++;
                if (!RussianDisplay.TryClassEquipment("Silver Mage Boots", out string boots) || boots != "Серебряные сапоги мага") failed++;
                if (!RussianDisplay.TryClassEquipment("Gold Mage Robe", out string robe) || robe != "Золотая мантия мага") failed++;
                if (RussianDisplay.Punctuation("Перековка (100 G)") != "Перековка — 100 G") failed++;
                if (!UiPolish.TryTranslate("Block absorption  10%", GameLanguage.Russian, out string block) || block != "Поглощение урона при блоке  10%") failed++;
                if (!UiPolish.TryTranslate("Physical damage  +16%", GameLanguage.Russian, out string physical) || physical != "Физический урон  +16%") failed++;
                if (!UiPolish.TryTranslate("Require level 14", GameLanguage.Russian, out string level) || level != "Требуется уровень 14") failed++;
                if (!UiPolish.TryTranslate("SCROLLS", GameLanguage.Russian, out string books) || books != "КНИГИ") failed++;
                if (!UiPolish.TryTranslate("SCROLLS", GameLanguage.Korean, out string koBooks) || koBooks != "서적") failed++;
                if (!UiPolish.TryTranslate("Smoke", GameLanguage.Russian, out string smoke) || smoke != "Ядовитый дым") failed++;

                if (!UiPolish.TryTranslate("Accuracy  +1,5%", GameLanguage.Russian, out string runtime0) || runtime0 != "Меткость  +1,5%") { failed++; Debug.LogError("[RU UI] Accuracy  +1,5%"); }
                if (!UiPolish.TryTranslate("Requires Level 14", GameLanguage.Russian, out string runtime1) || runtime1 != "Требуется уровень 14") { failed++; Debug.LogError("[RU UI] Requires Level 14"); }
                if (!UiPolish.TryTranslate("AGI  -3", GameLanguage.Russian, out string runtime2) || runtime2 != "ЛОВ  -3") { failed++; Debug.LogError("[RU UI] AGI  -3"); }
                if (!UiPolish.TryTranslate("MAGE   LV 30   10040 G", GameLanguage.Russian, out string runtime3) || runtime3 != "МАГ   УР. 30   10040 G") { failed++; Debug.LogError("[RU UI] MAGE   LV 30   10040 G"); }
                if (!UiPolish.TryTranslate("Freeze  60% chance: no actions for 2 turns", GameLanguage.Russian, out string runtime4) || runtime4 != "Заморозка: шанс 60%, цель пропускает 2 хода") { failed++; Debug.LogError("[RU UI] Freeze  60% chance: no actions for 2 turns"); }
                if (!UiPolish.TryTranslate("Necklace", GameLanguage.Russian, out string runtime5) || runtime5 != "Ожерелье") { failed++; Debug.LogError("[RU UI] Necklace"); }
                if (!UiPolish.TryTranslate("+25% ore drop chance.", GameLanguage.Russian, out string runtime6) || runtime6 != "Шанс добычи руды +25%") { failed++; Debug.LogError("[RU UI] +25% ore drop chance."); }
                if (!UiPolish.TryTranslate("Items sell for 15% more.", GameLanguage.Russian, out string runtime7) || runtime7 != "Цена продажи +15%") { failed++; Debug.LogError("[RU UI] Items sell for 15% more."); }

                string report = $"=== ABYSS LEGACY DISPLAY ALIASES {(failed == 0 ? "PASS" : "FAIL")} ===\nSource strings: {bySource.Count}\nEnglish/Korean/Russian alias mappings verified\nFAILED: {failed}\nThis checks the alias map, not scene/UI rendering or the installed translation tables.";
                if (failed == 0) Debug.Log(report); else Debug.LogError(report);
            }
#endif
            private const string Data = @"
ОЗ -- / --	HP -- / --	HP -- / --	ОЗ -- / --
ОМ  -- / --	MP  -- / --	MP  -- / --	ОМ  -- / --
Щёлкните правой кнопкой по ячейке, чтобы назначить навык	Right-click a slot to assign a skill	칸을 오른쪽 클릭해 스킬을 넣으세요	Щёлкните правой кнопкой по ячейке, чтобы назначить навык
구운 갈비	Roasted Ribs	구운 갈비	Запечённые рёбрышки
구운 달걀	Roasted Egg	구운 달걀	Запечённое яйцо
구운 닭다리	Roasted Drumstick	구운 닭다리	Запечённая куриная ножка
구운 돼지갈비	Roasted Pork Ribs	구운 돼지갈비	Запечённые свиные рёбрышки
구운 로스트 비프	Roasted Roast Beef	구운 로스트 비프	Запечённый ростбиф
구운 사태살	Roasted Shank Cut	구운 사태살	Запечённая голяшка
구운 스테이크	Roasted Steak	구운 스테이크	Запечённый стейк
궁수의 손가락을 보호하는 활골무. 보조무기 칸에 장착해 명중률과 방어구 관통을 높입니다.	A thumb ring protecting an archer's finger. Equip in the offhand slot to improve accuracy and armor penetration.	궁수의 손가락을 보호하는 활골무. 보조무기 칸에 장착해 명중률과 방어구 관통을 높입니다.	Кольцо, защищающее палец лучника. В ячейке второй руки повышает меткость и пробитие брони.
금 가는 반지	Gold Thin Ring	금 가는 반지	Золотое тонкое кольцо
금 가는 완드	Gold Slim Wand	금 가는 완드	Золотой тонкий жезл
금 가는 지팡이	Gold Slim Staff	금 가는 지팡이	Золотой тонкий посох
금 가면 두건	Gold Masked Hood	금 가면 두건	Золотой капюшон с маской
금 가시 장화	Gold Spiked Boots	금 가시 장화	Золотые шипованные сапоги
금 가시 철퇴	Gold Spiked Mace	금 가시 철퇴	Золотая шипастая булава
금 가죽 상의	Gold Leather Tunic	금 가죽 상의	Золотая туника с кожаной отделкой
금 가죽 신발	Gold Leather Shoes	금 가죽 신발	Золотые башмаки с кожаной отделкой
금 가죽 흉갑	Gold Leather Breastplate	금 가죽 흉갑	Золотой нагрудник с кожаной отделкой
금 갈고리 지팡이	Gold Hooked Staff	금 갈고리 지팡이	Золотой посох с крюком
금 갈퀴 지팡이	Gold Rake Staff	금 갈퀴 지팡이	Золотой посох с зубцами
금 강철 장화	Gold Steel Boots	금 강철 장화	Золотые сапоги стального образца
금 강화 장화	Gold Reinforced Boots	금 강화 장화	Золотые усиленные сапоги
금 강화 흉갑	Gold Reinforced Breastplate	금 강화 흉갑	Золотой усиленный нагрудник
금 결정 오브	Gold Crystal Orb	금 결정 오브	Золотая кристальная сфера
금 결정 파편	Gold Crystal Shard	금 결정 파편	Золотой осколок кристалла
금 결정 파편. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Gold Crystal Shard. Trade material. Can be sold to shops; cannot be used.	금 결정 파편. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Золотой осколок кристалла. Торговый материал. Можно продать в магазине, нельзя использовать.
금 고대 마법서	Gold Ancient Grimoire	금 고대 마법서	Золотой древний гримуар
금 고대 목걸이	Gold Ancient Necklace	금 고대 목걸이	Золотое древнее ожерелье
금 고리 목걸이	Gold Loop Necklace	금 고리 목걸이	Золотое ожерелье с кольцом
금 고리 반지	Gold Loop Ring	금 고리 반지	Золотое кольцо-петля
금 고리 오브	Gold Ringed Orb	금 고리 오브	Золотая сфера с кольцом
금 고리 지팡이	Gold Ring Staff	금 고리 지팡이	Золотой посох с кольцом
금 곡단검	Gold Curved Dagger	금 곡단검	Золотой изогнутый кинжал
금 곤봉	Gold Cudgel	금 곤봉	Золотая дубинка
금 광석	Gold Ore	금 광석	Золотая руда
금 광석 덩어리	Gold Ore Chunk	금 광석 덩어리	Кусок золотой руды
금 광석 덩어리. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Gold Ore Chunk. Trade material. Can be sold to shops; cannot be used.	금 광석 덩어리. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Кусок золотой руды. Торговый материал. Можно продать в магазине, нельзя использовать.
금 광석 조각	Gold Ore Fragment	금 광석 조각	Обломок золотой руды
금 광석 조각. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Gold Ore Fragment. Trade material. Can be sold to shops; cannot be used.	금 광석 조각. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Обломок золотой руды. Торговый материал. Можно продать в магазине, нельзя использовать.
금 광석. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Gold Ore. Trade material. Can be sold to shops; cannot be used.	금 광석. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Золотая руда. Торговый материал. Можно продать в магазине, нельзя использовать.
금 구슬 목걸이	Gold Beaded Necklace	금 구슬 목걸이	Золотое ожерелье из бусин
금 굽은 고깔모자	Gold Bent Pointed Hat	금 굽은 고깔모자	Золотой загнутый колпак
금 그레이트소드	Gold Greatsword	금 그레이트소드	Золотой двуручный меч
금 그레이트액스	Gold Greataxe	금 그레이트액스	Золотая двуручная секира
금 글레이브	Gold Glaive	금 글레이브	Золотая глефа
금 금박 마법서	Gold Gilded Grimoire	금 금박 마법서	Золотой гримуар с позолотой
금 기사 갑옷	Gold Knight Armor	금 기사 갑옷	Золотые рыцарские доспехи
금 기사 장화	Gold Knight Boots	금 기사 장화	Золотые рыцарские сапоги
금 기사 투구	Gold Knight Helmet	금 기사 투구	Золотой рыцарский шлем
금 꽃 장식 지팡이	Gold Floral Staff	금 꽃 장식 지팡이	Золотой посох с цветочным узором
금 끈 장화	Gold Laced Boots	금 끈 장화	Золотые сапоги на шнуровке
금 나선 완드	Gold Spiral Wand	금 나선 완드	Золотой спиральный жезл
금 나이프	Gold Knife	금 나이프	Золотой нож
금 날개 반지	Gold Winged Ring	금 날개 반지	Золотое крылатое кольцо
금 날개 오브	Gold Winged Orb	금 날개 오브	Золотая крылатая сфера
금 날개 장화	Gold Winged Boots	금 날개 장화	Золотые крылатые сапоги
금 낡은 마법서	Gold Worn Grimoire	금 낡은 마법서	Золотой потрёпанный гримуар
금 누비옷	Gold Quilted Jacket	금 누비옷	Золотая стёганка
금 눈물 목걸이	Gold Teardrop Necklace	금 눈물 목걸이	Золотое ожерелье-капля
금 단궁	Gold Shortbow	금 단궁	Золотой короткий лук
금 단창	Gold Short Spear	금 단창	Золотое короткое копьё
금 달 지팡이	Gold Moon Staff	금 달 지팡이	Золотой лунный посох
금 대궁	Gold Greatbow	금 대궁	Золотой большой лук
금 대마법사 모자	Gold Archmage Hat	금 대마법사 모자	Золотая шляпа архимага
금 두건 투구	Gold Hooded Helmet	금 두건 투구	Золотой шлем с капюшоном
금 두꺼운 마법서	Gold Thick Grimoire	금 두꺼운 마법서	Золотой толстый гримуар
금 두꺼운 주괴	Gold Thick Ingot	금 두꺼운 주괴	Золотой толстый слиток
금 두꺼운 주괴. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Gold Thick Ingot. Trade material. Can be sold to shops; cannot be used.	금 두꺼운 주괴. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Золотой толстый слиток. Торговый материал. Можно продать в магазине, нельзя использовать.
금 룬 마법서	Gold Runic Grimoire	금 룬 마법서	Золотой рунический гримуар
금 마력 오브	Gold Mana Orb	금 마력 오브	Золотая сфера маны
금 마법사 모자	Gold Wizard Hat	금 마법사 모자	Золотая шляпа мага
금 만고슈	Gold Main-Gauche	금 만고슈	Золотой мэн-гош
금 망치 지팡이	Gold Hammer Staff	금 망치 지팡이	Золотой посох-молот
금 망토 두건	Gold Cloak Hood	금 망토 두건	Золотой капюшон плаща
금 망토 상의	Gold Cloaked Tunic	금 망토 상의	Золотая туника с плащом
금 메달	Gold Medallion	금 메달	Золотой медальон
금 몽둥이	Gold Club	금 몽둥이	Золотая палица
금 문양 마법서	Gold Patterned Grimoire	금 문양 마법서	Золотой гримуар с узором
금 문장 방패	Gold Heraldic Shield	금 문장 방패	Золотой геральдический щит
금 민 반지	Gold Plain Ring	금 민 반지	Золотое простое кольцо
금 바스타드 소드	Gold Bastard Sword	금 바스타드 소드	Золотой полуторный меч
금 박쥐 날개 지팡이	Gold Batwing Staff	금 박쥐 날개 지팡이	Золотой посох с крыльями летучей мыши
금 반곡궁	Gold Recurve Bow	금 반곡궁	Золотой рекурсивный лук
금 반월 도끼	Gold Crescent Axe	금 반월 도끼	Золотая секира-полумесяц
금 버클러	Gold Buckler	금 버클러	Золотой баклер
금 별 모자	Gold Star Hat	금 별 모자	Золотая звёздная шляпа
금 별 오브	Gold Star Orb	금 별 오브	Золотая звёздная сфера
금 별 지팡이	Gold Star Staff	금 별 지팡이	Золотой звёздный посох
금 볏 투구	Gold Crested Helmet	금 볏 투구	Золотой шлем с гребнем
금 보석 반지	Gold Gem Ring	금 보석 반지	Золотое кольцо с камнем
금 보조 단검	Gold Offhand Dagger	금 보조 단검	Золотой вспомогательный кинжал
금 보주 완드	Gold Orb Wand	금 보주 완드	Золотой жезл со сферой
금 보주 지팡이	Gold Orb Staff	금 보주 지팡이	Золотой посох со сферой
금 봉인 마법서	Gold Sealed Grimoire	금 봉인 마법서	Золотой запечатанный гримуар
금 봉인 오브	Gold Sealed Orb	금 봉인 오브	Золотая запечатанная сфера
금 부적 목걸이	Gold Amulet Necklace	금 부적 목걸이	Золотое ожерелье-амулет
금 브로드소드	Gold Broadsword	금 브로드소드	Золотой палаш
금 뿔 두건	Gold Horned Hood	금 뿔 두건	Золотой рогатый капюшон
금 뿔 투구	Gold Horned Helmet	금 뿔 투구	Золотой рогатый шлем
금 사냥 활	Gold Hunting Bow	금 사냥 활	Золотой охотничий лук
금 사냥꾼 장화	Gold Hunter Boots	금 사냥꾼 장화	Золотые сапоги охотника
금 사제 두건	Gold Priest Hood	금 사제 두건	Золотой капюшон жреца
금 삼지창	Gold Trident	금 삼지창	Золотой трезубец
금 성채 방패	Gold Fortress Shield	금 성채 방패	Золотой щит-крепость
금 손도끼	Gold Hand Axe	금 손도끼	Золотой топорик
금 숏소드	Gold Shortsword	금 숏소드	Короткий золотой меч
금 수염 도끼	Gold Bearded Axe	금 수염 도끼	Золотой бородовидный топор
금 수정 지팡이	Gold Crystal Staff	금 수정 지팡이	Золотой кристальный посох
금 스틸레토	Gold Stiletto	금 스틸레토	Золотой стилет
금 시미터	Gold Scimitar	금 시미터	Золотой скимитар
금 십자 완드	Gold Cross Wand	금 십자 완드	Золотой крестообразный жезл
금 십자창	Gold Cross Spear	금 십자창	Золотое крестообразное копьё
금 쌍두 지팡이	Gold Twin-Headed Staff	금 쌍두 지팡이	Золотой двуглавый посох
금 암살자 두건	Gold Assassin Hood	금 암살자 두건	Золотой капюшон убийцы
금 양날 도끼	Gold Double-Bladed Axe	금 양날 도끼	Золотая двулезвийная секира
금 여행자 장화	Gold Traveler Boots	금 여행자 장화	Золотые сапоги путника
금 연 방패	Gold Kite Shield	금 연 방패	Золотой каплевидный щит
금 예복	Gold Ceremonial Robe	금 예복	Золотое церемониальное одеяние
금 외투	Gold Coat	금 외투	Золотое пальто
금 원뿔 투구	Gold Conical Helmet	금 원뿔 투구	Золотой конический шлем
금 원석	Gold Raw Gem	금 원석	Золотой необработанный камень
금 원석. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Gold Raw Gem. Trade material. Can be sold to shops; cannot be used.	금 원석. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Золотой необработанный камень. Торговый материал. Можно продать в магазине, нельзя использовать.
금 원형 방패	Gold Round Shield	금 원형 방패	Золотой круглый щит
금 육중한 곤봉	Gold Heavy Cudgel	금 육중한 곤봉	Золотая тяжёлая дубинка
금 의식용 단검	Gold Ritual Dagger	금 의식용 단검	Золотой ритуальный кинжал
금 인장 반지	Gold Signet Ring	금 인장 반지	Золотой перстень-печатка
금 작은 오브	Gold Small Orb	금 작은 오브	Золотая малая сфера
금 장창	Gold Long Spear	금 장창	Золотое длинное копьё
금 재질의 가는 반지. 반지 칸에 끼우는 장신구.	Gold Thin Ring. Accessory for a ring slot.	금 재질의 가는 반지. 반지 칸에 끼우는 장신구.	Золотое тонкое кольцо. Аксессуар для ячейки кольца.
금 재질의 가는 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Gold Slim Wand. Wand for magical basic attacks. Mage skills require a staff.	금 재질의 가는 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Золотой тонкий жезл. Жезл для обычных магических атак. Для навыков мага нужен посох.
금 재질의 가는 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Gold Slim Staff. Staff usable with Mage skills.	금 재질의 가는 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Золотой тонкий посох. Посох для навыков мага.
금 재질의 가면 두건. 머리에 쓰는 방어구.	Gold Masked Hood. Head armor.	금 재질의 가면 두건. 머리에 쓰는 방어구.	Золотой капюшон с маской. Защита головы.
금 재질의 가시 장화. 발에 신는 방어구.	Gold Spiked Boots. Foot armor.	금 재질의 가시 장화. 발에 신는 방어구.	Золотые шипованные сапоги. Защита ног.
금 재질의 가시 철퇴. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Gold Spiked Mace. Armor-piercing blunt weapon. No dedicated class skills.	금 재질의 가시 철퇴. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Золотая шипастая булава. Дробящее оружие с пробитием брони. Без специальных классовых навыков.
금 재질의 가죽 상의. 몸에 입는 방어구.	Gold Leather Tunic. Body armor.	금 재질의 가죽 상의. 몸에 입는 방어구.	Золотая туника с кожаной отделкой. Защита тела.
금 재질의 가죽 신발. 발에 신는 방어구.	Gold Leather Shoes. Foot armor.	금 재질의 가죽 신발. 발에 신는 방어구.	Золотые башмаки с кожаной отделкой. Защита ног.
금 재질의 가죽 흉갑. 몸에 입는 방어구.	Gold Leather Breastplate. Body armor.	금 재질의 가죽 흉갑. 몸에 입는 방어구.	Золотой нагрудник с кожаной отделкой. Защита тела.
금 재질의 갈고리 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Gold Hooked Staff. Staff usable with Mage skills.	금 재질의 갈고리 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Золотой посох с крюком. Посох для навыков мага.
금 재질의 갈퀴 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Gold Rake Staff. Staff usable with Mage skills.	금 재질의 갈퀴 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Золотой посох с зубцами. Посох для навыков мага.
금 재질의 강철 장화. 발에 신는 방어구.	Gold Steel Boots. Foot armor.	금 재질의 강철 장화. 발에 신는 방어구.	Золотые сапоги стального образца. Защита ног.
금 재질의 강화 장화. 발에 신는 방어구.	Gold Reinforced Boots. Foot armor.	금 재질의 강화 장화. 발에 신는 방어구.	Золотые усиленные сапоги. Защита ног.
금 재질의 강화 흉갑. 몸에 입는 방어구.	Gold Reinforced Breastplate. Body armor.	금 재질의 강화 흉갑. 몸에 입는 방어구.	Золотой усиленный нагрудник. Защита тела.
금 재질의 고대 목걸이. 목걸이 칸에 거는 장신구.	Gold Ancient Necklace. Accessory for the necklace slot.	금 재질의 고대 목걸이. 목걸이 칸에 거는 장신구.	Золотое древнее ожерелье. Аксессуар для ячейки ожерелья.
금 재질의 고리 목걸이. 목걸이 칸에 거는 장신구.	Gold Loop Necklace. Accessory for the necklace slot.	금 재질의 고리 목걸이. 목걸이 칸에 거는 장신구.	Золотое ожерелье с кольцом. Аксессуар для ячейки ожерелья.
금 재질의 고리 반지. 반지 칸에 끼우는 장신구.	Gold Loop Ring. Accessory for a ring slot.	금 재질의 고리 반지. 반지 칸에 끼우는 장신구.	Золотое кольцо-петля. Аксессуар для ячейки кольца.
금 재질의 고리 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Gold Ring Staff. Staff usable with Mage skills.	금 재질의 고리 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Золотой посох с кольцом. Посох для навыков мага.
금 재질의 곡단검. 도적 스킬에 쓸 수 있는 단검.	Gold Curved Dagger. Dagger usable with Rogue skills.	금 재질의 곡단검. 도적 스킬에 쓸 수 있는 단검.	Золотой изогнутый кинжал. Кинжал для навыков разбойника.
금 재질의 곤봉. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Gold Cudgel. Armor-piercing blunt weapon. No dedicated class skills.	금 재질의 곤봉. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Золотая дубинка. Дробящее оружие с пробитием брони. Без специальных классовых навыков.
금 재질의 구슬 목걸이. 목걸이 칸에 거는 장신구.	Gold Beaded Necklace. Accessory for the necklace slot.	금 재질의 구슬 목걸이. 목걸이 칸에 거는 장신구.	Золотое ожерелье из бусин. Аксессуар для ячейки ожерелья.
금 재질의 굽은 고깔모자. 머리에 쓰는 방어구.	Gold Bent Pointed Hat. Head armor.	금 재질의 굽은 고깔모자. 머리에 쓰는 방어구.	Золотой загнутый колпак. Защита головы.
금 재질의 그레이트소드. 전사 스킬에 쓸 수 있는 검.	Gold Greatsword. Sword usable with Warrior skills.	금 재질의 그레이트소드. 전사 스킬에 쓸 수 있는 검.	Золотой двуручный меч. Меч для навыков воина.
금 재질의 그레이트액스. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Gold Greataxe. Heavy melee weapon. No dedicated class skills.	금 재질의 그레이트액스. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Золотая двуручная секира. Тяжёлое оружие ближнего боя. Без специальных классовых навыков.
금 재질의 글레이브. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Gold Glaive. Spear usable with Warrior skills. Attack range: 2.	금 재질의 글레이브. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Золотая глефа. Копьё для навыков воина. Дальность атаки: 2.
금 재질의 기사 갑옷. 몸에 입는 방어구.	Gold Knight Armor. Body armor.	금 재질의 기사 갑옷. 몸에 입는 방어구.	Золотые рыцарские доспехи. Защита тела.
금 재질의 기사 장화. 발에 신는 방어구.	Gold Knight Boots. Foot armor.	금 재질의 기사 장화. 발에 신는 방어구.	Золотые рыцарские сапоги. Защита ног.
금 재질의 기사 투구. 머리에 쓰는 방어구.	Gold Knight Helmet. Head armor.	금 재질의 기사 투구. 머리에 쓰는 방어구.	Золотой рыцарский шлем. Защита головы.
금 재질의 꽃 장식 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Gold Floral Staff. Staff usable with Mage skills.	금 재질의 꽃 장식 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Золотой посох с цветочным узором. Посох для навыков мага.
금 재질의 끈 장화. 발에 신는 방어구.	Gold Laced Boots. Foot armor.	금 재질의 끈 장화. 발에 신는 방어구.	Золотые сапоги на шнуровке. Защита ног.
금 재질의 나선 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Gold Spiral Wand. Wand for magical basic attacks. Mage skills require a staff.	금 재질의 나선 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Золотой спиральный жезл. Жезл для обычных магических атак. Для навыков мага нужен посох.
금 재질의 나이프. 도적 스킬에 쓸 수 있는 단검.	Gold Knife. Dagger usable with Rogue skills.	금 재질의 나이프. 도적 스킬에 쓸 수 있는 단검.	Золотой нож. Кинжал для навыков разбойника.
금 재질의 날개 반지. 반지 칸에 끼우는 장신구.	Gold Winged Ring. Accessory for a ring slot.	금 재질의 날개 반지. 반지 칸에 끼우는 장신구.	Золотое крылатое кольцо. Аксессуар для ячейки кольца.
금 재질의 날개 장화. 발에 신는 방어구.	Gold Winged Boots. Foot armor.	금 재질의 날개 장화. 발에 신는 방어구.	Золотые крылатые сапоги. Защита ног.
금 재질의 누비옷. 몸에 입는 방어구.	Gold Quilted Jacket. Body armor.	금 재질의 누비옷. 몸에 입는 방어구.	Золотая стёганка. Защита тела.
금 재질의 눈물 목걸이. 목걸이 칸에 거는 장신구.	Gold Teardrop Necklace. Accessory for the necklace slot.	금 재질의 눈물 목걸이. 목걸이 칸에 거는 장신구.	Золотое ожерелье-капля. Аксессуар для ячейки ожерелья.
금 재질의 단궁. 궁수 스킬에 쓸 수 있는 활.	Gold Shortbow. Bow usable with Archer skills.	금 재질의 단궁. 궁수 스킬에 쓸 수 있는 활.	Золотой короткий лук. Лук для навыков лучника.
금 재질의 단창. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Gold Short Spear. Spear usable with Warrior skills. Attack range: 2.	금 재질의 단창. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Золотое короткое копьё. Копьё для навыков воина. Дальность атаки: 2.
금 재질의 달 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Gold Moon Staff. Staff usable with Mage skills.	금 재질의 달 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Золотой лунный посох. Посох для навыков мага.
금 재질의 대궁. 궁수 스킬에 쓸 수 있는 활.	Gold Greatbow. Bow usable with Archer skills.	금 재질의 대궁. 궁수 스킬에 쓸 수 있는 활.	Золотой большой лук. Лук для навыков лучника.
금 재질의 대마법사 모자. 머리에 쓰는 방어구.	Gold Archmage Hat. Head armor.	금 재질의 대마법사 모자. 머리에 쓰는 방어구.	Золотая шляпа архимага. Защита головы.
금 재질의 두건 투구. 머리에 쓰는 방어구.	Gold Hooded Helmet. Head armor.	금 재질의 두건 투구. 머리에 쓰는 방어구.	Золотой шлем с капюшоном. Защита головы.
금 재질의 마법사 모자. 머리에 쓰는 방어구.	Gold Wizard Hat. Head armor.	금 재질의 마법사 모자. 머리에 쓰는 방어구.	Золотая шляпа мага. Защита головы.
금 재질의 만고슈. 도적 스킬에 쓸 수 있는 단검.	Gold Main-Gauche. Dagger usable with Rogue skills.	금 재질의 만고슈. 도적 스킬에 쓸 수 있는 단검.	Золотой мэн-гош. Кинжал для навыков разбойника.
금 재질의 망치 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Gold Hammer Staff. Staff usable with Mage skills.	금 재질의 망치 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Золотой посох-молот. Посох для навыков мага.
금 재질의 망토 두건. 머리에 쓰는 방어구.	Gold Cloak Hood. Head armor.	금 재질의 망토 두건. 머리에 쓰는 방어구.	Золотой капюшон плаща. Защита головы.
금 재질의 망토 상의. 몸에 입는 방어구.	Gold Cloaked Tunic. Body armor.	금 재질의 망토 상의. 몸에 입는 방어구.	Золотая туника с плащом. Защита тела.
금 재질의 메달. 목걸이 칸에 거는 장신구.	Gold Medallion. Accessory for the necklace slot.	금 재질의 메달. 목걸이 칸에 거는 장신구.	Золотой медальон. Аксессуар для ячейки ожерелья.
금 재질의 몽둥이. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Gold Club. Armor-piercing blunt weapon. No dedicated class skills.	금 재질의 몽둥이. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Золотая палица. Дробящее оружие с пробитием брони. Без специальных классовых навыков.
금 재질의 문장 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Gold Heraldic Shield. Offhand shield. Can block attacks.	금 재질의 문장 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Золотой геральдический щит. Щит для второй руки. Позволяет блокировать атаки.
금 재질의 민 반지. 반지 칸에 끼우는 장신구.	Gold Plain Ring. Accessory for a ring slot.	금 재질의 민 반지. 반지 칸에 끼우는 장신구.	Золотое простое кольцо. Аксессуар для ячейки кольца.
금 재질의 바스타드 소드. 전사 스킬에 쓸 수 있는 검.	Gold Bastard Sword. Sword usable with Warrior skills.	금 재질의 바스타드 소드. 전사 스킬에 쓸 수 있는 검.	Золотой полуторный меч. Меч для навыков воина.
금 재질의 박쥐 날개 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Gold Batwing Staff. Staff usable with Mage skills.	금 재질의 박쥐 날개 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Золотой посох с крыльями летучей мыши. Посох для навыков мага.
금 재질의 반곡궁. 궁수 스킬에 쓸 수 있는 활.	Gold Recurve Bow. Bow usable with Archer skills.	금 재질의 반곡궁. 궁수 스킬에 쓸 수 있는 활.	Золотой рекурсивный лук. Лук для навыков лучника.
금 재질의 반월 도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Gold Crescent Axe. Heavy melee weapon. No dedicated class skills.	금 재질의 반월 도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Золотая секира-полумесяц. Тяжёлое оружие ближнего боя. Без специальных классовых навыков.
금 재질의 버클러. 보조 손에 드는 방패. 공격을 막을 수 있다.	Gold Buckler. Offhand shield. Can block attacks.	금 재질의 버클러. 보조 손에 드는 방패. 공격을 막을 수 있다.	Золотой баклер. Щит для второй руки. Позволяет блокировать атаки.
금 재질의 별 모자. 머리에 쓰는 방어구.	Gold Star Hat. Head armor.	금 재질의 별 모자. 머리에 쓰는 방어구.	Золотая звёздная шляпа. Защита головы.
금 재질의 별 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Gold Star Staff. Staff usable with Mage skills.	금 재질의 별 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Золотой звёздный посох. Посох для навыков мага.
금 재질의 볏 투구. 머리에 쓰는 방어구.	Gold Crested Helmet. Head armor.	금 재질의 볏 투구. 머리에 쓰는 방어구.	Золотой шлем с гребнем. Защита головы.
금 재질의 보석 반지. 반지 칸에 끼우는 장신구.	Gold Gem Ring. Accessory for a ring slot.	금 재질의 보석 반지. 반지 칸에 끼우는 장신구.	Золотое кольцо с камнем. Аксессуар для ячейки кольца.
금 재질의 보주 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Gold Orb Wand. Wand for magical basic attacks. Mage skills require a staff.	금 재질의 보주 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Золотой жезл со сферой. Жезл для обычных магических атак. Для навыков мага нужен посох.
금 재질의 보주 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Gold Orb Staff. Staff usable with Mage skills.	금 재질의 보주 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Золотой посох со сферой. Посох для навыков мага.
금 재질의 부적 목걸이. 목걸이 칸에 거는 장신구.	Gold Amulet Necklace. Accessory for the necklace slot.	금 재질의 부적 목걸이. 목걸이 칸에 거는 장신구.	Золотое ожерелье-амулет. Аксессуар для ячейки ожерелья.
금 재질의 브로드소드. 전사 스킬에 쓸 수 있는 검.	Gold Broadsword. Sword usable with Warrior skills.	금 재질의 브로드소드. 전사 스킬에 쓸 수 있는 검.	Золотой палаш. Меч для навыков воина.
금 재질의 뿔 두건. 머리에 쓰는 방어구.	Gold Horned Hood. Head armor.	금 재질의 뿔 두건. 머리에 쓰는 방어구.	Золотой рогатый капюшон. Защита головы.
금 재질의 뿔 투구. 머리에 쓰는 방어구.	Gold Horned Helmet. Head armor.	금 재질의 뿔 투구. 머리에 쓰는 방어구.	Золотой рогатый шлем. Защита головы.
금 재질의 사냥 활. 궁수 스킬에 쓸 수 있는 활.	Gold Hunting Bow. Bow usable with Archer skills.	금 재질의 사냥 활. 궁수 스킬에 쓸 수 있는 활.	Золотой охотничий лук. Лук для навыков лучника.
금 재질의 사냥꾼 장화. 발에 신는 방어구.	Gold Hunter Boots. Foot armor.	금 재질의 사냥꾼 장화. 발에 신는 방어구.	Золотые сапоги охотника. Защита ног.
금 재질의 사제 두건. 머리에 쓰는 방어구.	Gold Priest Hood. Head armor.	금 재질의 사제 두건. 머리에 쓰는 방어구.	Золотой капюшон жреца. Защита головы.
금 재질의 삼지창. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Gold Trident. Spear usable with Warrior skills. Attack range: 2.	금 재질의 삼지창. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Золотой трезубец. Копьё для навыков воина. Дальность атаки: 2.
금 재질의 성채 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Gold Fortress Shield. Offhand shield. Can block attacks.	금 재질의 성채 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Золотой щит-крепость. Щит для второй руки. Позволяет блокировать атаки.
금 재질의 손도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Gold Hand Axe. Heavy melee weapon. No dedicated class skills.	금 재질의 손도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Золотой топорик. Тяжёлое оружие ближнего боя. Без специальных классовых навыков.
금 재질의 숏소드. 전사 스킬에 쓸 수 있는 검.	Gold Shortsword. Sword usable with Warrior skills.	금 재질의 숏소드. 전사 스킬에 쓸 수 있는 검.	Короткий золотой меч. Меч для навыков воина.
금 재질의 수염 도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Gold Bearded Axe. Heavy melee weapon. No dedicated class skills.	금 재질의 수염 도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Золотой бородовидный топор. Тяжёлое оружие ближнего боя. Без специальных классовых навыков.
금 재질의 수정 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Gold Crystal Staff. Staff usable with Mage skills.	금 재질의 수정 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Золотой кристальный посох. Посох для навыков мага.
금 재질의 스틸레토. 도적 스킬에 쓸 수 있는 단검.	Gold Stiletto. Dagger usable with Rogue skills.	금 재질의 스틸레토. 도적 스킬에 쓸 수 있는 단검.	Золотой стилет. Кинжал для навыков разбойника.
금 재질의 시미터. 전사 스킬에 쓸 수 있는 검.	Gold Scimitar. Sword usable with Warrior skills.	금 재질의 시미터. 전사 스킬에 쓸 수 있는 검.	Золотой скимитар. Меч для навыков воина.
금 재질의 십자 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Gold Cross Wand. Wand for magical basic attacks. Mage skills require a staff.	금 재질의 십자 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Золотой крестообразный жезл. Жезл для обычных магических атак. Для навыков мага нужен посох.
금 재질의 십자창. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Gold Cross Spear. Spear usable with Warrior skills. Attack range: 2.	금 재질의 십자창. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Золотое крестообразное копьё. Копьё для навыков воина. Дальность атаки: 2.
금 재질의 쌍두 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Gold Twin-Headed Staff. Staff usable with Mage skills.	금 재질의 쌍두 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Золотой двуглавый посох. Посох для навыков мага.
금 재질의 암살자 두건. 머리에 쓰는 방어구.	Gold Assassin Hood. Head armor.	금 재질의 암살자 두건. 머리에 쓰는 방어구.	Золотой капюшон убийцы. Защита головы.
금 재질의 양날 도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Gold Double-Bladed Axe. Heavy melee weapon. No dedicated class skills.	금 재질의 양날 도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Золотая двулезвийная секира. Тяжёлое оружие ближнего боя. Без специальных классовых навыков.
금 재질의 여행자 장화. 발에 신는 방어구.	Gold Traveler Boots. Foot armor.	금 재질의 여행자 장화. 발에 신는 방어구.	Золотые сапоги путника. Защита ног.
금 재질의 연 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Gold Kite Shield. Offhand shield. Can block attacks.	금 재질의 연 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Золотой каплевидный щит. Щит для второй руки. Позволяет блокировать атаки.
금 재질의 예복. 몸에 입는 방어구.	Gold Ceremonial Robe. Body armor.	금 재질의 예복. 몸에 입는 방어구.	Золотое церемониальное одеяние. Защита тела.
금 재질의 외투. 몸에 입는 방어구.	Gold Coat. Body armor.	금 재질의 외투. 몸에 입는 방어구.	Золотое пальто. Защита тела.
금 재질의 원뿔 투구. 머리에 쓰는 방어구.	Gold Conical Helmet. Head armor.	금 재질의 원뿔 투구. 머리에 쓰는 방어구.	Золотой конический шлем. Защита головы.
금 재질의 원형 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Gold Round Shield. Offhand shield. Can block attacks.	금 재질의 원형 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Золотой круглый щит. Щит для второй руки. Позволяет блокировать атаки.
금 재질의 육중한 곤봉. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Gold Heavy Cudgel. Armor-piercing blunt weapon. No dedicated class skills.	금 재질의 육중한 곤봉. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Золотая тяжёлая дубинка. Дробящее оружие с пробитием брони. Без специальных классовых навыков.
금 재질의 의식용 단검. 도적 스킬에 쓸 수 있는 단검.	Gold Ritual Dagger. Dagger usable with Rogue skills.	금 재질의 의식용 단검. 도적 스킬에 쓸 수 있는 단검.	Золотой ритуальный кинжал. Кинжал для навыков разбойника.
금 재질의 인장 반지. 반지 칸에 끼우는 장신구.	Gold Signet Ring. Accessory for a ring slot.	금 재질의 인장 반지. 반지 칸에 끼우는 장신구.	Золотой перстень-печатка. Аксессуар для ячейки кольца.
금 재질의 장창. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Gold Long Spear. Spear usable with Warrior skills. Attack range: 2.	금 재질의 장창. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Золотое длинное копьё. Копьё для навыков воина. Дальность атаки: 2.
금 재질의 전투 도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Gold Battle Axe. Heavy melee weapon. No dedicated class skills.	금 재질의 전투 도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Золотой боевой топор. Тяжёлое оружие ближнего боя. Без специальных классовых навыков.
금 재질의 전투 망치. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Gold War Hammer. Armor-piercing blunt weapon. No dedicated class skills.	금 재질의 전투 망치. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Золотой боевой молот. Дробящее оружие с пробитием брони. Без специальных классовых навыков.
금 재질의 전투 활. 궁수 스킬에 쓸 수 있는 활.	Gold War Bow. Bow usable with Archer skills.	금 재질의 전투 활. 궁수 스킬에 쓸 수 있는 활.	Золотой боевой лук. Лук для навыков лучника.
금 재질의 조각 반지. 반지 칸에 끼우는 장신구.	Gold Carved Ring. Accessory for a ring slot.	금 재질의 조각 반지. 반지 칸에 끼우는 장신구.	Золотое резное кольцо. Аксессуар для ячейки кольца.
금 재질의 조끼. 몸에 입는 방어구.	Gold Vest. Body armor.	금 재질의 조끼. 몸에 입는 방어구.	Золотой жилет. Защита тела.
금 재질의 중갑. 몸에 입는 방어구.	Gold Heavy Armor. Body armor.	금 재질의 중갑. 몸에 입는 방어구.	Золотой тяжёлый доспех. Защита тела.
금 재질의 중장 장화. 발에 신는 방어구.	Gold Heavy Boots. Foot armor.	금 재질의 중장 장화. 발에 신는 방어구.	Золотые тяжёлые сапоги. Защита ног.
금 재질의 징 박힌 대곤봉. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Gold Studded Greatclub. Armor-piercing blunt weapon. No dedicated class skills.	금 재질의 징 박힌 대곤봉. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Золотая большая шипастая палица. Дробящее оружие с пробитием брони. Без специальных классовых навыков.
금 재질의 창끝 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Gold Spearpoint Wand. Wand for magical basic attacks. Mage skills require a staff.	금 재질의 창끝 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Золотой жезл с наконечником копья. Жезл для обычных магических атак. Для навыков мага нужен посох.
금 재질의 창날 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Gold Blade Staff. Staff usable with Mage skills.	금 재질의 창날 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Золотой посох с клинком. Посох для навыков мага.
금 재질의 챙 넓은 모자. 머리에 쓰는 방어구.	Gold Wide-Brimmed Hat. Head armor.	금 재질의 챙 넓은 모자. 머리에 쓰는 방어구.	Золотая широкополая шляпа. Защита головы.
금 재질의 처형인의 도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Gold Executioner Axe. Heavy melee weapon. No dedicated class skills.	금 재질의 처형인의 도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Золотой топор палача. Тяжёлое оружие ближнего боя. Без специальных классовых навыков.
금 재질의 천 두건. 머리에 쓰는 방어구.	Gold Cloth Hood. Head armor.	금 재질의 천 두건. 머리에 쓰는 방어구.	Золотой тканевый капюшон. Защита головы.
금 재질의 철 신발. 발에 신는 방어구.	Gold Iron Shoes. Foot armor.	금 재질의 철 신발. 발에 신는 방어구.	Золотые башмаки железного образца. Защита ног.
금 재질의 철퇴. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Gold Mace. Armor-piercing blunt weapon. No dedicated class skills.	금 재질의 철퇴. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Золотая булава. Дробящее оружие с пробитием брони. Без специальных классовых навыков.
금 재질의 카람빗. 도적 스킬에 쓸 수 있는 단검.	Gold Karambit. Dagger usable with Rogue skills.	금 재질의 카람빗. 도적 스킬에 쓸 수 있는 단검.	Золотой керамбит. Кинжал для навыков разбойника.
금 재질의 탑 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Gold Tower Shield. Offhand shield. Can block attacks.	금 재질의 탑 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Золотой башенный щит. Щит для второй руки. Позволяет блокировать атаки.
금 재질의 통 투구. 머리에 쓰는 방어구.	Gold Great Helm. Head armor.	금 재질의 통 투구. 머리에 쓰는 방어구.	Золотой топфхельм. Защита головы.
금 재질의 파르티잔. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Gold Partisan. Spear usable with Warrior skills. Attack range: 2.	금 재질의 파르티잔. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Золотой протазан. Копьё для навыков воина. Дальность атаки: 2.
금 재질의 판금 갑옷. 몸에 입는 방어구.	Gold Plate Armor. Body armor.	금 재질의 판금 갑옷. 몸에 입는 방어구.	Золотой латный доспех. Защита тела.
금 재질의 판금 신발. 발에 신는 방어구.	Gold Plate Shoes. Foot armor.	금 재질의 판금 신발. 발에 신는 방어구.	Золотые латные башмаки. Защита ног.
금 재질의 판금 흉갑. 몸에 입는 방어구.	Gold Plate Breastplate. Body armor.	금 재질의 판금 흉갑. 몸에 입는 방어구.	Золотой латный нагрудник. Защита тела.
금 재질의 팔시온. 전사 스킬에 쓸 수 있는 검.	Gold Falchion. Sword usable with Warrior skills.	금 재질의 팔시온. 전사 스킬에 쓸 수 있는 검.	Золотой фальшион. Меч для навыков воина.
금 재질의 펜던트. 목걸이 칸에 거는 장신구.	Gold Pendant. Accessory for the necklace slot.	금 재질의 펜던트. 목걸이 칸에 거는 장신구.	Золотой кулон. Аксессуар для ячейки ожерелья.
금 재질의 할버드. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Gold Halberd. Spear usable with Warrior skills. Attack range: 2.	금 재질의 할버드. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Золотая алебарда. Копьё для навыков воина. Дальность атаки: 2.
금 재질의 합성궁. 궁수 스킬에 쓸 수 있는 활.	Gold Composite Bow. Bow usable with Archer skills.	금 재질의 합성궁. 궁수 스킬에 쓸 수 있는 활.	Золотой составной лук. Лук для навыков лучника.
금 재질의 현자의 모자. 머리에 쓰는 방어구.	Gold Sage Hat. Head armor.	금 재질의 현자의 모자. 머리에 쓰는 방어구.	Золотая шляпа мудреца. Защита головы.
금 재질의 화살촉 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Gold Arrowhead Wand. Wand for magical basic attacks. Mage skills require a staff.	금 재질의 화살촉 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Золотой жезл с наконечником стрелы. Жезл для обычных магических атак. Для навыков мага нужен посох.
금 재질의 횃불 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Gold Torch Wand. Wand for magical basic attacks. Mage skills require a staff.	금 재질의 횃불 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Золотой жезл-факел. Жезл для обычных магических атак. Для навыков мага нужен посох.
금 재질의 히터 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Gold Heater Shield. Offhand shield. Can block attacks.	금 재질의 히터 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Золотой треугольный щит. Щит для второй руки. Позволяет блокировать атаки.
금 전투 도끼	Gold Battle Axe	금 전투 도끼	Золотой боевой топор
금 전투 망치	Gold War Hammer	금 전투 망치	Золотой боевой молот
금 전투 활	Gold War Bow	금 전투 활	Золотой боевой лук
금 조각 반지	Gold Carved Ring	금 조각 반지	Золотое резное кольцо
금 조끼	Gold Vest	금 조끼	Золотой жилет
금 주괴	Gold Ingot	금 주괴	Золотой слиток
금 주괴. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Gold Ingot. Trade material. Can be sold to shops; cannot be used.	금 주괴. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Золотой слиток. Торговый материал. Можно продать в магазине, нельзя использовать.
금 중갑	Gold Heavy Armor	금 중갑	Золотой тяжёлый доспех
금 중장 장화	Gold Heavy Boots	금 중장 장화	Золотые тяжёлые сапоги
금 징 박힌 대곤봉	Gold Studded Greatclub	금 징 박힌 대곤봉	Золотая большая шипастая палица
금 창끝 완드	Gold Spearpoint Wand	금 창끝 완드	Золотой жезл с наконечником копья
금 창날 지팡이	Gold Blade Staff	금 창날 지팡이	Золотой посох с клинком
금 챙 넓은 모자	Gold Wide-Brimmed Hat	금 챙 넓은 모자	Золотая широкополая шляпа
금 처형인의 도끼	Gold Executioner Axe	금 처형인의 도끼	Золотой топор палача
금 천 두건	Gold Cloth Hood	금 천 두건	Золотой тканевый капюшон
금 철 신발	Gold Iron Shoes	금 철 신발	Золотые башмаки железного образца
금 철퇴	Gold Mace	금 철퇴	Золотая булава
금 카람빗	Gold Karambit	금 카람빗	Золотой керамбит
금 탑 방패	Gold Tower Shield	금 탑 방패	Золотой башенный щит
금 통 투구	Gold Great Helm	금 통 투구	Золотой топфхельм
금 파르티잔	Gold Partisan	금 파르티잔	Золотой протазан
금 판금 갑옷	Gold Plate Armor	금 판금 갑옷	Золотой латный доспех
금 판금 신발	Gold Plate Shoes	금 판금 신발	Золотые латные башмаки
금 판금 흉갑	Gold Plate Breastplate	금 판금 흉갑	Золотой латный нагрудник
금 팔시온	Gold Falchion	금 팔시온	Золотой фальшион
금 펜던트	Gold Pendant	금 펜던트	Золотой кулон
금 할버드	Gold Halberd	금 할버드	Золотая алебарда
금 합성궁	Gold Composite Bow	금 합성궁	Золотой составной лук
금 현자의 모자	Gold Sage Hat	금 현자의 모자	Золотая шляпа мудреца
금 화살촉 완드	Gold Arrowhead Wand	금 화살촉 완드	Золотой жезл с наконечником стрелы
금 활골무	Gold Thumb Ring	금 활골무	Золотое кольцо лучника
금 횃불 완드	Gold Torch Wand	금 횃불 완드	Золотой жезл-факел
금 히터 방패	Gold Heater Shield	금 히터 방패	Золотой треугольный щит
꿀을 바른 갈비	Honey-Glazed Ribs	꿀을 바른 갈비	Рёбрышки с медовой глазурью
꿀을 바른 달걀	Honey-Glazed Egg	꿀을 바른 달걀	Яйцо с медовой глазурью
꿀을 바른 돼지갈비	Honey-Glazed Pork Ribs	꿀을 바른 돼지갈비	Свиные рёбрышки с медовой глазурью
꿀을 바른 로스트 비프	Honey-Glazed Roast Beef	꿀을 바른 로스트 비프	Ростбиф с медовой глазурью
꿀을 바른 사태살	Honey-Glazed Shank Cut	꿀을 바른 사태살	Голяшка с медовой глазурью
꿀을 바른 스테이크	Honey-Glazed Steak	꿀을 바른 스테이크	Стейк с медовой глазурью
다이아몬드 가는 반지	Diamond Thin Ring	다이아몬드 가는 반지	Алмазное тонкое кольцо
다이아몬드 가는 완드	Diamond Slim Wand	다이아몬드 가는 완드	Алмазный тонкий жезл
다이아몬드 가는 지팡이	Diamond Slim Staff	다이아몬드 가는 지팡이	Алмазный тонкий посох
다이아몬드 가면 두건	Diamond Masked Hood	다이아몬드 가면 두건	Алмазный капюшон с маской
다이아몬드 가시 장화	Diamond Spiked Boots	다이아몬드 가시 장화	Алмазные шипованные сапоги
다이아몬드 가시 철퇴	Diamond Spiked Mace	다이아몬드 가시 철퇴	Алмазная шипастая булава
다이아몬드 가죽 상의	Diamond Leather Tunic	다이아몬드 가죽 상의	Алмазная туника с кожаной отделкой
다이아몬드 가죽 신발	Diamond Leather Shoes	다이아몬드 가죽 신발	Алмазные башмаки с кожаной отделкой
다이아몬드 가죽 흉갑	Diamond Leather Breastplate	다이아몬드 가죽 흉갑	Алмазный нагрудник с кожаной отделкой
다이아몬드 갈고리 지팡이	Diamond Hooked Staff	다이아몬드 갈고리 지팡이	Алмазный посох с крюком
다이아몬드 갈퀴 지팡이	Diamond Rake Staff	다이아몬드 갈퀴 지팡이	Алмазный посох с зубцами
다이아몬드 강철 장화	Diamond Steel Boots	다이아몬드 강철 장화	Алмазные сапоги стального образца
다이아몬드 강화 장화	Diamond Reinforced Boots	다이아몬드 강화 장화	Алмазные усиленные сапоги
다이아몬드 강화 흉갑	Diamond Reinforced Breastplate	다이아몬드 강화 흉갑	Алмазный усиленный нагрудник
다이아몬드 결정 오브	Diamond Crystal Orb	다이아몬드 결정 오브	Алмазная кристальная сфера
다이아몬드 결정 파편	Diamond Crystal Shard	다이아몬드 결정 파편	Алмазный осколок кристалла
다이아몬드 결정 파편. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Diamond Crystal Shard. Trade material. Can be sold to shops; cannot be used.	다이아몬드 결정 파편. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Алмазный осколок кристалла. Торговый материал. Можно продать в магазине, нельзя использовать.
다이아몬드 고대 마법서	Diamond Ancient Grimoire	다이아몬드 고대 마법서	Алмазный древний гримуар
다이아몬드 고대 목걸이	Diamond Ancient Necklace	다이아몬드 고대 목걸이	Алмазное древнее ожерелье
다이아몬드 고리 목걸이	Diamond Loop Necklace	다이아몬드 고리 목걸이	Алмазное ожерелье с кольцом
다이아몬드 고리 반지	Diamond Loop Ring	다이아몬드 고리 반지	Алмазное кольцо-петля
다이아몬드 고리 오브	Diamond Ringed Orb	다이아몬드 고리 오브	Алмазная сфера с кольцом
다이아몬드 고리 지팡이	Diamond Ring Staff	다이아몬드 고리 지팡이	Алмазный посох с кольцом
다이아몬드 곡단검	Diamond Curved Dagger	다이아몬드 곡단검	Алмазный изогнутый кинжал
다이아몬드 곤봉	Diamond Cudgel	다이아몬드 곤봉	Алмазная дубинка
다이아몬드 광석	Diamond Ore	다이아몬드 광석	Алмазная руда
다이아몬드 광석 덩어리	Diamond Ore Chunk	다이아몬드 광석 덩어리	Кусок алмазной руды
다이아몬드 광석 덩어리. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Diamond Ore Chunk. Trade material. Can be sold to shops; cannot be used.	다이아몬드 광석 덩어리. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Кусок алмазной руды. Торговый материал. Можно продать в магазине, нельзя использовать.
다이아몬드 광석 조각	Diamond Ore Fragment	다이아몬드 광석 조각	Обломок алмазной руды
다이아몬드 광석 조각. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Diamond Ore Fragment. Trade material. Can be sold to shops; cannot be used.	다이아몬드 광석 조각. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Обломок алмазной руды. Торговый материал. Можно продать в магазине, нельзя использовать.
다이아몬드 광석. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Diamond Ore. Trade material. Can be sold to shops; cannot be used.	다이아몬드 광석. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Алмазная руда. Торговый материал. Можно продать в магазине, нельзя использовать.
다이아몬드 구슬 목걸이	Diamond Beaded Necklace	다이아몬드 구슬 목걸이	Алмазное ожерелье из бусин
다이아몬드 굽은 고깔모자	Diamond Bent Pointed Hat	다이아몬드 굽은 고깔모자	Алмазный загнутый колпак
다이아몬드 그레이트소드	Diamond Greatsword	다이아몬드 그레이트소드	Алмазный двуручный меч
다이아몬드 그레이트액스	Diamond Greataxe	다이아몬드 그레이트액스	Алмазная двуручная секира
다이아몬드 글레이브	Diamond Glaive	다이아몬드 글레이브	Алмазная глефа
다이아몬드 금박 마법서	Diamond Gilded Grimoire	다이아몬드 금박 마법서	Алмазный гримуар с позолотой
다이아몬드 기사 갑옷	Diamond Knight Armor	다이아몬드 기사 갑옷	Алмазные рыцарские доспехи
다이아몬드 기사 투구	Diamond Knight Helmet	다이아몬드 기사 투구	Алмазный рыцарский шлем
다이아몬드 깃털 투구	Diamond Feathered Helmet	다이아몬드 깃털 투구	Алмазный шлем с пером
다이아몬드 꽃 장식 지팡이	Diamond Floral Staff	다이아몬드 꽃 장식 지팡이	Алмазный посох с цветочным узором
다이아몬드 끈 장화	Diamond Laced Boots	다이아몬드 끈 장화	Алмазные сапоги на шнуровке
다이아몬드 나선 완드	Diamond Spiral Wand	다이아몬드 나선 완드	Алмазный спиральный жезл
다이아몬드 나이프	Diamond Knife	다이아몬드 나이프	Алмазный нож
다이아몬드 날개 반지	Diamond Winged Ring	다이아몬드 날개 반지	Алмазное крылатое кольцо
다이아몬드 날개 오브	Diamond Winged Orb	다이아몬드 날개 오브	Алмазная крылатая сфера
다이아몬드 날개 장화	Diamond Winged Boots	다이아몬드 날개 장화	Алмазные крылатые сапоги
다이아몬드 날개 지팡이	Diamond Winged Staff	다이아몬드 날개 지팡이	Алмазный крылатый посох
다이아몬드 낡은 마법서	Diamond Worn Grimoire	다이아몬드 낡은 마법서	Алмазный потрёпанный гримуар
다이아몬드 누비옷	Diamond Quilted Jacket	다이아몬드 누비옷	Алмазная стёганка
다이아몬드 눈물 목걸이	Diamond Teardrop Necklace	다이아몬드 눈물 목걸이	Алмазное ожерелье-капля
다이아몬드 단궁	Diamond Shortbow	다이아몬드 단궁	Алмазный короткий лук
다이아몬드 단창	Diamond Short Spear	다이아몬드 단창	Алмазное короткое копьё
다이아몬드 달 지팡이	Diamond Moon Staff	다이아몬드 달 지팡이	Алмазный лунный посох
다이아몬드 대궁	Diamond Greatbow	다이아몬드 대궁	Алмазный большой лук
다이아몬드 대마법사 모자	Diamond Archmage Hat	다이아몬드 대마법사 모자	Алмазная шляпа архимага
다이아몬드 두건 투구	Diamond Hooded Helmet	다이아몬드 두건 투구	Алмазный шлем с капюшоном
다이아몬드 두꺼운 마법서	Diamond Thick Grimoire	다이아몬드 두꺼운 마법서	Алмазный толстый гримуар
다이아몬드 두꺼운 주괴	Diamond Thick Ingot	다이아몬드 두꺼운 주괴	Алмазный толстый слиток
다이아몬드 두꺼운 주괴. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Diamond Thick Ingot. Trade material. Can be sold to shops; cannot be used.	다이아몬드 두꺼운 주괴. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Алмазный толстый слиток. Торговый материал. Можно продать в магазине, нельзя использовать.
다이아몬드 롱소드	Diamond Longsword	다이아몬드 롱소드	Алмазный длинный меч
다이아몬드 룬 마법서	Diamond Runic Grimoire	다이아몬드 룬 마법서	Алмазный рунический гримуар
다이아몬드 마력 오브	Diamond Mana Orb	다이아몬드 마력 오브	Алмазная сфера маны
다이아몬드 마법사 모자	Diamond Wizard Hat	다이아몬드 마법사 모자	Алмазная шляпа мага
다이아몬드 만고슈	Diamond Main-Gauche	다이아몬드 만고슈	Алмазный мэн-гош
다이아몬드 망치 지팡이	Diamond Hammer Staff	다이아몬드 망치 지팡이	Алмазный посох-молот
다이아몬드 망토 두건	Diamond Cloak Hood	다이아몬드 망토 두건	Алмазный капюшон плаща
다이아몬드 망토 상의	Diamond Cloaked Tunic	다이아몬드 망토 상의	Алмазная туника с плащом
다이아몬드 메달	Diamond Medallion	다이아몬드 메달	Алмазный медальон
다이아몬드 몽둥이	Diamond Club	다이아몬드 몽둥이	Алмазная палица
다이아몬드 문양 마법서	Diamond Patterned Grimoire	다이아몬드 문양 마법서	Алмазный гримуар с узором
다이아몬드 문장 방패	Diamond Heraldic Shield	다이아몬드 문장 방패	Алмазный геральдический щит
다이아몬드 민 반지	Diamond Plain Ring	다이아몬드 민 반지	Алмазное простое кольцо
다이아몬드 바스타드 소드	Diamond Bastard Sword	다이아몬드 바스타드 소드	Алмазный полуторный меч
다이아몬드 박쥐 날개 지팡이	Diamond Batwing Staff	다이아몬드 박쥐 날개 지팡이	Алмазный посох с крыльями летучей мыши
다이아몬드 반월 도끼	Diamond Crescent Axe	다이아몬드 반월 도끼	Алмазная секира-полумесяц
다이아몬드 버클러	Diamond Buckler	다이아몬드 버클러	Алмазный баклер
다이아몬드 별 모자	Diamond Star Hat	다이아몬드 별 모자	Алмазная звёздная шляпа
다이아몬드 별 오브	Diamond Star Orb	다이아몬드 별 오브	Алмазная звёздная сфера
다이아몬드 볏 투구	Diamond Crested Helmet	다이아몬드 볏 투구	Алмазный шлем с гребнем
다이아몬드 보석 반지	Diamond Gem Ring	다이아몬드 보석 반지	Алмазное кольцо с камнем
다이아몬드 보조 단검	Diamond Offhand Dagger	다이아몬드 보조 단검	Алмазный вспомогательный кинжал
다이아몬드 보주 완드	Diamond Orb Wand	다이아몬드 보주 완드	Алмазный жезл со сферой
다이아몬드 보주 지팡이	Diamond Orb Staff	다이아몬드 보주 지팡이	Алмазный посох со сферой
다이아몬드 봉인 마법서	Diamond Sealed Grimoire	다이아몬드 봉인 마법서	Алмазный запечатанный гримуар
다이아몬드 봉인 오브	Diamond Sealed Orb	다이아몬드 봉인 오브	Алмазная запечатанная сфера
다이아몬드 부적 목걸이	Diamond Amulet Necklace	다이아몬드 부적 목걸이	Алмазное ожерелье-амулет
다이아몬드 브로드소드	Diamond Broadsword	다이아몬드 브로드소드	Алмазный палаш
다이아몬드 비늘 갑옷	Diamond Scale Armor	다이아몬드 비늘 갑옷	Алмазный чешуйчатый доспех
다이아몬드 뿔 두건	Diamond Horned Hood	다이아몬드 뿔 두건	Алмазный рогатый капюшон
다이아몬드 뿔 투구	Diamond Horned Helmet	다이아몬드 뿔 투구	Алмазный рогатый шлем
다이아몬드 사냥 활	Diamond Hunting Bow	다이아몬드 사냥 활	Алмазный охотничий лук
다이아몬드 사냥꾼 장화	Diamond Hunter Boots	다이아몬드 사냥꾼 장화	Алмазные сапоги охотника
다이아몬드 사제 두건	Diamond Priest Hood	다이아몬드 사제 두건	Алмазный капюшон жреца
다이아몬드 삼지창	Diamond Trident	다이아몬드 삼지창	Алмазный трезубец
다이아몬드 성채 방패	Diamond Fortress Shield	다이아몬드 성채 방패	Алмазный щит-крепость
다이아몬드 손도끼	Diamond Hand Axe	다이아몬드 손도끼	Алмазный топорик
다이아몬드 숏소드	Diamond Shortsword	다이아몬드 숏소드	Короткий алмазный меч
다이아몬드 수염 도끼	Diamond Bearded Axe	다이아몬드 수염 도끼	Алмазный бородовидный топор
다이아몬드 수정 지팡이	Diamond Crystal Staff	다이아몬드 수정 지팡이	Алмазный кристальный посох
다이아몬드 스틸레토	Diamond Stiletto	다이아몬드 스틸레토	Алмазный стилет
다이아몬드 십자 완드	Diamond Cross Wand	다이아몬드 십자 완드	Алмазный крестообразный жезл
다이아몬드 십자창	Diamond Cross Spear	다이아몬드 십자창	Алмазное крестообразное копьё
다이아몬드 쌍두 지팡이	Diamond Twin-Headed Staff	다이아몬드 쌍두 지팡이	Алмазный двуглавый посох
다이아몬드 암살자 두건	Diamond Assassin Hood	다이아몬드 암살자 두건	Алмазный капюшон убийцы
다이아몬드 양날 도끼	Diamond Double-Bladed Axe	다이아몬드 양날 도끼	Алмазная двулезвийная секира
다이아몬드 여행자 장화	Diamond Traveler Boots	다이아몬드 여행자 장화	Алмазные сапоги путника
다이아몬드 연 방패	Diamond Kite Shield	다이아몬드 연 방패	Алмазный каплевидный щит
다이아몬드 예복	Diamond Ceremonial Robe	다이아몬드 예복	Алмазное церемониальное одеяние
다이아몬드 외투	Diamond Coat	다이아몬드 외투	Алмазное пальто
다이아몬드 원뿔 투구	Diamond Conical Helmet	다이아몬드 원뿔 투구	Алмазный конический шлем
다이아몬드 원석	Diamond Raw Gem	다이아몬드 원석	Алмазный необработанный камень
다이아몬드 원석. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Diamond Raw Gem. Trade material. Can be sold to shops; cannot be used.	다이아몬드 원석. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Алмазный необработанный камень. Торговый материал. Можно продать в магазине, нельзя использовать.
다이아몬드 원형 방패	Diamond Round Shield	다이아몬드 원형 방패	Алмазный круглый щит
다이아몬드 육중한 곤봉	Diamond Heavy Cudgel	다이아몬드 육중한 곤봉	Алмазная тяжёлая дубинка
다이아몬드 의식용 단검	Diamond Ritual Dagger	다이아몬드 의식용 단검	Алмазный ритуальный кинжал
다이아몬드 인장 반지	Diamond Signet Ring	다이아몬드 인장 반지	Алмазный перстень-печатка
다이아몬드 작은 오브	Diamond Small Orb	다이아몬드 작은 오브	Алмазная малая сфера
다이아몬드 장궁	Diamond Longbow	다이아몬드 장궁	Алмазный длинный лук
다이아몬드 장창	Diamond Long Spear	다이아몬드 장창	Алмазное длинное копьё
다이아몬드 재질의 가는 반지. 반지 칸에 끼우는 장신구.	Diamond Thin Ring. Accessory for a ring slot.	다이아몬드 재질의 가는 반지. 반지 칸에 끼우는 장신구.	Алмазное тонкое кольцо. Аксессуар для ячейки кольца.
다이아몬드 재질의 가는 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Diamond Slim Wand. Wand for magical basic attacks. Mage skills require a staff.	다이아몬드 재질의 가는 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Алмазный тонкий жезл. Жезл для обычных магических атак. Для навыков мага нужен посох.
다이아몬드 재질의 가는 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Diamond Slim Staff. Staff usable with Mage skills.	다이아몬드 재질의 가는 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Алмазный тонкий посох. Посох для навыков мага.
다이아몬드 재질의 가면 두건. 머리에 쓰는 방어구.	Diamond Masked Hood. Head armor.	다이아몬드 재질의 가면 두건. 머리에 쓰는 방어구.	Алмазный капюшон с маской. Защита головы.
다이아몬드 재질의 가시 장화. 발에 신는 방어구.	Diamond Spiked Boots. Foot armor.	다이아몬드 재질의 가시 장화. 발에 신는 방어구.	Алмазные шипованные сапоги. Защита ног.
다이아몬드 재질의 가시 철퇴. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Diamond Spiked Mace. Armor-piercing blunt weapon. No dedicated class skills.	다이아몬드 재질의 가시 철퇴. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Алмазная шипастая булава. Дробящее оружие с пробитием брони. Без специальных классовых навыков.
다이아몬드 재질의 가죽 상의. 몸에 입는 방어구.	Diamond Leather Tunic. Body armor.	다이아몬드 재질의 가죽 상의. 몸에 입는 방어구.	Алмазная туника с кожаной отделкой. Защита тела.
다이아몬드 재질의 가죽 신발. 발에 신는 방어구.	Diamond Leather Shoes. Foot armor.	다이아몬드 재질의 가죽 신발. 발에 신는 방어구.	Алмазные башмаки с кожаной отделкой. Защита ног.
다이아몬드 재질의 가죽 흉갑. 몸에 입는 방어구.	Diamond Leather Breastplate. Body armor.	다이아몬드 재질의 가죽 흉갑. 몸에 입는 방어구.	Алмазный нагрудник с кожаной отделкой. Защита тела.
다이아몬드 재질의 갈고리 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Diamond Hooked Staff. Staff usable with Mage skills.	다이아몬드 재질의 갈고리 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Алмазный посох с крюком. Посох для навыков мага.
다이아몬드 재질의 갈퀴 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Diamond Rake Staff. Staff usable with Mage skills.	다이아몬드 재질의 갈퀴 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Алмазный посох с зубцами. Посох для навыков мага.
다이아몬드 재질의 강철 장화. 발에 신는 방어구.	Diamond Steel Boots. Foot armor.	다이아몬드 재질의 강철 장화. 발에 신는 방어구.	Алмазные сапоги стального образца. Защита ног.
다이아몬드 재질의 강화 장화. 발에 신는 방어구.	Diamond Reinforced Boots. Foot armor.	다이아몬드 재질의 강화 장화. 발에 신는 방어구.	Алмазные усиленные сапоги. Защита ног.
다이아몬드 재질의 강화 흉갑. 몸에 입는 방어구.	Diamond Reinforced Breastplate. Body armor.	다이아몬드 재질의 강화 흉갑. 몸에 입는 방어구.	Алмазный усиленный нагрудник. Защита тела.
다이아몬드 재질의 고대 목걸이. 목걸이 칸에 거는 장신구.	Diamond Ancient Necklace. Accessory for the necklace slot.	다이아몬드 재질의 고대 목걸이. 목걸이 칸에 거는 장신구.	Алмазное древнее ожерелье. Аксессуар для ячейки ожерелья.
다이아몬드 재질의 고리 목걸이. 목걸이 칸에 거는 장신구.	Diamond Loop Necklace. Accessory for the necklace slot.	다이아몬드 재질의 고리 목걸이. 목걸이 칸에 거는 장신구.	Алмазное ожерелье с кольцом. Аксессуар для ячейки ожерелья.
다이아몬드 재질의 고리 반지. 반지 칸에 끼우는 장신구.	Diamond Loop Ring. Accessory for a ring slot.	다이아몬드 재질의 고리 반지. 반지 칸에 끼우는 장신구.	Алмазное кольцо-петля. Аксессуар для ячейки кольца.
다이아몬드 재질의 고리 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Diamond Ring Staff. Staff usable with Mage skills.	다이아몬드 재질의 고리 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Алмазный посох с кольцом. Посох для навыков мага.
다이아몬드 재질의 곡단검. 도적 스킬에 쓸 수 있는 단검.	Diamond Curved Dagger. Dagger usable with Rogue skills.	다이아몬드 재질의 곡단검. 도적 스킬에 쓸 수 있는 단검.	Алмазный изогнутый кинжал. Кинжал для навыков разбойника.
다이아몬드 재질의 곤봉. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Diamond Cudgel. Armor-piercing blunt weapon. No dedicated class skills.	다이아몬드 재질의 곤봉. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Алмазная дубинка. Дробящее оружие с пробитием брони. Без специальных классовых навыков.
다이아몬드 재질의 구슬 목걸이. 목걸이 칸에 거는 장신구.	Diamond Beaded Necklace. Accessory for the necklace slot.	다이아몬드 재질의 구슬 목걸이. 목걸이 칸에 거는 장신구.	Алмазное ожерелье из бусин. Аксессуар для ячейки ожерелья.
다이아몬드 재질의 굽은 고깔모자. 머리에 쓰는 방어구.	Diamond Bent Pointed Hat. Head armor.	다이아몬드 재질의 굽은 고깔모자. 머리에 쓰는 방어구.	Алмазный загнутый колпак. Защита головы.
다이아몬드 재질의 그레이트소드. 전사 스킬에 쓸 수 있는 검.	Diamond Greatsword. Sword usable with Warrior skills.	다이아몬드 재질의 그레이트소드. 전사 스킬에 쓸 수 있는 검.	Алмазный двуручный меч. Меч для навыков воина.
다이아몬드 재질의 그레이트액스. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Diamond Greataxe. Heavy melee weapon. No dedicated class skills.	다이아몬드 재질의 그레이트액스. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Алмазная двуручная секира. Тяжёлое оружие ближнего боя. Без специальных классовых навыков.
다이아몬드 재질의 글레이브. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Diamond Glaive. Spear usable with Warrior skills. Attack range: 2.	다이아몬드 재질의 글레이브. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Алмазная глефа. Копьё для навыков воина. Дальность атаки: 2.
다이아몬드 재질의 기사 갑옷. 몸에 입는 방어구.	Diamond Knight Armor. Body armor.	다이아몬드 재질의 기사 갑옷. 몸에 입는 방어구.	Алмазные рыцарские доспехи. Защита тела.
다이아몬드 재질의 기사 투구. 머리에 쓰는 방어구.	Diamond Knight Helmet. Head armor.	다이아몬드 재질의 기사 투구. 머리에 쓰는 방어구.	Алмазный рыцарский шлем. Защита головы.
다이아몬드 재질의 깃털 투구. 머리에 쓰는 방어구.	Diamond Feathered Helmet. Head armor.	다이아몬드 재질의 깃털 투구. 머리에 쓰는 방어구.	Алмазный шлем с пером. Защита головы.
다이아몬드 재질의 꽃 장식 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Diamond Floral Staff. Staff usable with Mage skills.	다이아몬드 재질의 꽃 장식 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Алмазный посох с цветочным узором. Посох для навыков мага.
다이아몬드 재질의 끈 장화. 발에 신는 방어구.	Diamond Laced Boots. Foot armor.	다이아몬드 재질의 끈 장화. 발에 신는 방어구.	Алмазные сапоги на шнуровке. Защита ног.
다이아몬드 재질의 나선 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Diamond Spiral Wand. Wand for magical basic attacks. Mage skills require a staff.	다이아몬드 재질의 나선 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Алмазный спиральный жезл. Жезл для обычных магических атак. Для навыков мага нужен посох.
다이아몬드 재질의 나이프. 도적 스킬에 쓸 수 있는 단검.	Diamond Knife. Dagger usable with Rogue skills.	다이아몬드 재질의 나이프. 도적 스킬에 쓸 수 있는 단검.	Алмазный нож. Кинжал для навыков разбойника.
다이아몬드 재질의 날개 반지. 반지 칸에 끼우는 장신구.	Diamond Winged Ring. Accessory for a ring slot.	다이아몬드 재질의 날개 반지. 반지 칸에 끼우는 장신구.	Алмазное крылатое кольцо. Аксессуар для ячейки кольца.
다이아몬드 재질의 날개 장화. 발에 신는 방어구.	Diamond Winged Boots. Foot armor.	다이아몬드 재질의 날개 장화. 발에 신는 방어구.	Алмазные крылатые сапоги. Защита ног.
다이아몬드 재질의 날개 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Diamond Winged Staff. Staff usable with Mage skills.	다이아몬드 재질의 날개 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Алмазный крылатый посох. Посох для навыков мага.
다이아몬드 재질의 누비옷. 몸에 입는 방어구.	Diamond Quilted Jacket. Body armor.	다이아몬드 재질의 누비옷. 몸에 입는 방어구.	Алмазная стёганка. Защита тела.
다이아몬드 재질의 눈물 목걸이. 목걸이 칸에 거는 장신구.	Diamond Teardrop Necklace. Accessory for the necklace slot.	다이아몬드 재질의 눈물 목걸이. 목걸이 칸에 거는 장신구.	Алмазное ожерелье-капля. Аксессуар для ячейки ожерелья.
다이아몬드 재질의 단궁. 궁수 스킬에 쓸 수 있는 활.	Diamond Shortbow. Bow usable with Archer skills.	다이아몬드 재질의 단궁. 궁수 스킬에 쓸 수 있는 활.	Алмазный короткий лук. Лук для навыков лучника.
다이아몬드 재질의 단창. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Diamond Short Spear. Spear usable with Warrior skills. Attack range: 2.	다이아몬드 재질의 단창. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Алмазное короткое копьё. Копьё для навыков воина. Дальность атаки: 2.
다이아몬드 재질의 달 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Diamond Moon Staff. Staff usable with Mage skills.	다이아몬드 재질의 달 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Алмазный лунный посох. Посох для навыков мага.
다이아몬드 재질의 대궁. 궁수 스킬에 쓸 수 있는 활.	Diamond Greatbow. Bow usable with Archer skills.	다이아몬드 재질의 대궁. 궁수 스킬에 쓸 수 있는 활.	Алмазный большой лук. Лук для навыков лучника.
다이아몬드 재질의 대마법사 모자. 머리에 쓰는 방어구.	Diamond Archmage Hat. Head armor.	다이아몬드 재질의 대마법사 모자. 머리에 쓰는 방어구.	Алмазная шляпа архимага. Защита головы.
다이아몬드 재질의 두건 투구. 머리에 쓰는 방어구.	Diamond Hooded Helmet. Head armor.	다이아몬드 재질의 두건 투구. 머리에 쓰는 방어구.	Алмазный шлем с капюшоном. Защита головы.
다이아몬드 재질의 롱소드. 전사 스킬에 쓸 수 있는 검.	Diamond Longsword. Sword usable with Warrior skills.	다이아몬드 재질의 롱소드. 전사 스킬에 쓸 수 있는 검.	Алмазный длинный меч. Меч для навыков воина.
다이아몬드 재질의 마법사 모자. 머리에 쓰는 방어구.	Diamond Wizard Hat. Head armor.	다이아몬드 재질의 마법사 모자. 머리에 쓰는 방어구.	Алмазная шляпа мага. Защита головы.
다이아몬드 재질의 만고슈. 도적 스킬에 쓸 수 있는 단검.	Diamond Main-Gauche. Dagger usable with Rogue skills.	다이아몬드 재질의 만고슈. 도적 스킬에 쓸 수 있는 단검.	Алмазный мэн-гош. Кинжал для навыков разбойника.
다이아몬드 재질의 망치 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Diamond Hammer Staff. Staff usable with Mage skills.	다이아몬드 재질의 망치 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Алмазный посох-молот. Посох для навыков мага.
다이아몬드 재질의 망토 두건. 머리에 쓰는 방어구.	Diamond Cloak Hood. Head armor.	다이아몬드 재질의 망토 두건. 머리에 쓰는 방어구.	Алмазный капюшон плаща. Защита головы.
다이아몬드 재질의 망토 상의. 몸에 입는 방어구.	Diamond Cloaked Tunic. Body armor.	다이아몬드 재질의 망토 상의. 몸에 입는 방어구.	Алмазная туника с плащом. Защита тела.
다이아몬드 재질의 메달. 목걸이 칸에 거는 장신구.	Diamond Medallion. Accessory for the necklace slot.	다이아몬드 재질의 메달. 목걸이 칸에 거는 장신구.	Алмазный медальон. Аксессуар для ячейки ожерелья.
다이아몬드 재질의 몽둥이. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Diamond Club. Armor-piercing blunt weapon. No dedicated class skills.	다이아몬드 재질의 몽둥이. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Алмазная палица. Дробящее оружие с пробитием брони. Без специальных классовых навыков.
다이아몬드 재질의 문장 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Diamond Heraldic Shield. Offhand shield. Can block attacks.	다이아몬드 재질의 문장 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Алмазный геральдический щит. Щит для второй руки. Позволяет блокировать атаки.
다이아몬드 재질의 민 반지. 반지 칸에 끼우는 장신구.	Diamond Plain Ring. Accessory for a ring slot.	다이아몬드 재질의 민 반지. 반지 칸에 끼우는 장신구.	Алмазное простое кольцо. Аксессуар для ячейки кольца.
다이아몬드 재질의 바스타드 소드. 전사 스킬에 쓸 수 있는 검.	Diamond Bastard Sword. Sword usable with Warrior skills.	다이아몬드 재질의 바스타드 소드. 전사 스킬에 쓸 수 있는 검.	Алмазный полуторный меч. Меч для навыков воина.
다이아몬드 재질의 박쥐 날개 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Diamond Batwing Staff. Staff usable with Mage skills.	다이아몬드 재질의 박쥐 날개 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Алмазный посох с крыльями летучей мыши. Посох для навыков мага.
다이아몬드 재질의 반월 도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Diamond Crescent Axe. Heavy melee weapon. No dedicated class skills.	다이아몬드 재질의 반월 도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Алмазная секира-полумесяц. Тяжёлое оружие ближнего боя. Без специальных классовых навыков.
다이아몬드 재질의 버클러. 보조 손에 드는 방패. 공격을 막을 수 있다.	Diamond Buckler. Offhand shield. Can block attacks.	다이아몬드 재질의 버클러. 보조 손에 드는 방패. 공격을 막을 수 있다.	Алмазный баклер. Щит для второй руки. Позволяет блокировать атаки.
다이아몬드 재질의 별 모자. 머리에 쓰는 방어구.	Diamond Star Hat. Head armor.	다이아몬드 재질의 별 모자. 머리에 쓰는 방어구.	Алмазная звёздная шляпа. Защита головы.
다이아몬드 재질의 볏 투구. 머리에 쓰는 방어구.	Diamond Crested Helmet. Head armor.	다이아몬드 재질의 볏 투구. 머리에 쓰는 방어구.	Алмазный шлем с гребнем. Защита головы.
다이아몬드 재질의 보석 반지. 반지 칸에 끼우는 장신구.	Diamond Gem Ring. Accessory for a ring slot.	다이아몬드 재질의 보석 반지. 반지 칸에 끼우는 장신구.	Алмазное кольцо с камнем. Аксессуар для ячейки кольца.
다이아몬드 재질의 보주 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Diamond Orb Wand. Wand for magical basic attacks. Mage skills require a staff.	다이아몬드 재질의 보주 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Алмазный жезл со сферой. Жезл для обычных магических атак. Для навыков мага нужен посох.
다이아몬드 재질의 보주 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Diamond Orb Staff. Staff usable with Mage skills.	다이아몬드 재질의 보주 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Алмазный посох со сферой. Посох для навыков мага.
다이아몬드 재질의 부적 목걸이. 목걸이 칸에 거는 장신구.	Diamond Amulet Necklace. Accessory for the necklace slot.	다이아몬드 재질의 부적 목걸이. 목걸이 칸에 거는 장신구.	Алмазное ожерелье-амулет. Аксессуар для ячейки ожерелья.
다이아몬드 재질의 브로드소드. 전사 스킬에 쓸 수 있는 검.	Diamond Broadsword. Sword usable with Warrior skills.	다이아몬드 재질의 브로드소드. 전사 스킬에 쓸 수 있는 검.	Алмазный палаш. Меч для навыков воина.
다이아몬드 재질의 비늘 갑옷. 몸에 입는 방어구.	Diamond Scale Armor. Body armor.	다이아몬드 재질의 비늘 갑옷. 몸에 입는 방어구.	Алмазный чешуйчатый доспех. Защита тела.
다이아몬드 재질의 뿔 두건. 머리에 쓰는 방어구.	Diamond Horned Hood. Head armor.	다이아몬드 재질의 뿔 두건. 머리에 쓰는 방어구.	Алмазный рогатый капюшон. Защита головы.
다이아몬드 재질의 뿔 투구. 머리에 쓰는 방어구.	Diamond Horned Helmet. Head armor.	다이아몬드 재질의 뿔 투구. 머리에 쓰는 방어구.	Алмазный рогатый шлем. Защита головы.
다이아몬드 재질의 사냥 활. 궁수 스킬에 쓸 수 있는 활.	Diamond Hunting Bow. Bow usable with Archer skills.	다이아몬드 재질의 사냥 활. 궁수 스킬에 쓸 수 있는 활.	Алмазный охотничий лук. Лук для навыков лучника.
다이아몬드 재질의 사냥꾼 장화. 발에 신는 방어구.	Diamond Hunter Boots. Foot armor.	다이아몬드 재질의 사냥꾼 장화. 발에 신는 방어구.	Алмазные сапоги охотника. Защита ног.
다이아몬드 재질의 사제 두건. 머리에 쓰는 방어구.	Diamond Priest Hood. Head armor.	다이아몬드 재질의 사제 두건. 머리에 쓰는 방어구.	Алмазный капюшон жреца. Защита головы.
다이아몬드 재질의 삼지창. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Diamond Trident. Spear usable with Warrior skills. Attack range: 2.	다이아몬드 재질의 삼지창. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Алмазный трезубец. Копьё для навыков воина. Дальность атаки: 2.
다이아몬드 재질의 성채 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Diamond Fortress Shield. Offhand shield. Can block attacks.	다이아몬드 재질의 성채 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Алмазный щит-крепость. Щит для второй руки. Позволяет блокировать атаки.
다이아몬드 재질의 손도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Diamond Hand Axe. Heavy melee weapon. No dedicated class skills.	다이아몬드 재질의 손도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Алмазный топорик. Тяжёлое оружие ближнего боя. Без специальных классовых навыков.
다이아몬드 재질의 숏소드. 전사 스킬에 쓸 수 있는 검.	Diamond Shortsword. Sword usable with Warrior skills.	다이아몬드 재질의 숏소드. 전사 스킬에 쓸 수 있는 검.	Короткий алмазный меч. Меч для навыков воина.
다이아몬드 재질의 수염 도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Diamond Bearded Axe. Heavy melee weapon. No dedicated class skills.	다이아몬드 재질의 수염 도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Алмазный бородовидный топор. Тяжёлое оружие ближнего боя. Без специальных классовых навыков.
다이아몬드 재질의 수정 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Diamond Crystal Staff. Staff usable with Mage skills.	다이아몬드 재질의 수정 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Алмазный кристальный посох. Посох для навыков мага.
다이아몬드 재질의 스틸레토. 도적 스킬에 쓸 수 있는 단검.	Diamond Stiletto. Dagger usable with Rogue skills.	다이아몬드 재질의 스틸레토. 도적 스킬에 쓸 수 있는 단검.	Алмазный стилет. Кинжал для навыков разбойника.
다이아몬드 재질의 십자 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Diamond Cross Wand. Wand for magical basic attacks. Mage skills require a staff.	다이아몬드 재질의 십자 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Алмазный крестообразный жезл. Жезл для обычных магических атак. Для навыков мага нужен посох.
다이아몬드 재질의 십자창. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Diamond Cross Spear. Spear usable with Warrior skills. Attack range: 2.	다이아몬드 재질의 십자창. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Алмазное крестообразное копьё. Копьё для навыков воина. Дальность атаки: 2.
다이아몬드 재질의 쌍두 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Diamond Twin-Headed Staff. Staff usable with Mage skills.	다이아몬드 재질의 쌍두 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Алмазный двуглавый посох. Посох для навыков мага.
다이아몬드 재질의 암살자 두건. 머리에 쓰는 방어구.	Diamond Assassin Hood. Head armor.	다이아몬드 재질의 암살자 두건. 머리에 쓰는 방어구.	Алмазный капюшон убийцы. Защита головы.
다이아몬드 재질의 양날 도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Diamond Double-Bladed Axe. Heavy melee weapon. No dedicated class skills.	다이아몬드 재질의 양날 도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Алмазная двулезвийная секира. Тяжёлое оружие ближнего боя. Без специальных классовых навыков.
다이아몬드 재질의 여행자 장화. 발에 신는 방어구.	Diamond Traveler Boots. Foot armor.	다이아몬드 재질의 여행자 장화. 발에 신는 방어구.	Алмазные сапоги путника. Защита ног.
다이아몬드 재질의 연 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Diamond Kite Shield. Offhand shield. Can block attacks.	다이아몬드 재질의 연 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Алмазный каплевидный щит. Щит для второй руки. Позволяет блокировать атаки.
다이아몬드 재질의 예복. 몸에 입는 방어구.	Diamond Ceremonial Robe. Body armor.	다이아몬드 재질의 예복. 몸에 입는 방어구.	Алмазное церемониальное одеяние. Защита тела.
다이아몬드 재질의 외투. 몸에 입는 방어구.	Diamond Coat. Body armor.	다이아몬드 재질의 외투. 몸에 입는 방어구.	Алмазное пальто. Защита тела.
다이아몬드 재질의 원뿔 투구. 머리에 쓰는 방어구.	Diamond Conical Helmet. Head armor.	다이아몬드 재질의 원뿔 투구. 머리에 쓰는 방어구.	Алмазный конический шлем. Защита головы.
다이아몬드 재질의 원형 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Diamond Round Shield. Offhand shield. Can block attacks.	다이아몬드 재질의 원형 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Алмазный круглый щит. Щит для второй руки. Позволяет блокировать атаки.
다이아몬드 재질의 육중한 곤봉. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Diamond Heavy Cudgel. Armor-piercing blunt weapon. No dedicated class skills.	다이아몬드 재질의 육중한 곤봉. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Алмазная тяжёлая дубинка. Дробящее оружие с пробитием брони. Без специальных классовых навыков.
다이아몬드 재질의 의식용 단검. 도적 스킬에 쓸 수 있는 단검.	Diamond Ritual Dagger. Dagger usable with Rogue skills.	다이아몬드 재질의 의식용 단검. 도적 스킬에 쓸 수 있는 단검.	Алмазный ритуальный кинжал. Кинжал для навыков разбойника.
다이아몬드 재질의 인장 반지. 반지 칸에 끼우는 장신구.	Diamond Signet Ring. Accessory for a ring slot.	다이아몬드 재질의 인장 반지. 반지 칸에 끼우는 장신구.	Алмазный перстень-печатка. Аксессуар для ячейки кольца.
다이아몬드 재질의 장궁. 궁수 스킬에 쓸 수 있는 활.	Diamond Longbow. Bow usable with Archer skills.	다이아몬드 재질의 장궁. 궁수 스킬에 쓸 수 있는 활.	Алмазный длинный лук. Лук для навыков лучника.
다이아몬드 재질의 장창. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Diamond Long Spear. Spear usable with Warrior skills. Attack range: 2.	다이아몬드 재질의 장창. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Алмазное длинное копьё. Копьё для навыков воина. Дальность атаки: 2.
다이아몬드 재질의 전투 도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Diamond Battle Axe. Heavy melee weapon. No dedicated class skills.	다이아몬드 재질의 전투 도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Алмазный боевой топор. Тяжёлое оружие ближнего боя. Без специальных классовых навыков.
다이아몬드 재질의 전투 망치. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Diamond War Hammer. Armor-piercing blunt weapon. No dedicated class skills.	다이아몬드 재질의 전투 망치. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Алмазный боевой молот. Дробящее оружие с пробитием брони. Без специальных классовых навыков.
다이아몬드 재질의 전투 활. 궁수 스킬에 쓸 수 있는 활.	Diamond War Bow. Bow usable with Archer skills.	다이아몬드 재질의 전투 활. 궁수 스킬에 쓸 수 있는 활.	Алмазный боевой лук. Лук для навыков лучника.
다이아몬드 재질의 정강이 장화. 발에 신는 방어구.	Diamond Shin Guard Boots. Foot armor.	다이아몬드 재질의 정강이 장화. 발에 신는 방어구.	Алмазные сапоги с поножами. Защита ног.
다이아몬드 재질의 조각 반지. 반지 칸에 끼우는 장신구.	Diamond Carved Ring. Accessory for a ring slot.	다이아몬드 재질의 조각 반지. 반지 칸에 끼우는 장신구.	Алмазное резное кольцо. Аксессуар для ячейки кольца.
다이아몬드 재질의 조끼. 몸에 입는 방어구.	Diamond Vest. Body armor.	다이아몬드 재질의 조끼. 몸에 입는 방어구.	Алмазный жилет. Защита тела.
다이아몬드 재질의 중갑. 몸에 입는 방어구.	Diamond Heavy Armor. Body armor.	다이아몬드 재질의 중갑. 몸에 입는 방어구.	Алмазный тяжёлый доспех. Защита тела.
다이아몬드 재질의 중장 장화. 발에 신는 방어구.	Diamond Heavy Boots. Foot armor.	다이아몬드 재질의 중장 장화. 발에 신는 방어구.	Алмазные тяжёлые сапоги. Защита ног.
다이아몬드 재질의 징 박힌 대곤봉. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Diamond Studded Greatclub. Armor-piercing blunt weapon. No dedicated class skills.	다이아몬드 재질의 징 박힌 대곤봉. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Алмазная большая шипастая палица. Дробящее оружие с пробитием брони. Без специальных классовых навыков.
다이아몬드 재질의 창끝 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Diamond Spearpoint Wand. Wand for magical basic attacks. Mage skills require a staff.	다이아몬드 재질의 창끝 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Алмазный жезл с наконечником копья. Жезл для обычных магических атак. Для навыков мага нужен посох.
다이아몬드 재질의 창날 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Diamond Blade Staff. Staff usable with Mage skills.	다이아몬드 재질의 창날 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Алмазный посох с клинком. Посох для навыков мага.
다이아몬드 재질의 챙 넓은 모자. 머리에 쓰는 방어구.	Diamond Wide-Brimmed Hat. Head armor.	다이아몬드 재질의 챙 넓은 모자. 머리에 쓰는 방어구.	Алмазная широкополая шляпа. Защита головы.
다이아몬드 재질의 처형인의 도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Diamond Executioner Axe. Heavy melee weapon. No dedicated class skills.	다이아몬드 재질의 처형인의 도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Алмазный топор палача. Тяжёлое оружие ближнего боя. Без специальных классовых навыков.
다이아몬드 재질의 천 두건. 머리에 쓰는 방어구.	Diamond Cloth Hood. Head armor.	다이아몬드 재질의 천 두건. 머리에 쓰는 방어구.	Алмазный тканевый капюшон. Защита головы.
다이아몬드 재질의 철 신발. 발에 신는 방어구.	Diamond Iron Shoes. Foot armor.	다이아몬드 재질의 철 신발. 발에 신는 방어구.	Алмазные башмаки железного образца. Защита ног.
다이아몬드 재질의 철퇴. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Diamond Mace. Armor-piercing blunt weapon. No dedicated class skills.	다이아몬드 재질의 철퇴. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Алмазная булава. Дробящее оружие с пробитием брони. Без специальных классовых навыков.
다이아몬드 재질의 쿠크리. 도적 스킬에 쓸 수 있는 단검.	Diamond Kukri. Dagger usable with Rogue skills.	다이아몬드 재질의 쿠크리. 도적 스킬에 쓸 수 있는 단검.	Алмазный кукри. Кинжал для навыков разбойника.
다이아몬드 재질의 탑 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Diamond Tower Shield. Offhand shield. Can block attacks.	다이아몬드 재질의 탑 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Алмазный башенный щит. Щит для второй руки. Позволяет блокировать атаки.
다이아몬드 재질의 파르티잔. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Diamond Partisan. Spear usable with Warrior skills. Attack range: 2.	다이아몬드 재질의 파르티잔. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Алмазный протазан. Копьё для навыков воина. Дальность атаки: 2.
다이아몬드 재질의 판금 신발. 발에 신는 방어구.	Diamond Plate Shoes. Foot armor.	다이아몬드 재질의 판금 신발. 발에 신는 방어구.	Алмазные латные башмаки. Защита ног.
다이아몬드 재질의 판금 흉갑. 몸에 입는 방어구.	Diamond Plate Breastplate. Body armor.	다이아몬드 재질의 판금 흉갑. 몸에 입는 방어구.	Алмазный латный нагрудник. Защита тела.
다이아몬드 재질의 팔시온. 전사 스킬에 쓸 수 있는 검.	Diamond Falchion. Sword usable with Warrior skills.	다이아몬드 재질의 팔시온. 전사 스킬에 쓸 수 있는 검.	Алмазный фальшион. Меч для навыков воина.
다이아몬드 재질의 펜던트. 목걸이 칸에 거는 장신구.	Diamond Pendant. Accessory for the necklace slot.	다이아몬드 재질의 펜던트. 목걸이 칸에 거는 장신구.	Алмазный кулон. Аксессуар для ячейки ожерелья.
다이아몬드 재질의 할버드. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Diamond Halberd. Spear usable with Warrior skills. Attack range: 2.	다이아몬드 재질의 할버드. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Алмазная алебарда. Копьё для навыков воина. Дальность атаки: 2.
다이아몬드 재질의 합성궁. 궁수 스킬에 쓸 수 있는 활.	Diamond Composite Bow. Bow usable with Archer skills.	다이아몬드 재질의 합성궁. 궁수 스킬에 쓸 수 있는 활.	Алмазный составной лук. Лук для навыков лучника.
다이아몬드 재질의 현자의 모자. 머리에 쓰는 방어구.	Diamond Sage Hat. Head armor.	다이아몬드 재질의 현자의 모자. 머리에 쓰는 방어구.	Алмазная шляпа мудреца. Защита головы.
다이아몬드 재질의 화살촉 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Diamond Arrowhead Wand. Wand for magical basic attacks. Mage skills require a staff.	다이아몬드 재질의 화살촉 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Алмазный жезл с наконечником стрелы. Жезл для обычных магических атак. Для навыков мага нужен посох.
다이아몬드 재질의 횃불 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Diamond Torch Wand. Wand for magical basic attacks. Mage skills require a staff.	다이아몬드 재질의 횃불 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Алмазный жезл-факел. Жезл для обычных магических атак. Для навыков мага нужен посох.
다이아몬드 재질의 히터 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Diamond Heater Shield. Offhand shield. Can block attacks.	다이아몬드 재질의 히터 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Алмазный треугольный щит. Щит для второй руки. Позволяет блокировать атаки.
다이아몬드 전투 도끼	Diamond Battle Axe	다이아몬드 전투 도끼	Алмазный боевой топор
다이아몬드 전투 망치	Diamond War Hammer	다이아몬드 전투 망치	Алмазный боевой молот
다이아몬드 전투 활	Diamond War Bow	다이아몬드 전투 활	Алмазный боевой лук
다이아몬드 정강이 장화	Diamond Shin Guard Boots	다이아몬드 정강이 장화	Алмазные сапоги с поножами
다이아몬드 조각 반지	Diamond Carved Ring	다이아몬드 조각 반지	Алмазное резное кольцо
다이아몬드 조끼	Diamond Vest	다이아몬드 조끼	Алмазный жилет
다이아몬드 주괴	Diamond Ingot	다이아몬드 주괴	Алмазный слиток
다이아몬드 주괴. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Diamond Ingot. Trade material. Can be sold to shops; cannot be used.	다이아몬드 주괴. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Алмазный слиток. Торговый материал. Можно продать в магазине, нельзя использовать.
다이아몬드 중갑	Diamond Heavy Armor	다이아몬드 중갑	Алмазный тяжёлый доспех
다이아몬드 중장 장화	Diamond Heavy Boots	다이아몬드 중장 장화	Алмазные тяжёлые сапоги
다이아몬드 징 박힌 대곤봉	Diamond Studded Greatclub	다이아몬드 징 박힌 대곤봉	Алмазная большая шипастая палица
다이아몬드 창끝 완드	Diamond Spearpoint Wand	다이아몬드 창끝 완드	Алмазный жезл с наконечником копья
다이아몬드 창날 지팡이	Diamond Blade Staff	다이아몬드 창날 지팡이	Алмазный посох с клинком
다이아몬드 챙 넓은 모자	Diamond Wide-Brimmed Hat	다이아몬드 챙 넓은 모자	Алмазная широкополая шляпа
다이아몬드 처형인의 도끼	Diamond Executioner Axe	다이아몬드 처형인의 도끼	Алмазный топор палача
다이아몬드 천 두건	Diamond Cloth Hood	다이아몬드 천 두건	Алмазный тканевый капюшон
다이아몬드 철 신발	Diamond Iron Shoes	다이아몬드 철 신발	Алмазные башмаки железного образца
다이아몬드 철퇴	Diamond Mace	다이아몬드 철퇴	Алмазная булава
다이아몬드 쿠크리	Diamond Kukri	다이아몬드 쿠크리	Алмазный кукри
다이아몬드 탑 방패	Diamond Tower Shield	다이아몬드 탑 방패	Алмазный башенный щит
다이아몬드 파르티잔	Diamond Partisan	다이아몬드 파르티잔	Алмазный протазан
다이아몬드 판금 신발	Diamond Plate Shoes	다이아몬드 판금 신발	Алмазные латные башмаки
다이아몬드 판금 흉갑	Diamond Plate Breastplate	다이아몬드 판금 흉갑	Алмазный латный нагрудник
다이아몬드 팔시온	Diamond Falchion	다이아몬드 팔시온	Алмазный фальшион
다이아몬드 펜던트	Diamond Pendant	다이아몬드 펜던트	Алмазный кулон
다이아몬드 할버드	Diamond Halberd	다이아몬드 할버드	Алмазная алебарда
다이아몬드 합성궁	Diamond Composite Bow	다이아몬드 합성궁	Алмазный составной лук
다이아몬드 현자의 모자	Diamond Sage Hat	다이아몬드 현자의 모자	Алмазная шляпа мудреца
다이아몬드 화살촉 완드	Diamond Arrowhead Wand	다이아몬드 화살촉 완드	Алмазный жезл с наконечником стрелы
다이아몬드 활골무	Diamond Thumb Ring	다이아몬드 활골무	Алмазное кольцо лучника
다이아몬드 횃불 완드	Diamond Torch Wand	다이아몬드 횃불 완드	Алмазный жезл-факел
다이아몬드 히터 방패	Diamond Heater Shield	다이아몬드 히터 방패	Алмазный треугольный щит
도적의 보조 단검. 보조무기 칸에 장착해 치명타 확률과 회피율을 높입니다.	A rogue's offhand dagger. Equip in the offhand slot to improve critical chance and dodge.	도적의 보조 단검. 보조무기 칸에 장착해 치명타 확률과 회피율을 높입니다.	Вспомогательный кинжал разбойника. В ячейке второй руки повышает шанс критического удара и уклонение.
마력이 깃든 갈비	Enchanted Ribs	마력이 깃든 갈비	Зачарованные рёбрышки
마력이 깃든 달걀	Enchanted Egg	마력이 깃든 달걀	Зачарованное яйцо
마력이 깃든 닭다리	Enchanted Drumstick	마력이 깃든 닭다리	Зачарованная куриная ножка
마력이 깃든 돼지갈비	Enchanted Pork Ribs	마력이 깃든 돼지갈비	Зачарованные свиные рёбрышки
마력이 깃든 로스트 비프	Enchanted Roast Beef	마력이 깃든 로스트 비프	Зачарованный ростбиф
마력이 깃든 사태살	Enchanted Shank Cut	마력이 깃든 사태살	Зачарованная голяшка
마력이 깃든 스테이크	Enchanted Steak	마력이 깃든 스테이크	Зачарованный стейк
마법사 보조무기. 보조 손에 드는 보주로, 마법 위력을 높입니다.	Mage offhand orb. Increases magic power.	마법사 보조무기. 보조 손에 드는 보주로, 마법 위력을 높입니다.	Сфера для второй руки мага. Повышает силу магии.
보랏빛 가지	Purple Eggplant	보랏빛 가지	Фиолетовый баклажан
보랏빛 감자	Purple Potato	보랏빛 감자	Фиолетовый картофель
보랏빛 고추	Purple Chili Pepper	보랏빛 고추	Фиолетовый перец чили
보랏빛 당근	Purple Carrot	보랏빛 당근	Фиолетовая морковь
보랏빛 대파	Purple Green Onion	보랏빛 대파	Фиолетовый зелёный лук
보랏빛 무	Purple Radish	보랏빛 무	Фиолетовая редька
보랏빛 바나나	Purple Banana	보랏빛 바나나	Фиолетовый банан
보랏빛 배	Purple Pear	보랏빛 배	Фиолетовая груша
보랏빛 사과	Purple Apple	보랏빛 사과	Фиолетовое яблоко
보랏빛 수박	Purple Watermelon	보랏빛 수박	Фиолетовый арбуз
보랏빛 아보카도	Purple Avocado	보랏빛 아보카도	Фиолетовое авокадо
보랏빛 양파	Purple Onion	보랏빛 양파	Фиолетовый лук
보랏빛 영약 물약 (각진 병, 대)	Large Purple Elixir (Square Bottle)	보랏빛 영약 물약 (각진 병, 대)	Большое фиолетовый эликсир в угловатом флаконе
보랏빛 영약 물약 (각진 병, 소)	Small Purple Elixir (Square Bottle)	보랏빛 영약 물약 (각진 병, 소)	Малое фиолетовый эликсир в угловатом флаконе
보랏빛 영약 물약 (각진 병, 중)	Medium Purple Elixir (Square Bottle)	보랏빛 영약 물약 (각진 병, 중)	Среднее фиолетовый эликсир в угловатом флаконе
보랏빛 영약 물약 (둥근 플라스크, 대)	Large Purple Elixir (Round Flask)	보랏빛 영약 물약 (둥근 플라스크, 대)	Большое фиолетовый эликсир в круглой колбе
보랏빛 영약 물약 (둥근 플라스크, 소)	Small Purple Elixir (Round Flask)	보랏빛 영약 물약 (둥근 플라스크, 소)	Малое фиолетовый эликсир в круглой колбе
보랏빛 영약 물약 (둥근 플라스크, 중)	Medium Purple Elixir (Round Flask)	보랏빛 영약 물약 (둥근 플라스크, 중)	Среднее фиолетовый эликсир в круглой колбе
보랏빛 영약 물약 (마름모 병, 대)	Large Purple Elixir (Diamond Bottle)	보랏빛 영약 물약 (마름모 병, 대)	Большое фиолетовый эликсир в ромбовидном флаконе
보랏빛 영약 물약 (마름모 병, 소)	Small Purple Elixir (Diamond Bottle)	보랏빛 영약 물약 (마름모 병, 소)	Малое фиолетовый эликсир в ромбовидном флаконе
보랏빛 영약 물약 (마름모 병, 중)	Medium Purple Elixir (Diamond Bottle)	보랏빛 영약 물약 (마름모 병, 중)	Среднее фиолетовый эликсир в ромбовидном флаконе
보랏빛 영약 물약 (물방울 병, 대)	Large Purple Elixir (Teardrop Bottle)	보랏빛 영약 물약 (물방울 병, 대)	Большое фиолетовый эликсир в флаконе-капле
보랏빛 영약 물약 (물방울 병, 소)	Small Purple Elixir (Teardrop Bottle)	보랏빛 영약 물약 (물방울 병, 소)	Малое фиолетовый эликсир в флаконе-капле
보랏빛 영약 물약 (물방울 병, 중)	Medium Purple Elixir (Teardrop Bottle)	보랏빛 영약 물약 (물방울 병, 중)	Среднее фиолетовый эликсир в флаконе-капле
보랏빛 영약 물약 (시험관, 대)	Large Purple Elixir (Test Tube)	보랏빛 영약 물약 (시험관, 대)	Большое фиолетовый эликсир в пробирке
보랏빛 영약 물약 (시험관, 소)	Small Purple Elixir (Test Tube)	보랏빛 영약 물약 (시험관, 소)	Малое фиолетовый эликсир в пробирке
보랏빛 영약 물약 (시험관, 중)	Medium Purple Elixir (Test Tube)	보랏빛 영약 물약 (시험관, 중)	Среднее фиолетовый эликсир в пробирке
보랏빛 영약 물약 (원뿔 플라스크, 대)	Large Purple Elixir (Conical Flask)	보랏빛 영약 물약 (원뿔 플라스크, 대)	Большое фиолетовый эликсир в конической колбе
보랏빛 영약 물약 (원뿔 플라스크, 소)	Small Purple Elixir (Conical Flask)	보랏빛 영약 물약 (원뿔 플라스크, 소)	Малое фиолетовый эликсир в конической колбе
보랏빛 영약 물약 (원뿔 플라스크, 중)	Medium Purple Elixir (Conical Flask)	보랏빛 영약 물약 (원뿔 플라스크, 중)	Среднее фиолетовый эликсир в конической колбе
보랏빛 영약 물약 (장식 병, 대)	Large Purple Elixir (Ornate Bottle)	보랏빛 영약 물약 (장식 병, 대)	Большое фиолетовый эликсир в декоративном флаконе
보랏빛 영약 물약 (장식 병, 소)	Small Purple Elixir (Ornate Bottle)	보랏빛 영약 물약 (장식 병, 소)	Малое фиолетовый эликсир в декоративном флаконе
보랏빛 영약 물약 (장식 병, 중)	Medium Purple Elixir (Ornate Bottle)	보랏빛 영약 물약 (장식 병, 중)	Среднее фиолетовый эликсир в декоративном флаконе
보랏빛 영약 물약 (호리병, 대)	Large Purple Elixir (Gourd Bottle)	보랏빛 영약 물약 (호리병, 대)	Большое фиолетовый эликсир в флаконе-горлянке
보랏빛 영약 물약 (호리병, 소)	Small Purple Elixir (Gourd Bottle)	보랏빛 영약 물약 (호리병, 소)	Малое фиолетовый эликсир в флаконе-горлянке
보랏빛 영약 물약 (호리병, 중)	Medium Purple Elixir (Gourd Bottle)	보랏빛 영약 물약 (호리병, 중)	Среднее фиолетовый эликсир в флаконе-горлянке
보랏빛 파인애플	Purple Pineapple	보랏빛 파인애플	Фиолетовый ананас
보랏빛 포도	Purple Grapes	보랏빛 포도	Фиолетовый виноград
붉은 가지	Red Eggplant	붉은 가지	Красный баклажан
붉은 감자	Red Potato	붉은 감자	Красный картофель
붉은 고추	Red Chili Pepper	붉은 고추	Красный перец чили
붉은 당근	Red Carrot	붉은 당근	Красная морковь
붉은 대파	Red Green Onion	붉은 대파	Красный зелёный лук
붉은 무	Red Radish	붉은 무	Красная редька
붉은 바나나	Red Banana	붉은 바나나	Красный банан
붉은 배	Red Pear	붉은 배	Красная груша
붉은 아보카도	Red Avocado	붉은 아보카도	Красное авокадо
붉은 양파	Red Onion	붉은 양파	Красный лук
붉은 체력 물약 (각진 병, 대)	Large Red Health Potion (Square Bottle)	붉은 체력 물약 (각진 병, 대)	Большое красное зелье здоровья в угловатом флаконе
붉은 체력 물약 (각진 병, 소)	Small Red Health Potion (Square Bottle)	붉은 체력 물약 (각진 병, 소)	Малое красное зелье здоровья в угловатом флаконе
붉은 체력 물약 (각진 병, 중)	Medium Red Health Potion (Square Bottle)	붉은 체력 물약 (각진 병, 중)	Среднее красное зелье здоровья в угловатом флаконе
붉은 체력 물약 (둥근 플라스크, 대)	Large Red Health Potion (Round Flask)	붉은 체력 물약 (둥근 플라스크, 대)	Большое красное зелье здоровья в круглой колбе
붉은 체력 물약 (둥근 플라스크, 소)	Small Red Health Potion (Round Flask)	붉은 체력 물약 (둥근 플라스크, 소)	Малое красное зелье здоровья в круглой колбе
붉은 체력 물약 (둥근 플라스크, 중)	Medium Red Health Potion (Round Flask)	붉은 체력 물약 (둥근 플라스크, 중)	Среднее красное зелье здоровья в круглой колбе
붉은 체력 물약 (물방울 병, 대)	Large Red Health Potion (Teardrop Bottle)	붉은 체력 물약 (물방울 병, 대)	Большое красное зелье здоровья в флаконе-капле
붉은 체력 물약 (물방울 병, 소)	Small Red Health Potion (Teardrop Bottle)	붉은 체력 물약 (물방울 병, 소)	Малое красное зелье здоровья в флаконе-капле
붉은 체력 물약 (물방울 병, 중)	Medium Red Health Potion (Teardrop Bottle)	붉은 체력 물약 (물방울 병, 중)	Среднее красное зелье здоровья в флаконе-капле
붉은 체력 물약 (시험관, 대)	Large Red Health Potion (Test Tube)	붉은 체력 물약 (시험관, 대)	Большое красное зелье здоровья в пробирке
붉은 체력 물약 (시험관, 소)	Small Red Health Potion (Test Tube)	붉은 체력 물약 (시험관, 소)	Малое красное зелье здоровья в пробирке
붉은 체력 물약 (시험관, 중)	Medium Red Health Potion (Test Tube)	붉은 체력 물약 (시험관, 중)	Среднее красное зелье здоровья в пробирке
붉은 체력 물약 (원뿔 플라스크, 대)	Large Red Health Potion (Conical Flask)	붉은 체력 물약 (원뿔 플라스크, 대)	Большое красное зелье здоровья в конической колбе
붉은 체력 물약 (원뿔 플라스크, 소)	Small Red Health Potion (Conical Flask)	붉은 체력 물약 (원뿔 플라스크, 소)	Малое красное зелье здоровья в конической колбе
붉은 체력 물약 (원뿔 플라스크, 중)	Medium Red Health Potion (Conical Flask)	붉은 체력 물약 (원뿔 플라스크, 중)	Среднее красное зелье здоровья в конической колбе
붉은 체력 물약 (장식 병, 소)	Small Red Health Potion (Ornate Bottle)	붉은 체력 물약 (장식 병, 소)	Малое красное зелье здоровья в декоративном флаконе
붉은 체력 물약 (장식 병, 중)	Medium Red Health Potion (Ornate Bottle)	붉은 체력 물약 (장식 병, 중)	Среднее красное зелье здоровья в декоративном флаконе
붉은 체력 물약 (호리병, 대)	Large Red Health Potion (Gourd Bottle)	붉은 체력 물약 (호리병, 대)	Большое красное зелье здоровья в флаконе-горлянке
붉은 체력 물약 (호리병, 소)	Small Red Health Potion (Gourd Bottle)	붉은 체력 물약 (호리병, 소)	Малое красное зелье здоровья в флаконе-горлянке
붉은 체력 물약 (호리병, 중)	Medium Red Health Potion (Gourd Bottle)	붉은 체력 물약 (호리병, 중)	Среднее красное зелье здоровья в флаконе-горлянке
붉은 파인애플	Red Pineapple	붉은 파인애플	Красный ананас
아다만타이트 가는 반지	Adamantite Thin Ring	아다만타이트 가는 반지	Адамантитовое тонкое кольцо
아다만타이트 가는 완드	Adamantite Slim Wand	아다만타이트 가는 완드	Адамантитовый тонкий жезл
아다만타이트 가는 지팡이	Adamantite Slim Staff	아다만타이트 가는 지팡이	Адамантитовый тонкий посох
아다만타이트 가면 두건	Adamantite Masked Hood	아다만타이트 가면 두건	Адамантитовый капюшон с маской
아다만타이트 가시 장화	Adamantite Spiked Boots	아다만타이트 가시 장화	Адамантитовые шипованные сапоги
아다만타이트 가시 철퇴	Adamantite Spiked Mace	아다만타이트 가시 철퇴	Адамантитовая шипастая булава
아다만타이트 가죽 상의	Adamantite Leather Tunic	아다만타이트 가죽 상의	Адамантитовая туника с кожаной отделкой
아다만타이트 가죽 신발	Adamantite Leather Shoes	아다만타이트 가죽 신발	Адамантитовые башмаки с кожаной отделкой
아다만타이트 가죽 흉갑	Adamantite Leather Breastplate	아다만타이트 가죽 흉갑	Адамантитовый нагрудник с кожаной отделкой
아다만타이트 갈고리 지팡이	Adamantite Hooked Staff	아다만타이트 갈고리 지팡이	Адамантитовый посох с крюком
아다만타이트 갈퀴 지팡이	Adamantite Rake Staff	아다만타이트 갈퀴 지팡이	Адамантитовый посох с зубцами
아다만타이트 강철 장화	Adamantite Steel Boots	아다만타이트 강철 장화	Адамантитовые сапоги стального образца
아다만타이트 강화 장화	Adamantite Reinforced Boots	아다만타이트 강화 장화	Адамантитовые усиленные сапоги
아다만타이트 강화 흉갑	Adamantite Reinforced Breastplate	아다만타이트 강화 흉갑	Адамантитовый усиленный нагрудник
아다만타이트 결정 오브	Adamantite Crystal Orb	아다만타이트 결정 오브	Адамантитовая кристальная сфера
아다만타이트 결정 파편	Adamantite Crystal Shard	아다만타이트 결정 파편	Адамантитовый осколок кристалла
아다만타이트 결정 파편. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Adamantite Crystal Shard. Trade material. Can be sold to shops; cannot be used.	아다만타이트 결정 파편. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Адамантитовый осколок кристалла. Торговый материал. Можно продать в магазине, нельзя использовать.
아다만타이트 고대 마법서	Adamantite Ancient Grimoire	아다만타이트 고대 마법서	Адамантитовый древний гримуар
아다만타이트 고대 목걸이	Adamantite Ancient Necklace	아다만타이트 고대 목걸이	Адамантитовое древнее ожерелье
아다만타이트 고리 목걸이	Adamantite Loop Necklace	아다만타이트 고리 목걸이	Адамантитовое ожерелье с кольцом
아다만타이트 고리 반지	Adamantite Loop Ring	아다만타이트 고리 반지	Адамантитовое кольцо-петля
아다만타이트 고리 오브	Adamantite Ringed Orb	아다만타이트 고리 오브	Адамантитовая сфера с кольцом
아다만타이트 고리 지팡이	Adamantite Ring Staff	아다만타이트 고리 지팡이	Адамантитовый посох с кольцом
아다만타이트 곡단검	Adamantite Curved Dagger	아다만타이트 곡단검	Адамантитовый изогнутый кинжал
아다만타이트 곤봉	Adamantite Cudgel	아다만타이트 곤봉	Адамантитовая дубинка
아다만타이트 광석	Adamantite Ore	아다만타이트 광석	Адамантитовая руда
아다만타이트 광석 덩어리	Adamantite Ore Chunk	아다만타이트 광석 덩어리	Кусок адамантитовой руды
아다만타이트 광석 덩어리. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Adamantite Ore Chunk. Trade material. Can be sold to shops; cannot be used.	아다만타이트 광석 덩어리. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Кусок адамантитовой руды. Торговый материал. Можно продать в магазине, нельзя использовать.
아다만타이트 광석 조각	Adamantite Ore Fragment	아다만타이트 광석 조각	Обломок адамантитовой руды
아다만타이트 광석 조각. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Adamantite Ore Fragment. Trade material. Can be sold to shops; cannot be used.	아다만타이트 광석 조각. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Обломок адамантитовой руды. Торговый материал. Можно продать в магазине, нельзя использовать.
아다만타이트 광석. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Adamantite Ore. Trade material. Can be sold to shops; cannot be used.	아다만타이트 광석. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Адамантитовая руда. Торговый материал. Можно продать в магазине, нельзя использовать.
아다만타이트 구슬 목걸이	Adamantite Beaded Necklace	아다만타이트 구슬 목걸이	Адамантитовое ожерелье из бусин
아다만타이트 굽은 고깔모자	Adamantite Bent Pointed Hat	아다만타이트 굽은 고깔모자	Адамантитовый загнутый колпак
아다만타이트 그레이트소드	Adamantite Greatsword	아다만타이트 그레이트소드	Адамантитовый двуручный меч
아다만타이트 그레이트액스	Adamantite Greataxe	아다만타이트 그레이트액스	Адамантитовая двуручная секира
아다만타이트 글레이브	Adamantite Glaive	아다만타이트 글레이브	Адамантитовая глефа
아다만타이트 금박 마법서	Adamantite Gilded Grimoire	아다만타이트 금박 마법서	Адамантитовый гримуар с позолотой
아다만타이트 기사 갑옷	Adamantite Knight Armor	아다만타이트 기사 갑옷	Адамантитовые рыцарские доспехи
아다만타이트 기사 장화	Adamantite Knight Boots	아다만타이트 기사 장화	Адамантитовые рыцарские сапоги
아다만타이트 깃털 투구	Adamantite Feathered Helmet	아다만타이트 깃털 투구	Адамантитовый шлем с пером
아다만타이트 꽃 장식 지팡이	Adamantite Floral Staff	아다만타이트 꽃 장식 지팡이	Адамантитовый посох с цветочным узором
아다만타이트 끈 장화	Adamantite Laced Boots	아다만타이트 끈 장화	Адамантитовые сапоги на шнуровке
아다만타이트 나선 완드	Adamantite Spiral Wand	아다만타이트 나선 완드	Адамантитовый спиральный жезл
아다만타이트 나이프	Adamantite Knife	아다만타이트 나이프	Адамантитовый нож
아다만타이트 날개 반지	Adamantite Winged Ring	아다만타이트 날개 반지	Адамантитовое крылатое кольцо
아다만타이트 날개 오브	Adamantite Winged Orb	아다만타이트 날개 오브	Адамантитовая крылатая сфера
아다만타이트 날개 장화	Adamantite Winged Boots	아다만타이트 날개 장화	Адамантитовые крылатые сапоги
아다만타이트 날개 지팡이	Adamantite Winged Staff	아다만타이트 날개 지팡이	Адамантитовый крылатый посох
아다만타이트 낡은 마법서	Adamantite Worn Grimoire	아다만타이트 낡은 마법서	Адамантитовый потрёпанный гримуар
아다만타이트 누비옷	Adamantite Quilted Jacket	아다만타이트 누비옷	Адамантитовая стёганка
아다만타이트 눈물 목걸이	Adamantite Teardrop Necklace	아다만타이트 눈물 목걸이	Адамантитовое ожерелье-капля
아다만타이트 단궁	Adamantite Shortbow	아다만타이트 단궁	Адамантитовый короткий лук
아다만타이트 단창	Adamantite Short Spear	아다만타이트 단창	Адамантитовое короткое копьё
아다만타이트 대궁	Adamantite Greatbow	아다만타이트 대궁	Адамантитовый большой лук
아다만타이트 대마법사 모자	Adamantite Archmage Hat	아다만타이트 대마법사 모자	Адамантитовая шляпа архимага
아다만타이트 두건 투구	Adamantite Hooded Helmet	아다만타이트 두건 투구	Адамантитовый шлем с капюшоном
아다만타이트 두꺼운 마법서	Adamantite Thick Grimoire	아다만타이트 두꺼운 마법서	Адамантитовый толстый гримуар
아다만타이트 두꺼운 주괴	Adamantite Thick Ingot	아다만타이트 두꺼운 주괴	Адамантитовый толстый слиток
아다만타이트 두꺼운 주괴. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Adamantite Thick Ingot. Trade material. Can be sold to shops; cannot be used.	아다만타이트 두꺼운 주괴. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Адамантитовый толстый слиток. Торговый материал. Можно продать в магазине, нельзя использовать.
아다만타이트 롱소드	Adamantite Longsword	아다만타이트 롱소드	Адамантитовый длинный меч
아다만타이트 룬 마법서	Adamantite Runic Grimoire	아다만타이트 룬 마법서	Адамантитовый рунический гримуар
아다만타이트 마력 오브	Adamantite Mana Orb	아다만타이트 마력 오브	Адамантитовая сфера маны
아다만타이트 마법사 모자	Adamantite Wizard Hat	아다만타이트 마법사 모자	Адамантитовая шляпа мага
아다만타이트 망치 지팡이	Adamantite Hammer Staff	아다만타이트 망치 지팡이	Адамантитовый посох-молот
아다만타이트 망토 두건	Adamantite Cloak Hood	아다만타이트 망토 두건	Адамантитовый капюшон плаща
아다만타이트 망토 상의	Adamantite Cloaked Tunic	아다만타이트 망토 상의	Адамантитовая туника с плащом
아다만타이트 메달	Adamantite Medallion	아다만타이트 메달	Адамантитовый медальон
아다만타이트 몽둥이	Adamantite Club	아다만타이트 몽둥이	Адамантитовая палица
아다만타이트 문양 마법서	Adamantite Patterned Grimoire	아다만타이트 문양 마법서	Адамантитовый гримуар с узором
아다만타이트 문장 방패	Adamantite Heraldic Shield	아다만타이트 문장 방패	Адамантитовый геральдический щит
아다만타이트 민 반지	Adamantite Plain Ring	아다만타이트 민 반지	Адамантитовое простое кольцо
아다만타이트 바스타드 소드	Adamantite Bastard Sword	아다만타이트 바스타드 소드	Адамантитовый полуторный меч
아다만타이트 박쥐 날개 지팡이	Adamantite Batwing Staff	아다만타이트 박쥐 날개 지팡이	Адамантитовый посох с крыльями летучей мыши
아다만타이트 반곡궁	Adamantite Recurve Bow	아다만타이트 반곡궁	Адамантитовый рекурсивный лук
아다만타이트 반월 도끼	Adamantite Crescent Axe	아다만타이트 반월 도끼	Адамантитовая секира-полумесяц
아다만타이트 버클러	Adamantite Buckler	아다만타이트 버클러	Адамантитовый баклер
아다만타이트 별 모자	Adamantite Star Hat	아다만타이트 별 모자	Адамантитовая звёздная шляпа
아다만타이트 별 오브	Adamantite Star Orb	아다만타이트 별 오브	Адамантитовая звёздная сфера
아다만타이트 별 지팡이	Adamantite Star Staff	아다만타이트 별 지팡이	Адамантитовый звёздный посох
아다만타이트 볏 투구	Adamantite Crested Helmet	아다만타이트 볏 투구	Адамантитовый шлем с гребнем
아다만타이트 보석 반지	Adamantite Gem Ring	아다만타이트 보석 반지	Адамантитовое кольцо с камнем
아다만타이트 보조 단검	Adamantite Offhand Dagger	아다만타이트 보조 단검	Адамантитовый вспомогательный кинжал
아다만타이트 보주 완드	Adamantite Orb Wand	아다만타이트 보주 완드	Адамантитовый жезл со сферой
아다만타이트 보주 지팡이	Adamantite Orb Staff	아다만타이트 보주 지팡이	Адамантитовый посох со сферой
아다만타이트 봉인 마법서	Adamantite Sealed Grimoire	아다만타이트 봉인 마법서	Адамантитовый запечатанный гримуар
아다만타이트 봉인 오브	Adamantite Sealed Orb	아다만타이트 봉인 오브	Адамантитовая запечатанная сфера
아다만타이트 부적 목걸이	Adamantite Amulet Necklace	아다만타이트 부적 목걸이	Адамантитовое ожерелье-амулет
아다만타이트 브로드소드	Adamantite Broadsword	아다만타이트 브로드소드	Адамантитовый палаш
아다만타이트 비늘 갑옷	Adamantite Scale Armor	아다만타이트 비늘 갑옷	Адамантитовый чешуйчатый доспех
아다만타이트 뿔 두건	Adamantite Horned Hood	아다만타이트 뿔 두건	Адамантитовый рогатый капюшон
아다만타이트 뿔 투구	Adamantite Horned Helmet	아다만타이트 뿔 투구	Адамантитовый рогатый шлем
아다만타이트 사냥 활	Adamantite Hunting Bow	아다만타이트 사냥 활	Адамантитовый охотничий лук
아다만타이트 사냥꾼 장화	Adamantite Hunter Boots	아다만타이트 사냥꾼 장화	Адамантитовые сапоги охотника
아다만타이트 사제 두건	Adamantite Priest Hood	아다만타이트 사제 두건	Адамантитовый капюшон жреца
아다만타이트 삼지창	Adamantite Trident	아다만타이트 삼지창	Адамантитовый трезубец
아다만타이트 성채 방패	Adamantite Fortress Shield	아다만타이트 성채 방패	Адамантитовый щит-крепость
아다만타이트 손도끼	Adamantite Hand Axe	아다만타이트 손도끼	Адамантитовый топорик
아다만타이트 숏소드	Adamantite Shortsword	아다만타이트 숏소드	Короткий адамантитовый меч
아다만타이트 수염 도끼	Adamantite Bearded Axe	아다만타이트 수염 도끼	Адамантитовый бородовидный топор
아다만타이트 수정 지팡이	Adamantite Crystal Staff	아다만타이트 수정 지팡이	Адамантитовый кристальный посох
아다만타이트 스틸레토	Adamantite Stiletto	아다만타이트 스틸레토	Адамантитовый стилет
아다만타이트 시미터	Adamantite Scimitar	아다만타이트 시미터	Адамантитовый скимитар
아다만타이트 십자 완드	Adamantite Cross Wand	아다만타이트 십자 완드	Адамантитовый крестообразный жезл
아다만타이트 십자창	Adamantite Cross Spear	아다만타이트 십자창	Адамантитовое крестообразное копьё
아다만타이트 쌍두 지팡이	Adamantite Twin-Headed Staff	아다만타이트 쌍두 지팡이	Адамантитовый двуглавый посох
아다만타이트 암살자 두건	Adamantite Assassin Hood	아다만타이트 암살자 두건	Адамантитовый капюшон убийцы
아다만타이트 양날 도끼	Adamantite Double-Bladed Axe	아다만타이트 양날 도끼	Адамантитовая двулезвийная секира
아다만타이트 여행자 장화	Adamantite Traveler Boots	아다만타이트 여행자 장화	Адамантитовые сапоги путника
아다만타이트 연 방패	Adamantite Kite Shield	아다만타이트 연 방패	Адамантитовый каплевидный щит
아다만타이트 예복	Adamantite Ceremonial Robe	아다만타이트 예복	Адамантитовое церемониальное одеяние
아다만타이트 외투	Adamantite Coat	아다만타이트 외투	Адамантитовое пальто
아다만타이트 원뿔 투구	Adamantite Conical Helmet	아다만타이트 원뿔 투구	Адамантитовый конический шлем
아다만타이트 원석	Adamantite Raw Gem	아다만타이트 원석	Адамантитовый необработанный камень
아다만타이트 원석. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Adamantite Raw Gem. Trade material. Can be sold to shops; cannot be used.	아다만타이트 원석. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Адамантитовый необработанный камень. Торговый материал. Можно продать в магазине, нельзя использовать.
아다만타이트 원형 방패	Adamantite Round Shield	아다만타이트 원형 방패	Адамантитовый круглый щит
아다만타이트 육중한 곤봉	Adamantite Heavy Cudgel	아다만타이트 육중한 곤봉	Адамантитовая тяжёлая дубинка
아다만타이트 의식용 단검	Adamantite Ritual Dagger	아다만타이트 의식용 단검	Адамантитовый ритуальный кинжал
아다만타이트 인장 반지	Adamantite Signet Ring	아다만타이트 인장 반지	Адамантитовый перстень-печатка
아다만타이트 작은 오브	Adamantite Small Orb	아다만타이트 작은 오브	Адамантитовая малая сфера
아다만타이트 장궁	Adamantite Longbow	아다만타이트 장궁	Адамантитовый длинный лук
아다만타이트 장창	Adamantite Long Spear	아다만타이트 장창	Адамантитовое длинное копьё
아다만타이트 재질의 가는 반지. 반지 칸에 끼우는 장신구.	Adamantite Thin Ring. Accessory for a ring slot.	아다만타이트 재질의 가는 반지. 반지 칸에 끼우는 장신구.	Адамантитовое тонкое кольцо. Аксессуар для ячейки кольца.
아다만타이트 재질의 가는 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Adamantite Slim Wand. Wand for magical basic attacks. Mage skills require a staff.	아다만타이트 재질의 가는 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Адамантитовый тонкий жезл. Жезл для обычных магических атак. Для навыков мага нужен посох.
아다만타이트 재질의 가는 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Adamantite Slim Staff. Staff usable with Mage skills.	아다만타이트 재질의 가는 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Адамантитовый тонкий посох. Посох для навыков мага.
아다만타이트 재질의 가면 두건. 머리에 쓰는 방어구.	Adamantite Masked Hood. Head armor.	아다만타이트 재질의 가면 두건. 머리에 쓰는 방어구.	Адамантитовый капюшон с маской. Защита головы.
아다만타이트 재질의 가시 장화. 발에 신는 방어구.	Adamantite Spiked Boots. Foot armor.	아다만타이트 재질의 가시 장화. 발에 신는 방어구.	Адамантитовые шипованные сапоги. Защита ног.
아다만타이트 재질의 가시 철퇴. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Adamantite Spiked Mace. Armor-piercing blunt weapon. No dedicated class skills.	아다만타이트 재질의 가시 철퇴. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Адамантитовая шипастая булава. Дробящее оружие с пробитием брони. Без специальных классовых навыков.
아다만타이트 재질의 가죽 상의. 몸에 입는 방어구.	Adamantite Leather Tunic. Body armor.	아다만타이트 재질의 가죽 상의. 몸에 입는 방어구.	Адамантитовая туника с кожаной отделкой. Защита тела.
아다만타이트 재질의 가죽 신발. 발에 신는 방어구.	Adamantite Leather Shoes. Foot armor.	아다만타이트 재질의 가죽 신발. 발에 신는 방어구.	Адамантитовые башмаки с кожаной отделкой. Защита ног.
아다만타이트 재질의 가죽 흉갑. 몸에 입는 방어구.	Adamantite Leather Breastplate. Body armor.	아다만타이트 재질의 가죽 흉갑. 몸에 입는 방어구.	Адамантитовый нагрудник с кожаной отделкой. Защита тела.
아다만타이트 재질의 갈고리 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Adamantite Hooked Staff. Staff usable with Mage skills.	아다만타이트 재질의 갈고리 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Адамантитовый посох с крюком. Посох для навыков мага.
아다만타이트 재질의 갈퀴 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Adamantite Rake Staff. Staff usable with Mage skills.	아다만타이트 재질의 갈퀴 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Адамантитовый посох с зубцами. Посох для навыков мага.
아다만타이트 재질의 강철 장화. 발에 신는 방어구.	Adamantite Steel Boots. Foot armor.	아다만타이트 재질의 강철 장화. 발에 신는 방어구.	Адамантитовые сапоги стального образца. Защита ног.
아다만타이트 재질의 강화 장화. 발에 신는 방어구.	Adamantite Reinforced Boots. Foot armor.	아다만타이트 재질의 강화 장화. 발에 신는 방어구.	Адамантитовые усиленные сапоги. Защита ног.
아다만타이트 재질의 강화 흉갑. 몸에 입는 방어구.	Adamantite Reinforced Breastplate. Body armor.	아다만타이트 재질의 강화 흉갑. 몸에 입는 방어구.	Адамантитовый усиленный нагрудник. Защита тела.
아다만타이트 재질의 고대 목걸이. 목걸이 칸에 거는 장신구.	Adamantite Ancient Necklace. Accessory for the necklace slot.	아다만타이트 재질의 고대 목걸이. 목걸이 칸에 거는 장신구.	Адамантитовое древнее ожерелье. Аксессуар для ячейки ожерелья.
아다만타이트 재질의 고리 목걸이. 목걸이 칸에 거는 장신구.	Adamantite Loop Necklace. Accessory for the necklace slot.	아다만타이트 재질의 고리 목걸이. 목걸이 칸에 거는 장신구.	Адамантитовое ожерелье с кольцом. Аксессуар для ячейки ожерелья.
아다만타이트 재질의 고리 반지. 반지 칸에 끼우는 장신구.	Adamantite Loop Ring. Accessory for a ring slot.	아다만타이트 재질의 고리 반지. 반지 칸에 끼우는 장신구.	Адамантитовое кольцо-петля. Аксессуар для ячейки кольца.
아다만타이트 재질의 고리 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Adamantite Ring Staff. Staff usable with Mage skills.	아다만타이트 재질의 고리 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Адамантитовый посох с кольцом. Посох для навыков мага.
아다만타이트 재질의 곡단검. 도적 스킬에 쓸 수 있는 단검.	Adamantite Curved Dagger. Dagger usable with Rogue skills.	아다만타이트 재질의 곡단검. 도적 스킬에 쓸 수 있는 단검.	Адамантитовый изогнутый кинжал. Кинжал для навыков разбойника.
아다만타이트 재질의 곤봉. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Adamantite Cudgel. Armor-piercing blunt weapon. No dedicated class skills.	아다만타이트 재질의 곤봉. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Адамантитовая дубинка. Дробящее оружие с пробитием брони. Без специальных классовых навыков.
아다만타이트 재질의 구슬 목걸이. 목걸이 칸에 거는 장신구.	Adamantite Beaded Necklace. Accessory for the necklace slot.	아다만타이트 재질의 구슬 목걸이. 목걸이 칸에 거는 장신구.	Адамантитовое ожерелье из бусин. Аксессуар для ячейки ожерелья.
아다만타이트 재질의 굽은 고깔모자. 머리에 쓰는 방어구.	Adamantite Bent Pointed Hat. Head armor.	아다만타이트 재질의 굽은 고깔모자. 머리에 쓰는 방어구.	Адамантитовый загнутый колпак. Защита головы.
아다만타이트 재질의 그레이트소드. 전사 스킬에 쓸 수 있는 검.	Adamantite Greatsword. Sword usable with Warrior skills.	아다만타이트 재질의 그레이트소드. 전사 스킬에 쓸 수 있는 검.	Адамантитовый двуручный меч. Меч для навыков воина.
아다만타이트 재질의 그레이트액스. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Adamantite Greataxe. Heavy melee weapon. No dedicated class skills.	아다만타이트 재질의 그레이트액스. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Адамантитовая двуручная секира. Тяжёлое оружие ближнего боя. Без специальных классовых навыков.
아다만타이트 재질의 글레이브. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Adamantite Glaive. Spear usable with Warrior skills. Attack range: 2.	아다만타이트 재질의 글레이브. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Адамантитовая глефа. Копьё для навыков воина. Дальность атаки: 2.
아다만타이트 재질의 기사 갑옷. 몸에 입는 방어구.	Adamantite Knight Armor. Body armor.	아다만타이트 재질의 기사 갑옷. 몸에 입는 방어구.	Адамантитовые рыцарские доспехи. Защита тела.
아다만타이트 재질의 기사 장화. 발에 신는 방어구.	Adamantite Knight Boots. Foot armor.	아다만타이트 재질의 기사 장화. 발에 신는 방어구.	Адамантитовые рыцарские сапоги. Защита ног.
아다만타이트 재질의 깃털 투구. 머리에 쓰는 방어구.	Adamantite Feathered Helmet. Head armor.	아다만타이트 재질의 깃털 투구. 머리에 쓰는 방어구.	Адамантитовый шлем с пером. Защита головы.
아다만타이트 재질의 꽃 장식 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Adamantite Floral Staff. Staff usable with Mage skills.	아다만타이트 재질의 꽃 장식 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Адамантитовый посох с цветочным узором. Посох для навыков мага.
아다만타이트 재질의 끈 장화. 발에 신는 방어구.	Adamantite Laced Boots. Foot armor.	아다만타이트 재질의 끈 장화. 발에 신는 방어구.	Адамантитовые сапоги на шнуровке. Защита ног.
아다만타이트 재질의 나선 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Adamantite Spiral Wand. Wand for magical basic attacks. Mage skills require a staff.	아다만타이트 재질의 나선 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Адамантитовый спиральный жезл. Жезл для обычных магических атак. Для навыков мага нужен посох.
아다만타이트 재질의 나이프. 도적 스킬에 쓸 수 있는 단검.	Adamantite Knife. Dagger usable with Rogue skills.	아다만타이트 재질의 나이프. 도적 스킬에 쓸 수 있는 단검.	Адамантитовый нож. Кинжал для навыков разбойника.
아다만타이트 재질의 날개 반지. 반지 칸에 끼우는 장신구.	Adamantite Winged Ring. Accessory for a ring slot.	아다만타이트 재질의 날개 반지. 반지 칸에 끼우는 장신구.	Адамантитовое крылатое кольцо. Аксессуар для ячейки кольца.
아다만타이트 재질의 날개 장화. 발에 신는 방어구.	Adamantite Winged Boots. Foot armor.	아다만타이트 재질의 날개 장화. 발에 신는 방어구.	Адамантитовые крылатые сапоги. Защита ног.
아다만타이트 재질의 날개 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Adamantite Winged Staff. Staff usable with Mage skills.	아다만타이트 재질의 날개 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Адамантитовый крылатый посох. Посох для навыков мага.
아다만타이트 재질의 누비옷. 몸에 입는 방어구.	Adamantite Quilted Jacket. Body armor.	아다만타이트 재질의 누비옷. 몸에 입는 방어구.	Адамантитовая стёганка. Защита тела.
아다만타이트 재질의 눈물 목걸이. 목걸이 칸에 거는 장신구.	Adamantite Teardrop Necklace. Accessory for the necklace slot.	아다만타이트 재질의 눈물 목걸이. 목걸이 칸에 거는 장신구.	Адамантитовое ожерелье-капля. Аксессуар для ячейки ожерелья.
아다만타이트 재질의 단궁. 궁수 스킬에 쓸 수 있는 활.	Adamantite Shortbow. Bow usable with Archer skills.	아다만타이트 재질의 단궁. 궁수 스킬에 쓸 수 있는 활.	Адамантитовый короткий лук. Лук для навыков лучника.
아다만타이트 재질의 단창. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Adamantite Short Spear. Spear usable with Warrior skills. Attack range: 2.	아다만타이트 재질의 단창. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Адамантитовое короткое копьё. Копьё для навыков воина. Дальность атаки: 2.
아다만타이트 재질의 대궁. 궁수 스킬에 쓸 수 있는 활.	Adamantite Greatbow. Bow usable with Archer skills.	아다만타이트 재질의 대궁. 궁수 스킬에 쓸 수 있는 활.	Адамантитовый большой лук. Лук для навыков лучника.
아다만타이트 재질의 대마법사 모자. 머리에 쓰는 방어구.	Adamantite Archmage Hat. Head armor.	아다만타이트 재질의 대마법사 모자. 머리에 쓰는 방어구.	Адамантитовая шляпа архимага. Защита головы.
아다만타이트 재질의 두건 투구. 머리에 쓰는 방어구.	Adamantite Hooded Helmet. Head armor.	아다만타이트 재질의 두건 투구. 머리에 쓰는 방어구.	Адамантитовый шлем с капюшоном. Защита головы.
아다만타이트 재질의 롱소드. 전사 스킬에 쓸 수 있는 검.	Adamantite Longsword. Sword usable with Warrior skills.	아다만타이트 재질의 롱소드. 전사 스킬에 쓸 수 있는 검.	Адамантитовый длинный меч. Меч для навыков воина.
아다만타이트 재질의 마법사 모자. 머리에 쓰는 방어구.	Adamantite Wizard Hat. Head armor.	아다만타이트 재질의 마법사 모자. 머리에 쓰는 방어구.	Адамантитовая шляпа мага. Защита головы.
아다만타이트 재질의 망치 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Adamantite Hammer Staff. Staff usable with Mage skills.	아다만타이트 재질의 망치 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Адамантитовый посох-молот. Посох для навыков мага.
아다만타이트 재질의 망토 두건. 머리에 쓰는 방어구.	Adamantite Cloak Hood. Head armor.	아다만타이트 재질의 망토 두건. 머리에 쓰는 방어구.	Адамантитовый капюшон плаща. Защита головы.
아다만타이트 재질의 망토 상의. 몸에 입는 방어구.	Adamantite Cloaked Tunic. Body armor.	아다만타이트 재질의 망토 상의. 몸에 입는 방어구.	Адамантитовая туника с плащом. Защита тела.
아다만타이트 재질의 메달. 목걸이 칸에 거는 장신구.	Adamantite Medallion. Accessory for the necklace slot.	아다만타이트 재질의 메달. 목걸이 칸에 거는 장신구.	Адамантитовый медальон. Аксессуар для ячейки ожерелья.
아다만타이트 재질의 몽둥이. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Adamantite Club. Armor-piercing blunt weapon. No dedicated class skills.	아다만타이트 재질의 몽둥이. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Адамантитовая палица. Дробящее оружие с пробитием брони. Без специальных классовых навыков.
아다만타이트 재질의 문장 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Adamantite Heraldic Shield. Offhand shield. Can block attacks.	아다만타이트 재질의 문장 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Адамантитовый геральдический щит. Щит для второй руки. Позволяет блокировать атаки.
아다만타이트 재질의 민 반지. 반지 칸에 끼우는 장신구.	Adamantite Plain Ring. Accessory for a ring slot.	아다만타이트 재질의 민 반지. 반지 칸에 끼우는 장신구.	Адамантитовое простое кольцо. Аксессуар для ячейки кольца.
아다만타이트 재질의 바스타드 소드. 전사 스킬에 쓸 수 있는 검.	Adamantite Bastard Sword. Sword usable with Warrior skills.	아다만타이트 재질의 바스타드 소드. 전사 스킬에 쓸 수 있는 검.	Адамантитовый полуторный меч. Меч для навыков воина.
아다만타이트 재질의 박쥐 날개 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Adamantite Batwing Staff. Staff usable with Mage skills.	아다만타이트 재질의 박쥐 날개 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Адамантитовый посох с крыльями летучей мыши. Посох для навыков мага.
아다만타이트 재질의 반곡궁. 궁수 스킬에 쓸 수 있는 활.	Adamantite Recurve Bow. Bow usable with Archer skills.	아다만타이트 재질의 반곡궁. 궁수 스킬에 쓸 수 있는 활.	Адамантитовый рекурсивный лук. Лук для навыков лучника.
아다만타이트 재질의 반월 도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Adamantite Crescent Axe. Heavy melee weapon. No dedicated class skills.	아다만타이트 재질의 반월 도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Адамантитовая секира-полумесяц. Тяжёлое оружие ближнего боя. Без специальных классовых навыков.
아다만타이트 재질의 버클러. 보조 손에 드는 방패. 공격을 막을 수 있다.	Adamantite Buckler. Offhand shield. Can block attacks.	아다만타이트 재질의 버클러. 보조 손에 드는 방패. 공격을 막을 수 있다.	Адамантитовый баклер. Щит для второй руки. Позволяет блокировать атаки.
아다만타이트 재질의 별 모자. 머리에 쓰는 방어구.	Adamantite Star Hat. Head armor.	아다만타이트 재질의 별 모자. 머리에 쓰는 방어구.	Адамантитовая звёздная шляпа. Защита головы.
아다만타이트 재질의 별 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Adamantite Star Staff. Staff usable with Mage skills.	아다만타이트 재질의 별 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Адамантитовый звёздный посох. Посох для навыков мага.
아다만타이트 재질의 볏 투구. 머리에 쓰는 방어구.	Adamantite Crested Helmet. Head armor.	아다만타이트 재질의 볏 투구. 머리에 쓰는 방어구.	Адамантитовый шлем с гребнем. Защита головы.
아다만타이트 재질의 보석 반지. 반지 칸에 끼우는 장신구.	Adamantite Gem Ring. Accessory for a ring slot.	아다만타이트 재질의 보석 반지. 반지 칸에 끼우는 장신구.	Адамантитовое кольцо с камнем. Аксессуар для ячейки кольца.
아다만타이트 재질의 보주 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Adamantite Orb Wand. Wand for magical basic attacks. Mage skills require a staff.	아다만타이트 재질의 보주 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Адамантитовый жезл со сферой. Жезл для обычных магических атак. Для навыков мага нужен посох.
아다만타이트 재질의 보주 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Adamantite Orb Staff. Staff usable with Mage skills.	아다만타이트 재질의 보주 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Адамантитовый посох со сферой. Посох для навыков мага.
아다만타이트 재질의 부적 목걸이. 목걸이 칸에 거는 장신구.	Adamantite Amulet Necklace. Accessory for the necklace slot.	아다만타이트 재질의 부적 목걸이. 목걸이 칸에 거는 장신구.	Адамантитовое ожерелье-амулет. Аксессуар для ячейки ожерелья.
아다만타이트 재질의 브로드소드. 전사 스킬에 쓸 수 있는 검.	Adamantite Broadsword. Sword usable with Warrior skills.	아다만타이트 재질의 브로드소드. 전사 스킬에 쓸 수 있는 검.	Адамантитовый палаш. Меч для навыков воина.
아다만타이트 재질의 비늘 갑옷. 몸에 입는 방어구.	Adamantite Scale Armor. Body armor.	아다만타이트 재질의 비늘 갑옷. 몸에 입는 방어구.	Адамантитовый чешуйчатый доспех. Защита тела.
아다만타이트 재질의 뿔 두건. 머리에 쓰는 방어구.	Adamantite Horned Hood. Head armor.	아다만타이트 재질의 뿔 두건. 머리에 쓰는 방어구.	Адамантитовый рогатый капюшон. Защита головы.
아다만타이트 재질의 뿔 투구. 머리에 쓰는 방어구.	Adamantite Horned Helmet. Head armor.	아다만타이트 재질의 뿔 투구. 머리에 쓰는 방어구.	Адамантитовый рогатый шлем. Защита головы.
아다만타이트 재질의 사냥 활. 궁수 스킬에 쓸 수 있는 활.	Adamantite Hunting Bow. Bow usable with Archer skills.	아다만타이트 재질의 사냥 활. 궁수 스킬에 쓸 수 있는 활.	Адамантитовый охотничий лук. Лук для навыков лучника.
아다만타이트 재질의 사냥꾼 장화. 발에 신는 방어구.	Adamantite Hunter Boots. Foot armor.	아다만타이트 재질의 사냥꾼 장화. 발에 신는 방어구.	Адамантитовые сапоги охотника. Защита ног.
아다만타이트 재질의 사제 두건. 머리에 쓰는 방어구.	Adamantite Priest Hood. Head armor.	아다만타이트 재질의 사제 두건. 머리에 쓰는 방어구.	Адамантитовый капюшон жреца. Защита головы.
아다만타이트 재질의 삼지창. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Adamantite Trident. Spear usable with Warrior skills. Attack range: 2.	아다만타이트 재질의 삼지창. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Адамантитовый трезубец. Копьё для навыков воина. Дальность атаки: 2.
아다만타이트 재질의 성채 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Adamantite Fortress Shield. Offhand shield. Can block attacks.	아다만타이트 재질의 성채 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Адамантитовый щит-крепость. Щит для второй руки. Позволяет блокировать атаки.
아다만타이트 재질의 손도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Adamantite Hand Axe. Heavy melee weapon. No dedicated class skills.	아다만타이트 재질의 손도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Адамантитовый топорик. Тяжёлое оружие ближнего боя. Без специальных классовых навыков.
아다만타이트 재질의 숏소드. 전사 스킬에 쓸 수 있는 검.	Adamantite Shortsword. Sword usable with Warrior skills.	아다만타이트 재질의 숏소드. 전사 스킬에 쓸 수 있는 검.	Короткий адамантитовый меч. Меч для навыков воина.
아다만타이트 재질의 수염 도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Adamantite Bearded Axe. Heavy melee weapon. No dedicated class skills.	아다만타이트 재질의 수염 도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Адамантитовый бородовидный топор. Тяжёлое оружие ближнего боя. Без специальных классовых навыков.
아다만타이트 재질의 수정 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Adamantite Crystal Staff. Staff usable with Mage skills.	아다만타이트 재질의 수정 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Адамантитовый кристальный посох. Посох для навыков мага.
아다만타이트 재질의 스틸레토. 도적 스킬에 쓸 수 있는 단검.	Adamantite Stiletto. Dagger usable with Rogue skills.	아다만타이트 재질의 스틸레토. 도적 스킬에 쓸 수 있는 단검.	Адамантитовый стилет. Кинжал для навыков разбойника.
아다만타이트 재질의 시미터. 전사 스킬에 쓸 수 있는 검.	Adamantite Scimitar. Sword usable with Warrior skills.	아다만타이트 재질의 시미터. 전사 스킬에 쓸 수 있는 검.	Адамантитовый скимитар. Меч для навыков воина.
아다만타이트 재질의 십자 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Adamantite Cross Wand. Wand for magical basic attacks. Mage skills require a staff.	아다만타이트 재질의 십자 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Адамантитовый крестообразный жезл. Жезл для обычных магических атак. Для навыков мага нужен посох.
아다만타이트 재질의 십자창. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Adamantite Cross Spear. Spear usable with Warrior skills. Attack range: 2.	아다만타이트 재질의 십자창. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Адамантитовое крестообразное копьё. Копьё для навыков воина. Дальность атаки: 2.
아다만타이트 재질의 쌍두 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Adamantite Twin-Headed Staff. Staff usable with Mage skills.	아다만타이트 재질의 쌍두 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Адамантитовый двуглавый посох. Посох для навыков мага.
아다만타이트 재질의 암살자 두건. 머리에 쓰는 방어구.	Adamantite Assassin Hood. Head armor.	아다만타이트 재질의 암살자 두건. 머리에 쓰는 방어구.	Адамантитовый капюшон убийцы. Защита головы.
아다만타이트 재질의 양날 도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Adamantite Double-Bladed Axe. Heavy melee weapon. No dedicated class skills.	아다만타이트 재질의 양날 도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Адамантитовая двулезвийная секира. Тяжёлое оружие ближнего боя. Без специальных классовых навыков.
아다만타이트 재질의 여행자 장화. 발에 신는 방어구.	Adamantite Traveler Boots. Foot armor.	아다만타이트 재질의 여행자 장화. 발에 신는 방어구.	Адамантитовые сапоги путника. Защита ног.
아다만타이트 재질의 연 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Adamantite Kite Shield. Offhand shield. Can block attacks.	아다만타이트 재질의 연 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Адамантитовый каплевидный щит. Щит для второй руки. Позволяет блокировать атаки.
아다만타이트 재질의 예복. 몸에 입는 방어구.	Adamantite Ceremonial Robe. Body armor.	아다만타이트 재질의 예복. 몸에 입는 방어구.	Адамантитовое церемониальное одеяние. Защита тела.
아다만타이트 재질의 외투. 몸에 입는 방어구.	Adamantite Coat. Body armor.	아다만타이트 재질의 외투. 몸에 입는 방어구.	Адамантитовое пальто. Защита тела.
아다만타이트 재질의 원뿔 투구. 머리에 쓰는 방어구.	Adamantite Conical Helmet. Head armor.	아다만타이트 재질의 원뿔 투구. 머리에 쓰는 방어구.	Адамантитовый конический шлем. Защита головы.
아다만타이트 재질의 원형 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Adamantite Round Shield. Offhand shield. Can block attacks.	아다만타이트 재질의 원형 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Адамантитовый круглый щит. Щит для второй руки. Позволяет блокировать атаки.
아다만타이트 재질의 육중한 곤봉. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Adamantite Heavy Cudgel. Armor-piercing blunt weapon. No dedicated class skills.	아다만타이트 재질의 육중한 곤봉. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Адамантитовая тяжёлая дубинка. Дробящее оружие с пробитием брони. Без специальных классовых навыков.
아다만타이트 재질의 의식용 단검. 도적 스킬에 쓸 수 있는 단검.	Adamantite Ritual Dagger. Dagger usable with Rogue skills.	아다만타이트 재질의 의식용 단검. 도적 스킬에 쓸 수 있는 단검.	Адамантитовый ритуальный кинжал. Кинжал для навыков разбойника.
아다만타이트 재질의 인장 반지. 반지 칸에 끼우는 장신구.	Adamantite Signet Ring. Accessory for a ring slot.	아다만타이트 재질의 인장 반지. 반지 칸에 끼우는 장신구.	Адамантитовый перстень-печатка. Аксессуар для ячейки кольца.
아다만타이트 재질의 장궁. 궁수 스킬에 쓸 수 있는 활.	Adamantite Longbow. Bow usable with Archer skills.	아다만타이트 재질의 장궁. 궁수 스킬에 쓸 수 있는 활.	Адамантитовый длинный лук. Лук для навыков лучника.
아다만타이트 재질의 장창. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Adamantite Long Spear. Spear usable with Warrior skills. Attack range: 2.	아다만타이트 재질의 장창. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Адамантитовое длинное копьё. Копьё для навыков воина. Дальность атаки: 2.
아다만타이트 재질의 전투 도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Adamantite Battle Axe. Heavy melee weapon. No dedicated class skills.	아다만타이트 재질의 전투 도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Адамантитовый боевой топор. Тяжёлое оружие ближнего боя. Без специальных классовых навыков.
아다만타이트 재질의 전투 망치. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Adamantite War Hammer. Armor-piercing blunt weapon. No dedicated class skills.	아다만타이트 재질의 전투 망치. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Адамантитовый боевой молот. Дробящее оружие с пробитием брони. Без специальных классовых навыков.
아다만타이트 재질의 정강이 장화. 발에 신는 방어구.	Adamantite Shin Guard Boots. Foot armor.	아다만타이트 재질의 정강이 장화. 발에 신는 방어구.	Адамантитовые сапоги с поножами. Защита ног.
아다만타이트 재질의 조각 반지. 반지 칸에 끼우는 장신구.	Adamantite Carved Ring. Accessory for a ring slot.	아다만타이트 재질의 조각 반지. 반지 칸에 끼우는 장신구.	Адамантитовое резное кольцо. Аксессуар для ячейки кольца.
아다만타이트 재질의 조끼. 몸에 입는 방어구.	Adamantite Vest. Body armor.	아다만타이트 재질의 조끼. 몸에 입는 방어구.	Адамантитовый жилет. Защита тела.
아다만타이트 재질의 징 박힌 대곤봉. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Adamantite Studded Greatclub. Armor-piercing blunt weapon. No dedicated class skills.	아다만타이트 재질의 징 박힌 대곤봉. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Адамантитовая большая шипастая палица. Дробящее оружие с пробитием брони. Без специальных классовых навыков.
아다만타이트 재질의 창끝 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Adamantite Spearpoint Wand. Wand for magical basic attacks. Mage skills require a staff.	아다만타이트 재질의 창끝 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Адамантитовый жезл с наконечником копья. Жезл для обычных магических атак. Для навыков мага нужен посох.
아다만타이트 재질의 창날 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Adamantite Blade Staff. Staff usable with Mage skills.	아다만타이트 재질의 창날 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Адамантитовый посох с клинком. Посох для навыков мага.
아다만타이트 재질의 챙 넓은 모자. 머리에 쓰는 방어구.	Adamantite Wide-Brimmed Hat. Head armor.	아다만타이트 재질의 챙 넓은 모자. 머리에 쓰는 방어구.	Адамантитовая широкополая шляпа. Защита головы.
아다만타이트 재질의 처형인의 도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Adamantite Executioner Axe. Heavy melee weapon. No dedicated class skills.	아다만타이트 재질의 처형인의 도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Адамантитовый топор палача. Тяжёлое оружие ближнего боя. Без специальных классовых навыков.
아다만타이트 재질의 천 두건. 머리에 쓰는 방어구.	Adamantite Cloth Hood. Head armor.	아다만타이트 재질의 천 두건. 머리에 쓰는 방어구.	Адамантитовый тканевый капюшон. Защита головы.
아다만타이트 재질의 철 신발. 발에 신는 방어구.	Adamantite Iron Shoes. Foot armor.	아다만타이트 재질의 철 신발. 발에 신는 방어구.	Адамантитовые башмаки железного образца. Защита ног.
아다만타이트 재질의 철퇴. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Adamantite Mace. Armor-piercing blunt weapon. No dedicated class skills.	아다만타이트 재질의 철퇴. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Адамантитовая булава. Дробящее оружие с пробитием брони. Без специальных классовых навыков.
아다만타이트 재질의 카람빗. 도적 스킬에 쓸 수 있는 단검.	Adamantite Karambit. Dagger usable with Rogue skills.	아다만타이트 재질의 카람빗. 도적 스킬에 쓸 수 있는 단검.	Адамантитовый керамбит. Кинжал для навыков разбойника.
아다만타이트 재질의 쿠크리. 도적 스킬에 쓸 수 있는 단검.	Adamantite Kukri. Dagger usable with Rogue skills.	아다만타이트 재질의 쿠크리. 도적 스킬에 쓸 수 있는 단검.	Адамантитовый кукри. Кинжал для навыков разбойника.
아다만타이트 재질의 탑 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Adamantite Tower Shield. Offhand shield. Can block attacks.	아다만타이트 재질의 탑 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Адамантитовый башенный щит. Щит для второй руки. Позволяет блокировать атаки.
아다만타이트 재질의 통 투구. 머리에 쓰는 방어구.	Adamantite Great Helm. Head armor.	아다만타이트 재질의 통 투구. 머리에 쓰는 방어구.	Адамантитовый топфхельм. Защита головы.
아다만타이트 재질의 파르티잔. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Adamantite Partisan. Spear usable with Warrior skills. Attack range: 2.	아다만타이트 재질의 파르티잔. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Адамантитовый протазан. Копьё для навыков воина. Дальность атаки: 2.
아다만타이트 재질의 판금 갑옷. 몸에 입는 방어구.	Adamantite Plate Armor. Body armor.	아다만타이트 재질의 판금 갑옷. 몸에 입는 방어구.	Адамантитовый латный доспех. Защита тела.
아다만타이트 재질의 판금 신발. 발에 신는 방어구.	Adamantite Plate Shoes. Foot armor.	아다만타이트 재질의 판금 신발. 발에 신는 방어구.	Адамантитовые латные башмаки. Защита ног.
아다만타이트 재질의 판금 흉갑. 몸에 입는 방어구.	Adamantite Plate Breastplate. Body armor.	아다만타이트 재질의 판금 흉갑. 몸에 입는 방어구.	Адамантитовый латный нагрудник. Защита тела.
아다만타이트 재질의 펜던트. 목걸이 칸에 거는 장신구.	Adamantite Pendant. Accessory for the necklace slot.	아다만타이트 재질의 펜던트. 목걸이 칸에 거는 장신구.	Адамантитовый кулон. Аксессуар для ячейки ожерелья.
아다만타이트 재질의 할버드. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Adamantite Halberd. Spear usable with Warrior skills. Attack range: 2.	아다만타이트 재질의 할버드. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Адамантитовая алебарда. Копьё для навыков воина. Дальность атаки: 2.
아다만타이트 재질의 합성궁. 궁수 스킬에 쓸 수 있는 활.	Adamantite Composite Bow. Bow usable with Archer skills.	아다만타이트 재질의 합성궁. 궁수 스킬에 쓸 수 있는 활.	Адамантитовый составной лук. Лук для навыков лучника.
아다만타이트 재질의 현자의 모자. 머리에 쓰는 방어구.	Adamantite Sage Hat. Head armor.	아다만타이트 재질의 현자의 모자. 머리에 쓰는 방어구.	Адамантитовая шляпа мудреца. Защита головы.
아다만타이트 재질의 화살촉 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Adamantite Arrowhead Wand. Wand for magical basic attacks. Mage skills require a staff.	아다만타이트 재질의 화살촉 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Адамантитовый жезл с наконечником стрелы. Жезл для обычных магических атак. Для навыков мага нужен посох.
아다만타이트 재질의 횃불 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Adamantite Torch Wand. Wand for magical basic attacks. Mage skills require a staff.	아다만타이트 재질의 횃불 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Адамантитовый жезл-факел. Жезл для обычных магических атак. Для навыков мага нужен посох.
아다만타이트 재질의 히터 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Adamantite Heater Shield. Offhand shield. Can block attacks.	아다만타이트 재질의 히터 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Адамантитовый треугольный щит. Щит для второй руки. Позволяет блокировать атаки.
아다만타이트 전투 도끼	Adamantite Battle Axe	아다만타이트 전투 도끼	Адамантитовый боевой топор
아다만타이트 전투 망치	Adamantite War Hammer	아다만타이트 전투 망치	Адамантитовый боевой молот
아다만타이트 정강이 장화	Adamantite Shin Guard Boots	아다만타이트 정강이 장화	Адамантитовые сапоги с поножами
아다만타이트 조각 반지	Adamantite Carved Ring	아다만타이트 조각 반지	Адамантитовое резное кольцо
아다만타이트 조끼	Adamantite Vest	아다만타이트 조끼	Адамантитовый жилет
아다만타이트 주괴	Adamantite Ingot	아다만타이트 주괴	Адамантитовый слиток
아다만타이트 주괴. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Adamantite Ingot. Trade material. Can be sold to shops; cannot be used.	아다만타이트 주괴. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Адамантитовый слиток. Торговый материал. Можно продать в магазине, нельзя использовать.
아다만타이트 징 박힌 대곤봉	Adamantite Studded Greatclub	아다만타이트 징 박힌 대곤봉	Адамантитовая большая шипастая палица
아다만타이트 창끝 완드	Adamantite Spearpoint Wand	아다만타이트 창끝 완드	Адамантитовый жезл с наконечником копья
아다만타이트 창날 지팡이	Adamantite Blade Staff	아다만타이트 창날 지팡이	Адамантитовый посох с клинком
아다만타이트 챙 넓은 모자	Adamantite Wide-Brimmed Hat	아다만타이트 챙 넓은 모자	Адамантитовая широкополая шляпа
아다만타이트 처형인의 도끼	Adamantite Executioner Axe	아다만타이트 처형인의 도끼	Адамантитовый топор палача
아다만타이트 천 두건	Adamantite Cloth Hood	아다만타이트 천 두건	Адамантитовый тканевый капюшон
아다만타이트 철 신발	Adamantite Iron Shoes	아다만타이트 철 신발	Адамантитовые башмаки железного образца
아다만타이트 철퇴	Adamantite Mace	아다만타이트 철퇴	Адамантитовая булава
아다만타이트 카람빗	Adamantite Karambit	아다만타이트 카람빗	Адамантитовый керамбит
아다만타이트 쿠크리	Adamantite Kukri	아다만타이트 쿠크리	Адамантитовый кукри
아다만타이트 탑 방패	Adamantite Tower Shield	아다만타이트 탑 방패	Адамантитовый башенный щит
아다만타이트 통 투구	Adamantite Great Helm	아다만타이트 통 투구	Адамантитовый топфхельм
아다만타이트 파르티잔	Adamantite Partisan	아다만타이트 파르티잔	Адамантитовый протазан
아다만타이트 판금 갑옷	Adamantite Plate Armor	아다만타이트 판금 갑옷	Адамантитовый латный доспех
아다만타이트 판금 신발	Adamantite Plate Shoes	아다만타이트 판금 신발	Адамантитовые латные башмаки
아다만타이트 판금 흉갑	Adamantite Plate Breastplate	아다만타이트 판금 흉갑	Адамантитовый латный нагрудник
아다만타이트 펜던트	Adamantite Pendant	아다만타이트 펜던트	Адамантитовый кулон
아다만타이트 할버드	Adamantite Halberd	아다만타이트 할버드	Адамантитовая алебарда
아다만타이트 합성궁	Adamantite Composite Bow	아다만타이트 합성궁	Адамантитовый составной лук
아다만타이트 현자의 모자	Adamantite Sage Hat	아다만타이트 현자의 모자	Адамантитовая шляпа мудреца
아다만타이트 화살촉 완드	Adamantite Arrowhead Wand	아다만타이트 화살촉 완드	Адамантитовый жезл с наконечником стрелы
아다만타이트 활골무	Adamantite Thumb Ring	아다만타이트 활골무	Адамантитовое кольцо лучника
아다만타이트 횃불 완드	Adamantite Torch Wand	아다만타이트 횃불 완드	Адамантитовый жезл-факел
아다만타이트 히터 방패	Adamantite Heater Shield	아다만타이트 히터 방패	Адамантитовый треугольный щит
아케나이트 가는 반지	Arcanite Thin Ring	아케나이트 가는 반지	Арканитовое тонкое кольцо
아케나이트 가는 완드	Arcanite Slim Wand	아케나이트 가는 완드	Арканитовый тонкий жезл
아케나이트 가는 지팡이	Arcanite Slim Staff	아케나이트 가는 지팡이	Арканитовый тонкий посох
아케나이트 가면 두건	Arcanite Masked Hood	아케나이트 가면 두건	Арканитовый капюшон с маской
아케나이트 가시 철퇴	Arcanite Spiked Mace	아케나이트 가시 철퇴	Арканитовая шипастая булава
아케나이트 가죽 상의	Arcanite Leather Tunic	아케나이트 가죽 상의	Арканитовая туника с кожаной отделкой
아케나이트 가죽 신발	Arcanite Leather Shoes	아케나이트 가죽 신발	Арканитовые башмаки с кожаной отделкой
아케나이트 가죽 흉갑	Arcanite Leather Breastplate	아케나이트 가죽 흉갑	Арканитовый нагрудник с кожаной отделкой
아케나이트 갈고리 지팡이	Arcanite Hooked Staff	아케나이트 갈고리 지팡이	Арканитовый посох с крюком
아케나이트 갈퀴 지팡이	Arcanite Rake Staff	아케나이트 갈퀴 지팡이	Арканитовый посох с зубцами
아케나이트 강철 장화	Arcanite Steel Boots	아케나이트 강철 장화	Арканитовые сапоги стального образца
아케나이트 강화 장화	Arcanite Reinforced Boots	아케나이트 강화 장화	Арканитовые усиленные сапоги
아케나이트 강화 흉갑	Arcanite Reinforced Breastplate	아케나이트 강화 흉갑	Арканитовый усиленный нагрудник
아케나이트 결정 오브	Arcanite Crystal Orb	아케나이트 결정 오브	Арканитовая кристальная сфера
아케나이트 결정 파편	Arcanite Crystal Shard	아케나이트 결정 파편	Арканитовый осколок кристалла
아케나이트 결정 파편. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Arcanite Crystal Shard. Trade material. Can be sold to shops; cannot be used.	아케나이트 결정 파편. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Арканитовый осколок кристалла. Торговый материал. Можно продать в магазине, нельзя использовать.
아케나이트 고대 마법서	Arcanite Ancient Grimoire	아케나이트 고대 마법서	Арканитовый древний гримуар
아케나이트 고대 목걸이	Arcanite Ancient Necklace	아케나이트 고대 목걸이	Арканитовое древнее ожерелье
아케나이트 고리 목걸이	Arcanite Loop Necklace	아케나이트 고리 목걸이	Арканитовое ожерелье с кольцом
아케나이트 고리 반지	Arcanite Loop Ring	아케나이트 고리 반지	Арканитовое кольцо-петля
아케나이트 고리 오브	Arcanite Ringed Orb	아케나이트 고리 오브	Арканитовая сфера с кольцом
아케나이트 고리 지팡이	Arcanite Ring Staff	아케나이트 고리 지팡이	Арканитовый посох с кольцом
아케나이트 곡단검	Arcanite Curved Dagger	아케나이트 곡단검	Арканитовый изогнутый кинжал
아케나이트 곤봉	Arcanite Cudgel	아케나이트 곤봉	Арканитовая дубинка
아케나이트 광석	Arcanite Ore	아케나이트 광석	Арканитовая руда
아케나이트 광석 덩어리	Arcanite Ore Chunk	아케나이트 광석 덩어리	Кусок арканитовой руды
아케나이트 광석 덩어리. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Arcanite Ore Chunk. Trade material. Can be sold to shops; cannot be used.	아케나이트 광석 덩어리. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Кусок арканитовой руды. Торговый материал. Можно продать в магазине, нельзя использовать.
아케나이트 광석 조각	Arcanite Ore Fragment	아케나이트 광석 조각	Обломок арканитовой руды
아케나이트 광석 조각. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Arcanite Ore Fragment. Trade material. Can be sold to shops; cannot be used.	아케나이트 광석 조각. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Обломок арканитовой руды. Торговый материал. Можно продать в магазине, нельзя использовать.
아케나이트 광석. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Arcanite Ore. Trade material. Can be sold to shops; cannot be used.	아케나이트 광석. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Арканитовая руда. Торговый материал. Можно продать в магазине, нельзя использовать.
아케나이트 구슬 목걸이	Arcanite Beaded Necklace	아케나이트 구슬 목걸이	Арканитовое ожерелье из бусин
아케나이트 굽은 고깔모자	Arcanite Bent Pointed Hat	아케나이트 굽은 고깔모자	Арканитовый загнутый колпак
아케나이트 그레이트액스	Arcanite Greataxe	아케나이트 그레이트액스	Арканитовая двуручная секира
아케나이트 글레이브	Arcanite Glaive	아케나이트 글레이브	Арканитовая глефа
아케나이트 금박 마법서	Arcanite Gilded Grimoire	아케나이트 금박 마법서	Арканитовый гримуар с позолотой
아케나이트 기사 장화	Arcanite Knight Boots	아케나이트 기사 장화	Арканитовые рыцарские сапоги
아케나이트 기사 투구	Arcanite Knight Helmet	아케나이트 기사 투구	Арканитовый рыцарский шлем
아케나이트 깃털 투구	Arcanite Feathered Helmet	아케나이트 깃털 투구	Арканитовый шлем с пером
아케나이트 꽃 장식 지팡이	Arcanite Floral Staff	아케나이트 꽃 장식 지팡이	Арканитовый посох с цветочным узором
아케나이트 끈 장화	Arcanite Laced Boots	아케나이트 끈 장화	Арканитовые сапоги на шнуровке
아케나이트 나선 완드	Arcanite Spiral Wand	아케나이트 나선 완드	Арканитовый спиральный жезл
아케나이트 나이프	Arcanite Knife	아케나이트 나이프	Арканитовый нож
아케나이트 날개 반지	Arcanite Winged Ring	아케나이트 날개 반지	Арканитовое крылатое кольцо
아케나이트 날개 오브	Arcanite Winged Orb	아케나이트 날개 오브	Арканитовая крылатая сфера
아케나이트 날개 장화	Arcanite Winged Boots	아케나이트 날개 장화	Арканитовые крылатые сапоги
아케나이트 날개 지팡이	Arcanite Winged Staff	아케나이트 날개 지팡이	Арканитовый крылатый посох
아케나이트 낡은 마법서	Arcanite Worn Grimoire	아케나이트 낡은 마법서	Арканитовый потрёпанный гримуар
아케나이트 누비옷	Arcanite Quilted Jacket	아케나이트 누비옷	Арканитовая стёганка
아케나이트 눈물 목걸이	Arcanite Teardrop Necklace	아케나이트 눈물 목걸이	Арканитовое ожерелье-капля
아케나이트 단궁	Arcanite Shortbow	아케나이트 단궁	Арканитовый короткий лук
아케나이트 단창	Arcanite Short Spear	아케나이트 단창	Арканитовое короткое копьё
아케나이트 달 지팡이	Arcanite Moon Staff	아케나이트 달 지팡이	Арканитовый лунный посох
아케나이트 대마법사 모자	Arcanite Archmage Hat	아케나이트 대마법사 모자	Арканитовая шляпа архимага
아케나이트 두건 투구	Arcanite Hooded Helmet	아케나이트 두건 투구	Арканитовый шлем с капюшоном
아케나이트 두꺼운 마법서	Arcanite Thick Grimoire	아케나이트 두꺼운 마법서	Арканитовый толстый гримуар
아케나이트 두꺼운 주괴	Arcanite Thick Ingot	아케나이트 두꺼운 주괴	Арканитовый толстый слиток
아케나이트 두꺼운 주괴. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Arcanite Thick Ingot. Trade material. Can be sold to shops; cannot be used.	아케나이트 두꺼운 주괴. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Арканитовый толстый слиток. Торговый материал. Можно продать в магазине, нельзя использовать.
아케나이트 롱소드	Arcanite Longsword	아케나이트 롱소드	Арканитовый длинный меч
아케나이트 룬 마법서	Arcanite Runic Grimoire	아케나이트 룬 마법서	Арканитовый рунический гримуар
아케나이트 마력 오브	Arcanite Mana Orb	아케나이트 마력 오브	Арканитовая сфера маны
아케나이트 마법사 모자	Arcanite Wizard Hat	아케나이트 마법사 모자	Арканитовая шляпа мага
아케나이트 만고슈	Arcanite Main-Gauche	아케나이트 만고슈	Арканитовый мэн-гош
아케나이트 망치 지팡이	Arcanite Hammer Staff	아케나이트 망치 지팡이	Арканитовый посох-молот
아케나이트 망토 두건	Arcanite Cloak Hood	아케나이트 망토 두건	Арканитовый капюшон плаща
아케나이트 망토 상의	Arcanite Cloaked Tunic	아케나이트 망토 상의	Арканитовая туника с плащом
아케나이트 메달	Arcanite Medallion	아케나이트 메달	Арканитовый медальон
아케나이트 몽둥이	Arcanite Club	아케나이트 몽둥이	Арканитовая палица
아케나이트 문양 마법서	Arcanite Patterned Grimoire	아케나이트 문양 마법서	Арканитовый гримуар с узором
아케나이트 문장 방패	Arcanite Heraldic Shield	아케나이트 문장 방패	Арканитовый геральдический щит
아케나이트 민 반지	Arcanite Plain Ring	아케나이트 민 반지	Арканитовое простое кольцо
아케나이트 바스타드 소드	Arcanite Bastard Sword	아케나이트 바스타드 소드	Арканитовый полуторный меч
아케나이트 반곡궁	Arcanite Recurve Bow	아케나이트 반곡궁	Арканитовый рекурсивный лук
아케나이트 반월 도끼	Arcanite Crescent Axe	아케나이트 반월 도끼	Арканитовая секира-полумесяц
아케나이트 버클러	Arcanite Buckler	아케나이트 버클러	Арканитовый баклер
아케나이트 별 모자	Arcanite Star Hat	아케나이트 별 모자	Арканитовая звёздная шляпа
아케나이트 별 오브	Arcanite Star Orb	아케나이트 별 오브	Арканитовая звёздная сфера
아케나이트 별 지팡이	Arcanite Star Staff	아케나이트 별 지팡이	Арканитовый звёздный посох
아케나이트 보석 반지	Arcanite Gem Ring	아케나이트 보석 반지	Арканитовое кольцо с камнем
아케나이트 보조 단검	Arcanite Offhand Dagger	아케나이트 보조 단검	Арканитовый вспомогательный кинжал
아케나이트 보주 완드	Arcanite Orb Wand	아케나이트 보주 완드	Арканитовый жезл со сферой
아케나이트 보주 지팡이	Arcanite Orb Staff	아케나이트 보주 지팡이	Арканитовый посох со сферой
아케나이트 봉인 마법서	Arcanite Sealed Grimoire	아케나이트 봉인 마법서	Арканитовый запечатанный гримуар
아케나이트 봉인 오브	Arcanite Sealed Orb	아케나이트 봉인 오브	Арканитовая запечатанная сфера
아케나이트 부적 목걸이	Arcanite Amulet Necklace	아케나이트 부적 목걸이	Арканитовое ожерелье-амулет
아케나이트 브로드소드	Arcanite Broadsword	아케나이트 브로드소드	Арканитовый палаш
아케나이트 비늘 갑옷	Arcanite Scale Armor	아케나이트 비늘 갑옷	Арканитовый чешуйчатый доспех
아케나이트 뿔 두건	Arcanite Horned Hood	아케나이트 뿔 두건	Арканитовый рогатый капюшон
아케나이트 뿔 투구	Arcanite Horned Helmet	아케나이트 뿔 투구	Арканитовый рогатый шлем
아케나이트 사냥 활	Arcanite Hunting Bow	아케나이트 사냥 활	Арканитовый охотничий лук
아케나이트 사냥꾼 장화	Arcanite Hunter Boots	아케나이트 사냥꾼 장화	Арканитовые сапоги охотника
아케나이트 사제 두건	Arcanite Priest Hood	아케나이트 사제 두건	Арканитовый капюшон жреца
아케나이트 삼지창	Arcanite Trident	아케나이트 삼지창	Арканитовый трезубец
아케나이트 성채 방패	Arcanite Fortress Shield	아케나이트 성채 방패	Арканитовый щит-крепость
아케나이트 손도끼	Arcanite Hand Axe	아케나이트 손도끼	Арканитовый топорик
아케나이트 숏소드	Arcanite Shortsword	아케나이트 숏소드	Короткий арканитовый меч
아케나이트 수염 도끼	Arcanite Bearded Axe	아케나이트 수염 도끼	Арканитовый бородовидный топор
아케나이트 수정 지팡이	Arcanite Crystal Staff	아케나이트 수정 지팡이	Арканитовый кристальный посох
아케나이트 스틸레토	Arcanite Stiletto	아케나이트 스틸레토	Арканитовый стилет
아케나이트 시미터	Arcanite Scimitar	아케나이트 시미터	Арканитовый скимитар
아케나이트 십자 완드	Arcanite Cross Wand	아케나이트 십자 완드	Арканитовый крестообразный жезл
아케나이트 십자창	Arcanite Cross Spear	아케나이트 십자창	Арканитовое крестообразное копьё
아케나이트 쌍두 지팡이	Arcanite Twin-Headed Staff	아케나이트 쌍두 지팡이	Арканитовый двуглавый посох
아케나이트 암살자 두건	Arcanite Assassin Hood	아케나이트 암살자 두건	Арканитовый капюшон убийцы
아케나이트 양날 도끼	Arcanite Double-Bladed Axe	아케나이트 양날 도끼	Арканитовая двулезвийная секира
아케나이트 여행자 장화	Arcanite Traveler Boots	아케나이트 여행자 장화	Арканитовые сапоги путника
아케나이트 연 방패	Arcanite Kite Shield	아케나이트 연 방패	Арканитовый каплевидный щит
아케나이트 예복	Arcanite Ceremonial Robe	아케나이트 예복	Арканитовое церемониальное одеяние
아케나이트 외투	Arcanite Coat	아케나이트 외투	Арканитовое пальто
아케나이트 원뿔 투구	Arcanite Conical Helmet	아케나이트 원뿔 투구	Арканитовый конический шлем
아케나이트 원석	Arcanite Raw Gem	아케나이트 원석	Арканитовый необработанный камень
아케나이트 원석. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Arcanite Raw Gem. Trade material. Can be sold to shops; cannot be used.	아케나이트 원석. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Арканитовый необработанный камень. Торговый материал. Можно продать в магазине, нельзя использовать.
아케나이트 원형 방패	Arcanite Round Shield	아케나이트 원형 방패	Арканитовый круглый щит
아케나이트 육중한 곤봉	Arcanite Heavy Cudgel	아케나이트 육중한 곤봉	Арканитовая тяжёлая дубинка
아케나이트 인장 반지	Arcanite Signet Ring	아케나이트 인장 반지	Арканитовый перстень-печатка
아케나이트 작은 오브	Arcanite Small Orb	아케나이트 작은 오브	Арканитовая малая сфера
아케나이트 장궁	Arcanite Longbow	아케나이트 장궁	Арканитовый длинный лук
아케나이트 장창	Arcanite Long Spear	아케나이트 장창	Арканитовое длинное копьё
아케나이트 재질의 가는 반지. 반지 칸에 끼우는 장신구.	Arcanite Thin Ring. Accessory for a ring slot.	아케나이트 재질의 가는 반지. 반지 칸에 끼우는 장신구.	Арканитовое тонкое кольцо. Аксессуар для ячейки кольца.
아케나이트 재질의 가는 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Arcanite Slim Wand. Wand for magical basic attacks. Mage skills require a staff.	아케나이트 재질의 가는 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Арканитовый тонкий жезл. Жезл для обычных магических атак. Для навыков мага нужен посох.
아케나이트 재질의 가는 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Arcanite Slim Staff. Staff usable with Mage skills.	아케나이트 재질의 가는 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Арканитовый тонкий посох. Посох для навыков мага.
아케나이트 재질의 가면 두건. 머리에 쓰는 방어구.	Arcanite Masked Hood. Head armor.	아케나이트 재질의 가면 두건. 머리에 쓰는 방어구.	Арканитовый капюшон с маской. Защита головы.
아케나이트 재질의 가시 철퇴. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Arcanite Spiked Mace. Armor-piercing blunt weapon. No dedicated class skills.	아케나이트 재질의 가시 철퇴. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Арканитовая шипастая булава. Дробящее оружие с пробитием брони. Без специальных классовых навыков.
아케나이트 재질의 가죽 상의. 몸에 입는 방어구.	Arcanite Leather Tunic. Body armor.	아케나이트 재질의 가죽 상의. 몸에 입는 방어구.	Арканитовая туника с кожаной отделкой. Защита тела.
아케나이트 재질의 가죽 신발. 발에 신는 방어구.	Arcanite Leather Shoes. Foot armor.	아케나이트 재질의 가죽 신발. 발에 신는 방어구.	Арканитовые башмаки с кожаной отделкой. Защита ног.
아케나이트 재질의 가죽 흉갑. 몸에 입는 방어구.	Arcanite Leather Breastplate. Body armor.	아케나이트 재질의 가죽 흉갑. 몸에 입는 방어구.	Арканитовый нагрудник с кожаной отделкой. Защита тела.
아케나이트 재질의 갈고리 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Arcanite Hooked Staff. Staff usable with Mage skills.	아케나이트 재질의 갈고리 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Арканитовый посох с крюком. Посох для навыков мага.
아케나이트 재질의 갈퀴 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Arcanite Rake Staff. Staff usable with Mage skills.	아케나이트 재질의 갈퀴 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Арканитовый посох с зубцами. Посох для навыков мага.
아케나이트 재질의 강철 장화. 발에 신는 방어구.	Arcanite Steel Boots. Foot armor.	아케나이트 재질의 강철 장화. 발에 신는 방어구.	Арканитовые сапоги стального образца. Защита ног.
아케나이트 재질의 강화 장화. 발에 신는 방어구.	Arcanite Reinforced Boots. Foot armor.	아케나이트 재질의 강화 장화. 발에 신는 방어구.	Арканитовые усиленные сапоги. Защита ног.
아케나이트 재질의 강화 흉갑. 몸에 입는 방어구.	Arcanite Reinforced Breastplate. Body armor.	아케나이트 재질의 강화 흉갑. 몸에 입는 방어구.	Арканитовый усиленный нагрудник. Защита тела.
아케나이트 재질의 고대 목걸이. 목걸이 칸에 거는 장신구.	Arcanite Ancient Necklace. Accessory for the necklace slot.	아케나이트 재질의 고대 목걸이. 목걸이 칸에 거는 장신구.	Арканитовое древнее ожерелье. Аксессуар для ячейки ожерелья.
아케나이트 재질의 고리 목걸이. 목걸이 칸에 거는 장신구.	Arcanite Loop Necklace. Accessory for the necklace slot.	아케나이트 재질의 고리 목걸이. 목걸이 칸에 거는 장신구.	Арканитовое ожерелье с кольцом. Аксессуар для ячейки ожерелья.
아케나이트 재질의 고리 반지. 반지 칸에 끼우는 장신구.	Arcanite Loop Ring. Accessory for a ring slot.	아케나이트 재질의 고리 반지. 반지 칸에 끼우는 장신구.	Арканитовое кольцо-петля. Аксессуар для ячейки кольца.
아케나이트 재질의 고리 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Arcanite Ring Staff. Staff usable with Mage skills.	아케나이트 재질의 고리 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Арканитовый посох с кольцом. Посох для навыков мага.
아케나이트 재질의 곡단검. 도적 스킬에 쓸 수 있는 단검.	Arcanite Curved Dagger. Dagger usable with Rogue skills.	아케나이트 재질의 곡단검. 도적 스킬에 쓸 수 있는 단검.	Арканитовый изогнутый кинжал. Кинжал для навыков разбойника.
아케나이트 재질의 곤봉. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Arcanite Cudgel. Armor-piercing blunt weapon. No dedicated class skills.	아케나이트 재질의 곤봉. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Арканитовая дубинка. Дробящее оружие с пробитием брони. Без специальных классовых навыков.
아케나이트 재질의 구슬 목걸이. 목걸이 칸에 거는 장신구.	Arcanite Beaded Necklace. Accessory for the necklace slot.	아케나이트 재질의 구슬 목걸이. 목걸이 칸에 거는 장신구.	Арканитовое ожерелье из бусин. Аксессуар для ячейки ожерелья.
아케나이트 재질의 굽은 고깔모자. 머리에 쓰는 방어구.	Arcanite Bent Pointed Hat. Head armor.	아케나이트 재질의 굽은 고깔모자. 머리에 쓰는 방어구.	Арканитовый загнутый колпак. Защита головы.
아케나이트 재질의 그레이트액스. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Arcanite Greataxe. Heavy melee weapon. No dedicated class skills.	아케나이트 재질의 그레이트액스. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Арканитовая двуручная секира. Тяжёлое оружие ближнего боя. Без специальных классовых навыков.
아케나이트 재질의 글레이브. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Arcanite Glaive. Spear usable with Warrior skills. Attack range: 2.	아케나이트 재질의 글레이브. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Арканитовая глефа. Копьё для навыков воина. Дальность атаки: 2.
아케나이트 재질의 기사 장화. 발에 신는 방어구.	Arcanite Knight Boots. Foot armor.	아케나이트 재질의 기사 장화. 발에 신는 방어구.	Арканитовые рыцарские сапоги. Защита ног.
아케나이트 재질의 기사 투구. 머리에 쓰는 방어구.	Arcanite Knight Helmet. Head armor.	아케나이트 재질의 기사 투구. 머리에 쓰는 방어구.	Арканитовый рыцарский шлем. Защита головы.
아케나이트 재질의 깃털 투구. 머리에 쓰는 방어구.	Arcanite Feathered Helmet. Head armor.	아케나이트 재질의 깃털 투구. 머리에 쓰는 방어구.	Арканитовый шлем с пером. Защита головы.
아케나이트 재질의 꽃 장식 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Arcanite Floral Staff. Staff usable with Mage skills.	아케나이트 재질의 꽃 장식 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Арканитовый посох с цветочным узором. Посох для навыков мага.
아케나이트 재질의 끈 장화. 발에 신는 방어구.	Arcanite Laced Boots. Foot armor.	아케나이트 재질의 끈 장화. 발에 신는 방어구.	Арканитовые сапоги на шнуровке. Защита ног.
아케나이트 재질의 나선 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Arcanite Spiral Wand. Wand for magical basic attacks. Mage skills require a staff.	아케나이트 재질의 나선 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Арканитовый спиральный жезл. Жезл для обычных магических атак. Для навыков мага нужен посох.
아케나이트 재질의 나이프. 도적 스킬에 쓸 수 있는 단검.	Arcanite Knife. Dagger usable with Rogue skills.	아케나이트 재질의 나이프. 도적 스킬에 쓸 수 있는 단검.	Арканитовый нож. Кинжал для навыков разбойника.
아케나이트 재질의 날개 반지. 반지 칸에 끼우는 장신구.	Arcanite Winged Ring. Accessory for a ring slot.	아케나이트 재질의 날개 반지. 반지 칸에 끼우는 장신구.	Арканитовое крылатое кольцо. Аксессуар для ячейки кольца.
아케나이트 재질의 날개 장화. 발에 신는 방어구.	Arcanite Winged Boots. Foot armor.	아케나이트 재질의 날개 장화. 발에 신는 방어구.	Арканитовые крылатые сапоги. Защита ног.
아케나이트 재질의 날개 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Arcanite Winged Staff. Staff usable with Mage skills.	아케나이트 재질의 날개 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Арканитовый крылатый посох. Посох для навыков мага.
아케나이트 재질의 누비옷. 몸에 입는 방어구.	Arcanite Quilted Jacket. Body armor.	아케나이트 재질의 누비옷. 몸에 입는 방어구.	Арканитовая стёганка. Защита тела.
아케나이트 재질의 눈물 목걸이. 목걸이 칸에 거는 장신구.	Arcanite Teardrop Necklace. Accessory for the necklace slot.	아케나이트 재질의 눈물 목걸이. 목걸이 칸에 거는 장신구.	Арканитовое ожерелье-капля. Аксессуар для ячейки ожерелья.
아케나이트 재질의 단궁. 궁수 스킬에 쓸 수 있는 활.	Arcanite Shortbow. Bow usable with Archer skills.	아케나이트 재질의 단궁. 궁수 스킬에 쓸 수 있는 활.	Арканитовый короткий лук. Лук для навыков лучника.
아케나이트 재질의 단창. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Arcanite Short Spear. Spear usable with Warrior skills. Attack range: 2.	아케나이트 재질의 단창. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Арканитовое короткое копьё. Копьё для навыков воина. Дальность атаки: 2.
아케나이트 재질의 달 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Arcanite Moon Staff. Staff usable with Mage skills.	아케나이트 재질의 달 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Арканитовый лунный посох. Посох для навыков мага.
아케나이트 재질의 대마법사 모자. 머리에 쓰는 방어구.	Arcanite Archmage Hat. Head armor.	아케나이트 재질의 대마법사 모자. 머리에 쓰는 방어구.	Арканитовая шляпа архимага. Защита головы.
아케나이트 재질의 두건 투구. 머리에 쓰는 방어구.	Arcanite Hooded Helmet. Head armor.	아케나이트 재질의 두건 투구. 머리에 쓰는 방어구.	Арканитовый шлем с капюшоном. Защита головы.
아케나이트 재질의 롱소드. 전사 스킬에 쓸 수 있는 검.	Arcanite Longsword. Sword usable with Warrior skills.	아케나이트 재질의 롱소드. 전사 스킬에 쓸 수 있는 검.	Арканитовый длинный меч. Меч для навыков воина.
아케나이트 재질의 마법사 모자. 머리에 쓰는 방어구.	Arcanite Wizard Hat. Head armor.	아케나이트 재질의 마법사 모자. 머리에 쓰는 방어구.	Арканитовая шляпа мага. Защита головы.
아케나이트 재질의 만고슈. 도적 스킬에 쓸 수 있는 단검.	Arcanite Main-Gauche. Dagger usable with Rogue skills.	아케나이트 재질의 만고슈. 도적 스킬에 쓸 수 있는 단검.	Арканитовый мэн-гош. Кинжал для навыков разбойника.
아케나이트 재질의 망치 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Arcanite Hammer Staff. Staff usable with Mage skills.	아케나이트 재질의 망치 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Арканитовый посох-молот. Посох для навыков мага.
아케나이트 재질의 망토 두건. 머리에 쓰는 방어구.	Arcanite Cloak Hood. Head armor.	아케나이트 재질의 망토 두건. 머리에 쓰는 방어구.	Арканитовый капюшон плаща. Защита головы.
아케나이트 재질의 망토 상의. 몸에 입는 방어구.	Arcanite Cloaked Tunic. Body armor.	아케나이트 재질의 망토 상의. 몸에 입는 방어구.	Арканитовая туника с плащом. Защита тела.
아케나이트 재질의 메달. 목걸이 칸에 거는 장신구.	Arcanite Medallion. Accessory for the necklace slot.	아케나이트 재질의 메달. 목걸이 칸에 거는 장신구.	Арканитовый медальон. Аксессуар для ячейки ожерелья.
아케나이트 재질의 몽둥이. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Arcanite Club. Armor-piercing blunt weapon. No dedicated class skills.	아케나이트 재질의 몽둥이. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Арканитовая палица. Дробящее оружие с пробитием брони. Без специальных классовых навыков.
아케나이트 재질의 문장 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Arcanite Heraldic Shield. Offhand shield. Can block attacks.	아케나이트 재질의 문장 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Арканитовый геральдический щит. Щит для второй руки. Позволяет блокировать атаки.
아케나이트 재질의 민 반지. 반지 칸에 끼우는 장신구.	Arcanite Plain Ring. Accessory for a ring slot.	아케나이트 재질의 민 반지. 반지 칸에 끼우는 장신구.	Арканитовое простое кольцо. Аксессуар для ячейки кольца.
아케나이트 재질의 바스타드 소드. 전사 스킬에 쓸 수 있는 검.	Arcanite Bastard Sword. Sword usable with Warrior skills.	아케나이트 재질의 바스타드 소드. 전사 스킬에 쓸 수 있는 검.	Арканитовый полуторный меч. Меч для навыков воина.
아케나이트 재질의 반곡궁. 궁수 스킬에 쓸 수 있는 활.	Arcanite Recurve Bow. Bow usable with Archer skills.	아케나이트 재질의 반곡궁. 궁수 스킬에 쓸 수 있는 활.	Арканитовый рекурсивный лук. Лук для навыков лучника.
아케나이트 재질의 반월 도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Arcanite Crescent Axe. Heavy melee weapon. No dedicated class skills.	아케나이트 재질의 반월 도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Арканитовая секира-полумесяц. Тяжёлое оружие ближнего боя. Без специальных классовых навыков.
아케나이트 재질의 버클러. 보조 손에 드는 방패. 공격을 막을 수 있다.	Arcanite Buckler. Offhand shield. Can block attacks.	아케나이트 재질의 버클러. 보조 손에 드는 방패. 공격을 막을 수 있다.	Арканитовый баклер. Щит для второй руки. Позволяет блокировать атаки.
아케나이트 재질의 별 모자. 머리에 쓰는 방어구.	Arcanite Star Hat. Head armor.	아케나이트 재질의 별 모자. 머리에 쓰는 방어구.	Арканитовая звёздная шляпа. Защита головы.
아케나이트 재질의 별 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Arcanite Star Staff. Staff usable with Mage skills.	아케나이트 재질의 별 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Арканитовый звёздный посох. Посох для навыков мага.
아케나이트 재질의 보석 반지. 반지 칸에 끼우는 장신구.	Arcanite Gem Ring. Accessory for a ring slot.	아케나이트 재질의 보석 반지. 반지 칸에 끼우는 장신구.	Арканитовое кольцо с камнем. Аксессуар для ячейки кольца.
아케나이트 재질의 보주 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Arcanite Orb Wand. Wand for magical basic attacks. Mage skills require a staff.	아케나이트 재질의 보주 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Арканитовый жезл со сферой. Жезл для обычных магических атак. Для навыков мага нужен посох.
아케나이트 재질의 보주 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Arcanite Orb Staff. Staff usable with Mage skills.	아케나이트 재질의 보주 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Арканитовый посох со сферой. Посох для навыков мага.
아케나이트 재질의 부적 목걸이. 목걸이 칸에 거는 장신구.	Arcanite Amulet Necklace. Accessory for the necklace slot.	아케나이트 재질의 부적 목걸이. 목걸이 칸에 거는 장신구.	Арканитовое ожерелье-амулет. Аксессуар для ячейки ожерелья.
아케나이트 재질의 브로드소드. 전사 스킬에 쓸 수 있는 검.	Arcanite Broadsword. Sword usable with Warrior skills.	아케나이트 재질의 브로드소드. 전사 스킬에 쓸 수 있는 검.	Арканитовый палаш. Меч для навыков воина.
아케나이트 재질의 비늘 갑옷. 몸에 입는 방어구.	Arcanite Scale Armor. Body armor.	아케나이트 재질의 비늘 갑옷. 몸에 입는 방어구.	Арканитовый чешуйчатый доспех. Защита тела.
아케나이트 재질의 뿔 두건. 머리에 쓰는 방어구.	Arcanite Horned Hood. Head armor.	아케나이트 재질의 뿔 두건. 머리에 쓰는 방어구.	Арканитовый рогатый капюшон. Защита головы.
아케나이트 재질의 뿔 투구. 머리에 쓰는 방어구.	Arcanite Horned Helmet. Head armor.	아케나이트 재질의 뿔 투구. 머리에 쓰는 방어구.	Арканитовый рогатый шлем. Защита головы.
아케나이트 재질의 사냥 활. 궁수 스킬에 쓸 수 있는 활.	Arcanite Hunting Bow. Bow usable with Archer skills.	아케나이트 재질의 사냥 활. 궁수 스킬에 쓸 수 있는 활.	Арканитовый охотничий лук. Лук для навыков лучника.
아케나이트 재질의 사냥꾼 장화. 발에 신는 방어구.	Arcanite Hunter Boots. Foot armor.	아케나이트 재질의 사냥꾼 장화. 발에 신는 방어구.	Арканитовые сапоги охотника. Защита ног.
아케나이트 재질의 사제 두건. 머리에 쓰는 방어구.	Arcanite Priest Hood. Head armor.	아케나이트 재질의 사제 두건. 머리에 쓰는 방어구.	Арканитовый капюшон жреца. Защита головы.
아케나이트 재질의 삼지창. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Arcanite Trident. Spear usable with Warrior skills. Attack range: 2.	아케나이트 재질의 삼지창. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Арканитовый трезубец. Копьё для навыков воина. Дальность атаки: 2.
아케나이트 재질의 성채 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Arcanite Fortress Shield. Offhand shield. Can block attacks.	아케나이트 재질의 성채 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Арканитовый щит-крепость. Щит для второй руки. Позволяет блокировать атаки.
아케나이트 재질의 손도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Arcanite Hand Axe. Heavy melee weapon. No dedicated class skills.	아케나이트 재질의 손도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Арканитовый топорик. Тяжёлое оружие ближнего боя. Без специальных классовых навыков.
아케나이트 재질의 숏소드. 전사 스킬에 쓸 수 있는 검.	Arcanite Shortsword. Sword usable with Warrior skills.	아케나이트 재질의 숏소드. 전사 스킬에 쓸 수 있는 검.	Короткий арканитовый меч. Меч для навыков воина.
아케나이트 재질의 수염 도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Arcanite Bearded Axe. Heavy melee weapon. No dedicated class skills.	아케나이트 재질의 수염 도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Арканитовый бородовидный топор. Тяжёлое оружие ближнего боя. Без специальных классовых навыков.
아케나이트 재질의 수정 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Arcanite Crystal Staff. Staff usable with Mage skills.	아케나이트 재질의 수정 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Арканитовый кристальный посох. Посох для навыков мага.
아케나이트 재질의 스틸레토. 도적 스킬에 쓸 수 있는 단검.	Arcanite Stiletto. Dagger usable with Rogue skills.	아케나이트 재질의 스틸레토. 도적 스킬에 쓸 수 있는 단검.	Арканитовый стилет. Кинжал для навыков разбойника.
아케나이트 재질의 시미터. 전사 스킬에 쓸 수 있는 검.	Arcanite Scimitar. Sword usable with Warrior skills.	아케나이트 재질의 시미터. 전사 스킬에 쓸 수 있는 검.	Арканитовый скимитар. Меч для навыков воина.
아케나이트 재질의 십자 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Arcanite Cross Wand. Wand for magical basic attacks. Mage skills require a staff.	아케나이트 재질의 십자 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Арканитовый крестообразный жезл. Жезл для обычных магических атак. Для навыков мага нужен посох.
아케나이트 재질의 십자창. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Arcanite Cross Spear. Spear usable with Warrior skills. Attack range: 2.	아케나이트 재질의 십자창. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Арканитовое крестообразное копьё. Копьё для навыков воина. Дальность атаки: 2.
아케나이트 재질의 쌍두 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Arcanite Twin-Headed Staff. Staff usable with Mage skills.	아케나이트 재질의 쌍두 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Арканитовый двуглавый посох. Посох для навыков мага.
아케나이트 재질의 암살자 두건. 머리에 쓰는 방어구.	Arcanite Assassin Hood. Head armor.	아케나이트 재질의 암살자 두건. 머리에 쓰는 방어구.	Арканитовый капюшон убийцы. Защита головы.
아케나이트 재질의 양날 도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Arcanite Double-Bladed Axe. Heavy melee weapon. No dedicated class skills.	아케나이트 재질의 양날 도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Арканитовая двулезвийная секира. Тяжёлое оружие ближнего боя. Без специальных классовых навыков.
아케나이트 재질의 여행자 장화. 발에 신는 방어구.	Arcanite Traveler Boots. Foot armor.	아케나이트 재질의 여행자 장화. 발에 신는 방어구.	Арканитовые сапоги путника. Защита ног.
아케나이트 재질의 연 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Arcanite Kite Shield. Offhand shield. Can block attacks.	아케나이트 재질의 연 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Арканитовый каплевидный щит. Щит для второй руки. Позволяет блокировать атаки.
아케나이트 재질의 예복. 몸에 입는 방어구.	Arcanite Ceremonial Robe. Body armor.	아케나이트 재질의 예복. 몸에 입는 방어구.	Арканитовое церемониальное одеяние. Защита тела.
아케나이트 재질의 외투. 몸에 입는 방어구.	Arcanite Coat. Body armor.	아케나이트 재질의 외투. 몸에 입는 방어구.	Арканитовое пальто. Защита тела.
아케나이트 재질의 원뿔 투구. 머리에 쓰는 방어구.	Arcanite Conical Helmet. Head armor.	아케나이트 재질의 원뿔 투구. 머리에 쓰는 방어구.	Арканитовый конический шлем. Защита головы.
아케나이트 재질의 원형 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Arcanite Round Shield. Offhand shield. Can block attacks.	아케나이트 재질의 원형 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Арканитовый круглый щит. Щит для второй руки. Позволяет блокировать атаки.
아케나이트 재질의 육중한 곤봉. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Arcanite Heavy Cudgel. Armor-piercing blunt weapon. No dedicated class skills.	아케나이트 재질의 육중한 곤봉. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Арканитовая тяжёлая дубинка. Дробящее оружие с пробитием брони. Без специальных классовых навыков.
아케나이트 재질의 인장 반지. 반지 칸에 끼우는 장신구.	Arcanite Signet Ring. Accessory for a ring slot.	아케나이트 재질의 인장 반지. 반지 칸에 끼우는 장신구.	Арканитовый перстень-печатка. Аксессуар для ячейки кольца.
아케나이트 재질의 장궁. 궁수 스킬에 쓸 수 있는 활.	Arcanite Longbow. Bow usable with Archer skills.	아케나이트 재질의 장궁. 궁수 스킬에 쓸 수 있는 활.	Арканитовый длинный лук. Лук для навыков лучника.
아케나이트 재질의 장창. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Arcanite Long Spear. Spear usable with Warrior skills. Attack range: 2.	아케나이트 재질의 장창. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Арканитовое длинное копьё. Копьё для навыков воина. Дальность атаки: 2.
아케나이트 재질의 전투 도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Arcanite Battle Axe. Heavy melee weapon. No dedicated class skills.	아케나이트 재질의 전투 도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Арканитовый боевой топор. Тяжёлое оружие ближнего боя. Без специальных классовых навыков.
아케나이트 재질의 전투 망치. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Arcanite War Hammer. Armor-piercing blunt weapon. No dedicated class skills.	아케나이트 재질의 전투 망치. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Арканитовый боевой молот. Дробящее оружие с пробитием брони. Без специальных классовых навыков.
아케나이트 재질의 전투 활. 궁수 스킬에 쓸 수 있는 활.	Arcanite War Bow. Bow usable with Archer skills.	아케나이트 재질의 전투 활. 궁수 스킬에 쓸 수 있는 활.	Арканитовый боевой лук. Лук для навыков лучника.
아케나이트 재질의 정강이 장화. 발에 신는 방어구.	Arcanite Shin Guard Boots. Foot armor.	아케나이트 재질의 정강이 장화. 발에 신는 방어구.	Арканитовые сапоги с поножами. Защита ног.
아케나이트 재질의 조각 반지. 반지 칸에 끼우는 장신구.	Arcanite Carved Ring. Accessory for a ring slot.	아케나이트 재질의 조각 반지. 반지 칸에 끼우는 장신구.	Арканитовое резное кольцо. Аксессуар для ячейки кольца.
아케나이트 재질의 조끼. 몸에 입는 방어구.	Arcanite Vest. Body armor.	아케나이트 재질의 조끼. 몸에 입는 방어구.	Арканитовый жилет. Защита тела.
아케나이트 재질의 중갑. 몸에 입는 방어구.	Arcanite Heavy Armor. Body armor.	아케나이트 재질의 중갑. 몸에 입는 방어구.	Арканитовый тяжёлый доспех. Защита тела.
아케나이트 재질의 중장 장화. 발에 신는 방어구.	Arcanite Heavy Boots. Foot armor.	아케나이트 재질의 중장 장화. 발에 신는 방어구.	Арканитовые тяжёлые сапоги. Защита ног.
아케나이트 재질의 징 박힌 대곤봉. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Arcanite Studded Greatclub. Armor-piercing blunt weapon. No dedicated class skills.	아케나이트 재질의 징 박힌 대곤봉. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Арканитовая большая шипастая палица. Дробящее оружие с пробитием брони. Без специальных классовых навыков.
아케나이트 재질의 창끝 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Arcanite Spearpoint Wand. Wand for magical basic attacks. Mage skills require a staff.	아케나이트 재질의 창끝 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Арканитовый жезл с наконечником копья. Жезл для обычных магических атак. Для навыков мага нужен посох.
아케나이트 재질의 창날 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Arcanite Blade Staff. Staff usable with Mage skills.	아케나이트 재질의 창날 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Арканитовый посох с клинком. Посох для навыков мага.
아케나이트 재질의 챙 넓은 모자. 머리에 쓰는 방어구.	Arcanite Wide-Brimmed Hat. Head armor.	아케나이트 재질의 챙 넓은 모자. 머리에 쓰는 방어구.	Арканитовая широкополая шляпа. Защита головы.
아케나이트 재질의 처형인의 도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Arcanite Executioner Axe. Heavy melee weapon. No dedicated class skills.	아케나이트 재질의 처형인의 도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Арканитовый топор палача. Тяжёлое оружие ближнего боя. Без специальных классовых навыков.
아케나이트 재질의 천 두건. 머리에 쓰는 방어구.	Arcanite Cloth Hood. Head armor.	아케나이트 재질의 천 두건. 머리에 쓰는 방어구.	Арканитовый тканевый капюшон. Защита головы.
아케나이트 재질의 철 신발. 발에 신는 방어구.	Arcanite Iron Shoes. Foot armor.	아케나이트 재질의 철 신발. 발에 신는 방어구.	Арканитовые башмаки железного образца. Защита ног.
아케나이트 재질의 철퇴. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Arcanite Mace. Armor-piercing blunt weapon. No dedicated class skills.	아케나이트 재질의 철퇴. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Арканитовая булава. Дробящее оружие с пробитием брони. Без специальных классовых навыков.
아케나이트 재질의 카람빗. 도적 스킬에 쓸 수 있는 단검.	Arcanite Karambit. Dagger usable with Rogue skills.	아케나이트 재질의 카람빗. 도적 스킬에 쓸 수 있는 단검.	Арканитовый керамбит. Кинжал для навыков разбойника.
아케나이트 재질의 쿠크리. 도적 스킬에 쓸 수 있는 단검.	Arcanite Kukri. Dagger usable with Rogue skills.	아케나이트 재질의 쿠크리. 도적 스킬에 쓸 수 있는 단검.	Арканитовый кукри. Кинжал для навыков разбойника.
아케나이트 재질의 탑 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Arcanite Tower Shield. Offhand shield. Can block attacks.	아케나이트 재질의 탑 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Арканитовый башенный щит. Щит для второй руки. Позволяет блокировать атаки.
아케나이트 재질의 통 투구. 머리에 쓰는 방어구.	Arcanite Great Helm. Head armor.	아케나이트 재질의 통 투구. 머리에 쓰는 방어구.	Арканитовый топфхельм. Защита головы.
아케나이트 재질의 파르티잔. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Arcanite Partisan. Spear usable with Warrior skills. Attack range: 2.	아케나이트 재질의 파르티잔. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Арканитовый протазан. Копьё для навыков воина. Дальность атаки: 2.
아케나이트 재질의 판금 갑옷. 몸에 입는 방어구.	Arcanite Plate Armor. Body armor.	아케나이트 재질의 판금 갑옷. 몸에 입는 방어구.	Арканитовый латный доспех. Защита тела.
아케나이트 재질의 판금 신발. 발에 신는 방어구.	Arcanite Plate Shoes. Foot armor.	아케나이트 재질의 판금 신발. 발에 신는 방어구.	Арканитовые латные башмаки. Защита ног.
아케나이트 재질의 판금 흉갑. 몸에 입는 방어구.	Arcanite Plate Breastplate. Body armor.	아케나이트 재질의 판금 흉갑. 몸에 입는 방어구.	Арканитовый латный нагрудник. Защита тела.
아케나이트 재질의 팔시온. 전사 스킬에 쓸 수 있는 검.	Arcanite Falchion. Sword usable with Warrior skills.	아케나이트 재질의 팔시온. 전사 스킬에 쓸 수 있는 검.	Арканитовый фальшион. Меч для навыков воина.
아케나이트 재질의 펜던트. 목걸이 칸에 거는 장신구.	Arcanite Pendant. Accessory for the necklace slot.	아케나이트 재질의 펜던트. 목걸이 칸에 거는 장신구.	Арканитовый кулон. Аксессуар для ячейки ожерелья.
아케나이트 재질의 할버드. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Arcanite Halberd. Spear usable with Warrior skills. Attack range: 2.	아케나이트 재질의 할버드. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Арканитовая алебарда. Копьё для навыков воина. Дальность атаки: 2.
아케나이트 재질의 합성궁. 궁수 스킬에 쓸 수 있는 활.	Arcanite Composite Bow. Bow usable with Archer skills.	아케나이트 재질의 합성궁. 궁수 스킬에 쓸 수 있는 활.	Арканитовый составной лук. Лук для навыков лучника.
아케나이트 재질의 현자의 모자. 머리에 쓰는 방어구.	Arcanite Sage Hat. Head armor.	아케나이트 재질의 현자의 모자. 머리에 쓰는 방어구.	Арканитовая шляпа мудреца. Защита головы.
아케나이트 재질의 화살촉 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Arcanite Arrowhead Wand. Wand for magical basic attacks. Mage skills require a staff.	아케나이트 재질의 화살촉 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Арканитовый жезл с наконечником стрелы. Жезл для обычных магических атак. Для навыков мага нужен посох.
아케나이트 재질의 횃불 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Arcanite Torch Wand. Wand for magical basic attacks. Mage skills require a staff.	아케나이트 재질의 횃불 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Арканитовый жезл-факел. Жезл для обычных магических атак. Для навыков мага нужен посох.
아케나이트 재질의 히터 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Arcanite Heater Shield. Offhand shield. Can block attacks.	아케나이트 재질의 히터 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Арканитовый треугольный щит. Щит для второй руки. Позволяет блокировать атаки.
아케나이트 전투 도끼	Arcanite Battle Axe	아케나이트 전투 도끼	Арканитовый боевой топор
아케나이트 전투 망치	Arcanite War Hammer	아케나이트 전투 망치	Арканитовый боевой молот
아케나이트 전투 활	Arcanite War Bow	아케나이트 전투 활	Арканитовый боевой лук
아케나이트 정강이 장화	Arcanite Shin Guard Boots	아케나이트 정강이 장화	Арканитовые сапоги с поножами
아케나이트 조각 반지	Arcanite Carved Ring	아케나이트 조각 반지	Арканитовое резное кольцо
아케나이트 조끼	Arcanite Vest	아케나이트 조끼	Арканитовый жилет
아케나이트 주괴	Arcanite Ingot	아케나이트 주괴	Арканитовый слиток
아케나이트 주괴. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Arcanite Ingot. Trade material. Can be sold to shops; cannot be used.	아케나이트 주괴. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Арканитовый слиток. Торговый материал. Можно продать в магазине, нельзя использовать.
아케나이트 중갑	Arcanite Heavy Armor	아케나이트 중갑	Арканитовый тяжёлый доспех
아케나이트 중장 장화	Arcanite Heavy Boots	아케나이트 중장 장화	Арканитовые тяжёлые сапоги
아케나이트 징 박힌 대곤봉	Arcanite Studded Greatclub	아케나이트 징 박힌 대곤봉	Арканитовая большая шипастая палица
아케나이트 창끝 완드	Arcanite Spearpoint Wand	아케나이트 창끝 완드	Арканитовый жезл с наконечником копья
아케나이트 창날 지팡이	Arcanite Blade Staff	아케나이트 창날 지팡이	Арканитовый посох с клинком
아케나이트 챙 넓은 모자	Arcanite Wide-Brimmed Hat	아케나이트 챙 넓은 모자	Арканитовая широкополая шляпа
아케나이트 처형인의 도끼	Arcanite Executioner Axe	아케나이트 처형인의 도끼	Арканитовый топор палача
아케나이트 천 두건	Arcanite Cloth Hood	아케나이트 천 두건	Арканитовый тканевый капюшон
아케나이트 철 신발	Arcanite Iron Shoes	아케나이트 철 신발	Арканитовые башмаки железного образца
아케나이트 철퇴	Arcanite Mace	아케나이트 철퇴	Арканитовая булава
아케나이트 카람빗	Arcanite Karambit	아케나이트 카람빗	Арканитовый керамбит
아케나이트 쿠크리	Arcanite Kukri	아케나이트 쿠크리	Арканитовый кукри
아케나이트 탑 방패	Arcanite Tower Shield	아케나이트 탑 방패	Арканитовый башенный щит
아케나이트 통 투구	Arcanite Great Helm	아케나이트 통 투구	Арканитовый топфхельм
아케나이트 파르티잔	Arcanite Partisan	아케나이트 파르티잔	Арканитовый протазан
아케나이트 판금 갑옷	Arcanite Plate Armor	아케나이트 판금 갑옷	Арканитовый латный доспех
아케나이트 판금 신발	Arcanite Plate Shoes	아케나이트 판금 신발	Арканитовые латные башмаки
아케나이트 판금 흉갑	Arcanite Plate Breastplate	아케나이트 판금 흉갑	Арканитовый латный нагрудник
아케나이트 팔시온	Arcanite Falchion	아케나이트 팔시온	Арканитовый фальшион
아케나이트 펜던트	Arcanite Pendant	아케나이트 펜던트	Арканитовый кулон
아케나이트 할버드	Arcanite Halberd	아케나이트 할버드	Арканитовая алебарда
아케나이트 합성궁	Arcanite Composite Bow	아케나이트 합성궁	Арканитовый составной лук
아케나이트 현자의 모자	Arcanite Sage Hat	아케나이트 현자의 모자	Арканитовая шляпа мудреца
아케나이트 화살촉 완드	Arcanite Arrowhead Wand	아케나이트 화살촉 완드	Арканитовый жезл с наконечником стрелы
아케나이트 활골무	Arcanite Thumb Ring	아케나이트 활골무	Арканитовое кольцо лучника
아케나이트 횃불 완드	Arcanite Torch Wand	아케나이트 횃불 완드	Арканитовый жезл-факел
아케나이트 히터 방패	Arcanite Heater Shield	아케나이트 히터 방패	Арканитовый треугольный щит
얼음에 재운 갈비	Ice-Cured Ribs	얼음에 재운 갈비	Охлаждённые рёбрышки
얼음에 재운 달걀	Ice-Cured Egg	얼음에 재운 달걀	Охлаждённое яйцо
얼음에 재운 닭다리	Ice-Cured Drumstick	얼음에 재운 닭다리	Охлаждённая куриная ножка
얼음에 재운 돼지갈비	Ice-Cured Pork Ribs	얼음에 재운 돼지갈비	Охлаждённые свиные рёбрышки
얼음에 재운 로스트 비프	Ice-Cured Roast Beef	얼음에 재운 로스트 비프	Охлаждённый ростбиф
얼음에 재운 사태살	Ice-Cured Shank Cut	얼음에 재운 사태살	Охлаждённая голяшка
얼음에 재운 스테이크	Ice-Cured Steak	얼음에 재운 스테이크	Охлаждённый стейк
에메랄드 가는 반지	Emerald Thin Ring	에메랄드 가는 반지	Изумрудное тонкое кольцо
에메랄드 가는 완드	Emerald Slim Wand	에메랄드 가는 완드	Изумрудный тонкий жезл
에메랄드 가는 지팡이	Emerald Slim Staff	에메랄드 가는 지팡이	Изумрудный тонкий посох
에메랄드 가면 두건	Emerald Masked Hood	에메랄드 가면 두건	Изумрудный капюшон с маской
에메랄드 가시 장화	Emerald Spiked Boots	에메랄드 가시 장화	Изумрудные шипованные сапоги
에메랄드 가시 철퇴	Emerald Spiked Mace	에메랄드 가시 철퇴	Изумрудная шипастая булава
에메랄드 가죽 상의	Emerald Leather Tunic	에메랄드 가죽 상의	Изумрудная туника с кожаной отделкой
에메랄드 가죽 신발	Emerald Leather Shoes	에메랄드 가죽 신발	Изумрудные башмаки с кожаной отделкой
에메랄드 가죽 흉갑	Emerald Leather Breastplate	에메랄드 가죽 흉갑	Изумрудный нагрудник с кожаной отделкой
에메랄드 갈고리 지팡이	Emerald Hooked Staff	에메랄드 갈고리 지팡이	Изумрудный посох с крюком
에메랄드 갈퀴 지팡이	Emerald Rake Staff	에메랄드 갈퀴 지팡이	Изумрудный посох с зубцами
에메랄드 강화 장화	Emerald Reinforced Boots	에메랄드 강화 장화	Изумрудные усиленные сапоги
에메랄드 결정 오브	Emerald Crystal Orb	에메랄드 결정 오브	Изумрудная кристальная сфера
에메랄드 결정 파편	Emerald Crystal Shard	에메랄드 결정 파편	Изумрудный осколок кристалла
에메랄드 결정 파편. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Emerald Crystal Shard. Trade material. Can be sold to shops; cannot be used.	에메랄드 결정 파편. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Изумрудный осколок кристалла. Торговый материал. Можно продать в магазине, нельзя использовать.
에메랄드 고대 마법서	Emerald Ancient Grimoire	에메랄드 고대 마법서	Изумрудный древний гримуар
에메랄드 고대 목걸이	Emerald Ancient Necklace	에메랄드 고대 목걸이	Изумрудное древнее ожерелье
에메랄드 고리 목걸이	Emerald Loop Necklace	에메랄드 고리 목걸이	Изумрудное ожерелье с кольцом
에메랄드 고리 반지	Emerald Loop Ring	에메랄드 고리 반지	Изумрудное кольцо-петля
에메랄드 고리 오브	Emerald Ringed Orb	에메랄드 고리 오브	Изумрудная сфера с кольцом
에메랄드 고리 지팡이	Emerald Ring Staff	에메랄드 고리 지팡이	Изумрудный посох с кольцом
에메랄드 곤봉	Emerald Cudgel	에메랄드 곤봉	Изумрудная дубинка
에메랄드 광석	Emerald Ore	에메랄드 광석	Изумрудная руда
에메랄드 광석 덩어리	Emerald Ore Chunk	에메랄드 광석 덩어리	Кусок изумрудной руды
에메랄드 광석 덩어리. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Emerald Ore Chunk. Trade material. Can be sold to shops; cannot be used.	에메랄드 광석 덩어리. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Кусок изумрудной руды. Торговый материал. Можно продать в магазине, нельзя использовать.
에메랄드 광석 조각	Emerald Ore Fragment	에메랄드 광석 조각	Обломок изумрудной руды
에메랄드 광석 조각. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Emerald Ore Fragment. Trade material. Can be sold to shops; cannot be used.	에메랄드 광석 조각. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Обломок изумрудной руды. Торговый материал. Можно продать в магазине, нельзя использовать.
에메랄드 광석. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Emerald Ore. Trade material. Can be sold to shops; cannot be used.	에메랄드 광석. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Изумрудная руда. Торговый материал. Можно продать в магазине, нельзя использовать.
에메랄드 구슬 목걸이	Emerald Beaded Necklace	에메랄드 구슬 목걸이	Изумрудное ожерелье из бусин
에메랄드 굽은 고깔모자	Emerald Bent Pointed Hat	에메랄드 굽은 고깔모자	Изумрудный загнутый колпак
에메랄드 그레이트소드	Emerald Greatsword	에메랄드 그레이트소드	Изумрудный двуручный меч
에메랄드 그레이트액스	Emerald Greataxe	에메랄드 그레이트액스	Изумрудная двуручная секира
에메랄드 글레이브	Emerald Glaive	에메랄드 글레이브	Изумрудная глефа
에메랄드 금박 마법서	Emerald Gilded Grimoire	에메랄드 금박 마법서	Изумрудный гримуар с позолотой
에메랄드 기사 갑옷	Emerald Knight Armor	에메랄드 기사 갑옷	Изумрудные рыцарские доспехи
에메랄드 기사 장화	Emerald Knight Boots	에메랄드 기사 장화	Изумрудные рыцарские сапоги
에메랄드 기사 투구	Emerald Knight Helmet	에메랄드 기사 투구	Изумрудный рыцарский шлем
에메랄드 깃털 투구	Emerald Feathered Helmet	에메랄드 깃털 투구	Изумрудный шлем с пером
에메랄드 꽃 장식 지팡이	Emerald Floral Staff	에메랄드 꽃 장식 지팡이	Изумрудный посох с цветочным узором
에메랄드 끈 장화	Emerald Laced Boots	에메랄드 끈 장화	Изумрудные сапоги на шнуровке
에메랄드 나선 완드	Emerald Spiral Wand	에메랄드 나선 완드	Изумрудный спиральный жезл
에메랄드 나이프	Emerald Knife	에메랄드 나이프	Изумрудный нож
에메랄드 날개 반지	Emerald Winged Ring	에메랄드 날개 반지	Изумрудное крылатое кольцо
에메랄드 날개 오브	Emerald Winged Orb	에메랄드 날개 오브	Изумрудная крылатая сфера
에메랄드 날개 장화	Emerald Winged Boots	에메랄드 날개 장화	Изумрудные крылатые сапоги
에메랄드 날개 지팡이	Emerald Winged Staff	에메랄드 날개 지팡이	Изумрудный крылатый посох
에메랄드 낡은 마법서	Emerald Worn Grimoire	에메랄드 낡은 마법서	Изумрудный потрёпанный гримуар
에메랄드 누비옷	Emerald Quilted Jacket	에메랄드 누비옷	Изумрудная стёганка
에메랄드 눈물 목걸이	Emerald Teardrop Necklace	에메랄드 눈물 목걸이	Изумрудное ожерелье-капля
에메랄드 단궁	Emerald Shortbow	에메랄드 단궁	Изумрудный короткий лук
에메랄드 단창	Emerald Short Spear	에메랄드 단창	Изумрудное короткое копьё
에메랄드 달 지팡이	Emerald Moon Staff	에메랄드 달 지팡이	Изумрудный лунный посох
에메랄드 대궁	Emerald Greatbow	에메랄드 대궁	Изумрудный большой лук
에메랄드 대마법사 모자	Emerald Archmage Hat	에메랄드 대마법사 모자	Изумрудная шляпа архимага
에메랄드 두건 투구	Emerald Hooded Helmet	에메랄드 두건 투구	Изумрудный шлем с капюшоном
에메랄드 두꺼운 마법서	Emerald Thick Grimoire	에메랄드 두꺼운 마법서	Изумрудный толстый гримуар
에메랄드 두꺼운 주괴	Emerald Thick Ingot	에메랄드 두꺼운 주괴	Изумрудный толстый слиток
에메랄드 두꺼운 주괴. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Emerald Thick Ingot. Trade material. Can be sold to shops; cannot be used.	에메랄드 두꺼운 주괴. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Изумрудный толстый слиток. Торговый материал. Можно продать в магазине, нельзя использовать.
에메랄드 롱소드	Emerald Longsword	에메랄드 롱소드	Изумрудный длинный меч
에메랄드 룬 마법서	Emerald Runic Grimoire	에메랄드 룬 마법서	Изумрудный рунический гримуар
에메랄드 마력 오브	Emerald Mana Orb	에메랄드 마력 오브	Изумрудная сфера маны
에메랄드 마법사 모자	Emerald Wizard Hat	에메랄드 마법사 모자	Изумрудная шляпа мага
에메랄드 만고슈	Emerald Main-Gauche	에메랄드 만고슈	Изумрудный мэн-гош
에메랄드 망치 지팡이	Emerald Hammer Staff	에메랄드 망치 지팡이	Изумрудный посох-молот
에메랄드 망토 두건	Emerald Cloak Hood	에메랄드 망토 두건	Изумрудный капюшон плаща
에메랄드 망토 상의	Emerald Cloaked Tunic	에메랄드 망토 상의	Изумрудная туника с плащом
에메랄드 메달	Emerald Medallion	에메랄드 메달	Изумрудный медальон
에메랄드 몽둥이	Emerald Club	에메랄드 몽둥이	Изумрудная палица
에메랄드 문양 마법서	Emerald Patterned Grimoire	에메랄드 문양 마법서	Изумрудный гримуар с узором
에메랄드 문장 방패	Emerald Heraldic Shield	에메랄드 문장 방패	Изумрудный геральдический щит
에메랄드 민 반지	Emerald Plain Ring	에메랄드 민 반지	Изумрудное простое кольцо
에메랄드 박쥐 날개 지팡이	Emerald Batwing Staff	에메랄드 박쥐 날개 지팡이	Изумрудный посох с крыльями летучей мыши
에메랄드 반곡궁	Emerald Recurve Bow	에메랄드 반곡궁	Изумрудный рекурсивный лук
에메랄드 반월 도끼	Emerald Crescent Axe	에메랄드 반월 도끼	Изумрудная секира-полумесяц
에메랄드 버클러	Emerald Buckler	에메랄드 버클러	Изумрудный баклер
에메랄드 별 모자	Emerald Star Hat	에메랄드 별 모자	Изумрудная звёздная шляпа
에메랄드 별 오브	Emerald Star Orb	에메랄드 별 오브	Изумрудная звёздная сфера
에메랄드 별 지팡이	Emerald Star Staff	에메랄드 별 지팡이	Изумрудный звёздный посох
에메랄드 볏 투구	Emerald Crested Helmet	에메랄드 볏 투구	Изумрудный шлем с гребнем
에메랄드 보석 반지	Emerald Gem Ring	에메랄드 보석 반지	Изумрудное кольцо с камнем
에메랄드 보조 단검	Emerald Offhand Dagger	에메랄드 보조 단검	Изумрудный вспомогательный кинжал
에메랄드 보주 완드	Emerald Orb Wand	에메랄드 보주 완드	Изумрудный жезл со сферой
에메랄드 보주 지팡이	Emerald Orb Staff	에메랄드 보주 지팡이	Изумрудный посох со сферой
에메랄드 봉인 마법서	Emerald Sealed Grimoire	에메랄드 봉인 마법서	Изумрудный запечатанный гримуар
에메랄드 봉인 오브	Emerald Sealed Orb	에메랄드 봉인 오브	Изумрудная запечатанная сфера
에메랄드 부적 목걸이	Emerald Amulet Necklace	에메랄드 부적 목걸이	Изумрудное ожерелье-амулет
에메랄드 브로드소드	Emerald Broadsword	에메랄드 브로드소드	Изумрудный палаш
에메랄드 비늘 갑옷	Emerald Scale Armor	에메랄드 비늘 갑옷	Изумрудный чешуйчатый доспех
에메랄드 뿔 두건	Emerald Horned Hood	에메랄드 뿔 두건	Изумрудный рогатый капюшон
에메랄드 사냥 활	Emerald Hunting Bow	에메랄드 사냥 활	Изумрудный охотничий лук
에메랄드 사냥꾼 장화	Emerald Hunter Boots	에메랄드 사냥꾼 장화	Изумрудные сапоги охотника
에메랄드 사제 두건	Emerald Priest Hood	에메랄드 사제 두건	Изумрудный капюшон жреца
에메랄드 삼지창	Emerald Trident	에메랄드 삼지창	Изумрудный трезубец
에메랄드 성채 방패	Emerald Fortress Shield	에메랄드 성채 방패	Изумрудный щит-крепость
에메랄드 손도끼	Emerald Hand Axe	에메랄드 손도끼	Изумрудный топорик
에메랄드 숏소드	Emerald Shortsword	에메랄드 숏소드	Короткий изумрудный меч
에메랄드 수염 도끼	Emerald Bearded Axe	에메랄드 수염 도끼	Изумрудный бородовидный топор
에메랄드 스틸레토	Emerald Stiletto	에메랄드 스틸레토	Изумрудный стилет
에메랄드 시미터	Emerald Scimitar	에메랄드 시미터	Изумрудный скимитар
에메랄드 십자 완드	Emerald Cross Wand	에메랄드 십자 완드	Изумрудный крестообразный жезл
에메랄드 십자창	Emerald Cross Spear	에메랄드 십자창	Изумрудное крестообразное копьё
에메랄드 쌍두 지팡이	Emerald Twin-Headed Staff	에메랄드 쌍두 지팡이	Изумрудный двуглавый посох
에메랄드 암살자 두건	Emerald Assassin Hood	에메랄드 암살자 두건	Изумрудный капюшон убийцы
에메랄드 양날 도끼	Emerald Double-Bladed Axe	에메랄드 양날 도끼	Изумрудная двулезвийная секира
에메랄드 여행자 장화	Emerald Traveler Boots	에메랄드 여행자 장화	Изумрудные сапоги путника
에메랄드 연 방패	Emerald Kite Shield	에메랄드 연 방패	Изумрудный каплевидный щит
에메랄드 예복	Emerald Ceremonial Robe	에메랄드 예복	Изумрудное церемониальное одеяние
에메랄드 외투	Emerald Coat	에메랄드 외투	Изумрудное пальто
에메랄드 원뿔 투구	Emerald Conical Helmet	에메랄드 원뿔 투구	Изумрудный конический шлем
에메랄드 원석	Emerald Raw Gem	에메랄드 원석	Изумрудный необработанный камень
에메랄드 원석. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Emerald Raw Gem. Trade material. Can be sold to shops; cannot be used.	에메랄드 원석. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Изумрудный необработанный камень. Торговый материал. Можно продать в магазине, нельзя использовать.
에메랄드 원형 방패	Emerald Round Shield	에메랄드 원형 방패	Изумрудный круглый щит
에메랄드 육중한 곤봉	Emerald Heavy Cudgel	에메랄드 육중한 곤봉	Изумрудная тяжёлая дубинка
에메랄드 의식용 단검	Emerald Ritual Dagger	에메랄드 의식용 단검	Изумрудный ритуальный кинжал
에메랄드 인장 반지	Emerald Signet Ring	에메랄드 인장 반지	Изумрудный перстень-печатка
에메랄드 작은 오브	Emerald Small Orb	에메랄드 작은 오브	Изумрудная малая сфера
에메랄드 장궁	Emerald Longbow	에메랄드 장궁	Изумрудный длинный лук
에메랄드 장창	Emerald Long Spear	에메랄드 장창	Изумрудное длинное копьё
에메랄드 재질의 가는 반지. 반지 칸에 끼우는 장신구.	Emerald Thin Ring. Accessory for a ring slot.	에메랄드 재질의 가는 반지. 반지 칸에 끼우는 장신구.	Изумрудное тонкое кольцо. Аксессуар для ячейки кольца.
에메랄드 재질의 가는 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Emerald Slim Wand. Wand for magical basic attacks. Mage skills require a staff.	에메랄드 재질의 가는 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Изумрудный тонкий жезл. Жезл для обычных магических атак. Для навыков мага нужен посох.
에메랄드 재질의 가는 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Emerald Slim Staff. Staff usable with Mage skills.	에메랄드 재질의 가는 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Изумрудный тонкий посох. Посох для навыков мага.
에메랄드 재질의 가면 두건. 머리에 쓰는 방어구.	Emerald Masked Hood. Head armor.	에메랄드 재질의 가면 두건. 머리에 쓰는 방어구.	Изумрудный капюшон с маской. Защита головы.
에메랄드 재질의 가시 장화. 발에 신는 방어구.	Emerald Spiked Boots. Foot armor.	에메랄드 재질의 가시 장화. 발에 신는 방어구.	Изумрудные шипованные сапоги. Защита ног.
에메랄드 재질의 가시 철퇴. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Emerald Spiked Mace. Armor-piercing blunt weapon. No dedicated class skills.	에메랄드 재질의 가시 철퇴. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Изумрудная шипастая булава. Дробящее оружие с пробитием брони. Без специальных классовых навыков.
에메랄드 재질의 가죽 상의. 몸에 입는 방어구.	Emerald Leather Tunic. Body armor.	에메랄드 재질의 가죽 상의. 몸에 입는 방어구.	Изумрудная туника с кожаной отделкой. Защита тела.
에메랄드 재질의 가죽 신발. 발에 신는 방어구.	Emerald Leather Shoes. Foot armor.	에메랄드 재질의 가죽 신발. 발에 신는 방어구.	Изумрудные башмаки с кожаной отделкой. Защита ног.
에메랄드 재질의 가죽 흉갑. 몸에 입는 방어구.	Emerald Leather Breastplate. Body armor.	에메랄드 재질의 가죽 흉갑. 몸에 입는 방어구.	Изумрудный нагрудник с кожаной отделкой. Защита тела.
에메랄드 재질의 갈고리 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Emerald Hooked Staff. Staff usable with Mage skills.	에메랄드 재질의 갈고리 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Изумрудный посох с крюком. Посох для навыков мага.
에메랄드 재질의 갈퀴 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Emerald Rake Staff. Staff usable with Mage skills.	에메랄드 재질의 갈퀴 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Изумрудный посох с зубцами. Посох для навыков мага.
에메랄드 재질의 강화 장화. 발에 신는 방어구.	Emerald Reinforced Boots. Foot armor.	에메랄드 재질의 강화 장화. 발에 신는 방어구.	Изумрудные усиленные сапоги. Защита ног.
에메랄드 재질의 고대 목걸이. 목걸이 칸에 거는 장신구.	Emerald Ancient Necklace. Accessory for the necklace slot.	에메랄드 재질의 고대 목걸이. 목걸이 칸에 거는 장신구.	Изумрудное древнее ожерелье. Аксессуар для ячейки ожерелья.
에메랄드 재질의 고리 목걸이. 목걸이 칸에 거는 장신구.	Emerald Loop Necklace. Accessory for the necklace slot.	에메랄드 재질의 고리 목걸이. 목걸이 칸에 거는 장신구.	Изумрудное ожерелье с кольцом. Аксессуар для ячейки ожерелья.
에메랄드 재질의 고리 반지. 반지 칸에 끼우는 장신구.	Emerald Loop Ring. Accessory for a ring slot.	에메랄드 재질의 고리 반지. 반지 칸에 끼우는 장신구.	Изумрудное кольцо-петля. Аксессуар для ячейки кольца.
에메랄드 재질의 고리 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Emerald Ring Staff. Staff usable with Mage skills.	에메랄드 재질의 고리 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Изумрудный посох с кольцом. Посох для навыков мага.
에메랄드 재질의 곤봉. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Emerald Cudgel. Armor-piercing blunt weapon. No dedicated class skills.	에메랄드 재질의 곤봉. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Изумрудная дубинка. Дробящее оружие с пробитием брони. Без специальных классовых навыков.
에메랄드 재질의 구슬 목걸이. 목걸이 칸에 거는 장신구.	Emerald Beaded Necklace. Accessory for the necklace slot.	에메랄드 재질의 구슬 목걸이. 목걸이 칸에 거는 장신구.	Изумрудное ожерелье из бусин. Аксессуар для ячейки ожерелья.
에메랄드 재질의 굽은 고깔모자. 머리에 쓰는 방어구.	Emerald Bent Pointed Hat. Head armor.	에메랄드 재질의 굽은 고깔모자. 머리에 쓰는 방어구.	Изумрудный загнутый колпак. Защита головы.
에메랄드 재질의 그레이트소드. 전사 스킬에 쓸 수 있는 검.	Emerald Greatsword. Sword usable with Warrior skills.	에메랄드 재질의 그레이트소드. 전사 스킬에 쓸 수 있는 검.	Изумрудный двуручный меч. Меч для навыков воина.
에메랄드 재질의 그레이트액스. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Emerald Greataxe. Heavy melee weapon. No dedicated class skills.	에메랄드 재질의 그레이트액스. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Изумрудная двуручная секира. Тяжёлое оружие ближнего боя. Без специальных классовых навыков.
에메랄드 재질의 글레이브. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Emerald Glaive. Spear usable with Warrior skills. Attack range: 2.	에메랄드 재질의 글레이브. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Изумрудная глефа. Копьё для навыков воина. Дальность атаки: 2.
에메랄드 재질의 기사 갑옷. 몸에 입는 방어구.	Emerald Knight Armor. Body armor.	에메랄드 재질의 기사 갑옷. 몸에 입는 방어구.	Изумрудные рыцарские доспехи. Защита тела.
에메랄드 재질의 기사 장화. 발에 신는 방어구.	Emerald Knight Boots. Foot armor.	에메랄드 재질의 기사 장화. 발에 신는 방어구.	Изумрудные рыцарские сапоги. Защита ног.
에메랄드 재질의 기사 투구. 머리에 쓰는 방어구.	Emerald Knight Helmet. Head armor.	에메랄드 재질의 기사 투구. 머리에 쓰는 방어구.	Изумрудный рыцарский шлем. Защита головы.
에메랄드 재질의 깃털 투구. 머리에 쓰는 방어구.	Emerald Feathered Helmet. Head armor.	에메랄드 재질의 깃털 투구. 머리에 쓰는 방어구.	Изумрудный шлем с пером. Защита головы.
에메랄드 재질의 꽃 장식 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Emerald Floral Staff. Staff usable with Mage skills.	에메랄드 재질의 꽃 장식 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Изумрудный посох с цветочным узором. Посох для навыков мага.
에메랄드 재질의 끈 장화. 발에 신는 방어구.	Emerald Laced Boots. Foot armor.	에메랄드 재질의 끈 장화. 발에 신는 방어구.	Изумрудные сапоги на шнуровке. Защита ног.
에메랄드 재질의 나선 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Emerald Spiral Wand. Wand for magical basic attacks. Mage skills require a staff.	에메랄드 재질의 나선 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Изумрудный спиральный жезл. Жезл для обычных магических атак. Для навыков мага нужен посох.
에메랄드 재질의 나이프. 도적 스킬에 쓸 수 있는 단검.	Emerald Knife. Dagger usable with Rogue skills.	에메랄드 재질의 나이프. 도적 스킬에 쓸 수 있는 단검.	Изумрудный нож. Кинжал для навыков разбойника.
에메랄드 재질의 날개 반지. 반지 칸에 끼우는 장신구.	Emerald Winged Ring. Accessory for a ring slot.	에메랄드 재질의 날개 반지. 반지 칸에 끼우는 장신구.	Изумрудное крылатое кольцо. Аксессуар для ячейки кольца.
에메랄드 재질의 날개 장화. 발에 신는 방어구.	Emerald Winged Boots. Foot armor.	에메랄드 재질의 날개 장화. 발에 신는 방어구.	Изумрудные крылатые сапоги. Защита ног.
에메랄드 재질의 날개 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Emerald Winged Staff. Staff usable with Mage skills.	에메랄드 재질의 날개 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Изумрудный крылатый посох. Посох для навыков мага.
에메랄드 재질의 누비옷. 몸에 입는 방어구.	Emerald Quilted Jacket. Body armor.	에메랄드 재질의 누비옷. 몸에 입는 방어구.	Изумрудная стёганка. Защита тела.
에메랄드 재질의 눈물 목걸이. 목걸이 칸에 거는 장신구.	Emerald Teardrop Necklace. Accessory for the necklace slot.	에메랄드 재질의 눈물 목걸이. 목걸이 칸에 거는 장신구.	Изумрудное ожерелье-капля. Аксессуар для ячейки ожерелья.
에메랄드 재질의 단궁. 궁수 스킬에 쓸 수 있는 활.	Emerald Shortbow. Bow usable with Archer skills.	에메랄드 재질의 단궁. 궁수 스킬에 쓸 수 있는 활.	Изумрудный короткий лук. Лук для навыков лучника.
에메랄드 재질의 단창. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Emerald Short Spear. Spear usable with Warrior skills. Attack range: 2.	에메랄드 재질의 단창. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Изумрудное короткое копьё. Копьё для навыков воина. Дальность атаки: 2.
에메랄드 재질의 달 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Emerald Moon Staff. Staff usable with Mage skills.	에메랄드 재질의 달 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Изумрудный лунный посох. Посох для навыков мага.
에메랄드 재질의 대궁. 궁수 스킬에 쓸 수 있는 활.	Emerald Greatbow. Bow usable with Archer skills.	에메랄드 재질의 대궁. 궁수 스킬에 쓸 수 있는 활.	Изумрудный большой лук. Лук для навыков лучника.
에메랄드 재질의 대마법사 모자. 머리에 쓰는 방어구.	Emerald Archmage Hat. Head armor.	에메랄드 재질의 대마법사 모자. 머리에 쓰는 방어구.	Изумрудная шляпа архимага. Защита головы.
에메랄드 재질의 두건 투구. 머리에 쓰는 방어구.	Emerald Hooded Helmet. Head armor.	에메랄드 재질의 두건 투구. 머리에 쓰는 방어구.	Изумрудный шлем с капюшоном. Защита головы.
에메랄드 재질의 롱소드. 전사 스킬에 쓸 수 있는 검.	Emerald Longsword. Sword usable with Warrior skills.	에메랄드 재질의 롱소드. 전사 스킬에 쓸 수 있는 검.	Изумрудный длинный меч. Меч для навыков воина.
에메랄드 재질의 마법사 모자. 머리에 쓰는 방어구.	Emerald Wizard Hat. Head armor.	에메랄드 재질의 마법사 모자. 머리에 쓰는 방어구.	Изумрудная шляпа мага. Защита головы.
에메랄드 재질의 만고슈. 도적 스킬에 쓸 수 있는 단검.	Emerald Main-Gauche. Dagger usable with Rogue skills.	에메랄드 재질의 만고슈. 도적 스킬에 쓸 수 있는 단검.	Изумрудный мэн-гош. Кинжал для навыков разбойника.
에메랄드 재질의 망치 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Emerald Hammer Staff. Staff usable with Mage skills.	에메랄드 재질의 망치 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Изумрудный посох-молот. Посох для навыков мага.
에메랄드 재질의 망토 두건. 머리에 쓰는 방어구.	Emerald Cloak Hood. Head armor.	에메랄드 재질의 망토 두건. 머리에 쓰는 방어구.	Изумрудный капюшон плаща. Защита головы.
에메랄드 재질의 망토 상의. 몸에 입는 방어구.	Emerald Cloaked Tunic. Body armor.	에메랄드 재질의 망토 상의. 몸에 입는 방어구.	Изумрудная туника с плащом. Защита тела.
에메랄드 재질의 메달. 목걸이 칸에 거는 장신구.	Emerald Medallion. Accessory for the necklace slot.	에메랄드 재질의 메달. 목걸이 칸에 거는 장신구.	Изумрудный медальон. Аксессуар для ячейки ожерелья.
에메랄드 재질의 몽둥이. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Emerald Club. Armor-piercing blunt weapon. No dedicated class skills.	에메랄드 재질의 몽둥이. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Изумрудная палица. Дробящее оружие с пробитием брони. Без специальных классовых навыков.
에메랄드 재질의 문장 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Emerald Heraldic Shield. Offhand shield. Can block attacks.	에메랄드 재질의 문장 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Изумрудный геральдический щит. Щит для второй руки. Позволяет блокировать атаки.
에메랄드 재질의 민 반지. 반지 칸에 끼우는 장신구.	Emerald Plain Ring. Accessory for a ring slot.	에메랄드 재질의 민 반지. 반지 칸에 끼우는 장신구.	Изумрудное простое кольцо. Аксессуар для ячейки кольца.
에메랄드 재질의 박쥐 날개 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Emerald Batwing Staff. Staff usable with Mage skills.	에메랄드 재질의 박쥐 날개 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Изумрудный посох с крыльями летучей мыши. Посох для навыков мага.
에메랄드 재질의 반곡궁. 궁수 스킬에 쓸 수 있는 활.	Emerald Recurve Bow. Bow usable with Archer skills.	에메랄드 재질의 반곡궁. 궁수 스킬에 쓸 수 있는 활.	Изумрудный рекурсивный лук. Лук для навыков лучника.
에메랄드 재질의 반월 도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Emerald Crescent Axe. Heavy melee weapon. No dedicated class skills.	에메랄드 재질의 반월 도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Изумрудная секира-полумесяц. Тяжёлое оружие ближнего боя. Без специальных классовых навыков.
에메랄드 재질의 버클러. 보조 손에 드는 방패. 공격을 막을 수 있다.	Emerald Buckler. Offhand shield. Can block attacks.	에메랄드 재질의 버클러. 보조 손에 드는 방패. 공격을 막을 수 있다.	Изумрудный баклер. Щит для второй руки. Позволяет блокировать атаки.
에메랄드 재질의 별 모자. 머리에 쓰는 방어구.	Emerald Star Hat. Head armor.	에메랄드 재질의 별 모자. 머리에 쓰는 방어구.	Изумрудная звёздная шляпа. Защита головы.
에메랄드 재질의 별 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Emerald Star Staff. Staff usable with Mage skills.	에메랄드 재질의 별 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Изумрудный звёздный посох. Посох для навыков мага.
에메랄드 재질의 볏 투구. 머리에 쓰는 방어구.	Emerald Crested Helmet. Head armor.	에메랄드 재질의 볏 투구. 머리에 쓰는 방어구.	Изумрудный шлем с гребнем. Защита головы.
에메랄드 재질의 보석 반지. 반지 칸에 끼우는 장신구.	Emerald Gem Ring. Accessory for a ring slot.	에메랄드 재질의 보석 반지. 반지 칸에 끼우는 장신구.	Изумрудное кольцо с камнем. Аксессуар для ячейки кольца.
에메랄드 재질의 보주 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Emerald Orb Wand. Wand for magical basic attacks. Mage skills require a staff.	에메랄드 재질의 보주 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Изумрудный жезл со сферой. Жезл для обычных магических атак. Для навыков мага нужен посох.
에메랄드 재질의 보주 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Emerald Orb Staff. Staff usable with Mage skills.	에메랄드 재질의 보주 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Изумрудный посох со сферой. Посох для навыков мага.
에메랄드 재질의 부적 목걸이. 목걸이 칸에 거는 장신구.	Emerald Amulet Necklace. Accessory for the necklace slot.	에메랄드 재질의 부적 목걸이. 목걸이 칸에 거는 장신구.	Изумрудное ожерелье-амулет. Аксессуар для ячейки ожерелья.
에메랄드 재질의 브로드소드. 전사 스킬에 쓸 수 있는 검.	Emerald Broadsword. Sword usable with Warrior skills.	에메랄드 재질의 브로드소드. 전사 스킬에 쓸 수 있는 검.	Изумрудный палаш. Меч для навыков воина.
에메랄드 재질의 비늘 갑옷. 몸에 입는 방어구.	Emerald Scale Armor. Body armor.	에메랄드 재질의 비늘 갑옷. 몸에 입는 방어구.	Изумрудный чешуйчатый доспех. Защита тела.
에메랄드 재질의 뿔 두건. 머리에 쓰는 방어구.	Emerald Horned Hood. Head armor.	에메랄드 재질의 뿔 두건. 머리에 쓰는 방어구.	Изумрудный рогатый капюшон. Защита головы.
에메랄드 재질의 사냥 활. 궁수 스킬에 쓸 수 있는 활.	Emerald Hunting Bow. Bow usable with Archer skills.	에메랄드 재질의 사냥 활. 궁수 스킬에 쓸 수 있는 활.	Изумрудный охотничий лук. Лук для навыков лучника.
에메랄드 재질의 사냥꾼 장화. 발에 신는 방어구.	Emerald Hunter Boots. Foot armor.	에메랄드 재질의 사냥꾼 장화. 발에 신는 방어구.	Изумрудные сапоги охотника. Защита ног.
에메랄드 재질의 사제 두건. 머리에 쓰는 방어구.	Emerald Priest Hood. Head armor.	에메랄드 재질의 사제 두건. 머리에 쓰는 방어구.	Изумрудный капюшон жреца. Защита головы.
에메랄드 재질의 삼지창. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Emerald Trident. Spear usable with Warrior skills. Attack range: 2.	에메랄드 재질의 삼지창. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Изумрудный трезубец. Копьё для навыков воина. Дальность атаки: 2.
에메랄드 재질의 성채 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Emerald Fortress Shield. Offhand shield. Can block attacks.	에메랄드 재질의 성채 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Изумрудный щит-крепость. Щит для второй руки. Позволяет блокировать атаки.
에메랄드 재질의 손도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Emerald Hand Axe. Heavy melee weapon. No dedicated class skills.	에메랄드 재질의 손도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Изумрудный топорик. Тяжёлое оружие ближнего боя. Без специальных классовых навыков.
에메랄드 재질의 숏소드. 전사 스킬에 쓸 수 있는 검.	Emerald Shortsword. Sword usable with Warrior skills.	에메랄드 재질의 숏소드. 전사 스킬에 쓸 수 있는 검.	Короткий изумрудный меч. Меч для навыков воина.
에메랄드 재질의 수염 도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Emerald Bearded Axe. Heavy melee weapon. No dedicated class skills.	에메랄드 재질의 수염 도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Изумрудный бородовидный топор. Тяжёлое оружие ближнего боя. Без специальных классовых навыков.
에메랄드 재질의 스틸레토. 도적 스킬에 쓸 수 있는 단검.	Emerald Stiletto. Dagger usable with Rogue skills.	에메랄드 재질의 스틸레토. 도적 스킬에 쓸 수 있는 단검.	Изумрудный стилет. Кинжал для навыков разбойника.
에메랄드 재질의 시미터. 전사 스킬에 쓸 수 있는 검.	Emerald Scimitar. Sword usable with Warrior skills.	에메랄드 재질의 시미터. 전사 스킬에 쓸 수 있는 검.	Изумрудный скимитар. Меч для навыков воина.
에메랄드 재질의 십자 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Emerald Cross Wand. Wand for magical basic attacks. Mage skills require a staff.	에메랄드 재질의 십자 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Изумрудный крестообразный жезл. Жезл для обычных магических атак. Для навыков мага нужен посох.
에메랄드 재질의 십자창. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Emerald Cross Spear. Spear usable with Warrior skills. Attack range: 2.	에메랄드 재질의 십자창. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Изумрудное крестообразное копьё. Копьё для навыков воина. Дальность атаки: 2.
에메랄드 재질의 쌍두 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Emerald Twin-Headed Staff. Staff usable with Mage skills.	에메랄드 재질의 쌍두 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Изумрудный двуглавый посох. Посох для навыков мага.
에메랄드 재질의 암살자 두건. 머리에 쓰는 방어구.	Emerald Assassin Hood. Head armor.	에메랄드 재질의 암살자 두건. 머리에 쓰는 방어구.	Изумрудный капюшон убийцы. Защита головы.
에메랄드 재질의 양날 도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Emerald Double-Bladed Axe. Heavy melee weapon. No dedicated class skills.	에메랄드 재질의 양날 도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Изумрудная двулезвийная секира. Тяжёлое оружие ближнего боя. Без специальных классовых навыков.
에메랄드 재질의 여행자 장화. 발에 신는 방어구.	Emerald Traveler Boots. Foot armor.	에메랄드 재질의 여행자 장화. 발에 신는 방어구.	Изумрудные сапоги путника. Защита ног.
에메랄드 재질의 연 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Emerald Kite Shield. Offhand shield. Can block attacks.	에메랄드 재질의 연 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Изумрудный каплевидный щит. Щит для второй руки. Позволяет блокировать атаки.
에메랄드 재질의 예복. 몸에 입는 방어구.	Emerald Ceremonial Robe. Body armor.	에메랄드 재질의 예복. 몸에 입는 방어구.	Изумрудное церемониальное одеяние. Защита тела.
에메랄드 재질의 외투. 몸에 입는 방어구.	Emerald Coat. Body armor.	에메랄드 재질의 외투. 몸에 입는 방어구.	Изумрудное пальто. Защита тела.
에메랄드 재질의 원뿔 투구. 머리에 쓰는 방어구.	Emerald Conical Helmet. Head armor.	에메랄드 재질의 원뿔 투구. 머리에 쓰는 방어구.	Изумрудный конический шлем. Защита головы.
에메랄드 재질의 원형 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Emerald Round Shield. Offhand shield. Can block attacks.	에메랄드 재질의 원형 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Изумрудный круглый щит. Щит для второй руки. Позволяет блокировать атаки.
에메랄드 재질의 육중한 곤봉. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Emerald Heavy Cudgel. Armor-piercing blunt weapon. No dedicated class skills.	에메랄드 재질의 육중한 곤봉. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Изумрудная тяжёлая дубинка. Дробящее оружие с пробитием брони. Без специальных классовых навыков.
에메랄드 재질의 의식용 단검. 도적 스킬에 쓸 수 있는 단검.	Emerald Ritual Dagger. Dagger usable with Rogue skills.	에메랄드 재질의 의식용 단검. 도적 스킬에 쓸 수 있는 단검.	Изумрудный ритуальный кинжал. Кинжал для навыков разбойника.
에메랄드 재질의 인장 반지. 반지 칸에 끼우는 장신구.	Emerald Signet Ring. Accessory for a ring slot.	에메랄드 재질의 인장 반지. 반지 칸에 끼우는 장신구.	Изумрудный перстень-печатка. Аксессуар для ячейки кольца.
에메랄드 재질의 장궁. 궁수 스킬에 쓸 수 있는 활.	Emerald Longbow. Bow usable with Archer skills.	에메랄드 재질의 장궁. 궁수 스킬에 쓸 수 있는 활.	Изумрудный длинный лук. Лук для навыков лучника.
에메랄드 재질의 장창. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Emerald Long Spear. Spear usable with Warrior skills. Attack range: 2.	에메랄드 재질의 장창. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Изумрудное длинное копьё. Копьё для навыков воина. Дальность атаки: 2.
에메랄드 재질의 전투 도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Emerald Battle Axe. Heavy melee weapon. No dedicated class skills.	에메랄드 재질의 전투 도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Изумрудный боевой топор. Тяжёлое оружие ближнего боя. Без специальных классовых навыков.
에메랄드 재질의 전투 망치. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Emerald War Hammer. Armor-piercing blunt weapon. No dedicated class skills.	에메랄드 재질의 전투 망치. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Изумрудный боевой молот. Дробящее оружие с пробитием брони. Без специальных классовых навыков.
에메랄드 재질의 전투 활. 궁수 스킬에 쓸 수 있는 활.	Emerald War Bow. Bow usable with Archer skills.	에메랄드 재질의 전투 활. 궁수 스킬에 쓸 수 있는 활.	Изумрудный боевой лук. Лук для навыков лучника.
에메랄드 재질의 정강이 장화. 발에 신는 방어구.	Emerald Shin Guard Boots. Foot armor.	에메랄드 재질의 정강이 장화. 발에 신는 방어구.	Изумрудные сапоги с поножами. Защита ног.
에메랄드 재질의 조각 반지. 반지 칸에 끼우는 장신구.	Emerald Carved Ring. Accessory for a ring slot.	에메랄드 재질의 조각 반지. 반지 칸에 끼우는 장신구.	Изумрудное резное кольцо. Аксессуар для ячейки кольца.
에메랄드 재질의 조끼. 몸에 입는 방어구.	Emerald Vest. Body armor.	에메랄드 재질의 조끼. 몸에 입는 방어구.	Изумрудный жилет. Защита тела.
에메랄드 재질의 중갑. 몸에 입는 방어구.	Emerald Heavy Armor. Body armor.	에메랄드 재질의 중갑. 몸에 입는 방어구.	Изумрудный тяжёлый доспех. Защита тела.
에메랄드 재질의 중장 장화. 발에 신는 방어구.	Emerald Heavy Boots. Foot armor.	에메랄드 재질의 중장 장화. 발에 신는 방어구.	Изумрудные тяжёлые сапоги. Защита ног.
에메랄드 재질의 징 박힌 대곤봉. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Emerald Studded Greatclub. Armor-piercing blunt weapon. No dedicated class skills.	에메랄드 재질의 징 박힌 대곤봉. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Изумрудная большая шипастая палица. Дробящее оружие с пробитием брони. Без специальных классовых навыков.
에메랄드 재질의 창끝 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Emerald Spearpoint Wand. Wand for magical basic attacks. Mage skills require a staff.	에메랄드 재질의 창끝 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Изумрудный жезл с наконечником копья. Жезл для обычных магических атак. Для навыков мага нужен посох.
에메랄드 재질의 창날 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Emerald Blade Staff. Staff usable with Mage skills.	에메랄드 재질의 창날 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Изумрудный посох с клинком. Посох для навыков мага.
에메랄드 재질의 챙 넓은 모자. 머리에 쓰는 방어구.	Emerald Wide-Brimmed Hat. Head armor.	에메랄드 재질의 챙 넓은 모자. 머리에 쓰는 방어구.	Изумрудная широкополая шляпа. Защита головы.
에메랄드 재질의 처형인의 도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Emerald Executioner Axe. Heavy melee weapon. No dedicated class skills.	에메랄드 재질의 처형인의 도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Изумрудный топор палача. Тяжёлое оружие ближнего боя. Без специальных классовых навыков.
에메랄드 재질의 천 두건. 머리에 쓰는 방어구.	Emerald Cloth Hood. Head armor.	에메랄드 재질의 천 두건. 머리에 쓰는 방어구.	Изумрудный тканевый капюшон. Защита головы.
에메랄드 재질의 철 신발. 발에 신는 방어구.	Emerald Iron Shoes. Foot armor.	에메랄드 재질의 철 신발. 발에 신는 방어구.	Изумрудные башмаки железного образца. Защита ног.
에메랄드 재질의 철퇴. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Emerald Mace. Armor-piercing blunt weapon. No dedicated class skills.	에메랄드 재질의 철퇴. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Изумрудная булава. Дробящее оружие с пробитием брони. Без специальных классовых навыков.
에메랄드 재질의 카람빗. 도적 스킬에 쓸 수 있는 단검.	Emerald Karambit. Dagger usable with Rogue skills.	에메랄드 재질의 카람빗. 도적 스킬에 쓸 수 있는 단검.	Изумрудный керамбит. Кинжал для навыков разбойника.
에메랄드 재질의 쿠크리. 도적 스킬에 쓸 수 있는 단검.	Emerald Kukri. Dagger usable with Rogue skills.	에메랄드 재질의 쿠크리. 도적 스킬에 쓸 수 있는 단검.	Изумрудный кукри. Кинжал для навыков разбойника.
에메랄드 재질의 탑 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Emerald Tower Shield. Offhand shield. Can block attacks.	에메랄드 재질의 탑 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Изумрудный башенный щит. Щит для второй руки. Позволяет блокировать атаки.
에메랄드 재질의 통 투구. 머리에 쓰는 방어구.	Emerald Great Helm. Head armor.	에메랄드 재질의 통 투구. 머리에 쓰는 방어구.	Изумрудный топфхельм. Защита головы.
에메랄드 재질의 파르티잔. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Emerald Partisan. Spear usable with Warrior skills. Attack range: 2.	에메랄드 재질의 파르티잔. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Изумрудный протазан. Копьё для навыков воина. Дальность атаки: 2.
에메랄드 재질의 판금 갑옷. 몸에 입는 방어구.	Emerald Plate Armor. Body armor.	에메랄드 재질의 판금 갑옷. 몸에 입는 방어구.	Изумрудный латный доспех. Защита тела.
에메랄드 재질의 판금 신발. 발에 신는 방어구.	Emerald Plate Shoes. Foot armor.	에메랄드 재질의 판금 신발. 발에 신는 방어구.	Изумрудные латные башмаки. Защита ног.
에메랄드 재질의 판금 흉갑. 몸에 입는 방어구.	Emerald Plate Breastplate. Body armor.	에메랄드 재질의 판금 흉갑. 몸에 입는 방어구.	Изумрудный латный нагрудник. Защита тела.
에메랄드 재질의 팔시온. 전사 스킬에 쓸 수 있는 검.	Emerald Falchion. Sword usable with Warrior skills.	에메랄드 재질의 팔시온. 전사 스킬에 쓸 수 있는 검.	Изумрудный фальшион. Меч для навыков воина.
에메랄드 재질의 펜던트. 목걸이 칸에 거는 장신구.	Emerald Pendant. Accessory for the necklace slot.	에메랄드 재질의 펜던트. 목걸이 칸에 거는 장신구.	Изумрудный кулон. Аксессуар для ячейки ожерелья.
에메랄드 재질의 할버드. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Emerald Halberd. Spear usable with Warrior skills. Attack range: 2.	에메랄드 재질의 할버드. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Изумрудная алебарда. Копьё для навыков воина. Дальность атаки: 2.
에메랄드 재질의 현자의 모자. 머리에 쓰는 방어구.	Emerald Sage Hat. Head armor.	에메랄드 재질의 현자의 모자. 머리에 쓰는 방어구.	Изумрудная шляпа мудреца. Защита головы.
에메랄드 재질의 화살촉 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Emerald Arrowhead Wand. Wand for magical basic attacks. Mage skills require a staff.	에메랄드 재질의 화살촉 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Изумрудный жезл с наконечником стрелы. Жезл для обычных магических атак. Для навыков мага нужен посох.
에메랄드 재질의 횃불 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Emerald Torch Wand. Wand for magical basic attacks. Mage skills require a staff.	에메랄드 재질의 횃불 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Изумрудный жезл-факел. Жезл для обычных магических атак. Для навыков мага нужен посох.
에메랄드 재질의 히터 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Emerald Heater Shield. Offhand shield. Can block attacks.	에메랄드 재질의 히터 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Изумрудный треугольный щит. Щит для второй руки. Позволяет блокировать атаки.
에메랄드 전투 도끼	Emerald Battle Axe	에메랄드 전투 도끼	Изумрудный боевой топор
에메랄드 전투 망치	Emerald War Hammer	에메랄드 전투 망치	Изумрудный боевой молот
에메랄드 전투 활	Emerald War Bow	에메랄드 전투 활	Изумрудный боевой лук
에메랄드 정강이 장화	Emerald Shin Guard Boots	에메랄드 정강이 장화	Изумрудные сапоги с поножами
에메랄드 조각 반지	Emerald Carved Ring	에메랄드 조각 반지	Изумрудное резное кольцо
에메랄드 조끼	Emerald Vest	에메랄드 조끼	Изумрудный жилет
에메랄드 주괴	Emerald Ingot	에메랄드 주괴	Изумрудный слиток
에메랄드 주괴. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Emerald Ingot. Trade material. Can be sold to shops; cannot be used.	에메랄드 주괴. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Изумрудный слиток. Торговый материал. Можно продать в магазине, нельзя использовать.
에메랄드 중갑	Emerald Heavy Armor	에메랄드 중갑	Изумрудный тяжёлый доспех
에메랄드 중장 장화	Emerald Heavy Boots	에메랄드 중장 장화	Изумрудные тяжёлые сапоги
에메랄드 징 박힌 대곤봉	Emerald Studded Greatclub	에메랄드 징 박힌 대곤봉	Изумрудная большая шипастая палица
에메랄드 창끝 완드	Emerald Spearpoint Wand	에메랄드 창끝 완드	Изумрудный жезл с наконечником копья
에메랄드 창날 지팡이	Emerald Blade Staff	에메랄드 창날 지팡이	Изумрудный посох с клинком
에메랄드 챙 넓은 모자	Emerald Wide-Brimmed Hat	에메랄드 챙 넓은 모자	Изумрудная широкополая шляпа
에메랄드 처형인의 도끼	Emerald Executioner Axe	에메랄드 처형인의 도끼	Изумрудный топор палача
에메랄드 천 두건	Emerald Cloth Hood	에메랄드 천 두건	Изумрудный тканевый капюшон
에메랄드 철 신발	Emerald Iron Shoes	에메랄드 철 신발	Изумрудные башмаки железного образца
에메랄드 철퇴	Emerald Mace	에메랄드 철퇴	Изумрудная булава
에메랄드 카람빗	Emerald Karambit	에메랄드 카람빗	Изумрудный керамбит
에메랄드 쿠크리	Emerald Kukri	에메랄드 쿠크리	Изумрудный кукри
에메랄드 탑 방패	Emerald Tower Shield	에메랄드 탑 방패	Изумрудный башенный щит
에메랄드 통 투구	Emerald Great Helm	에메랄드 통 투구	Изумрудный топфхельм
에메랄드 파르티잔	Emerald Partisan	에메랄드 파르티잔	Изумрудный протазан
에메랄드 판금 갑옷	Emerald Plate Armor	에메랄드 판금 갑옷	Изумрудный латный доспех
에메랄드 판금 신발	Emerald Plate Shoes	에메랄드 판금 신발	Изумрудные латные башмаки
에메랄드 판금 흉갑	Emerald Plate Breastplate	에메랄드 판금 흉갑	Изумрудный латный нагрудник
에메랄드 팔시온	Emerald Falchion	에메랄드 팔시온	Изумрудный фальшион
에메랄드 펜던트	Emerald Pendant	에메랄드 펜던트	Изумрудный кулон
에메랄드 할버드	Emerald Halberd	에메랄드 할버드	Изумрудная алебарда
에메랄드 현자의 모자	Emerald Sage Hat	에메랄드 현자의 모자	Изумрудная шляпа мудреца
에메랄드 화살촉 완드	Emerald Arrowhead Wand	에메랄드 화살촉 완드	Изумрудный жезл с наконечником стрелы
에메랄드 활골무	Emerald Thumb Ring	에메랄드 활골무	Изумрудное кольцо лучника
에메랄드 횃불 완드	Emerald Torch Wand	에메랄드 횃불 완드	Изумрудный жезл-факел
에메랄드 히터 방패	Emerald Heater Shield	에메랄드 히터 방패	Изумрудный треугольный щит
은 가는 반지	Silver Thin Ring	은 가는 반지	Серебряное тонкое кольцо
은 가는 완드	Silver Slim Wand	은 가는 완드	Серебряный тонкий жезл
은 가는 지팡이	Silver Slim Staff	은 가는 지팡이	Серебряный тонкий посох
은 가면 두건	Silver Masked Hood	은 가면 두건	Серебряный капюшон с маской
은 가시 장화	Silver Spiked Boots	은 가시 장화	Серебряные шипованные сапоги
은 가시 철퇴	Silver Spiked Mace	은 가시 철퇴	Серебряная шипастая булава
은 가죽 상의	Silver Leather Tunic	은 가죽 상의	Серебряная туника с кожаной отделкой
은 가죽 신발	Silver Leather Shoes	은 가죽 신발	Серебряные башмаки с кожаной отделкой
은 가죽 흉갑	Silver Leather Breastplate	은 가죽 흉갑	Серебряный нагрудник с кожаной отделкой
은 갈고리 지팡이	Silver Hooked Staff	은 갈고리 지팡이	Серебряный посох с крюком
은 갈퀴 지팡이	Silver Rake Staff	은 갈퀴 지팡이	Серебряный посох с зубцами
은 강철 장화	Silver Steel Boots	은 강철 장화	Серебряные сапоги стального образца
은 강화 장화	Silver Reinforced Boots	은 강화 장화	Серебряные усиленные сапоги
은 강화 흉갑	Silver Reinforced Breastplate	은 강화 흉갑	Серебряный усиленный нагрудник
은 결정 오브	Silver Crystal Orb	은 결정 오브	Серебряная кристальная сфера
은 결정 파편	Silver Crystal Shard	은 결정 파편	Серебряный осколок кристалла
은 결정 파편. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Silver Crystal Shard. Trade material. Can be sold to shops; cannot be used.	은 결정 파편. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Серебряный осколок кристалла. Торговый материал. Можно продать в магазине, нельзя использовать.
은 고대 마법서	Silver Ancient Grimoire	은 고대 마법서	Серебряный древний гримуар
은 고대 목걸이	Silver Ancient Necklace	은 고대 목걸이	Серебряное древнее ожерелье
은 고리 목걸이	Silver Loop Necklace	은 고리 목걸이	Серебряное ожерелье с кольцом
은 고리 반지	Silver Loop Ring	은 고리 반지	Серебряное кольцо-петля
은 고리 오브	Silver Ringed Orb	은 고리 오브	Серебряная сфера с кольцом
은 고리 지팡이	Silver Ring Staff	은 고리 지팡이	Серебряный посох с кольцом
은 곡단검	Silver Curved Dagger	은 곡단검	Серебряный изогнутый кинжал
은 곤봉	Silver Cudgel	은 곤봉	Серебряная дубинка
은 광석	Silver Ore	은 광석	Серебряная руда
은 광석 덩어리	Silver Ore Chunk	은 광석 덩어리	Кусок серебряной руды
은 광석 덩어리. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Silver Ore Chunk. Trade material. Can be sold to shops; cannot be used.	은 광석 덩어리. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Кусок серебряной руды. Торговый материал. Можно продать в магазине, нельзя использовать.
은 광석 조각	Silver Ore Fragment	은 광석 조각	Обломок серебряной руды
은 광석 조각. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Silver Ore Fragment. Trade material. Can be sold to shops; cannot be used.	은 광석 조각. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Обломок серебряной руды. Торговый материал. Можно продать в магазине, нельзя использовать.
은 광석. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Silver Ore. Trade material. Can be sold to shops; cannot be used.	은 광석. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Серебряная руда. Торговый материал. Можно продать в магазине, нельзя использовать.
은 구슬 목걸이	Silver Beaded Necklace	은 구슬 목걸이	Серебряное ожерелье из бусин
은 굽은 고깔모자	Silver Bent Pointed Hat	은 굽은 고깔모자	Серебряный загнутый колпак
은 그레이트소드	Silver Greatsword	은 그레이트소드	Серебряный двуручный меч
은 그레이트액스	Silver Greataxe	은 그레이트액스	Серебряная двуручная секира
은 글레이브	Silver Glaive	은 글레이브	Серебряная глефа
은 금박 마법서	Silver Gilded Grimoire	은 금박 마법서	Серебряный гримуар с позолотой
은 기사 갑옷	Silver Knight Armor	은 기사 갑옷	Серебряные рыцарские доспехи
은 기사 장화	Silver Knight Boots	은 기사 장화	Серебряные рыцарские сапоги
은 기사 투구	Silver Knight Helmet	은 기사 투구	Серебряный рыцарский шлем
은 깃털 투구	Silver Feathered Helmet	은 깃털 투구	Серебряный шлем с пером
은 끈 장화	Silver Laced Boots	은 끈 장화	Серебряные сапоги на шнуровке
은 나선 완드	Silver Spiral Wand	은 나선 완드	Серебряный спиральный жезл
은 나이프	Silver Knife	은 나이프	Серебряный нож
은 날개 반지	Silver Winged Ring	은 날개 반지	Серебряное крылатое кольцо
은 날개 오브	Silver Winged Orb	은 날개 오브	Серебряная крылатая сфера
은 날개 장화	Silver Winged Boots	은 날개 장화	Серебряные крылатые сапоги
은 날개 지팡이	Silver Winged Staff	은 날개 지팡이	Серебряный крылатый посох
은 낡은 마법서	Silver Worn Grimoire	은 낡은 마법서	Серебряный потрёпанный гримуар
은 누비옷	Silver Quilted Jacket	은 누비옷	Серебряная стёганка
은 눈물 목걸이	Silver Teardrop Necklace	은 눈물 목걸이	Серебряное ожерелье-капля
은 단궁	Silver Shortbow	은 단궁	Серебряный короткий лук
은 단창	Silver Short Spear	은 단창	Серебряное короткое копьё
은 달 지팡이	Silver Moon Staff	은 달 지팡이	Серебряный лунный посох
은 대궁	Silver Greatbow	은 대궁	Серебряный большой лук
은 대마법사 모자	Silver Archmage Hat	은 대마법사 모자	Серебряная шляпа архимага
은 두건 투구	Silver Hooded Helmet	은 두건 투구	Серебряный шлем с капюшоном
은 두꺼운 마법서	Silver Thick Grimoire	은 두꺼운 마법서	Серебряный толстый гримуар
은 두꺼운 주괴	Silver Thick Ingot	은 두꺼운 주괴	Серебряный толстый слиток
은 두꺼운 주괴. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Silver Thick Ingot. Trade material. Can be sold to shops; cannot be used.	은 두꺼운 주괴. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Серебряный толстый слиток. Торговый материал. Можно продать в магазине, нельзя использовать.
은 롱소드	Silver Longsword	은 롱소드	Серебряный длинный меч
은 룬 마법서	Silver Runic Grimoire	은 룬 마법서	Серебряный рунический гримуар
은 마력 오브	Silver Mana Orb	은 마력 오브	Серебряная сфера маны
은 마법사 모자	Silver Wizard Hat	은 마법사 모자	Серебряная шляпа мага
은 만고슈	Silver Main-Gauche	은 만고슈	Серебряный мэн-гош
은 망치 지팡이	Silver Hammer Staff	은 망치 지팡이	Серебряный посох-молот
은 망토 두건	Silver Cloak Hood	은 망토 두건	Серебряный капюшон плаща
은 망토 상의	Silver Cloaked Tunic	은 망토 상의	Серебряная туника с плащом
은 메달	Silver Medallion	은 메달	Серебряный медальон
은 몽둥이	Silver Club	은 몽둥이	Серебряная палица
은 문양 마법서	Silver Patterned Grimoire	은 문양 마법서	Серебряный гримуар с узором
은 문장 방패	Silver Heraldic Shield	은 문장 방패	Серебряный геральдический щит
은 민 반지	Silver Plain Ring	은 민 반지	Серебряное простое кольцо
은 바스타드 소드	Silver Bastard Sword	은 바스타드 소드	Серебряный полуторный меч
은 박쥐 날개 지팡이	Silver Batwing Staff	은 박쥐 날개 지팡이	Серебряный посох с крыльями летучей мыши
은 반곡궁	Silver Recurve Bow	은 반곡궁	Серебряный рекурсивный лук
은 반월 도끼	Silver Crescent Axe	은 반월 도끼	Серебряная секира-полумесяц
은 버클러	Silver Buckler	은 버클러	Серебряный баклер
은 별 모자	Silver Star Hat	은 별 모자	Серебряная звёздная шляпа
은 별 오브	Silver Star Orb	은 별 오브	Серебряная звёздная сфера
은 별 지팡이	Silver Star Staff	은 별 지팡이	Серебряный звёздный посох
은 볏 투구	Silver Crested Helmet	은 볏 투구	Серебряный шлем с гребнем
은 보석 반지	Silver Gem Ring	은 보석 반지	Серебряное кольцо с камнем
은 보조 단검	Silver Offhand Dagger	은 보조 단검	Серебряный вспомогательный кинжал
은 보주 완드	Silver Orb Wand	은 보주 완드	Серебряный жезл со сферой
은 보주 지팡이	Silver Orb Staff	은 보주 지팡이	Серебряный посох со сферой
은 봉인 마법서	Silver Sealed Grimoire	은 봉인 마법서	Серебряный запечатанный гримуар
은 봉인 오브	Silver Sealed Orb	은 봉인 오브	Серебряная запечатанная сфера
은 부적 목걸이	Silver Amulet Necklace	은 부적 목걸이	Серебряное ожерелье-амулет
은 비늘 갑옷	Silver Scale Armor	은 비늘 갑옷	Серебряный чешуйчатый доспех
은 뿔 두건	Silver Horned Hood	은 뿔 두건	Серебряный рогатый капюшон
은 뿔 투구	Silver Horned Helmet	은 뿔 투구	Серебряный рогатый шлем
은 사냥꾼 장화	Silver Hunter Boots	은 사냥꾼 장화	Серебряные сапоги охотника
은 사제 두건	Silver Priest Hood	은 사제 두건	Серебряный капюшон жреца
은 삼지창	Silver Trident	은 삼지창	Серебряный трезубец
은 성채 방패	Silver Fortress Shield	은 성채 방패	Серебряный щит-крепость
은 손도끼	Silver Hand Axe	은 손도끼	Серебряный топорик
은 숏소드	Silver Shortsword	은 숏소드	Короткий серебряный меч
은 수염 도끼	Silver Bearded Axe	은 수염 도끼	Серебряный бородовидный топор
은 수정 지팡이	Silver Crystal Staff	은 수정 지팡이	Серебряный кристальный посох
은 시미터	Silver Scimitar	은 시미터	Серебряный скимитар
은 십자 완드	Silver Cross Wand	은 십자 완드	Серебряный крестообразный жезл
은 십자창	Silver Cross Spear	은 십자창	Серебряное крестообразное копьё
은 쌍두 지팡이	Silver Twin-Headed Staff	은 쌍두 지팡이	Серебряный двуглавый посох
은 암살자 두건	Silver Assassin Hood	은 암살자 두건	Серебряный капюшон убийцы
은 양날 도끼	Silver Double-Bladed Axe	은 양날 도끼	Серебряная двулезвийная секира
은 여행자 장화	Silver Traveler Boots	은 여행자 장화	Серебряные сапоги путника
은 연 방패	Silver Kite Shield	은 연 방패	Серебряный каплевидный щит
은 예복	Silver Ceremonial Robe	은 예복	Серебряное церемониальное одеяние
은 외투	Silver Coat	은 외투	Серебряное пальто
은 원석	Silver Raw Gem	은 원석	Серебряный необработанный камень
은 원석. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Silver Raw Gem. Trade material. Can be sold to shops; cannot be used.	은 원석. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Серебряный необработанный камень. Торговый материал. Можно продать в магазине, нельзя использовать.
은 원형 방패	Silver Round Shield	은 원형 방패	Серебряный круглый щит
은 육중한 곤봉	Silver Heavy Cudgel	은 육중한 곤봉	Серебряная тяжёлая дубинка
은 의식용 단검	Silver Ritual Dagger	은 의식용 단검	Серебряный ритуальный кинжал
은 인장 반지	Silver Signet Ring	은 인장 반지	Серебряный перстень-печатка
은 작은 오브	Silver Small Orb	은 작은 오브	Серебряная малая сфера
은 장궁	Silver Longbow	은 장궁	Серебряный длинный лук
은 장창	Silver Long Spear	은 장창	Серебряное длинное копьё
은 재질의 가는 반지. 반지 칸에 끼우는 장신구.	Silver Thin Ring. Accessory for a ring slot.	은 재질의 가는 반지. 반지 칸에 끼우는 장신구.	Серебряное тонкое кольцо. Аксессуар для ячейки кольца.
은 재질의 가는 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Silver Slim Wand. Wand for magical basic attacks. Mage skills require a staff.	은 재질의 가는 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Серебряный тонкий жезл. Жезл для обычных магических атак. Для навыков мага нужен посох.
은 재질의 가는 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Silver Slim Staff. Staff usable with Mage skills.	은 재질의 가는 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Серебряный тонкий посох. Посох для навыков мага.
은 재질의 가면 두건. 머리에 쓰는 방어구.	Silver Masked Hood. Head armor.	은 재질의 가면 두건. 머리에 쓰는 방어구.	Серебряный капюшон с маской. Защита головы.
은 재질의 가시 장화. 발에 신는 방어구.	Silver Spiked Boots. Foot armor.	은 재질의 가시 장화. 발에 신는 방어구.	Серебряные шипованные сапоги. Защита ног.
은 재질의 가시 철퇴. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Silver Spiked Mace. Armor-piercing blunt weapon. No dedicated class skills.	은 재질의 가시 철퇴. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Серебряная шипастая булава. Дробящее оружие с пробитием брони. Без специальных классовых навыков.
은 재질의 가죽 상의. 몸에 입는 방어구.	Silver Leather Tunic. Body armor.	은 재질의 가죽 상의. 몸에 입는 방어구.	Серебряная туника с кожаной отделкой. Защита тела.
은 재질의 가죽 신발. 발에 신는 방어구.	Silver Leather Shoes. Foot armor.	은 재질의 가죽 신발. 발에 신는 방어구.	Серебряные башмаки с кожаной отделкой. Защита ног.
은 재질의 가죽 흉갑. 몸에 입는 방어구.	Silver Leather Breastplate. Body armor.	은 재질의 가죽 흉갑. 몸에 입는 방어구.	Серебряный нагрудник с кожаной отделкой. Защита тела.
은 재질의 갈고리 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Silver Hooked Staff. Staff usable with Mage skills.	은 재질의 갈고리 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Серебряный посох с крюком. Посох для навыков мага.
은 재질의 갈퀴 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Silver Rake Staff. Staff usable with Mage skills.	은 재질의 갈퀴 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Серебряный посох с зубцами. Посох для навыков мага.
은 재질의 강철 장화. 발에 신는 방어구.	Silver Steel Boots. Foot armor.	은 재질의 강철 장화. 발에 신는 방어구.	Серебряные сапоги стального образца. Защита ног.
은 재질의 강화 장화. 발에 신는 방어구.	Silver Reinforced Boots. Foot armor.	은 재질의 강화 장화. 발에 신는 방어구.	Серебряные усиленные сапоги. Защита ног.
은 재질의 강화 흉갑. 몸에 입는 방어구.	Silver Reinforced Breastplate. Body armor.	은 재질의 강화 흉갑. 몸에 입는 방어구.	Серебряный усиленный нагрудник. Защита тела.
은 재질의 고대 목걸이. 목걸이 칸에 거는 장신구.	Silver Ancient Necklace. Accessory for the necklace slot.	은 재질의 고대 목걸이. 목걸이 칸에 거는 장신구.	Серебряное древнее ожерелье. Аксессуар для ячейки ожерелья.
은 재질의 고리 목걸이. 목걸이 칸에 거는 장신구.	Silver Loop Necklace. Accessory for the necklace slot.	은 재질의 고리 목걸이. 목걸이 칸에 거는 장신구.	Серебряное ожерелье с кольцом. Аксессуар для ячейки ожерелья.
은 재질의 고리 반지. 반지 칸에 끼우는 장신구.	Silver Loop Ring. Accessory for a ring slot.	은 재질의 고리 반지. 반지 칸에 끼우는 장신구.	Серебряное кольцо-петля. Аксессуар для ячейки кольца.
은 재질의 고리 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Silver Ring Staff. Staff usable with Mage skills.	은 재질의 고리 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Серебряный посох с кольцом. Посох для навыков мага.
은 재질의 곡단검. 도적 스킬에 쓸 수 있는 단검.	Silver Curved Dagger. Dagger usable with Rogue skills.	은 재질의 곡단검. 도적 스킬에 쓸 수 있는 단검.	Серебряный изогнутый кинжал. Кинжал для навыков разбойника.
은 재질의 곤봉. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Silver Cudgel. Armor-piercing blunt weapon. No dedicated class skills.	은 재질의 곤봉. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Серебряная дубинка. Дробящее оружие с пробитием брони. Без специальных классовых навыков.
은 재질의 구슬 목걸이. 목걸이 칸에 거는 장신구.	Silver Beaded Necklace. Accessory for the necklace slot.	은 재질의 구슬 목걸이. 목걸이 칸에 거는 장신구.	Серебряное ожерелье из бусин. Аксессуар для ячейки ожерелья.
은 재질의 굽은 고깔모자. 머리에 쓰는 방어구.	Silver Bent Pointed Hat. Head armor.	은 재질의 굽은 고깔모자. 머리에 쓰는 방어구.	Серебряный загнутый колпак. Защита головы.
은 재질의 그레이트소드. 전사 스킬에 쓸 수 있는 검.	Silver Greatsword. Sword usable with Warrior skills.	은 재질의 그레이트소드. 전사 스킬에 쓸 수 있는 검.	Серебряный двуручный меч. Меч для навыков воина.
은 재질의 그레이트액스. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Silver Greataxe. Heavy melee weapon. No dedicated class skills.	은 재질의 그레이트액스. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Серебряная двуручная секира. Тяжёлое оружие ближнего боя. Без специальных классовых навыков.
은 재질의 글레이브. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Silver Glaive. Spear usable with Warrior skills. Attack range: 2.	은 재질의 글레이브. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Серебряная глефа. Копьё для навыков воина. Дальность атаки: 2.
은 재질의 기사 갑옷. 몸에 입는 방어구.	Silver Knight Armor. Body armor.	은 재질의 기사 갑옷. 몸에 입는 방어구.	Серебряные рыцарские доспехи. Защита тела.
은 재질의 기사 장화. 발에 신는 방어구.	Silver Knight Boots. Foot armor.	은 재질의 기사 장화. 발에 신는 방어구.	Серебряные рыцарские сапоги. Защита ног.
은 재질의 기사 투구. 머리에 쓰는 방어구.	Silver Knight Helmet. Head armor.	은 재질의 기사 투구. 머리에 쓰는 방어구.	Серебряный рыцарский шлем. Защита головы.
은 재질의 깃털 투구. 머리에 쓰는 방어구.	Silver Feathered Helmet. Head armor.	은 재질의 깃털 투구. 머리에 쓰는 방어구.	Серебряный шлем с пером. Защита головы.
은 재질의 끈 장화. 발에 신는 방어구.	Silver Laced Boots. Foot armor.	은 재질의 끈 장화. 발에 신는 방어구.	Серебряные сапоги на шнуровке. Защита ног.
은 재질의 나선 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Silver Spiral Wand. Wand for magical basic attacks. Mage skills require a staff.	은 재질의 나선 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Серебряный спиральный жезл. Жезл для обычных магических атак. Для навыков мага нужен посох.
은 재질의 나이프. 도적 스킬에 쓸 수 있는 단검.	Silver Knife. Dagger usable with Rogue skills.	은 재질의 나이프. 도적 스킬에 쓸 수 있는 단검.	Серебряный нож. Кинжал для навыков разбойника.
은 재질의 날개 반지. 반지 칸에 끼우는 장신구.	Silver Winged Ring. Accessory for a ring slot.	은 재질의 날개 반지. 반지 칸에 끼우는 장신구.	Серебряное крылатое кольцо. Аксессуар для ячейки кольца.
은 재질의 날개 장화. 발에 신는 방어구.	Silver Winged Boots. Foot armor.	은 재질의 날개 장화. 발에 신는 방어구.	Серебряные крылатые сапоги. Защита ног.
은 재질의 날개 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Silver Winged Staff. Staff usable with Mage skills.	은 재질의 날개 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Серебряный крылатый посох. Посох для навыков мага.
은 재질의 누비옷. 몸에 입는 방어구.	Silver Quilted Jacket. Body armor.	은 재질의 누비옷. 몸에 입는 방어구.	Серебряная стёганка. Защита тела.
은 재질의 눈물 목걸이. 목걸이 칸에 거는 장신구.	Silver Teardrop Necklace. Accessory for the necklace slot.	은 재질의 눈물 목걸이. 목걸이 칸에 거는 장신구.	Серебряное ожерелье-капля. Аксессуар для ячейки ожерелья.
은 재질의 단궁. 궁수 스킬에 쓸 수 있는 활.	Silver Shortbow. Bow usable with Archer skills.	은 재질의 단궁. 궁수 스킬에 쓸 수 있는 활.	Серебряный короткий лук. Лук для навыков лучника.
은 재질의 단창. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Silver Short Spear. Spear usable with Warrior skills. Attack range: 2.	은 재질의 단창. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Серебряное короткое копьё. Копьё для навыков воина. Дальность атаки: 2.
은 재질의 달 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Silver Moon Staff. Staff usable with Mage skills.	은 재질의 달 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Серебряный лунный посох. Посох для навыков мага.
은 재질의 대궁. 궁수 스킬에 쓸 수 있는 활.	Silver Greatbow. Bow usable with Archer skills.	은 재질의 대궁. 궁수 스킬에 쓸 수 있는 활.	Серебряный большой лук. Лук для навыков лучника.
은 재질의 대마법사 모자. 머리에 쓰는 방어구.	Silver Archmage Hat. Head armor.	은 재질의 대마법사 모자. 머리에 쓰는 방어구.	Серебряная шляпа архимага. Защита головы.
은 재질의 두건 투구. 머리에 쓰는 방어구.	Silver Hooded Helmet. Head armor.	은 재질의 두건 투구. 머리에 쓰는 방어구.	Серебряный шлем с капюшоном. Защита головы.
은 재질의 롱소드. 전사 스킬에 쓸 수 있는 검.	Silver Longsword. Sword usable with Warrior skills.	은 재질의 롱소드. 전사 스킬에 쓸 수 있는 검.	Серебряный длинный меч. Меч для навыков воина.
은 재질의 마법사 모자. 머리에 쓰는 방어구.	Silver Wizard Hat. Head armor.	은 재질의 마법사 모자. 머리에 쓰는 방어구.	Серебряная шляпа мага. Защита головы.
은 재질의 만고슈. 도적 스킬에 쓸 수 있는 단검.	Silver Main-Gauche. Dagger usable with Rogue skills.	은 재질의 만고슈. 도적 스킬에 쓸 수 있는 단검.	Серебряный мэн-гош. Кинжал для навыков разбойника.
은 재질의 망치 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Silver Hammer Staff. Staff usable with Mage skills.	은 재질의 망치 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Серебряный посох-молот. Посох для навыков мага.
은 재질의 망토 두건. 머리에 쓰는 방어구.	Silver Cloak Hood. Head armor.	은 재질의 망토 두건. 머리에 쓰는 방어구.	Серебряный капюшон плаща. Защита головы.
은 재질의 망토 상의. 몸에 입는 방어구.	Silver Cloaked Tunic. Body armor.	은 재질의 망토 상의. 몸에 입는 방어구.	Серебряная туника с плащом. Защита тела.
은 재질의 메달. 목걸이 칸에 거는 장신구.	Silver Medallion. Accessory for the necklace slot.	은 재질의 메달. 목걸이 칸에 거는 장신구.	Серебряный медальон. Аксессуар для ячейки ожерелья.
은 재질의 몽둥이. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Silver Club. Armor-piercing blunt weapon. No dedicated class skills.	은 재질의 몽둥이. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Серебряная палица. Дробящее оружие с пробитием брони. Без специальных классовых навыков.
은 재질의 문장 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Silver Heraldic Shield. Offhand shield. Can block attacks.	은 재질의 문장 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Серебряный геральдический щит. Щит для второй руки. Позволяет блокировать атаки.
은 재질의 민 반지. 반지 칸에 끼우는 장신구.	Silver Plain Ring. Accessory for a ring slot.	은 재질의 민 반지. 반지 칸에 끼우는 장신구.	Серебряное простое кольцо. Аксессуар для ячейки кольца.
은 재질의 바스타드 소드. 전사 스킬에 쓸 수 있는 검.	Silver Bastard Sword. Sword usable with Warrior skills.	은 재질의 바스타드 소드. 전사 스킬에 쓸 수 있는 검.	Серебряный полуторный меч. Меч для навыков воина.
은 재질의 박쥐 날개 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Silver Batwing Staff. Staff usable with Mage skills.	은 재질의 박쥐 날개 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Серебряный посох с крыльями летучей мыши. Посох для навыков мага.
은 재질의 반곡궁. 궁수 스킬에 쓸 수 있는 활.	Silver Recurve Bow. Bow usable with Archer skills.	은 재질의 반곡궁. 궁수 스킬에 쓸 수 있는 활.	Серебряный рекурсивный лук. Лук для навыков лучника.
은 재질의 반월 도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Silver Crescent Axe. Heavy melee weapon. No dedicated class skills.	은 재질의 반월 도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Серебряная секира-полумесяц. Тяжёлое оружие ближнего боя. Без специальных классовых навыков.
은 재질의 버클러. 보조 손에 드는 방패. 공격을 막을 수 있다.	Silver Buckler. Offhand shield. Can block attacks.	은 재질의 버클러. 보조 손에 드는 방패. 공격을 막을 수 있다.	Серебряный баклер. Щит для второй руки. Позволяет блокировать атаки.
은 재질의 별 모자. 머리에 쓰는 방어구.	Silver Star Hat. Head armor.	은 재질의 별 모자. 머리에 쓰는 방어구.	Серебряная звёздная шляпа. Защита головы.
은 재질의 별 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Silver Star Staff. Staff usable with Mage skills.	은 재질의 별 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Серебряный звёздный посох. Посох для навыков мага.
은 재질의 볏 투구. 머리에 쓰는 방어구.	Silver Crested Helmet. Head armor.	은 재질의 볏 투구. 머리에 쓰는 방어구.	Серебряный шлем с гребнем. Защита головы.
은 재질의 보석 반지. 반지 칸에 끼우는 장신구.	Silver Gem Ring. Accessory for a ring slot.	은 재질의 보석 반지. 반지 칸에 끼우는 장신구.	Серебряное кольцо с камнем. Аксессуар для ячейки кольца.
은 재질의 보주 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Silver Orb Wand. Wand for magical basic attacks. Mage skills require a staff.	은 재질의 보주 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Серебряный жезл со сферой. Жезл для обычных магических атак. Для навыков мага нужен посох.
은 재질의 보주 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Silver Orb Staff. Staff usable with Mage skills.	은 재질의 보주 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Серебряный посох со сферой. Посох для навыков мага.
은 재질의 부적 목걸이. 목걸이 칸에 거는 장신구.	Silver Amulet Necklace. Accessory for the necklace slot.	은 재질의 부적 목걸이. 목걸이 칸에 거는 장신구.	Серебряное ожерелье-амулет. Аксессуар для ячейки ожерелья.
은 재질의 비늘 갑옷. 몸에 입는 방어구.	Silver Scale Armor. Body armor.	은 재질의 비늘 갑옷. 몸에 입는 방어구.	Серебряный чешуйчатый доспех. Защита тела.
은 재질의 뿔 두건. 머리에 쓰는 방어구.	Silver Horned Hood. Head armor.	은 재질의 뿔 두건. 머리에 쓰는 방어구.	Серебряный рогатый капюшон. Защита головы.
은 재질의 뿔 투구. 머리에 쓰는 방어구.	Silver Horned Helmet. Head armor.	은 재질의 뿔 투구. 머리에 쓰는 방어구.	Серебряный рогатый шлем. Защита головы.
은 재질의 사냥꾼 장화. 발에 신는 방어구.	Silver Hunter Boots. Foot armor.	은 재질의 사냥꾼 장화. 발에 신는 방어구.	Серебряные сапоги охотника. Защита ног.
은 재질의 사제 두건. 머리에 쓰는 방어구.	Silver Priest Hood. Head armor.	은 재질의 사제 두건. 머리에 쓰는 방어구.	Серебряный капюшон жреца. Защита головы.
은 재질의 삼지창. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Silver Trident. Spear usable with Warrior skills. Attack range: 2.	은 재질의 삼지창. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Серебряный трезубец. Копьё для навыков воина. Дальность атаки: 2.
은 재질의 성채 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Silver Fortress Shield. Offhand shield. Can block attacks.	은 재질의 성채 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Серебряный щит-крепость. Щит для второй руки. Позволяет блокировать атаки.
은 재질의 손도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Silver Hand Axe. Heavy melee weapon. No dedicated class skills.	은 재질의 손도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Серебряный топорик. Тяжёлое оружие ближнего боя. Без специальных классовых навыков.
은 재질의 숏소드. 전사 스킬에 쓸 수 있는 검.	Silver Shortsword. Sword usable with Warrior skills.	은 재질의 숏소드. 전사 스킬에 쓸 수 있는 검.	Короткий серебряный меч. Меч для навыков воина.
은 재질의 수염 도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Silver Bearded Axe. Heavy melee weapon. No dedicated class skills.	은 재질의 수염 도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Серебряный бородовидный топор. Тяжёлое оружие ближнего боя. Без специальных классовых навыков.
은 재질의 수정 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Silver Crystal Staff. Staff usable with Mage skills.	은 재질의 수정 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Серебряный кристальный посох. Посох для навыков мага.
은 재질의 시미터. 전사 스킬에 쓸 수 있는 검.	Silver Scimitar. Sword usable with Warrior skills.	은 재질의 시미터. 전사 스킬에 쓸 수 있는 검.	Серебряный скимитар. Меч для навыков воина.
은 재질의 십자 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Silver Cross Wand. Wand for magical basic attacks. Mage skills require a staff.	은 재질의 십자 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Серебряный крестообразный жезл. Жезл для обычных магических атак. Для навыков мага нужен посох.
은 재질의 십자창. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Silver Cross Spear. Spear usable with Warrior skills. Attack range: 2.	은 재질의 십자창. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Серебряное крестообразное копьё. Копьё для навыков воина. Дальность атаки: 2.
은 재질의 쌍두 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Silver Twin-Headed Staff. Staff usable with Mage skills.	은 재질의 쌍두 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Серебряный двуглавый посох. Посох для навыков мага.
은 재질의 암살자 두건. 머리에 쓰는 방어구.	Silver Assassin Hood. Head armor.	은 재질의 암살자 두건. 머리에 쓰는 방어구.	Серебряный капюшон убийцы. Защита головы.
은 재질의 양날 도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Silver Double-Bladed Axe. Heavy melee weapon. No dedicated class skills.	은 재질의 양날 도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Серебряная двулезвийная секира. Тяжёлое оружие ближнего боя. Без специальных классовых навыков.
은 재질의 여행자 장화. 발에 신는 방어구.	Silver Traveler Boots. Foot armor.	은 재질의 여행자 장화. 발에 신는 방어구.	Серебряные сапоги путника. Защита ног.
은 재질의 연 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Silver Kite Shield. Offhand shield. Can block attacks.	은 재질의 연 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Серебряный каплевидный щит. Щит для второй руки. Позволяет блокировать атаки.
은 재질의 예복. 몸에 입는 방어구.	Silver Ceremonial Robe. Body armor.	은 재질의 예복. 몸에 입는 방어구.	Серебряное церемониальное одеяние. Защита тела.
은 재질의 외투. 몸에 입는 방어구.	Silver Coat. Body armor.	은 재질의 외투. 몸에 입는 방어구.	Серебряное пальто. Защита тела.
은 재질의 원형 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Silver Round Shield. Offhand shield. Can block attacks.	은 재질의 원형 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Серебряный круглый щит. Щит для второй руки. Позволяет блокировать атаки.
은 재질의 육중한 곤봉. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Silver Heavy Cudgel. Armor-piercing blunt weapon. No dedicated class skills.	은 재질의 육중한 곤봉. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Серебряная тяжёлая дубинка. Дробящее оружие с пробитием брони. Без специальных классовых навыков.
은 재질의 의식용 단검. 도적 스킬에 쓸 수 있는 단검.	Silver Ritual Dagger. Dagger usable with Rogue skills.	은 재질의 의식용 단검. 도적 스킬에 쓸 수 있는 단검.	Серебряный ритуальный кинжал. Кинжал для навыков разбойника.
은 재질의 인장 반지. 반지 칸에 끼우는 장신구.	Silver Signet Ring. Accessory for a ring slot.	은 재질의 인장 반지. 반지 칸에 끼우는 장신구.	Серебряный перстень-печатка. Аксессуар для ячейки кольца.
은 재질의 장궁. 궁수 스킬에 쓸 수 있는 활.	Silver Longbow. Bow usable with Archer skills.	은 재질의 장궁. 궁수 스킬에 쓸 수 있는 활.	Серебряный длинный лук. Лук для навыков лучника.
은 재질의 장창. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Silver Long Spear. Spear usable with Warrior skills. Attack range: 2.	은 재질의 장창. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Серебряное длинное копьё. Копьё для навыков воина. Дальность атаки: 2.
은 재질의 전투 도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Silver Battle Axe. Heavy melee weapon. No dedicated class skills.	은 재질의 전투 도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Серебряный боевой топор. Тяжёлое оружие ближнего боя. Без специальных классовых навыков.
은 재질의 전투 망치. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Silver War Hammer. Armor-piercing blunt weapon. No dedicated class skills.	은 재질의 전투 망치. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Серебряный боевой молот. Дробящее оружие с пробитием брони. Без специальных классовых навыков.
은 재질의 전투 활. 궁수 스킬에 쓸 수 있는 활.	Silver War Bow. Bow usable with Archer skills.	은 재질의 전투 활. 궁수 스킬에 쓸 수 있는 활.	Серебряный боевой лук. Лук для навыков лучника.
은 재질의 정강이 장화. 발에 신는 방어구.	Silver Shin Guard Boots. Foot armor.	은 재질의 정강이 장화. 발에 신는 방어구.	Серебряные сапоги с поножами. Защита ног.
은 재질의 조각 반지. 반지 칸에 끼우는 장신구.	Silver Carved Ring. Accessory for a ring slot.	은 재질의 조각 반지. 반지 칸에 끼우는 장신구.	Серебряное резное кольцо. Аксессуар для ячейки кольца.
은 재질의 조끼. 몸에 입는 방어구.	Silver Vest. Body armor.	은 재질의 조끼. 몸에 입는 방어구.	Серебряный жилет. Защита тела.
은 재질의 중갑. 몸에 입는 방어구.	Silver Heavy Armor. Body armor.	은 재질의 중갑. 몸에 입는 방어구.	Серебряный тяжёлый доспех. Защита тела.
은 재질의 중장 장화. 발에 신는 방어구.	Silver Heavy Boots. Foot armor.	은 재질의 중장 장화. 발에 신는 방어구.	Серебряные тяжёлые сапоги. Защита ног.
은 재질의 징 박힌 대곤봉. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Silver Studded Greatclub. Armor-piercing blunt weapon. No dedicated class skills.	은 재질의 징 박힌 대곤봉. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Серебряная большая шипастая палица. Дробящее оружие с пробитием брони. Без специальных классовых навыков.
은 재질의 창끝 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Silver Spearpoint Wand. Wand for magical basic attacks. Mage skills require a staff.	은 재질의 창끝 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Серебряный жезл с наконечником копья. Жезл для обычных магических атак. Для навыков мага нужен посох.
은 재질의 창날 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Silver Blade Staff. Staff usable with Mage skills.	은 재질의 창날 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Серебряный посох с клинком. Посох для навыков мага.
은 재질의 챙 넓은 모자. 머리에 쓰는 방어구.	Silver Wide-Brimmed Hat. Head armor.	은 재질의 챙 넓은 모자. 머리에 쓰는 방어구.	Серебряная широкополая шляпа. Защита головы.
은 재질의 처형인의 도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Silver Executioner Axe. Heavy melee weapon. No dedicated class skills.	은 재질의 처형인의 도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Серебряный топор палача. Тяжёлое оружие ближнего боя. Без специальных классовых навыков.
은 재질의 천 두건. 머리에 쓰는 방어구.	Silver Cloth Hood. Head armor.	은 재질의 천 두건. 머리에 쓰는 방어구.	Серебряный тканевый капюшон. Защита головы.
은 재질의 철 신발. 발에 신는 방어구.	Silver Iron Shoes. Foot armor.	은 재질의 철 신발. 발에 신는 방어구.	Серебряные башмаки железного образца. Защита ног.
은 재질의 철퇴. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Silver Mace. Armor-piercing blunt weapon. No dedicated class skills.	은 재질의 철퇴. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Серебряная булава. Дробящее оружие с пробитием брони. Без специальных классовых навыков.
은 재질의 카람빗. 도적 스킬에 쓸 수 있는 단검.	Silver Karambit. Dagger usable with Rogue skills.	은 재질의 카람빗. 도적 스킬에 쓸 수 있는 단검.	Серебряный керамбит. Кинжал для навыков разбойника.
은 재질의 쿠크리. 도적 스킬에 쓸 수 있는 단검.	Silver Kukri. Dagger usable with Rogue skills.	은 재질의 쿠크리. 도적 스킬에 쓸 수 있는 단검.	Серебряный кукри. Кинжал для навыков разбойника.
은 재질의 탑 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Silver Tower Shield. Offhand shield. Can block attacks.	은 재질의 탑 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Серебряный башенный щит. Щит для второй руки. Позволяет блокировать атаки.
은 재질의 통 투구. 머리에 쓰는 방어구.	Silver Great Helm. Head armor.	은 재질의 통 투구. 머리에 쓰는 방어구.	Серебряный топфхельм. Защита головы.
은 재질의 파르티잔. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Silver Partisan. Spear usable with Warrior skills. Attack range: 2.	은 재질의 파르티잔. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Серебряный протазан. Копьё для навыков воина. Дальность атаки: 2.
은 재질의 판금 갑옷. 몸에 입는 방어구.	Silver Plate Armor. Body armor.	은 재질의 판금 갑옷. 몸에 입는 방어구.	Серебряный латный доспех. Защита тела.
은 재질의 팔시온. 전사 스킬에 쓸 수 있는 검.	Silver Falchion. Sword usable with Warrior skills.	은 재질의 팔시온. 전사 스킬에 쓸 수 있는 검.	Серебряный фальшион. Меч для навыков воина.
은 재질의 펜던트. 목걸이 칸에 거는 장신구.	Silver Pendant. Accessory for the necklace slot.	은 재질의 펜던트. 목걸이 칸에 거는 장신구.	Серебряный кулон. Аксессуар для ячейки ожерелья.
은 재질의 할버드. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Silver Halberd. Spear usable with Warrior skills. Attack range: 2.	은 재질의 할버드. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Серебряная алебарда. Копьё для навыков воина. Дальность атаки: 2.
은 재질의 합성궁. 궁수 스킬에 쓸 수 있는 활.	Silver Composite Bow. Bow usable with Archer skills.	은 재질의 합성궁. 궁수 스킬에 쓸 수 있는 활.	Серебряный составной лук. Лук для навыков лучника.
은 재질의 현자의 모자. 머리에 쓰는 방어구.	Silver Sage Hat. Head armor.	은 재질의 현자의 모자. 머리에 쓰는 방어구.	Серебряная шляпа мудреца. Защита головы.
은 재질의 화살촉 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Silver Arrowhead Wand. Wand for magical basic attacks. Mage skills require a staff.	은 재질의 화살촉 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Серебряный жезл с наконечником стрелы. Жезл для обычных магических атак. Для навыков мага нужен посох.
은 재질의 횃불 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Silver Torch Wand. Wand for magical basic attacks. Mage skills require a staff.	은 재질의 횃불 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Серебряный жезл-факел. Жезл для обычных магических атак. Для навыков мага нужен посох.
은 재질의 히터 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Silver Heater Shield. Offhand shield. Can block attacks.	은 재질의 히터 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Серебряный треугольный щит. Щит для второй руки. Позволяет блокировать атаки.
은 전투 도끼	Silver Battle Axe	은 전투 도끼	Серебряный боевой топор
은 전투 망치	Silver War Hammer	은 전투 망치	Серебряный боевой молот
은 전투 활	Silver War Bow	은 전투 활	Серебряный боевой лук
은 정강이 장화	Silver Shin Guard Boots	은 정강이 장화	Серебряные сапоги с поножами
은 조각 반지	Silver Carved Ring	은 조각 반지	Серебряное резное кольцо
은 조끼	Silver Vest	은 조끼	Серебряный жилет
은 주괴	Silver Ingot	은 주괴	Серебряный слиток
은 주괴. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Silver Ingot. Trade material. Can be sold to shops; cannot be used.	은 주괴. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Серебряный слиток. Торговый материал. Можно продать в магазине, нельзя использовать.
은 중갑	Silver Heavy Armor	은 중갑	Серебряный тяжёлый доспех
은 중장 장화	Silver Heavy Boots	은 중장 장화	Серебряные тяжёлые сапоги
은 징 박힌 대곤봉	Silver Studded Greatclub	은 징 박힌 대곤봉	Серебряная большая шипастая палица
은 창끝 완드	Silver Spearpoint Wand	은 창끝 완드	Серебряный жезл с наконечником копья
은 창날 지팡이	Silver Blade Staff	은 창날 지팡이	Серебряный посох с клинком
은 챙 넓은 모자	Silver Wide-Brimmed Hat	은 챙 넓은 모자	Серебряная широкополая шляпа
은 처형인의 도끼	Silver Executioner Axe	은 처형인의 도끼	Серебряный топор палача
은 천 두건	Silver Cloth Hood	은 천 두건	Серебряный тканевый капюшон
은 철 신발	Silver Iron Shoes	은 철 신발	Серебряные башмаки железного образца
은 철퇴	Silver Mace	은 철퇴	Серебряная булава
은 카람빗	Silver Karambit	은 카람빗	Серебряный керамбит
은 쿠크리	Silver Kukri	은 쿠크리	Серебряный кукри
은 탑 방패	Silver Tower Shield	은 탑 방패	Серебряный башенный щит
은 통 투구	Silver Great Helm	은 통 투구	Серебряный топфхельм
은 파르티잔	Silver Partisan	은 파르티잔	Серебряный протазан
은 판금 갑옷	Silver Plate Armor	은 판금 갑옷	Серебряный латный доспех
은 팔시온	Silver Falchion	은 팔시온	Серебряный фальшион
은 펜던트	Silver Pendant	은 펜던트	Серебряный кулон
은 할버드	Silver Halberd	은 할버드	Серебряная алебарда
은 합성궁	Silver Composite Bow	은 합성궁	Серебряный составной лук
은 현자의 모자	Silver Sage Hat	은 현자의 모자	Серебряная шляпа мудреца
은 화살촉 완드	Silver Arrowhead Wand	은 화살촉 완드	Серебряный жезл с наконечником стрелы
은 활골무	Silver Thumb Ring	은 활골무	Серебряное кольцо лучника
은 횃불 완드	Silver Torch Wand	은 횃불 완드	Серебряный жезл-факел
은 히터 방패	Silver Heater Shield	은 히터 방패	Серебряный треугольный щит
은빛 가지	Silver Eggplant	은빛 가지	Серебристый баклажан
은빛 감자	Silver Potato	은빛 감자	Серебристый картофель
은빛 고추	Silver Chili Pepper	은빛 고추	Серебристый перец чили
은빛 당근	Silver Carrot	은빛 당근	Серебристая морковь
은빛 대파	Silver Green Onion	은빛 대파	Серебристый зелёный лук
은빛 무	Silver Radish	은빛 무	Серебристая редька
은빛 바나나	Silver Banana	은빛 바나나	Серебристый банан
은빛 배	Silver Pear	은빛 배	Серебристая груша
은빛 사과	Silver Apple	은빛 사과	Серебристое яблоко
은빛 수박	Silver Watermelon	은빛 수박	Серебристый арбуз
은빛 아보카도	Silver Avocado	은빛 아보카도	Серебристое авокадо
은빛 양파	Silver Onion	은빛 양파	Серебристый лук
은빛 파인애플	Silver Pineapple	은빛 파인애플	Серебристый ананас
은빛 포도	Silver Grapes	은빛 포도	Серебристый виноград
잘 익은 가지	Ripe Eggplant	잘 익은 가지	Спелый баклажан
잘 익은 감자	Ripe Potato	잘 익은 감자	Спелый картофель
잘 익은 고추	Ripe Chili Pepper	잘 익은 고추	Спелый перец чили
잘 익은 당근	Ripe Carrot	잘 익은 당근	Спелая морковь
잘 익은 대파	Ripe Green Onion	잘 익은 대파	Спелый зелёный лук
잘 익은 무	Ripe Radish	잘 익은 무	Спелая редька
잘 익은 바나나	Ripe Banana	잘 익은 바나나	Спелый банан
잘 익은 배	Ripe Pear	잘 익은 배	Спелая груша
잘 익은 사과	Ripe Apple	잘 익은 사과	Спелое яблоко
잘 익은 수박	Ripe Watermelon	잘 익은 수박	Спелый арбуз
잘 익은 아보카도	Ripe Avocado	잘 익은 아보카도	Спелое авокадо
잘 익은 양파	Ripe Onion	잘 익은 양파	Спелый лук
잘 익은 파인애플	Ripe Pineapple	잘 익은 파인애플	Спелый ананас
잘 익은 포도	Ripe Grapes	잘 익은 포도	Спелый виноград
잿빛 정신 물약 (각진 병, 대)	Large Ashen Spirit Potion (Square Bottle)	잿빛 정신 물약 (각진 병, 대)	Большое пепельное зелье духа в угловатом флаконе
잿빛 정신 물약 (각진 병, 소)	Small Ashen Spirit Potion (Square Bottle)	잿빛 정신 물약 (각진 병, 소)	Малое пепельное зелье духа в угловатом флаконе
잿빛 정신 물약 (각진 병, 중)	Medium Ashen Spirit Potion (Square Bottle)	잿빛 정신 물약 (각진 병, 중)	Среднее пепельное зелье духа в угловатом флаконе
잿빛 정신 물약 (둥근 플라스크, 대)	Large Ashen Spirit Potion (Round Flask)	잿빛 정신 물약 (둥근 플라스크, 대)	Большое пепельное зелье духа в круглой колбе
잿빛 정신 물약 (둥근 플라스크, 소)	Small Ashen Spirit Potion (Round Flask)	잿빛 정신 물약 (둥근 플라스크, 소)	Малое пепельное зелье духа в круглой колбе
잿빛 정신 물약 (둥근 플라스크, 중)	Medium Ashen Spirit Potion (Round Flask)	잿빛 정신 물약 (둥근 플라스크, 중)	Среднее пепельное зелье духа в круглой колбе
잿빛 정신 물약 (마름모 병, 대)	Large Ashen Spirit Potion (Diamond Bottle)	잿빛 정신 물약 (마름모 병, 대)	Большое пепельное зелье духа в ромбовидном флаконе
잿빛 정신 물약 (마름모 병, 소)	Small Ashen Spirit Potion (Diamond Bottle)	잿빛 정신 물약 (마름모 병, 소)	Малое пепельное зелье духа в ромбовидном флаконе
잿빛 정신 물약 (마름모 병, 중)	Medium Ashen Spirit Potion (Diamond Bottle)	잿빛 정신 물약 (마름모 병, 중)	Среднее пепельное зелье духа в ромбовидном флаконе
잿빛 정신 물약 (물방울 병, 대)	Large Ashen Spirit Potion (Teardrop Bottle)	잿빛 정신 물약 (물방울 병, 대)	Большое пепельное зелье духа в флаконе-капле
잿빛 정신 물약 (물방울 병, 소)	Small Ashen Spirit Potion (Teardrop Bottle)	잿빛 정신 물약 (물방울 병, 소)	Малое пепельное зелье духа в флаконе-капле
잿빛 정신 물약 (물방울 병, 중)	Medium Ashen Spirit Potion (Teardrop Bottle)	잿빛 정신 물약 (물방울 병, 중)	Среднее пепельное зелье духа в флаконе-капле
잿빛 정신 물약 (시험관, 대)	Large Ashen Spirit Potion (Test Tube)	잿빛 정신 물약 (시험관, 대)	Большое пепельное зелье духа в пробирке
잿빛 정신 물약 (시험관, 소)	Small Ashen Spirit Potion (Test Tube)	잿빛 정신 물약 (시험관, 소)	Малое пепельное зелье духа в пробирке
잿빛 정신 물약 (시험관, 중)	Medium Ashen Spirit Potion (Test Tube)	잿빛 정신 물약 (시험관, 중)	Среднее пепельное зелье духа в пробирке
잿빛 정신 물약 (원뿔 플라스크, 대)	Large Ashen Spirit Potion (Conical Flask)	잿빛 정신 물약 (원뿔 플라스크, 대)	Большое пепельное зелье духа в конической колбе
잿빛 정신 물약 (원뿔 플라스크, 소)	Small Ashen Spirit Potion (Conical Flask)	잿빛 정신 물약 (원뿔 플라스크, 소)	Малое пепельное зелье духа в конической колбе
잿빛 정신 물약 (원뿔 플라스크, 중)	Medium Ashen Spirit Potion (Conical Flask)	잿빛 정신 물약 (원뿔 플라스크, 중)	Среднее пепельное зелье духа в конической колбе
잿빛 정신 물약 (장식 병, 소)	Small Ashen Spirit Potion (Ornate Bottle)	잿빛 정신 물약 (장식 병, 소)	Малое пепельное зелье духа в декоративном флаконе
잿빛 정신 물약 (장식 병, 중)	Medium Ashen Spirit Potion (Ornate Bottle)	잿빛 정신 물약 (장식 병, 중)	Среднее пепельное зелье духа в декоративном флаконе
잿빛 정신 물약 (호리병, 대)	Large Ashen Spirit Potion (Gourd Bottle)	잿빛 정신 물약 (호리병, 대)	Большое пепельное зелье духа в флаконе-горлянке
잿빛 정신 물약 (호리병, 소)	Small Ashen Spirit Potion (Gourd Bottle)	잿빛 정신 물약 (호리병, 소)	Малое пепельное зелье духа в флаконе-горлянке
잿빛 정신 물약 (호리병, 중)	Medium Ashen Spirit Potion (Gourd Bottle)	잿빛 정신 물약 (호리병, 중)	Среднее пепельное зелье духа в флаконе-горлянке
청동 가는 반지	Bronze Thin Ring	청동 가는 반지	Бронзовое тонкое кольцо
청동 가는 완드	Bronze Slim Wand	청동 가는 완드	Бронзовый тонкий жезл
청동 가면 두건	Bronze Masked Hood	청동 가면 두건	Бронзовый капюшон с маской
청동 가시 장화	Bronze Spiked Boots	청동 가시 장화	Бронзовые шипованные сапоги
청동 가시 철퇴	Bronze Spiked Mace	청동 가시 철퇴	Бронзовая шипастая булава
청동 가죽 상의	Bronze Leather Tunic	청동 가죽 상의	Бронзовая туника с кожаной отделкой
청동 가죽 신발	Bronze Leather Shoes	청동 가죽 신발	Бронзовые башмаки с кожаной отделкой
청동 갈고리 지팡이	Bronze Hooked Staff	청동 갈고리 지팡이	Бронзовый посох с крюком
청동 갈퀴 지팡이	Bronze Rake Staff	청동 갈퀴 지팡이	Бронзовый посох с зубцами
청동 강철 장화	Bronze Steel Boots	청동 강철 장화	Бронзовые сапоги стального образца
청동 강화 장화	Bronze Reinforced Boots	청동 강화 장화	Бронзовые усиленные сапоги
청동 강화 흉갑	Bronze Reinforced Breastplate	청동 강화 흉갑	Бронзовый усиленный нагрудник
청동 결정 오브	Bronze Crystal Orb	청동 결정 오브	Бронзовая кристальная сфера
청동 결정 파편	Bronze Crystal Shard	청동 결정 파편	Бронзовый осколок кристалла
청동 결정 파편. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Bronze Crystal Shard. Trade material. Can be sold to shops; cannot be used.	청동 결정 파편. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Бронзовый осколок кристалла. Торговый материал. Можно продать в магазине, нельзя использовать.
청동 고대 마법서	Bronze Ancient Grimoire	청동 고대 마법서	Бронзовый древний гримуар
청동 고대 목걸이	Bronze Ancient Necklace	청동 고대 목걸이	Бронзовое древнее ожерелье
청동 고리 목걸이	Bronze Loop Necklace	청동 고리 목걸이	Бронзовое ожерелье с кольцом
청동 고리 반지	Bronze Loop Ring	청동 고리 반지	Бронзовое кольцо-петля
청동 고리 오브	Bronze Ringed Orb	청동 고리 오브	Бронзовая сфера с кольцом
청동 고리 지팡이	Bronze Ring Staff	청동 고리 지팡이	Бронзовый посох с кольцом
청동 곡단검	Bronze Curved Dagger	청동 곡단검	Бронзовый изогнутый кинжал
청동 곤봉	Bronze Cudgel	청동 곤봉	Бронзовая дубинка
청동 광석	Bronze Ore	청동 광석	Бронзовая руда
청동 광석 덩어리	Bronze Ore Chunk	청동 광석 덩어리	Кусок бронзовой руды
청동 광석 덩어리. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Bronze Ore Chunk. Trade material. Can be sold to shops; cannot be used.	청동 광석 덩어리. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Кусок бронзовой руды. Торговый материал. Можно продать в магазине, нельзя использовать.
청동 광석 조각	Bronze Ore Fragment	청동 광석 조각	Обломок бронзовой руды
청동 광석 조각. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Bronze Ore Fragment. Trade material. Can be sold to shops; cannot be used.	청동 광석 조각. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Обломок бронзовой руды. Торговый материал. Можно продать в магазине, нельзя использовать.
청동 광석. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Bronze Ore. Trade material. Can be sold to shops; cannot be used.	청동 광석. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Бронзовая руда. Торговый материал. Можно продать в магазине, нельзя использовать.
청동 구슬 목걸이	Bronze Beaded Necklace	청동 구슬 목걸이	Бронзовое ожерелье из бусин
청동 굽은 고깔모자	Bronze Bent Pointed Hat	청동 굽은 고깔모자	Бронзовый загнутый колпак
청동 그레이트소드	Bronze Greatsword	청동 그레이트소드	Бронзовый двуручный меч
청동 그레이트액스	Bronze Greataxe	청동 그레이트액스	Бронзовая двуручная секира
청동 글레이브	Bronze Glaive	청동 글레이브	Бронзовая глефа
청동 금박 마법서	Bronze Gilded Grimoire	청동 금박 마법서	Бронзовый гримуар с позолотой
청동 기사 갑옷	Bronze Knight Armor	청동 기사 갑옷	Бронзовые рыцарские доспехи
청동 기사 장화	Bronze Knight Boots	청동 기사 장화	Бронзовые рыцарские сапоги
청동 기사 투구	Bronze Knight Helmet	청동 기사 투구	Бронзовый рыцарский шлем
청동 깃털 투구	Bronze Feathered Helmet	청동 깃털 투구	Бронзовый шлем с пером
청동 꽃 장식 지팡이	Bronze Floral Staff	청동 꽃 장식 지팡이	Бронзовый посох с цветочным узором
청동 끈 장화	Bronze Laced Boots	청동 끈 장화	Бронзовые сапоги на шнуровке
청동 나선 완드	Bronze Spiral Wand	청동 나선 완드	Бронзовый спиральный жезл
청동 날개 반지	Bronze Winged Ring	청동 날개 반지	Бронзовое крылатое кольцо
청동 날개 오브	Bronze Winged Orb	청동 날개 오브	Бронзовая крылатая сфера
청동 날개 장화	Bronze Winged Boots	청동 날개 장화	Бронзовые крылатые сапоги
청동 날개 지팡이	Bronze Winged Staff	청동 날개 지팡이	Бронзовый крылатый посох
청동 낡은 마법서	Bronze Worn Grimoire	청동 낡은 마법서	Бронзовый потрёпанный гримуар
청동 누비옷	Bronze Quilted Jacket	청동 누비옷	Бронзовая стёганка
청동 눈물 목걸이	Bronze Teardrop Necklace	청동 눈물 목걸이	Бронзовое ожерелье-капля
청동 단창	Bronze Short Spear	청동 단창	Бронзовое короткое копьё
청동 달 지팡이	Bronze Moon Staff	청동 달 지팡이	Бронзовый лунный посох
청동 대궁	Bronze Greatbow	청동 대궁	Бронзовый большой лук
청동 대마법사 모자	Bronze Archmage Hat	청동 대마법사 모자	Бронзовая шляпа архимага
청동 두꺼운 마법서	Bronze Thick Grimoire	청동 두꺼운 마법서	Бронзовый толстый гримуар
청동 두꺼운 주괴	Bronze Thick Ingot	청동 두꺼운 주괴	Бронзовый толстый слиток
청동 두꺼운 주괴. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Bronze Thick Ingot. Trade material. Can be sold to shops; cannot be used.	청동 두꺼운 주괴. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Бронзовый толстый слиток. Торговый материал. Можно продать в магазине, нельзя использовать.
청동 롱소드	Bronze Longsword	청동 롱소드	Бронзовый длинный меч
청동 룬 마법서	Bronze Runic Grimoire	청동 룬 마법서	Бронзовый рунический гримуар
청동 마력 오브	Bronze Mana Orb	청동 마력 오브	Бронзовая сфера маны
청동 마법사 모자	Bronze Wizard Hat	청동 마법사 모자	Бронзовая шляпа мага
청동 만고슈	Bronze Main-Gauche	청동 만고슈	Бронзовый мэн-гош
청동 망치 지팡이	Bronze Hammer Staff	청동 망치 지팡이	Бронзовый посох-молот
청동 망토 두건	Bronze Cloak Hood	청동 망토 두건	Бронзовый капюшон плаща
청동 망토 상의	Bronze Cloaked Tunic	청동 망토 상의	Бронзовая туника с плащом
청동 메달	Bronze Medallion	청동 메달	Бронзовый медальон
청동 몽둥이	Bronze Club	청동 몽둥이	Бронзовая палица
청동 문양 마법서	Bronze Patterned Grimoire	청동 문양 마법서	Бронзовый гримуар с узором
청동 문장 방패	Bronze Heraldic Shield	청동 문장 방패	Бронзовый геральдический щит
청동 민 반지	Bronze Plain Ring	청동 민 반지	Бронзовое простое кольцо
청동 바스타드 소드	Bronze Bastard Sword	청동 바스타드 소드	Бронзовый полуторный меч
청동 박쥐 날개 지팡이	Bronze Batwing Staff	청동 박쥐 날개 지팡이	Бронзовый посох с крыльями летучей мыши
청동 반곡궁	Bronze Recurve Bow	청동 반곡궁	Бронзовый рекурсивный лук
청동 반월 도끼	Bronze Crescent Axe	청동 반월 도끼	Бронзовая секира-полумесяц
청동 버클러	Bronze Buckler	청동 버클러	Бронзовый баклер
청동 별 모자	Bronze Star Hat	청동 별 모자	Бронзовая звёздная шляпа
청동 별 오브	Bronze Star Orb	청동 별 오브	Бронзовая звёздная сфера
청동 별 지팡이	Bronze Star Staff	청동 별 지팡이	Бронзовый звёздный посох
청동 볏 투구	Bronze Crested Helmet	청동 볏 투구	Бронзовый шлем с гребнем
청동 보석 반지	Bronze Gem Ring	청동 보석 반지	Бронзовое кольцо с камнем
청동 보조 단검	Bronze Offhand Dagger	청동 보조 단검	Бронзовый вспомогательный кинжал
청동 보주 완드	Bronze Orb Wand	청동 보주 완드	Бронзовый жезл со сферой
청동 보주 지팡이	Bronze Orb Staff	청동 보주 지팡이	Бронзовый посох со сферой
청동 봉인 마법서	Bronze Sealed Grimoire	청동 봉인 마법서	Бронзовый запечатанный гримуар
청동 봉인 오브	Bronze Sealed Orb	청동 봉인 오브	Бронзовая запечатанная сфера
청동 부적 목걸이	Bronze Amulet Necklace	청동 부적 목걸이	Бронзовое ожерелье-амулет
청동 브로드소드	Bronze Broadsword	청동 브로드소드	Бронзовый палаш
청동 비늘 갑옷	Bronze Scale Armor	청동 비늘 갑옷	Бронзовый чешуйчатый доспех
청동 뿔 두건	Bronze Horned Hood	청동 뿔 두건	Бронзовый рогатый капюшон
청동 뿔 투구	Bronze Horned Helmet	청동 뿔 투구	Бронзовый рогатый шлем
청동 사냥 활	Bronze Hunting Bow	청동 사냥 활	Бронзовый охотничий лук
청동 사냥꾼 장화	Bronze Hunter Boots	청동 사냥꾼 장화	Бронзовые сапоги охотника
청동 사제 두건	Bronze Priest Hood	청동 사제 두건	Бронзовый капюшон жреца
청동 삼지창	Bronze Trident	청동 삼지창	Бронзовый трезубец
청동 성채 방패	Bronze Fortress Shield	청동 성채 방패	Бронзовый щит-крепость
청동 손도끼	Bronze Hand Axe	청동 손도끼	Бронзовый топорик
청동 수염 도끼	Bronze Bearded Axe	청동 수염 도끼	Бронзовый бородовидный топор
청동 수정 지팡이	Bronze Crystal Staff	청동 수정 지팡이	Бронзовый кристальный посох
청동 스틸레토	Bronze Stiletto	청동 스틸레토	Бронзовый стилет
청동 시미터	Bronze Scimitar	청동 시미터	Бронзовый скимитар
청동 십자 완드	Bronze Cross Wand	청동 십자 완드	Бронзовый крестообразный жезл
청동 십자창	Bronze Cross Spear	청동 십자창	Бронзовое крестообразное копьё
청동 쌍두 지팡이	Bronze Twin-Headed Staff	청동 쌍두 지팡이	Бронзовый двуглавый посох
청동 암살자 두건	Bronze Assassin Hood	청동 암살자 두건	Бронзовый капюшон убийцы
청동 양날 도끼	Bronze Double-Bladed Axe	청동 양날 도끼	Бронзовая двулезвийная секира
청동 여행자 장화	Bronze Traveler Boots	청동 여행자 장화	Бронзовые сапоги путника
청동 연 방패	Bronze Kite Shield	청동 연 방패	Бронзовый каплевидный щит
청동 예복	Bronze Ceremonial Robe	청동 예복	Бронзовое церемониальное одеяние
청동 외투	Bronze Coat	청동 외투	Бронзовое пальто
청동 원뿔 투구	Bronze Conical Helmet	청동 원뿔 투구	Бронзовый конический шлем
청동 원석	Bronze Raw Gem	청동 원석	Бронзовый необработанный камень
청동 원석. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Bronze Raw Gem. Trade material. Can be sold to shops; cannot be used.	청동 원석. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Бронзовый необработанный камень. Торговый материал. Можно продать в магазине, нельзя использовать.
청동 원형 방패	Bronze Round Shield	청동 원형 방패	Бронзовый круглый щит
청동 육중한 곤봉	Bronze Heavy Cudgel	청동 육중한 곤봉	Бронзовая тяжёлая дубинка
청동 의식용 단검	Bronze Ritual Dagger	청동 의식용 단검	Бронзовый ритуальный кинжал
청동 인장 반지	Bronze Signet Ring	청동 인장 반지	Бронзовый перстень-печатка
청동 작은 오브	Bronze Small Orb	청동 작은 오브	Бронзовая малая сфера
청동 장궁	Bronze Longbow	청동 장궁	Бронзовый длинный лук
청동 장창	Bronze Long Spear	청동 장창	Бронзовое длинное копьё
청동 재질의 가는 반지. 반지 칸에 끼우는 장신구.	Bronze Thin Ring. Accessory for a ring slot.	청동 재질의 가는 반지. 반지 칸에 끼우는 장신구.	Бронзовое тонкое кольцо. Аксессуар для ячейки кольца.
청동 재질의 가는 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Bronze Slim Wand. Wand for magical basic attacks. Mage skills require a staff.	청동 재질의 가는 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Бронзовый тонкий жезл. Жезл для обычных магических атак. Для навыков мага нужен посох.
청동 재질의 가면 두건. 머리에 쓰는 방어구.	Bronze Masked Hood. Head armor.	청동 재질의 가면 두건. 머리에 쓰는 방어구.	Бронзовый капюшон с маской. Защита головы.
청동 재질의 가시 장화. 발에 신는 방어구.	Bronze Spiked Boots. Foot armor.	청동 재질의 가시 장화. 발에 신는 방어구.	Бронзовые шипованные сапоги. Защита ног.
청동 재질의 가시 철퇴. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Bronze Spiked Mace. Armor-piercing blunt weapon. No dedicated class skills.	청동 재질의 가시 철퇴. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Бронзовая шипастая булава. Дробящее оружие с пробитием брони. Без специальных классовых навыков.
청동 재질의 가죽 상의. 몸에 입는 방어구.	Bronze Leather Tunic. Body armor.	청동 재질의 가죽 상의. 몸에 입는 방어구.	Бронзовая туника с кожаной отделкой. Защита тела.
청동 재질의 가죽 신발. 발에 신는 방어구.	Bronze Leather Shoes. Foot armor.	청동 재질의 가죽 신발. 발에 신는 방어구.	Бронзовые башмаки с кожаной отделкой. Защита ног.
청동 재질의 갈고리 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Bronze Hooked Staff. Staff usable with Mage skills.	청동 재질의 갈고리 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Бронзовый посох с крюком. Посох для навыков мага.
청동 재질의 갈퀴 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Bronze Rake Staff. Staff usable with Mage skills.	청동 재질의 갈퀴 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Бронзовый посох с зубцами. Посох для навыков мага.
청동 재질의 강철 장화. 발에 신는 방어구.	Bronze Steel Boots. Foot armor.	청동 재질의 강철 장화. 발에 신는 방어구.	Бронзовые сапоги стального образца. Защита ног.
청동 재질의 강화 장화. 발에 신는 방어구.	Bronze Reinforced Boots. Foot armor.	청동 재질의 강화 장화. 발에 신는 방어구.	Бронзовые усиленные сапоги. Защита ног.
청동 재질의 강화 흉갑. 몸에 입는 방어구.	Bronze Reinforced Breastplate. Body armor.	청동 재질의 강화 흉갑. 몸에 입는 방어구.	Бронзовый усиленный нагрудник. Защита тела.
청동 재질의 고대 목걸이. 목걸이 칸에 거는 장신구.	Bronze Ancient Necklace. Accessory for the necklace slot.	청동 재질의 고대 목걸이. 목걸이 칸에 거는 장신구.	Бронзовое древнее ожерелье. Аксессуар для ячейки ожерелья.
청동 재질의 고리 목걸이. 목걸이 칸에 거는 장신구.	Bronze Loop Necklace. Accessory for the necklace slot.	청동 재질의 고리 목걸이. 목걸이 칸에 거는 장신구.	Бронзовое ожерелье с кольцом. Аксессуар для ячейки ожерелья.
청동 재질의 고리 반지. 반지 칸에 끼우는 장신구.	Bronze Loop Ring. Accessory for a ring slot.	청동 재질의 고리 반지. 반지 칸에 끼우는 장신구.	Бронзовое кольцо-петля. Аксессуар для ячейки кольца.
청동 재질의 고리 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Bronze Ring Staff. Staff usable with Mage skills.	청동 재질의 고리 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Бронзовый посох с кольцом. Посох для навыков мага.
청동 재질의 곡단검. 도적 스킬에 쓸 수 있는 단검.	Bronze Curved Dagger. Dagger usable with Rogue skills.	청동 재질의 곡단검. 도적 스킬에 쓸 수 있는 단검.	Бронзовый изогнутый кинжал. Кинжал для навыков разбойника.
청동 재질의 곤봉. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Bronze Cudgel. Armor-piercing blunt weapon. No dedicated class skills.	청동 재질의 곤봉. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Бронзовая дубинка. Дробящее оружие с пробитием брони. Без специальных классовых навыков.
청동 재질의 구슬 목걸이. 목걸이 칸에 거는 장신구.	Bronze Beaded Necklace. Accessory for the necklace slot.	청동 재질의 구슬 목걸이. 목걸이 칸에 거는 장신구.	Бронзовое ожерелье из бусин. Аксессуар для ячейки ожерелья.
청동 재질의 굽은 고깔모자. 머리에 쓰는 방어구.	Bronze Bent Pointed Hat. Head armor.	청동 재질의 굽은 고깔모자. 머리에 쓰는 방어구.	Бронзовый загнутый колпак. Защита головы.
청동 재질의 그레이트소드. 전사 스킬에 쓸 수 있는 검.	Bronze Greatsword. Sword usable with Warrior skills.	청동 재질의 그레이트소드. 전사 스킬에 쓸 수 있는 검.	Бронзовый двуручный меч. Меч для навыков воина.
청동 재질의 그레이트액스. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Bronze Greataxe. Heavy melee weapon. No dedicated class skills.	청동 재질의 그레이트액스. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Бронзовая двуручная секира. Тяжёлое оружие ближнего боя. Без специальных классовых навыков.
청동 재질의 글레이브. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Bronze Glaive. Spear usable with Warrior skills. Attack range: 2.	청동 재질의 글레이브. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Бронзовая глефа. Копьё для навыков воина. Дальность атаки: 2.
청동 재질의 기사 갑옷. 몸에 입는 방어구.	Bronze Knight Armor. Body armor.	청동 재질의 기사 갑옷. 몸에 입는 방어구.	Бронзовые рыцарские доспехи. Защита тела.
청동 재질의 기사 장화. 발에 신는 방어구.	Bronze Knight Boots. Foot armor.	청동 재질의 기사 장화. 발에 신는 방어구.	Бронзовые рыцарские сапоги. Защита ног.
청동 재질의 기사 투구. 머리에 쓰는 방어구.	Bronze Knight Helmet. Head armor.	청동 재질의 기사 투구. 머리에 쓰는 방어구.	Бронзовый рыцарский шлем. Защита головы.
청동 재질의 깃털 투구. 머리에 쓰는 방어구.	Bronze Feathered Helmet. Head armor.	청동 재질의 깃털 투구. 머리에 쓰는 방어구.	Бронзовый шлем с пером. Защита головы.
청동 재질의 꽃 장식 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Bronze Floral Staff. Staff usable with Mage skills.	청동 재질의 꽃 장식 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Бронзовый посох с цветочным узором. Посох для навыков мага.
청동 재질의 끈 장화. 발에 신는 방어구.	Bronze Laced Boots. Foot armor.	청동 재질의 끈 장화. 발에 신는 방어구.	Бронзовые сапоги на шнуровке. Защита ног.
청동 재질의 나선 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Bronze Spiral Wand. Wand for magical basic attacks. Mage skills require a staff.	청동 재질의 나선 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Бронзовый спиральный жезл. Жезл для обычных магических атак. Для навыков мага нужен посох.
청동 재질의 날개 반지. 반지 칸에 끼우는 장신구.	Bronze Winged Ring. Accessory for a ring slot.	청동 재질의 날개 반지. 반지 칸에 끼우는 장신구.	Бронзовое крылатое кольцо. Аксессуар для ячейки кольца.
청동 재질의 날개 장화. 발에 신는 방어구.	Bronze Winged Boots. Foot armor.	청동 재질의 날개 장화. 발에 신는 방어구.	Бронзовые крылатые сапоги. Защита ног.
청동 재질의 날개 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Bronze Winged Staff. Staff usable with Mage skills.	청동 재질의 날개 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Бронзовый крылатый посох. Посох для навыков мага.
청동 재질의 누비옷. 몸에 입는 방어구.	Bronze Quilted Jacket. Body armor.	청동 재질의 누비옷. 몸에 입는 방어구.	Бронзовая стёганка. Защита тела.
청동 재질의 눈물 목걸이. 목걸이 칸에 거는 장신구.	Bronze Teardrop Necklace. Accessory for the necklace slot.	청동 재질의 눈물 목걸이. 목걸이 칸에 거는 장신구.	Бронзовое ожерелье-капля. Аксессуар для ячейки ожерелья.
청동 재질의 단창. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Bronze Short Spear. Spear usable with Warrior skills. Attack range: 2.	청동 재질의 단창. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Бронзовое короткое копьё. Копьё для навыков воина. Дальность атаки: 2.
청동 재질의 달 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Bronze Moon Staff. Staff usable with Mage skills.	청동 재질의 달 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Бронзовый лунный посох. Посох для навыков мага.
청동 재질의 대궁. 궁수 스킬에 쓸 수 있는 활.	Bronze Greatbow. Bow usable with Archer skills.	청동 재질의 대궁. 궁수 스킬에 쓸 수 있는 활.	Бронзовый большой лук. Лук для навыков лучника.
청동 재질의 대마법사 모자. 머리에 쓰는 방어구.	Bronze Archmage Hat. Head armor.	청동 재질의 대마법사 모자. 머리에 쓰는 방어구.	Бронзовая шляпа архимага. Защита головы.
청동 재질의 롱소드. 전사 스킬에 쓸 수 있는 검.	Bronze Longsword. Sword usable with Warrior skills.	청동 재질의 롱소드. 전사 스킬에 쓸 수 있는 검.	Бронзовый длинный меч. Меч для навыков воина.
청동 재질의 마법사 모자. 머리에 쓰는 방어구.	Bronze Wizard Hat. Head armor.	청동 재질의 마법사 모자. 머리에 쓰는 방어구.	Бронзовая шляпа мага. Защита головы.
청동 재질의 만고슈. 도적 스킬에 쓸 수 있는 단검.	Bronze Main-Gauche. Dagger usable with Rogue skills.	청동 재질의 만고슈. 도적 스킬에 쓸 수 있는 단검.	Бронзовый мэн-гош. Кинжал для навыков разбойника.
청동 재질의 망치 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Bronze Hammer Staff. Staff usable with Mage skills.	청동 재질의 망치 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Бронзовый посох-молот. Посох для навыков мага.
청동 재질의 망토 두건. 머리에 쓰는 방어구.	Bronze Cloak Hood. Head armor.	청동 재질의 망토 두건. 머리에 쓰는 방어구.	Бронзовый капюшон плаща. Защита головы.
청동 재질의 망토 상의. 몸에 입는 방어구.	Bronze Cloaked Tunic. Body armor.	청동 재질의 망토 상의. 몸에 입는 방어구.	Бронзовая туника с плащом. Защита тела.
청동 재질의 메달. 목걸이 칸에 거는 장신구.	Bronze Medallion. Accessory for the necklace slot.	청동 재질의 메달. 목걸이 칸에 거는 장신구.	Бронзовый медальон. Аксессуар для ячейки ожерелья.
청동 재질의 몽둥이. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Bronze Club. Armor-piercing blunt weapon. No dedicated class skills.	청동 재질의 몽둥이. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Бронзовая палица. Дробящее оружие с пробитием брони. Без специальных классовых навыков.
청동 재질의 문장 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Bronze Heraldic Shield. Offhand shield. Can block attacks.	청동 재질의 문장 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Бронзовый геральдический щит. Щит для второй руки. Позволяет блокировать атаки.
청동 재질의 민 반지. 반지 칸에 끼우는 장신구.	Bronze Plain Ring. Accessory for a ring slot.	청동 재질의 민 반지. 반지 칸에 끼우는 장신구.	Бронзовое простое кольцо. Аксессуар для ячейки кольца.
청동 재질의 바스타드 소드. 전사 스킬에 쓸 수 있는 검.	Bronze Bastard Sword. Sword usable with Warrior skills.	청동 재질의 바스타드 소드. 전사 스킬에 쓸 수 있는 검.	Бронзовый полуторный меч. Меч для навыков воина.
청동 재질의 박쥐 날개 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Bronze Batwing Staff. Staff usable with Mage skills.	청동 재질의 박쥐 날개 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Бронзовый посох с крыльями летучей мыши. Посох для навыков мага.
청동 재질의 반곡궁. 궁수 스킬에 쓸 수 있는 활.	Bronze Recurve Bow. Bow usable with Archer skills.	청동 재질의 반곡궁. 궁수 스킬에 쓸 수 있는 활.	Бронзовый рекурсивный лук. Лук для навыков лучника.
청동 재질의 반월 도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Bronze Crescent Axe. Heavy melee weapon. No dedicated class skills.	청동 재질의 반월 도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Бронзовая секира-полумесяц. Тяжёлое оружие ближнего боя. Без специальных классовых навыков.
청동 재질의 버클러. 보조 손에 드는 방패. 공격을 막을 수 있다.	Bronze Buckler. Offhand shield. Can block attacks.	청동 재질의 버클러. 보조 손에 드는 방패. 공격을 막을 수 있다.	Бронзовый баклер. Щит для второй руки. Позволяет блокировать атаки.
청동 재질의 별 모자. 머리에 쓰는 방어구.	Bronze Star Hat. Head armor.	청동 재질의 별 모자. 머리에 쓰는 방어구.	Бронзовая звёздная шляпа. Защита головы.
청동 재질의 별 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Bronze Star Staff. Staff usable with Mage skills.	청동 재질의 별 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Бронзовый звёздный посох. Посох для навыков мага.
청동 재질의 볏 투구. 머리에 쓰는 방어구.	Bronze Crested Helmet. Head armor.	청동 재질의 볏 투구. 머리에 쓰는 방어구.	Бронзовый шлем с гребнем. Защита головы.
청동 재질의 보석 반지. 반지 칸에 끼우는 장신구.	Bronze Gem Ring. Accessory for a ring slot.	청동 재질의 보석 반지. 반지 칸에 끼우는 장신구.	Бронзовое кольцо с камнем. Аксессуар для ячейки кольца.
청동 재질의 보주 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Bronze Orb Wand. Wand for magical basic attacks. Mage skills require a staff.	청동 재질의 보주 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Бронзовый жезл со сферой. Жезл для обычных магических атак. Для навыков мага нужен посох.
청동 재질의 보주 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Bronze Orb Staff. Staff usable with Mage skills.	청동 재질의 보주 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Бронзовый посох со сферой. Посох для навыков мага.
청동 재질의 부적 목걸이. 목걸이 칸에 거는 장신구.	Bronze Amulet Necklace. Accessory for the necklace slot.	청동 재질의 부적 목걸이. 목걸이 칸에 거는 장신구.	Бронзовое ожерелье-амулет. Аксессуар для ячейки ожерелья.
청동 재질의 브로드소드. 전사 스킬에 쓸 수 있는 검.	Bronze Broadsword. Sword usable with Warrior skills.	청동 재질의 브로드소드. 전사 스킬에 쓸 수 있는 검.	Бронзовый палаш. Меч для навыков воина.
청동 재질의 비늘 갑옷. 몸에 입는 방어구.	Bronze Scale Armor. Body armor.	청동 재질의 비늘 갑옷. 몸에 입는 방어구.	Бронзовый чешуйчатый доспех. Защита тела.
청동 재질의 뿔 두건. 머리에 쓰는 방어구.	Bronze Horned Hood. Head armor.	청동 재질의 뿔 두건. 머리에 쓰는 방어구.	Бронзовый рогатый капюшон. Защита головы.
청동 재질의 뿔 투구. 머리에 쓰는 방어구.	Bronze Horned Helmet. Head armor.	청동 재질의 뿔 투구. 머리에 쓰는 방어구.	Бронзовый рогатый шлем. Защита головы.
청동 재질의 사냥 활. 궁수 스킬에 쓸 수 있는 활.	Bronze Hunting Bow. Bow usable with Archer skills.	청동 재질의 사냥 활. 궁수 스킬에 쓸 수 있는 활.	Бронзовый охотничий лук. Лук для навыков лучника.
청동 재질의 사냥꾼 장화. 발에 신는 방어구.	Bronze Hunter Boots. Foot armor.	청동 재질의 사냥꾼 장화. 발에 신는 방어구.	Бронзовые сапоги охотника. Защита ног.
청동 재질의 사제 두건. 머리에 쓰는 방어구.	Bronze Priest Hood. Head armor.	청동 재질의 사제 두건. 머리에 쓰는 방어구.	Бронзовый капюшон жреца. Защита головы.
청동 재질의 삼지창. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Bronze Trident. Spear usable with Warrior skills. Attack range: 2.	청동 재질의 삼지창. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Бронзовый трезубец. Копьё для навыков воина. Дальность атаки: 2.
청동 재질의 성채 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Bronze Fortress Shield. Offhand shield. Can block attacks.	청동 재질의 성채 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Бронзовый щит-крепость. Щит для второй руки. Позволяет блокировать атаки.
청동 재질의 손도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Bronze Hand Axe. Heavy melee weapon. No dedicated class skills.	청동 재질의 손도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Бронзовый топорик. Тяжёлое оружие ближнего боя. Без специальных классовых навыков.
청동 재질의 수염 도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Bronze Bearded Axe. Heavy melee weapon. No dedicated class skills.	청동 재질의 수염 도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Бронзовый бородовидный топор. Тяжёлое оружие ближнего боя. Без специальных классовых навыков.
청동 재질의 수정 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Bronze Crystal Staff. Staff usable with Mage skills.	청동 재질의 수정 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Бронзовый кристальный посох. Посох для навыков мага.
청동 재질의 스틸레토. 도적 스킬에 쓸 수 있는 단검.	Bronze Stiletto. Dagger usable with Rogue skills.	청동 재질의 스틸레토. 도적 스킬에 쓸 수 있는 단검.	Бронзовый стилет. Кинжал для навыков разбойника.
청동 재질의 시미터. 전사 스킬에 쓸 수 있는 검.	Bronze Scimitar. Sword usable with Warrior skills.	청동 재질의 시미터. 전사 스킬에 쓸 수 있는 검.	Бронзовый скимитар. Меч для навыков воина.
청동 재질의 십자 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Bronze Cross Wand. Wand for magical basic attacks. Mage skills require a staff.	청동 재질의 십자 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Бронзовый крестообразный жезл. Жезл для обычных магических атак. Для навыков мага нужен посох.
청동 재질의 십자창. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Bronze Cross Spear. Spear usable with Warrior skills. Attack range: 2.	청동 재질의 십자창. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Бронзовое крестообразное копьё. Копьё для навыков воина. Дальность атаки: 2.
청동 재질의 쌍두 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Bronze Twin-Headed Staff. Staff usable with Mage skills.	청동 재질의 쌍두 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Бронзовый двуглавый посох. Посох для навыков мага.
청동 재질의 암살자 두건. 머리에 쓰는 방어구.	Bronze Assassin Hood. Head armor.	청동 재질의 암살자 두건. 머리에 쓰는 방어구.	Бронзовый капюшон убийцы. Защита головы.
청동 재질의 양날 도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Bronze Double-Bladed Axe. Heavy melee weapon. No dedicated class skills.	청동 재질의 양날 도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Бронзовая двулезвийная секира. Тяжёлое оружие ближнего боя. Без специальных классовых навыков.
청동 재질의 여행자 장화. 발에 신는 방어구.	Bronze Traveler Boots. Foot armor.	청동 재질의 여행자 장화. 발에 신는 방어구.	Бронзовые сапоги путника. Защита ног.
청동 재질의 연 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Bronze Kite Shield. Offhand shield. Can block attacks.	청동 재질의 연 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Бронзовый каплевидный щит. Щит для второй руки. Позволяет блокировать атаки.
청동 재질의 예복. 몸에 입는 방어구.	Bronze Ceremonial Robe. Body armor.	청동 재질의 예복. 몸에 입는 방어구.	Бронзовое церемониальное одеяние. Защита тела.
청동 재질의 외투. 몸에 입는 방어구.	Bronze Coat. Body armor.	청동 재질의 외투. 몸에 입는 방어구.	Бронзовое пальто. Защита тела.
청동 재질의 원뿔 투구. 머리에 쓰는 방어구.	Bronze Conical Helmet. Head armor.	청동 재질의 원뿔 투구. 머리에 쓰는 방어구.	Бронзовый конический шлем. Защита головы.
청동 재질의 원형 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Bronze Round Shield. Offhand shield. Can block attacks.	청동 재질의 원형 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Бронзовый круглый щит. Щит для второй руки. Позволяет блокировать атаки.
청동 재질의 육중한 곤봉. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Bronze Heavy Cudgel. Armor-piercing blunt weapon. No dedicated class skills.	청동 재질의 육중한 곤봉. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Бронзовая тяжёлая дубинка. Дробящее оружие с пробитием брони. Без специальных классовых навыков.
청동 재질의 의식용 단검. 도적 스킬에 쓸 수 있는 단검.	Bronze Ritual Dagger. Dagger usable with Rogue skills.	청동 재질의 의식용 단검. 도적 스킬에 쓸 수 있는 단검.	Бронзовый ритуальный кинжал. Кинжал для навыков разбойника.
청동 재질의 인장 반지. 반지 칸에 끼우는 장신구.	Bronze Signet Ring. Accessory for a ring slot.	청동 재질의 인장 반지. 반지 칸에 끼우는 장신구.	Бронзовый перстень-печатка. Аксессуар для ячейки кольца.
청동 재질의 장궁. 궁수 스킬에 쓸 수 있는 활.	Bronze Longbow. Bow usable with Archer skills.	청동 재질의 장궁. 궁수 스킬에 쓸 수 있는 활.	Бронзовый длинный лук. Лук для навыков лучника.
청동 재질의 장창. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Bronze Long Spear. Spear usable with Warrior skills. Attack range: 2.	청동 재질의 장창. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Бронзовое длинное копьё. Копьё для навыков воина. Дальность атаки: 2.
청동 재질의 전투 도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Bronze Battle Axe. Heavy melee weapon. No dedicated class skills.	청동 재질의 전투 도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Бронзовый боевой топор. Тяжёлое оружие ближнего боя. Без специальных классовых навыков.
청동 재질의 전투 망치. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Bronze War Hammer. Armor-piercing blunt weapon. No dedicated class skills.	청동 재질의 전투 망치. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Бронзовый боевой молот. Дробящее оружие с пробитием брони. Без специальных классовых навыков.
청동 재질의 전투 활. 궁수 스킬에 쓸 수 있는 활.	Bronze War Bow. Bow usable with Archer skills.	청동 재질의 전투 활. 궁수 스킬에 쓸 수 있는 활.	Бронзовый боевой лук. Лук для навыков лучника.
청동 재질의 정강이 장화. 발에 신는 방어구.	Bronze Shin Guard Boots. Foot armor.	청동 재질의 정강이 장화. 발에 신는 방어구.	Бронзовые сапоги с поножами. Защита ног.
청동 재질의 조각 반지. 반지 칸에 끼우는 장신구.	Bronze Carved Ring. Accessory for a ring slot.	청동 재질의 조각 반지. 반지 칸에 끼우는 장신구.	Бронзовое резное кольцо. Аксессуар для ячейки кольца.
청동 재질의 조끼. 몸에 입는 방어구.	Bronze Vest. Body armor.	청동 재질의 조끼. 몸에 입는 방어구.	Бронзовый жилет. Защита тела.
청동 재질의 중갑. 몸에 입는 방어구.	Bronze Heavy Armor. Body armor.	청동 재질의 중갑. 몸에 입는 방어구.	Бронзовый тяжёлый доспех. Защита тела.
청동 재질의 중장 장화. 발에 신는 방어구.	Bronze Heavy Boots. Foot armor.	청동 재질의 중장 장화. 발에 신는 방어구.	Бронзовые тяжёлые сапоги. Защита ног.
청동 재질의 징 박힌 대곤봉. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Bronze Studded Greatclub. Armor-piercing blunt weapon. No dedicated class skills.	청동 재질의 징 박힌 대곤봉. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Бронзовая большая шипастая палица. Дробящее оружие с пробитием брони. Без специальных классовых навыков.
청동 재질의 창끝 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Bronze Spearpoint Wand. Wand for magical basic attacks. Mage skills require a staff.	청동 재질의 창끝 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Бронзовый жезл с наконечником копья. Жезл для обычных магических атак. Для навыков мага нужен посох.
청동 재질의 창날 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Bronze Blade Staff. Staff usable with Mage skills.	청동 재질의 창날 지팡이. 마법사 스킬에 쓸 수 있는 지팡이.	Бронзовый посох с клинком. Посох для навыков мага.
청동 재질의 챙 넓은 모자. 머리에 쓰는 방어구.	Bronze Wide-Brimmed Hat. Head armor.	청동 재질의 챙 넓은 모자. 머리에 쓰는 방어구.	Бронзовая широкополая шляпа. Защита головы.
청동 재질의 처형인의 도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Bronze Executioner Axe. Heavy melee weapon. No dedicated class skills.	청동 재질의 처형인의 도끼. 묵직한 근접 무기. 전용 클래스 스킬은 없다.	Бронзовый топор палача. Тяжёлое оружие ближнего боя. Без специальных классовых навыков.
청동 재질의 천 두건. 머리에 쓰는 방어구.	Bronze Cloth Hood. Head armor.	청동 재질의 천 두건. 머리에 쓰는 방어구.	Бронзовый тканевый капюшон. Защита головы.
청동 재질의 철퇴. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Bronze Mace. Armor-piercing blunt weapon. No dedicated class skills.	청동 재질의 철퇴. 방어를 뚫는 둔기. 전용 클래스 스킬은 없다.	Бронзовая булава. Дробящее оружие с пробитием брони. Без специальных классовых навыков.
청동 재질의 카람빗. 도적 스킬에 쓸 수 있는 단검.	Bronze Karambit. Dagger usable with Rogue skills.	청동 재질의 카람빗. 도적 스킬에 쓸 수 있는 단검.	Бронзовый керамбит. Кинжал для навыков разбойника.
청동 재질의 쿠크리. 도적 스킬에 쓸 수 있는 단검.	Bronze Kukri. Dagger usable with Rogue skills.	청동 재질의 쿠크리. 도적 스킬에 쓸 수 있는 단검.	Бронзовый кукри. Кинжал для навыков разбойника.
청동 재질의 탑 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Bronze Tower Shield. Offhand shield. Can block attacks.	청동 재질의 탑 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Бронзовый башенный щит. Щит для второй руки. Позволяет блокировать атаки.
청동 재질의 통 투구. 머리에 쓰는 방어구.	Bronze Great Helm. Head armor.	청동 재질의 통 투구. 머리에 쓰는 방어구.	Бронзовый топфхельм. Защита головы.
청동 재질의 파르티잔. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Bronze Partisan. Spear usable with Warrior skills. Attack range: 2.	청동 재질의 파르티잔. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Бронзовый протазан. Копьё для навыков воина. Дальность атаки: 2.
청동 재질의 판금 갑옷. 몸에 입는 방어구.	Bronze Plate Armor. Body armor.	청동 재질의 판금 갑옷. 몸에 입는 방어구.	Бронзовый латный доспех. Защита тела.
청동 재질의 판금 신발. 발에 신는 방어구.	Bronze Plate Shoes. Foot armor.	청동 재질의 판금 신발. 발에 신는 방어구.	Бронзовые латные башмаки. Защита ног.
청동 재질의 판금 흉갑. 몸에 입는 방어구.	Bronze Plate Breastplate. Body armor.	청동 재질의 판금 흉갑. 몸에 입는 방어구.	Бронзовый латный нагрудник. Защита тела.
청동 재질의 팔시온. 전사 스킬에 쓸 수 있는 검.	Bronze Falchion. Sword usable with Warrior skills.	청동 재질의 팔시온. 전사 스킬에 쓸 수 있는 검.	Бронзовый фальшион. Меч для навыков воина.
청동 재질의 펜던트. 목걸이 칸에 거는 장신구.	Bronze Pendant. Accessory for the necklace slot.	청동 재질의 펜던트. 목걸이 칸에 거는 장신구.	Бронзовый кулон. Аксессуар для ячейки ожерелья.
청동 재질의 할버드. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Bronze Halberd. Spear usable with Warrior skills. Attack range: 2.	청동 재질의 할버드. 전사 스킬에 쓸 수 있는 창. 공격 사거리 2.	Бронзовая алебарда. Копьё для навыков воина. Дальность атаки: 2.
청동 재질의 합성궁. 궁수 스킬에 쓸 수 있는 활.	Bronze Composite Bow. Bow usable with Archer skills.	청동 재질의 합성궁. 궁수 스킬에 쓸 수 있는 활.	Бронзовый составной лук. Лук для навыков лучника.
청동 재질의 현자의 모자. 머리에 쓰는 방어구.	Bronze Sage Hat. Head armor.	청동 재질의 현자의 모자. 머리에 쓰는 방어구.	Бронзовая шляпа мудреца. Защита головы.
청동 재질의 화살촉 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Bronze Arrowhead Wand. Wand for magical basic attacks. Mage skills require a staff.	청동 재질의 화살촉 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Бронзовый жезл с наконечником стрелы. Жезл для обычных магических атак. Для навыков мага нужен посох.
청동 재질의 횃불 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Bronze Torch Wand. Wand for magical basic attacks. Mage skills require a staff.	청동 재질의 횃불 완드. 마법 기본 공격용 완드. 마법사 스킬에는 지팡이가 필요하다.	Бронзовый жезл-факел. Жезл для обычных магических атак. Для навыков мага нужен посох.
청동 재질의 히터 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Bronze Heater Shield. Offhand shield. Can block attacks.	청동 재질의 히터 방패. 보조 손에 드는 방패. 공격을 막을 수 있다.	Бронзовый треугольный щит. Щит для второй руки. Позволяет блокировать атаки.
청동 전투 도끼	Bronze Battle Axe	청동 전투 도끼	Бронзовый боевой топор
청동 전투 망치	Bronze War Hammer	청동 전투 망치	Бронзовый боевой молот
청동 전투 활	Bronze War Bow	청동 전투 활	Бронзовый боевой лук
청동 정강이 장화	Bronze Shin Guard Boots	청동 정강이 장화	Бронзовые сапоги с поножами
청동 조각 반지	Bronze Carved Ring	청동 조각 반지	Бронзовое резное кольцо
청동 조끼	Bronze Vest	청동 조끼	Бронзовый жилет
청동 주괴	Bronze Ingot	청동 주괴	Бронзовый слиток
청동 주괴. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Bronze Ingot. Trade material. Can be sold to shops; cannot be used.	청동 주괴. 상점에 되팔 수 있는 거래용 재료이며 사용할 수 없다.	Бронзовый слиток. Торговый материал. Можно продать в магазине, нельзя использовать.
청동 중갑	Bronze Heavy Armor	청동 중갑	Бронзовый тяжёлый доспех
청동 중장 장화	Bronze Heavy Boots	청동 중장 장화	Бронзовые тяжёлые сапоги
청동 징 박힌 대곤봉	Bronze Studded Greatclub	청동 징 박힌 대곤봉	Бронзовая большая шипастая палица
청동 창끝 완드	Bronze Spearpoint Wand	청동 창끝 완드	Бронзовый жезл с наконечником копья
청동 창날 지팡이	Bronze Blade Staff	청동 창날 지팡이	Бронзовый посох с клинком
청동 챙 넓은 모자	Bronze Wide-Brimmed Hat	청동 챙 넓은 모자	Бронзовая широкополая шляпа
청동 처형인의 도끼	Bronze Executioner Axe	청동 처형인의 도끼	Бронзовый топор палача
청동 천 두건	Bronze Cloth Hood	청동 천 두건	Бронзовый тканевый капюшон
청동 철퇴	Bronze Mace	청동 철퇴	Бронзовая булава
청동 카람빗	Bronze Karambit	청동 카람빗	Бронзовый керамбит
청동 쿠크리	Bronze Kukri	청동 쿠크리	Бронзовый кукри
청동 탑 방패	Bronze Tower Shield	청동 탑 방패	Бронзовый башенный щит
청동 통 투구	Bronze Great Helm	청동 통 투구	Бронзовый топфхельм
청동 파르티잔	Bronze Partisan	청동 파르티잔	Бронзовый протазан
청동 판금 갑옷	Bronze Plate Armor	청동 판금 갑옷	Бронзовый латный доспех
청동 판금 신발	Bronze Plate Shoes	청동 판금 신발	Бронзовые латные башмаки
청동 판금 흉갑	Bronze Plate Breastplate	청동 판금 흉갑	Бронзовый латный нагрудник
청동 팔시온	Bronze Falchion	청동 팔시온	Бронзовый фальшион
청동 펜던트	Bronze Pendant	청동 펜던트	Бронзовый кулон
청동 할버드	Bronze Halberd	청동 할버드	Бронзовая алебарда
청동 합성궁	Bronze Composite Bow	청동 합성궁	Бронзовый составной лук
청동 현자의 모자	Bronze Sage Hat	청동 현자의 모자	Бронзовая шляпа мудреца
청동 화살촉 완드	Bronze Arrowhead Wand	청동 화살촉 완드	Бронзовый жезл с наконечником стрелы
청동 활골무	Bronze Thumb Ring	청동 활골무	Бронзовое кольцо лучника
청동 횃불 완드	Bronze Torch Wand	청동 횃불 완드	Бронзовый жезл-факел
청동 히터 방패	Bronze Heater Shield	청동 히터 방패	Бронзовый треугольный щит
초록 가지	Green Eggplant	초록 가지	Зелёный баклажан
초록 감자	Green Potato	초록 감자	Зелёный картофель
초록 고추	Green Chili Pepper	초록 고추	Зелёный перец чили
초록 당근	Green Carrot	초록 당근	Зелёная морковь
초록 대파	Green Green Onion	초록 대파	Зелёный зелёный лук
초록 무	Green Radish	초록 무	Зелёная редька
초록 바나나	Green Banana	초록 바나나	Зелёный банан
초록 배	Green Pear	초록 배	Зелёная груша
초록 사과	Green Apple	초록 사과	Зелёное яблоко
초록 수박	Green Watermelon	초록 수박	Зелёный арбуз
초록 약초 물약 (둥근 플라스크, 대)	Large Green Herbal Potion (Round Flask)	초록 약초 물약 (둥근 플라스크, 대)	Большое зелёное травяное зелье в круглой колбе
초록 약초 물약 (둥근 플라스크, 소)	Small Green Herbal Potion (Round Flask)	초록 약초 물약 (둥근 플라스크, 소)	Малое зелёное травяное зелье в круглой колбе
초록 약초 물약 (둥근 플라스크, 중)	Medium Green Herbal Potion (Round Flask)	초록 약초 물약 (둥근 플라스크, 중)	Среднее зелёное травяное зелье в круглой колбе
초록 약초 물약 (마름모 병, 대)	Large Green Herbal Potion (Diamond Bottle)	초록 약초 물약 (마름모 병, 대)	Большое зелёное травяное зелье в ромбовидном флаконе
초록 약초 물약 (마름모 병, 소)	Small Green Herbal Potion (Diamond Bottle)	초록 약초 물약 (마름모 병, 소)	Малое зелёное травяное зелье в ромбовидном флаконе
초록 약초 물약 (마름모 병, 중)	Medium Green Herbal Potion (Diamond Bottle)	초록 약초 물약 (마름모 병, 중)	Среднее зелёное травяное зелье в ромбовидном флаконе
초록 약초 물약 (물방울 병, 대)	Large Green Herbal Potion (Teardrop Bottle)	초록 약초 물약 (물방울 병, 대)	Большое зелёное травяное зелье в флаконе-капле
초록 약초 물약 (물방울 병, 소)	Small Green Herbal Potion (Teardrop Bottle)	초록 약초 물약 (물방울 병, 소)	Малое зелёное травяное зелье в флаконе-капле
초록 약초 물약 (물방울 병, 중)	Medium Green Herbal Potion (Teardrop Bottle)	초록 약초 물약 (물방울 병, 중)	Среднее зелёное травяное зелье в флаконе-капле
초록 약초 물약 (시험관, 대)	Large Green Herbal Potion (Test Tube)	초록 약초 물약 (시험관, 대)	Большое зелёное травяное зелье в пробирке
초록 약초 물약 (시험관, 소)	Small Green Herbal Potion (Test Tube)	초록 약초 물약 (시험관, 소)	Малое зелёное травяное зелье в пробирке
초록 약초 물약 (시험관, 중)	Medium Green Herbal Potion (Test Tube)	초록 약초 물약 (시험관, 중)	Среднее зелёное травяное зелье в пробирке
초록 약초 물약 (원뿔 플라스크, 대)	Large Green Herbal Potion (Conical Flask)	초록 약초 물약 (원뿔 플라스크, 대)	Большое зелёное травяное зелье в конической колбе
초록 약초 물약 (원뿔 플라스크, 소)	Small Green Herbal Potion (Conical Flask)	초록 약초 물약 (원뿔 플라스크, 소)	Малое зелёное травяное зелье в конической колбе
초록 약초 물약 (원뿔 플라스크, 중)	Medium Green Herbal Potion (Conical Flask)	초록 약초 물약 (원뿔 플라스크, 중)	Среднее зелёное травяное зелье в конической колбе
초록 약초 물약 (장식 병, 소)	Small Green Herbal Potion (Ornate Bottle)	초록 약초 물약 (장식 병, 소)	Малое зелёное травяное зелье в декоративном флаконе
초록 약초 물약 (장식 병, 중)	Medium Green Herbal Potion (Ornate Bottle)	초록 약초 물약 (장식 병, 중)	Среднее зелёное травяное зелье в декоративном флаконе
초록 약초 물약 (호리병, 대)	Large Green Herbal Potion (Gourd Bottle)	초록 약초 물약 (호리병, 대)	Большое зелёное травяное зелье в флаконе-горлянке
초록 약초 물약 (호리병, 소)	Small Green Herbal Potion (Gourd Bottle)	초록 약초 물약 (호리병, 소)	Малое зелёное травяное зелье в флаконе-горлянке
초록 약초 물약 (호리병, 중)	Medium Green Herbal Potion (Gourd Bottle)	초록 약초 물약 (호리병, 중)	Среднее зелёное травяное зелье в флаконе-горлянке
초록 양파	Green Onion	초록 양파	Зелёный лук
초록 파인애플	Green Pineapple	초록 파인애플	Зелёный ананас
초록 포도	Green Grapes	초록 포도	Зелёный виноград
푸른 가지	Blue Eggplant	푸른 가지	Синий баклажан
푸른 감자	Blue Potato	푸른 감자	Синий картофель
푸른 고추	Blue Chili Pepper	푸른 고추	Синий перец чили
푸른 당근	Blue Carrot	푸른 당근	Синяя морковь
푸른 대파	Blue Green Onion	푸른 대파	Синий зелёный лук
푸른 마나 물약 (각진 병, 대)	Large Blue Mana Potion (Square Bottle)	푸른 마나 물약 (각진 병, 대)	Большое синее зелье маны в угловатом флаконе
푸른 마나 물약 (각진 병, 소)	Small Blue Mana Potion (Square Bottle)	푸른 마나 물약 (각진 병, 소)	Малое синее зелье маны в угловатом флаконе
푸른 마나 물약 (각진 병, 중)	Medium Blue Mana Potion (Square Bottle)	푸른 마나 물약 (각진 병, 중)	Среднее синее зелье маны в угловатом флаконе
푸른 마나 물약 (둥근 플라스크, 대)	Large Blue Mana Potion (Round Flask)	푸른 마나 물약 (둥근 플라스크, 대)	Большое синее зелье маны в круглой колбе
푸른 마나 물약 (둥근 플라스크, 소)	Small Blue Mana Potion (Round Flask)	푸른 마나 물약 (둥근 플라스크, 소)	Малое синее зелье маны в круглой колбе
푸른 마나 물약 (둥근 플라스크, 중)	Medium Blue Mana Potion (Round Flask)	푸른 마나 물약 (둥근 플라스크, 중)	Среднее синее зелье маны в круглой колбе
푸른 마나 물약 (물방울 병, 대)	Large Blue Mana Potion (Teardrop Bottle)	푸른 마나 물약 (물방울 병, 대)	Большое синее зелье маны в флаконе-капле
푸른 마나 물약 (물방울 병, 소)	Small Blue Mana Potion (Teardrop Bottle)	푸른 마나 물약 (물방울 병, 소)	Малое синее зелье маны в флаконе-капле
푸른 마나 물약 (물방울 병, 중)	Medium Blue Mana Potion (Teardrop Bottle)	푸른 마나 물약 (물방울 병, 중)	Среднее синее зелье маны в флаконе-капле
푸른 마나 물약 (시험관, 대)	Large Blue Mana Potion (Test Tube)	푸른 마나 물약 (시험관, 대)	Большое синее зелье маны в пробирке
푸른 마나 물약 (시험관, 소)	Small Blue Mana Potion (Test Tube)	푸른 마나 물약 (시험관, 소)	Малое синее зелье маны в пробирке
푸른 마나 물약 (시험관, 중)	Medium Blue Mana Potion (Test Tube)	푸른 마나 물약 (시험관, 중)	Среднее синее зелье маны в пробирке
푸른 마나 물약 (원뿔 플라스크, 대)	Large Blue Mana Potion (Conical Flask)	푸른 마나 물약 (원뿔 플라스크, 대)	Большое синее зелье маны в конической колбе
푸른 마나 물약 (원뿔 플라스크, 소)	Small Blue Mana Potion (Conical Flask)	푸른 마나 물약 (원뿔 플라스크, 소)	Малое синее зелье маны в конической колбе
푸른 마나 물약 (원뿔 플라스크, 중)	Medium Blue Mana Potion (Conical Flask)	푸른 마나 물약 (원뿔 플라스크, 중)	Среднее синее зелье маны в конической колбе
푸른 마나 물약 (장식 병, 소)	Small Blue Mana Potion (Ornate Bottle)	푸른 마나 물약 (장식 병, 소)	Малое синее зелье маны в декоративном флаконе
푸른 마나 물약 (장식 병, 중)	Medium Blue Mana Potion (Ornate Bottle)	푸른 마나 물약 (장식 병, 중)	Среднее синее зелье маны в декоративном флаконе
푸른 마나 물약 (호리병, 대)	Large Blue Mana Potion (Gourd Bottle)	푸른 마나 물약 (호리병, 대)	Большое синее зелье маны в флаконе-горлянке
푸른 마나 물약 (호리병, 소)	Small Blue Mana Potion (Gourd Bottle)	푸른 마나 물약 (호리병, 소)	Малое синее зелье маны в флаконе-горлянке
푸른 마나 물약 (호리병, 중)	Medium Blue Mana Potion (Gourd Bottle)	푸른 마나 물약 (호리병, 중)	Среднее синее зелье маны в флаконе-горлянке
푸른 무	Blue Radish	푸른 무	Синяя редька
푸른 바나나	Blue Banana	푸른 바나나	Синий банан
푸른 배	Blue Pear	푸른 배	Синяя груша
푸른 사과	Blue Apple	푸른 사과	Синее яблоко
푸른 수박	Blue Watermelon	푸른 수박	Синий арбуз
푸른 아보카도	Blue Avocado	푸른 아보카도	Синее авокадо
푸른 양파	Blue Onion	푸른 양파	Синий лук
푸른 파인애플	Blue Pineapple	푸른 파인애플	Синий ананас
푸른 포도	Blue Grapes	푸른 포도	Синий виноград
향신료를 친 달걀	Spiced Egg	향신료를 친 달걀	Яйцо с пряностями
향신료를 친 닭다리	Spiced Drumstick	향신료를 친 닭다리	Куриная ножка с пряностями
허브를 곁들인 갈비	Herbed Ribs	허브를 곁들인 갈비	Рёбрышки с травами
허브를 곁들인 달걀	Herbed Egg	허브를 곁들인 달걀	Яйцо с травами
허브를 곁들인 닭다리	Herbed Drumstick	허브를 곁들인 닭다리	Куриная ножка с травами
허브를 곁들인 돼지갈비	Herbed Pork Ribs	허브를 곁들인 돼지갈비	Свиные рёбрышки с травами
허브를 곁들인 로스트 비프	Herbed Roast Beef	허브를 곁들인 로스트 비프	Ростбиф с травами
허브를 곁들인 사태살	Herbed Shank Cut	허브를 곁들인 사태살	Голяшка с травами
허브를 곁들인 스테이크	Herbed Steak	허브를 곁들인 스테이크	Стейк с травами
호박색 회복 물약 (각진 병, 대)	Large Amber Recovery Potion (Square Bottle)	호박색 회복 물약 (각진 병, 대)	Большое янтарное зелье восстановления в угловатом флаконе
호박색 회복 물약 (각진 병, 소)	Small Amber Recovery Potion (Square Bottle)	호박색 회복 물약 (각진 병, 소)	Малое янтарное зелье восстановления в угловатом флаконе
호박색 회복 물약 (각진 병, 중)	Medium Amber Recovery Potion (Square Bottle)	호박색 회복 물약 (각진 병, 중)	Среднее янтарное зелье восстановления в угловатом флаконе
호박색 회복 물약 (둥근 플라스크, 대)	Large Amber Recovery Potion (Round Flask)	호박색 회복 물약 (둥근 플라스크, 대)	Большое янтарное зелье восстановления в круглой колбе
호박색 회복 물약 (둥근 플라스크, 소)	Small Amber Recovery Potion (Round Flask)	호박색 회복 물약 (둥근 플라스크, 소)	Малое янтарное зелье восстановления в круглой колбе
호박색 회복 물약 (둥근 플라스크, 중)	Medium Amber Recovery Potion (Round Flask)	호박색 회복 물약 (둥근 플라스크, 중)	Среднее янтарное зелье восстановления в круглой колбе
호박색 회복 물약 (마름모 병, 대)	Large Amber Recovery Potion (Diamond Bottle)	호박색 회복 물약 (마름모 병, 대)	Большое янтарное зелье восстановления в ромбовидном флаконе
호박색 회복 물약 (마름모 병, 소)	Small Amber Recovery Potion (Diamond Bottle)	호박색 회복 물약 (마름모 병, 소)	Малое янтарное зелье восстановления в ромбовидном флаконе
호박색 회복 물약 (마름모 병, 중)	Medium Amber Recovery Potion (Diamond Bottle)	호박색 회복 물약 (마름모 병, 중)	Среднее янтарное зелье восстановления в ромбовидном флаконе
호박색 회복 물약 (물방울 병, 대)	Large Amber Recovery Potion (Teardrop Bottle)	호박색 회복 물약 (물방울 병, 대)	Большое янтарное зелье восстановления в флаконе-капле
호박색 회복 물약 (물방울 병, 소)	Small Amber Recovery Potion (Teardrop Bottle)	호박색 회복 물약 (물방울 병, 소)	Малое янтарное зелье восстановления в флаконе-капле
호박색 회복 물약 (물방울 병, 중)	Medium Amber Recovery Potion (Teardrop Bottle)	호박색 회복 물약 (물방울 병, 중)	Среднее янтарное зелье восстановления в флаконе-капле
호박색 회복 물약 (시험관, 대)	Large Amber Recovery Potion (Test Tube)	호박색 회복 물약 (시험관, 대)	Большое янтарное зелье восстановления в пробирке
호박색 회복 물약 (시험관, 소)	Small Amber Recovery Potion (Test Tube)	호박색 회복 물약 (시험관, 소)	Малое янтарное зелье восстановления в пробирке
호박색 회복 물약 (시험관, 중)	Medium Amber Recovery Potion (Test Tube)	호박색 회복 물약 (시험관, 중)	Среднее янтарное зелье восстановления в пробирке
호박색 회복 물약 (원뿔 플라스크, 대)	Large Amber Recovery Potion (Conical Flask)	호박색 회복 물약 (원뿔 플라스크, 대)	Большое янтарное зелье восстановления в конической колбе
호박색 회복 물약 (원뿔 플라스크, 소)	Small Amber Recovery Potion (Conical Flask)	호박색 회복 물약 (원뿔 플라스크, 소)	Малое янтарное зелье восстановления в конической колбе
호박색 회복 물약 (원뿔 플라스크, 중)	Medium Amber Recovery Potion (Conical Flask)	호박색 회복 물약 (원뿔 플라스크, 중)	Среднее янтарное зелье восстановления в конической колбе
호박색 회복 물약 (장식 병, 대)	Large Amber Recovery Potion (Ornate Bottle)	호박색 회복 물약 (장식 병, 대)	Большое янтарное зелье восстановления в декоративном флаконе
호박색 회복 물약 (장식 병, 소)	Small Amber Recovery Potion (Ornate Bottle)	호박색 회복 물약 (장식 병, 소)	Малое янтарное зелье восстановления в декоративном флаконе
호박색 회복 물약 (장식 병, 중)	Medium Amber Recovery Potion (Ornate Bottle)	호박색 회복 물약 (장식 병, 중)	Среднее янтарное зелье восстановления в декоративном флаконе
호박색 회복 물약 (호리병, 대)	Large Amber Recovery Potion (Gourd Bottle)	호박색 회복 물약 (호리병, 대)	Большое янтарное зелье восстановления в флаконе-горлянке
호박색 회복 물약 (호리병, 소)	Small Amber Recovery Potion (Gourd Bottle)	호박색 회복 물약 (호리병, 소)	Малое янтарное зелье восстановления в флаконе-горлянке
호박색 회복 물약 (호리병, 중)	Medium Amber Recovery Potion (Gourd Bottle)	호박색 회복 물약 (호리병, 중)	Среднее янтарное зелье восстановления в флаконе-горлянке
황금 가지	Golden Eggplant	황금 가지	Золотой баклажан
황금 감자	Golden Potato	황금 감자	Золотой картофель
황금 고추	Golden Chili Pepper	황금 고추	Золотой перец чили
황금 당근	Golden Carrot	황금 당근	Золотая морковь
황금 대파	Golden Green Onion	황금 대파	Золотой зелёный лук
황금 무	Golden Radish	황금 무	Золотая редька
황금 사과	Golden Apple	황금 사과	Золотое яблоко
황금 수박	Golden Watermelon	황금 수박	Золотой арбуз
황금 아보카도	Golden Avocado	황금 아보카도	Золотое авокадо
황금 양파	Golden Onion	황금 양파	Золотой лук
황금 포도	Golden Grapes	황금 포도	Золотой виноград
황금빛 만능 물약 (각진 병, 대)	Large Golden All-Purpose Potion (Square Bottle)	황금빛 만능 물약 (각진 병, 대)	Большое золотое универсальное зелье в угловатом флаконе
황금빛 만능 물약 (각진 병, 소)	Small Golden All-Purpose Potion (Square Bottle)	황금빛 만능 물약 (각진 병, 소)	Малое золотое универсальное зелье в угловатом флаконе
황금빛 만능 물약 (각진 병, 중)	Medium Golden All-Purpose Potion (Square Bottle)	황금빛 만능 물약 (각진 병, 중)	Среднее золотое универсальное зелье в угловатом флаконе
황금빛 만능 물약 (둥근 플라스크, 대)	Large Golden All-Purpose Potion (Round Flask)	황금빛 만능 물약 (둥근 플라스크, 대)	Большое золотое универсальное зелье в круглой колбе
황금빛 만능 물약 (둥근 플라스크, 소)	Small Golden All-Purpose Potion (Round Flask)	황금빛 만능 물약 (둥근 플라스크, 소)	Малое золотое универсальное зелье в круглой колбе
황금빛 만능 물약 (둥근 플라스크, 중)	Medium Golden All-Purpose Potion (Round Flask)	황금빛 만능 물약 (둥근 플라스크, 중)	Среднее золотое универсальное зелье в круглой колбе
황금빛 만능 물약 (마름모 병, 대)	Large Golden All-Purpose Potion (Diamond Bottle)	황금빛 만능 물약 (마름모 병, 대)	Большое золотое универсальное зелье в ромбовидном флаконе
황금빛 만능 물약 (마름모 병, 소)	Small Golden All-Purpose Potion (Diamond Bottle)	황금빛 만능 물약 (마름모 병, 소)	Малое золотое универсальное зелье в ромбовидном флаконе
황금빛 만능 물약 (마름모 병, 중)	Medium Golden All-Purpose Potion (Diamond Bottle)	황금빛 만능 물약 (마름모 병, 중)	Среднее золотое универсальное зелье в ромбовидном флаконе
황금빛 만능 물약 (물방울 병, 대)	Large Golden All-Purpose Potion (Teardrop Bottle)	황금빛 만능 물약 (물방울 병, 대)	Большое золотое универсальное зелье в флаконе-капле
황금빛 만능 물약 (물방울 병, 소)	Small Golden All-Purpose Potion (Teardrop Bottle)	황금빛 만능 물약 (물방울 병, 소)	Малое золотое универсальное зелье в флаконе-капле
황금빛 만능 물약 (물방울 병, 중)	Medium Golden All-Purpose Potion (Teardrop Bottle)	황금빛 만능 물약 (물방울 병, 중)	Среднее золотое универсальное зелье в флаконе-капле
황금빛 만능 물약 (시험관, 대)	Large Golden All-Purpose Potion (Test Tube)	황금빛 만능 물약 (시험관, 대)	Большое золотое универсальное зелье в пробирке
황금빛 만능 물약 (시험관, 소)	Small Golden All-Purpose Potion (Test Tube)	황금빛 만능 물약 (시험관, 소)	Малое золотое универсальное зелье в пробирке
황금빛 만능 물약 (시험관, 중)	Medium Golden All-Purpose Potion (Test Tube)	황금빛 만능 물약 (시험관, 중)	Среднее золотое универсальное зелье в пробирке
황금빛 만능 물약 (원뿔 플라스크, 대)	Large Golden All-Purpose Potion (Conical Flask)	황금빛 만능 물약 (원뿔 플라스크, 대)	Большое золотое универсальное зелье в конической колбе
황금빛 만능 물약 (원뿔 플라스크, 소)	Small Golden All-Purpose Potion (Conical Flask)	황금빛 만능 물약 (원뿔 플라스크, 소)	Малое золотое универсальное зелье в конической колбе
황금빛 만능 물약 (원뿔 플라스크, 중)	Medium Golden All-Purpose Potion (Conical Flask)	황금빛 만능 물약 (원뿔 플라스크, 중)	Среднее золотое универсальное зелье в конической колбе
황금빛 만능 물약 (장식 병, 소)	Small Golden All-Purpose Potion (Ornate Bottle)	황금빛 만능 물약 (장식 병, 소)	Малое золотое универсальное зелье в декоративном флаконе
황금빛 만능 물약 (장식 병, 중)	Medium Golden All-Purpose Potion (Ornate Bottle)	황금빛 만능 물약 (장식 병, 중)	Среднее золотое универсальное зелье в декоративном флаконе
황금빛 만능 물약 (호리병, 대)	Large Golden All-Purpose Potion (Gourd Bottle)	황금빛 만능 물약 (호리병, 대)	Большое золотое универсальное зелье в флаконе-горлянке
황금빛 만능 물약 (호리병, 소)	Small Golden All-Purpose Potion (Gourd Bottle)	황금빛 만능 물약 (호리병, 소)	Малое золотое универсальное зелье в флаконе-горлянке
황금빛 만능 물약 (호리병, 중)	Medium Golden All-Purpose Potion (Gourd Bottle)	황금빛 만능 물약 (호리병, 중)	Среднее золотое универсальное зелье в флаконе-горлянке
훈제한 갈비	Smoked Ribs	훈제한 갈비	Копчёные рёбрышки
훈제한 닭다리	Smoked Drumstick	훈제한 닭다리	Копчёная куриная ножка
훈제한 돼지갈비	Smoked Pork Ribs	훈제한 돼지갈비	Копчёные свиные рёбрышки
훈제한 로스트 비프	Smoked Roast Beef	훈제한 로스트 비프	Копчёный ростбиф
훈제한 사태살	Smoked Shank Cut	훈제한 사태살	Копчёная голяшка
훈제한 스테이크	Smoked Steak	훈제한 스테이크	Копчёный стейк
";
        }
#if UNITY_EDITOR
        [UnityEditor.MenuItem("AbyssRPG/Tools/Full Localization/7 - Audit legacy display aliases")]
        public static void AuditLegacyDisplayAliases() => LegacyDisplay.Audit();
#endif
    }
}

using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Abyss.UI.Editor
{
    // Abyss UI > Run Attribute Tooltip Checks
    // 배치 모드: Unity.exe -batchmode -executeMethod Abyss.UI.Editor.AttributeTooltipChecks.Run
    // 편집 모드 검사만 한다. 아무것도 저장하지 않는다.
    //  1. 문구: AttributeBalance 값, 마일스톤 표시(기본 능력치만, 장비 제외, PENDING/NEXT/LOCKED), 연결 안 된 효과
    //  2. 한국어: 툴팁의 모든 줄이 번역표(LocalizationSettings)로 번역되는지
    //  3. 분리된 미리보기 씬: StatsWindow + 툴팁 + 트리거로 표시/갱신(+ / - / APPLY / 다시 연결)/숨김/화면 안 맞춤
    //  4. 설치 도구: AbyssHUD.prefab 복사본(저장 안 함)에 설치 → 검사 통과, 두 번째 설치는 변경 없음, 기존 rows 그대로
    //  5. 실제 AbyssHUD.prefab이 설치되어 있는지 (설치 전에는 실패가 정상)
    public static class AttributeTooltipChecks
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private static int checks;
        private static List<string> failures;

        [MenuItem("Abyss UI/Run Attribute Tooltip Checks")]
        public static void Run()
        {
            if (EditorApplication.isPlaying)
                throw new InvalidOperationException("Stop Play Mode first.");

            checks = 0;
            failures = new List<string>();

            Section("text", TextChecks);
            Section("korean", KoreanChecks);
            Section("runtime", RuntimeChecks);
            Section("installer", InstallerChecks);
            Section("prefab", PrefabChecks);

            if (failures.Count == 0)
            {
                Debug.Log("ATTRIBUTE_TOOLTIP_CHECKS_PASS: " + checks);
                return;
            }

            string report = $"ATTRIBUTE_TOOLTIP_CHECKS_FAIL: {failures.Count}/{checks}\n" + string.Join("\n", failures);
            Debug.LogError(report);
            throw new Exception(report);
        }

        private static void Section(string name, Action body)
        {
            try { body(); }
            catch (Exception error) { Check(false, name + " exception: " + error); }
        }

        private static void Check(bool ok, string what)
        {
            checks++;
            if (!ok)
                failures.Add("FAIL " + what);
        }

        private static string Build(AttributeType type, AttributeBalance balance, int baseValue, int gear, int pending)
        {
            return AttributeTooltipText.Build(type, balance, baseValue, gear, pending, AttributeTooltipText.Colors.Default);
        }

        private static string Plain(string text) => Regex.Replace(text ?? "", "<[^>]+>", "");

        private static int Count(string text, string part) => Regex.Matches(Plain(text), Regex.Escape(part)).Count;

        private static bool Has(string text, string part) => Plain(text).Contains(part);

        // ---------- 1. 문구 ----------
        private static void TextChecks()
        {
            var balance = ScriptableObject.CreateInstance<AttributeBalance>();
            try
            {
                Check(Build(AttributeType.STR, null, 14, 0, 0) == null, "no balance: no tooltip");

                string str = Build(AttributeType.STR, balance, 14, 0, 1);
                Check(Has(str, "STRENGTH") && Has(str, "Base 14  |  Gear +0  |  Pending +1"), "STR header and base/gear/pending line");
                Check(Has(str, "+1.5% basic attack damage (non-magic weapons)") && Has(str, "+0.5% block chance"), "STR per point from balance");
                Check(Has(str, "+2.5% basic attack damage"), "STR milestone from strMilestoneDamage");
                Check(Has(str, "PENDING  15  (press APPLY)") && Has(str, "NEXT  20  (base needs 6 more)") &&
                      Has(str, "LOCKED  25") && Has(str, "LOCKED  30") && Count(str, "EARNED") == 0,
                    "STR 14 + pending 1: 15 pending, 20 next, others locked");
                Check(Has(str, "Counted now: 4 (base + gear)") && Has(str, "After APPLY: 5"), "STR counted points now / after APPLY");

                string gear = Build(AttributeType.STR, balance, 14, 6, 0);
                Check(Count(gear, "EARNED") == 0 && Has(gear, "NEXT  15  (base needs 1 more)") &&
                      Has(gear, "Gear bonuses never unlock milestones.") && Has(gear, "Counted now: 10 (base + gear)"),
                    "gear +6 counts per point but never unlocks a milestone");

                string twenty = Build(AttributeType.STR, balance, 20, 0, 0);
                Check(Has(twenty, "EARNED  15") && Has(twenty, "EARNED  20") && Has(twenty, "NEXT  25") && Count(twenty, "NEXT") == 1,
                    "STR 20: 15/20 earned, one next tier");

                string max = Build(AttributeType.STR, balance, 30, 0, 0);
                Check(Count(max, "EARNED") == 4 && Count(max, "NEXT") == 0 && Count(max, "LOCKED") == 0, "STR 30: all earned");

                string agi = Build(AttributeType.AGI, balance, 10, 0, 0);
                Check(Has(agi, "+0.6% dodge") && Has(agi, "+0.25% critical chance") && Has(agi, "+0.0125 critical multiplier") &&
                      Has(agi, "+1.25% dodge"), "AGI per point and milestone values");

                string vit = Build(AttributeType.VIT, balance, 10, 0, 0);
                Check(Has(vit, "+2 max HP") && Has(vit, "+0.75% magic resistance") && Has(vit, "+5 max HP") && Has(vit, "+1.25% magic resistance"),
                    "VIT per point and milestone values");

                string wis = Build(AttributeType.WIS, balance, 10, 0, 0);
                Check(Has(wis, "+3 max MP") && Has(wis, "+1.5% magic power") && Has(wis, "+2.5% magic power") &&
                      Has(wis, "-2.5% skill MP cost (rounded, min 1 MP)") &&
                      Has(wis, "-2.5% skill cooldown (whole turns, not targeted weapon skills)"),
                    "WIS values, MP rounding, cooldown limited to supported skills");

                string per = Build(AttributeType.PER, balance, 10, 0, 0);
                Check(Has(per, "+1.5% accuracy (over 100% lowers enemy dodge)") && Has(per, "+0.75% armor penetration") &&
                      Count(per, "+1.25% armor penetration") == 4, "PER per point and armor penetration every milestone");
                Check(Has(per, "+1 trap detection: effect is not connected yet.") && Count(per, "not connected") == 1,
                    "PER 20 trap detection is the only NOT CONNECTED effect");
                Check(Has(per, "+1 basic attack range (ranged and magic weapons)") && Count(per, "+1 vision range") == 2,
                    "PER 25 range limited to ranged/magic weapons, 15 and 30 vision");

                // 값은 AttributeBalance를 그대로 따른다
                balance.physicalDamage = 2.25f;
                balance.strMilestoneDamage = 3f;
                balance.per20TrapDetection = 2;
                Check(Has(Build(AttributeType.STR, balance, 10, 0, 0), "+2.25% basic attack damage") &&
                      Has(Build(AttributeType.STR, balance, 10, 0, 0), "+3% basic attack damage") &&
                      Has(Build(AttributeType.PER, balance, 10, 0, 0), "+2 trap detection"),
                    "edited balance values appear in the tooltip");
            }
            finally
            {
                Object.DestroyImmediate(balance);
            }
        }

        // ---------- 2. 한국어 ----------
        private static void KoreanChecks()
        {
            var settings = Resources.Load<LocalizationSettings>(LocalizationSettings.ResourcePath);
            Check(settings != null, "LocalizationSettings exists in Resources");
            if (settings == null)
                return;

            var balance = ScriptableObject.CreateInstance<AttributeBalance>();
            GameLanguage previous = GameSettings.Language;
            try
            {
                // 저장(PlayerPrefs)하지 않고 검사하는 동안만 언어를 바꾼다 (LocalizationFitChecks와 같은 방법)
                GameSettings.Language = GameLanguage.Korean;
                Localization.Load(settings);

                var untranslated = new HashSet<string>();
                foreach (AttributeType type in Enum.GetValues(typeof(AttributeType)))
                {
                    // 모든 줄 종류가 나오도록: 임시 배분 + 장비 + EARNED/PENDING/NEXT/LOCKED
                    string text = Build(type, balance, 15, 2, 5);
                    foreach (string line in text.Split('\n'))
                    {
                        string plain = Plain(line).Trim();
                        if (!Regex.IsMatch(plain, "[A-Za-z]"))
                            continue;

                        // 번역된 줄에는 영어 소문자 단어가 남지 않는다 (HP, MP, APPLY 같은 대문자 약어는 괜찮다)
                        string translated = Plain(Localization.Translate(line));
                        if (translated == Plain(line) || Regex.IsMatch(translated, "[a-z]{3,}"))
                            untranslated.Add(plain + "  =>  " + translated);
                    }
                }

                Check(untranslated.Count == 0, "Korean table covers every tooltip line (append localization/ko_ui.append.txt to ko_ui.txt):\n  " +
                                               string.Join("\n  ", untranslated));
            }
            finally
            {
                GameSettings.Language = previous;
                Localization.Load(settings);
                Object.DestroyImmediate(balance);
            }
        }

        // ---------- 3. 분리된 미리보기 씬 ----------
        private static void RuntimeChecks()
        {
            var preview = EditorSceneManager.NewPreviewScene();
            var created = new List<Object>();
            try
            {
                Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                var balance = ScriptableObject.CreateInstance<AttributeBalance>();
                created.Add(balance);

                // HUD Canvas 대신: 크기를 직접 정할 수 있는 World Space Canvas
                var canvasObject = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(canvasObject, preview);
                canvasObject.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
                var area = (RectTransform)canvasObject.transform;
                area.sizeDelta = new Vector2(1600f, 900f);

                // StatsWindow (이름 Text만 있는 다섯 줄)
                var windowObject = new GameObject("STATS [C]", typeof(RectTransform));
                windowObject.transform.SetParent(area, false);
                var window = windowObject.AddComponent<StatsWindow>();
                var labels = new Text[5];
                var windowData = new SerializedObject(window);
                SerializedProperty rows = windowData.FindProperty("rows");
                rows.arraySize = 5;
                for (int i = 0; i < 5; i++)
                {
                    labels[i] = MakeText("Stat Label " + i, windowObject.transform, font);
                    ((RectTransform)labels[i].transform).sizeDelta = new Vector2(80f, 24f);
                    ((RectTransform)labels[i].transform).anchoredPosition = new Vector2(-300f, 200f - i * 30f);
                    labels[i].raycastTarget = true;
                    SerializedProperty row = rows.GetArrayElementAtIndex(i);
                    row.FindPropertyRelative("attribute").intValue = i;
                    row.FindPropertyRelative("label").objectReferenceValue = labels[i];
                }
                windowData.ApplyModifiedPropertiesWithoutUndo();
                typeof(StatsWindow).GetMethod("Awake", Private).Invoke(window, null);

                // 툴팁 패널 (설치 도구가 만드는 모양과 같게)
                var panelObject = new GameObject("Attribute Tooltip", typeof(RectTransform), typeof(CanvasGroup));
                panelObject.transform.SetParent(area, false);
                var panel = (RectTransform)panelObject.transform;
                panel.pivot = new Vector2(0f, 1f);
                panel.sizeDelta = new Vector2(340f, 240f);
                panelObject.GetComponent<CanvasGroup>().blocksRaycasts = false;
                Text body = MakeText("Label", panel, font);
                var bodyRect = (RectTransform)body.transform;
                bodyRect.anchorMin = Vector2.zero;
                bodyRect.anchorMax = Vector2.one;
                bodyRect.sizeDelta = new Vector2(-32f, -32f);
                body.verticalOverflow = VerticalWrapMode.Overflow;
                body.supportRichText = true;
                var tooltip = panelObject.AddComponent<AttributeTooltip>();
                var tooltipData = new SerializedObject(tooltip);
                tooltipData.FindProperty("window").objectReferenceValue = window;
                tooltipData.FindProperty("text").objectReferenceValue = body;
                tooltipData.ApplyModifiedPropertiesWithoutUndo();
                panelObject.SetActive(false);

                var triggers = new AttributeTooltipTrigger[5];
                for (int i = 0; i < 5; i++)
                {
                    triggers[i] = labels[i].gameObject.AddComponent<AttributeTooltipTrigger>();
                    var triggerData = new SerializedObject(triggers[i]);
                    triggerData.FindProperty("tooltip").objectReferenceValue = tooltip;
                    triggerData.FindProperty("attribute").intValue = i;
                    triggerData.ApplyModifiedPropertiesWithoutUndo();
                }

                // 플레이어: 기본 STR 14, 장비 STR +6, 포인트 3
                var playerObject = new GameObject("Player");
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(playerObject, preview);
                var attributes = playerObject.AddComponent<CharacterAttributes>();
                var attributesData = new SerializedObject(attributes);
                attributesData.FindProperty("balance").objectReferenceValue = balance;
                attributesData.ApplyModifiedPropertiesWithoutUndo();
                attributes.SetStartingAttributes(14, 10, 10, 10, 10);
                attributes.GrantAttributePoints(3);
                var equipment = playerObject.AddComponent<EquipmentManager>();
                var ring = ScriptableObject.CreateInstance<EquipmentItemData>();
                created.Add(ring);
                ring.slot = EquipmentSlot.Body;
                ring.bonusAttribute = AttributeType.STR;
                ring.attributeBonus = 6;
                Check(equipment.Equip(ring), "test gear equips");

                window.Bind(null, attributes, equipment, null);
                Check(window.IsBound && window.Balance == balance && window.BaseAttribute(AttributeType.STR) == 14 &&
                      window.EquipmentBonus(AttributeType.STR) == 6 && window.PendingPoints(AttributeType.STR) == 0,
                    "StatsWindow read-only API: bound, balance, base 14, gear +6, pending 0");

                Action raise = () => ((Action)typeof(StatsWindow).GetField("Refreshed", Private).GetValue(window))?.Invoke();
                Func<string> shown = () => Plain(body.text);

                // 표시
                tooltip.Show(triggers[0]);
                Check(panelObject.activeSelf && tooltip.Current == triggers[0], "hover STR shows the tooltip");
                Check(shown().Contains("Base 14  |  Gear +6  |  Pending +0") && shown().Contains("NEXT  15") && !shown().Contains("EARNED"),
                    "STR 14 + gear 6: 15 is NEXT (gear does not unlock)");
                Check(typeof(StatsWindow).GetField("Refreshed", Private).GetValue(window) != null, "tooltip listens to StatsWindow.Refreshed while shown");

                // + / - / APPLY
                MethodInfo add = typeof(StatsWindow).GetMethod("AddPending", Private);
                MethodInfo remove = typeof(StatsWindow).GetMethod("RemovePending", Private);
                add.Invoke(window, new object[] { 0 });
                raise();
                Check(window.PendingPoints(AttributeType.STR) == 1 && shown().Contains("PENDING  15  (press APPLY)") && shown().Contains("Pending +1"),
                    "'+' updates the open tooltip to PENDING 15");
                remove.Invoke(window, new object[] { 0 });
                raise();
                Check(window.PendingPoints(AttributeType.STR) == 0 && shown().Contains("NEXT  15") && !shown().Contains("PENDING  15"),
                    "'-' updates the open tooltip back to NEXT 15");
                add.Invoke(window, new object[] { 0 });
                window.Apply();
                raise();
                Check(attributes.GetAttribute(AttributeType.STR) == 15 && window.PendingPoints(AttributeType.STR) == 0 &&
                      shown().Contains("EARNED  15") && shown().Contains("NEXT  20"),
                    "APPLY: base 15, tooltip shows EARNED 15 and NEXT 20");

                // 화면 안 맞춤: 오른쪽 아래 끝의 이름
                var corner = (RectTransform)labels[4].transform;
                corner.anchoredPosition = new Vector2(780f, -440f);
                tooltip.Show(triggers[4]);
                Check(Inside(panel, area), "tooltip stays inside the Canvas near the bottom-right edge");
                Check(tooltip.Current == triggers[4] && shown().Contains("PERCEPTION"), "moving to PER switches the tooltip");
                tooltip.HideFor(triggers[0]);
                Check(panelObject.activeSelf, "exit from a different label does not hide the current tooltip");
                tooltip.HideFor(triggers[4]);
                Check(!panelObject.activeSelf && tooltip.Current == null, "pointer exit hides");

                // 다시 연결 / 연결 끊김
                tooltip.Show(triggers[0]);
                attributes.SetStartingAttributes(25, 10, 10, 10, 10);
                window.Bind(null, attributes, equipment, null);
                raise();
                Check(panelObject.activeSelf && shown().Contains("EARNED  25") && shown().Contains("NEXT  30"), "rebind refreshes the open tooltip");
                window.Bind(null, null, null, null);
                raise();
                tooltip.Redraw();
                Check(!panelObject.activeSelf && tooltip.Current == null, "unbound player hides the tooltip");

                // 창 닫힘 / 트리거 꺼짐 / AttributeBalance 없음
                window.Bind(null, attributes, equipment, null);
                tooltip.Show(triggers[1]);
                windowObject.SetActive(false);
                tooltip.Redraw();
                Check(!panelObject.activeSelf, "closed StatsWindow hides the tooltip");
                windowObject.SetActive(true);
                tooltip.Show(triggers[1]);
                Check(panelObject.activeSelf, "tooltip shows again after reopening");
                typeof(AttributeTooltipTrigger).GetMethod("OnDisable", Private).Invoke(triggers[1], null);
                Check(!panelObject.activeSelf, "trigger OnDisable (window close) hides the tooltip");
                attributesData.FindProperty("balance").objectReferenceValue = null;
                attributesData.ApplyModifiedPropertiesWithoutUndo();
                tooltip.Show(triggers[2]);
                Check(!panelObject.activeSelf, "no AttributeBalance: no tooltip");
                attributesData.FindProperty("balance").objectReferenceValue = balance;
                attributesData.ApplyModifiedPropertiesWithoutUndo();

                // 마일스톤 표시 = CharacterAttributes.GetMilestoneCount (기본 능력치), 장비는 세지 않는다
                bool same = true;
                for (int value = 10; value <= 30; value++)
                {
                    attributes.SetStartingAttributes(value, value, value, value, value);
                    foreach (AttributeType type in Enum.GetValues(typeof(AttributeType)))
                    {
                        int expected = attributes.GetMilestoneCount(type);
                        same &= Count(Build(type, balance, value, 0, 0), "EARNED") == expected;
                        same &= Count(Build(type, balance, value, 10, 0), "EARNED") == expected;
                    }
                }
                Check(same, "EARNED tiers match CharacterAttributes.GetMilestoneCount for 10..30, gear ignored");
                Check(Mathf.Approximately(Time.timeScale, 1f), "tooltip does not touch Time.timeScale");
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(preview);
                foreach (Object obj in created)
                    Object.DestroyImmediate(obj);
            }
        }

        private static Text MakeText(string name, Transform parent, Font font)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            go.transform.SetParent(parent, false);
            var text = go.GetComponent<Text>();
            text.font = font;
            text.fontSize = 14;
            text.raycastTarget = false;
            return text;
        }

        private static bool Inside(RectTransform panel, RectTransform area)
        {
            var corners = new Vector3[4];
            panel.GetWorldCorners(corners);
            Rect bounds = area.rect;
            foreach (Vector3 corner in corners)
            {
                Vector3 local = area.InverseTransformPoint(corner);
                if (local.x < bounds.xMin - 0.5f || local.x > bounds.xMax + 0.5f ||
                    local.y < bounds.yMin - 0.5f || local.y > bounds.yMax + 0.5f)
                    return false;
            }
            return true;
        }

        // ---------- 4. 설치 도구 (프리팹 복사본, 저장 안 함) ----------
        private static void InstallerChecks()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(AttributeTooltipInstaller.PrefabPath);
            try
            {
                StatsWindow window = root.GetComponentInChildren<StatsWindow>(true);
                Check(window != null, "AbyssHUD.prefab has a StatsWindow");
                if (window == null)
                    return;

                List<Object> rowsBefore = RowReferences(window);
                int windowChildren = window.GetComponentsInChildren<Transform>(true).Length;

                var log = new List<string>();
                AttributeTooltipInstaller.InstallInto(root, log);
                List<string> problems = AttributeTooltipInstaller.Validate(root);
                Check(problems.Count == 0, "installed copy passes validation:\n  " + string.Join("\n  ", problems));
                Check(!AttributeTooltipInstaller.InstallInto(root, new List<string>()), "second install changes nothing (idempotent)");
                Check(root.GetComponentsInChildren<AttributeTooltip>(true).Length == 1, "exactly one tooltip panel");

                List<Object> rowsAfter = RowReferences(window);
                bool sameRows = rowsBefore.Count == rowsAfter.Count;
                for (int i = 0; sameRows && i < rowsBefore.Count; i++)
                    sameRows = rowsBefore[i] == rowsAfter[i];
                Check(sameRows, "StatsWindow rows (label/value/minus/plus) unchanged");
                Check(window.GetComponentsInChildren<Transform>(true).Length == windowChildren, "no objects added inside the Stats window");

                AttributeTooltip tooltip = root.GetComponentInChildren<AttributeTooltip>(true);
                if (AttributeTooltipInstaller.TryItemTooltipStyle(root, out RectTransform _, out Text itemText))
                    Check(tooltip.Content.font == itemText.font, "tooltip uses the Item Tooltip font");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static List<Object> RowReferences(StatsWindow window)
        {
            var result = new List<Object>();
            SerializedProperty rows = new SerializedObject(window).FindProperty("rows");
            for (int i = 0; i < rows.arraySize; i++)
            {
                SerializedProperty row = rows.GetArrayElementAtIndex(i);
                foreach (string field in new[] { "label", "value", "minus", "plus" })
                    result.Add(row.FindPropertyRelative(field).objectReferenceValue);
            }
            return result;
        }

        // ---------- 5. 실제 프리팹 ----------
        private static void PrefabChecks()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AttributeTooltipInstaller.PrefabPath);
            Check(prefab != null, "AbyssHUD.prefab loads");
            if (prefab == null)
                return;

            List<string> problems = AttributeTooltipInstaller.Validate(prefab);
            Check(problems.Count == 0, "AbyssHUD.prefab is installed (run Abyss UI > Install Attribute Tooltips first):\n  " +
                                       string.Join("\n  ", problems));
        }
    }
}

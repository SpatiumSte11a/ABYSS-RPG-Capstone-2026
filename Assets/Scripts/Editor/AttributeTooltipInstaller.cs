using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Abyss.UI.Editor
{
    // Abyss UI > Install Attribute Tooltips   (한 번 실행하는 설치 도구. 다시 실행해도 두 번 만들지 않는다)
    // Abyss UI > Check Attribute Tooltips     (저장하지 않고 검사만)
    //
    // AbyssHUD.prefab에 다음만 더한다. 기존 창 배치·글자·버튼은 건드리지 않는다:
    //  - HUD Canvas 아래에 "Attribute Tooltip" 패널 하나 (InventoryUIBridge가 쓰는 Item Tooltip을 복사해 같은 배경·글꼴을 쓴다)
    //    + AttributeTooltip, 마우스를 막지 않는 CanvasGroup, 위에 그려지는 Canvas(Override Sorting)
    //  - StatsWindow rows의 능력치 이름(label)마다 AttributeTooltipTrigger, label의 Raycast Target 켬
    // 이미 툴팁 패널이 있으면 위치·크기·색은 덮어쓰지 않고, 빠진 참조와 마우스 차단·정렬 설정만 고친다.
    // rows는 이름이 아니라 StatsWindow의 직렬화 값(SerializedObject)으로 찾는다.
    public static class AttributeTooltipInstaller
    {
        public const string PrefabPath = "Assets/Prefabs/AbyssHUD.prefab";
        public const string TooltipName = "Attribute Tooltip";

        // HUD Canvas의 Sorting Order보다 이만큼 위에 그린다
        private const int SortingAboveHud = 100;
        private const float TooltipWidth = 440f;
        private const int TooltipFontSize = 14;

        [MenuItem("Abyss UI/Install Attribute Tooltips")]
        public static void Install()
        {
            if (EditorApplication.isPlaying)
                throw new InvalidOperationException("Stop Play Mode first.");

            GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var log = new List<string>();
                bool changed = InstallInto(root, log);

                List<string> problems = Validate(root);
                if (problems.Count > 0)
                {
                    // 검사에 실패하면 저장하지 않는다
                    Debug.LogError("ATTRIBUTE_TOOLTIP_INSTALL_FAIL (not saved):\n" + string.Join("\n", problems));
                    return;
                }

                if (changed)
                    PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);

                Debug.Log((changed ? "ATTRIBUTE_TOOLTIP_INSTALLED" : "ATTRIBUTE_TOOLTIP_ALREADY_INSTALLED") +
                          (log.Count > 0 ? ":\n" + string.Join("\n", log) : ""));
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        [MenuItem("Abyss UI/Check Attribute Tooltips")]
        public static void Check()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                List<string> problems = Validate(root);
                if (problems.Count == 0)
                    Debug.Log("ATTRIBUTE_TOOLTIP_PREFAB_OK");
                else
                    Debug.LogError("ATTRIBUTE_TOOLTIP_PREFAB_FAIL:\n" + string.Join("\n", problems));
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        // root 안에서만 작업한다 (저장은 하지 않는다). 무엇이든 바꿨으면 true
        public static bool InstallInto(GameObject root, List<string> log)
        {
            StatsWindow window = root.GetComponentInChildren<StatsWindow>(true);
            if (window == null)
                throw new InvalidOperationException("No StatsWindow under " + root.name);

            Canvas hudCanvas = TopCanvas(window.transform);
            if (hudCanvas == null)
                throw new InvalidOperationException("StatsWindow is not under a Canvas");

            bool changed = false;
            AttributeTooltip tooltip = root.GetComponentInChildren<AttributeTooltip>(true);

            if (tooltip == null)
            {
                tooltip = CreateTooltip(root, hudCanvas, window, log);
                changed = true;
            }

            changed |= FixTooltip(tooltip, window, hudCanvas, log);
            changed |= FixTriggers(window, tooltip, log);
            return changed;
        }

        // ---------- 만들기 ----------

        private static AttributeTooltip CreateTooltip(GameObject root, Canvas hudCanvas, StatsWindow window, List<string> log)
        {
            GameObject panel;
            Text label;

            if (TryItemTooltipStyle(root, out RectTransform source, out Text sourceText))
            {
                panel = Object.Instantiate(source.gameObject, hudCanvas.transform, false);
                string path = AnimationUtility.CalculateTransformPath(sourceText.transform, source);
                Transform copy = path.Length == 0 ? panel.transform : panel.transform.Find(path);
                label = copy.GetComponent<Text>();
                log.Add($"created '{TooltipName}' from '{source.name}' style under '{hudCanvas.name}'");
            }
            else
            {
                // Item Tooltip이 없을 때: 단순한 어두운 배경 + 능력치 이름과 같은 글꼴
                panel = new GameObject(TooltipName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                panel.transform.SetParent(hudCanvas.transform, false);
                panel.GetComponent<Image>().color = new Color(0.08f, 0.07f, 0.12f, 0.95f);

                var textObject = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
                textObject.transform.SetParent(panel.transform, false);
                var textRect = (RectTransform)textObject.transform;
                textRect.anchorMin = Vector2.zero;
                textRect.anchorMax = Vector2.one;
                textRect.sizeDelta = new Vector2(-32f, -32f);

                label = textObject.GetComponent<Text>();
                label.color = new Color(0.85f, 0.84f, 0.95f);
                Text styleLabel = FirstRowLabel(window);
                if (styleLabel != null)
                    label.font = styleLabel.font;
                log.Add($"created plain '{TooltipName}' under '{hudCanvas.name}' (no Item Tooltip style found)");
            }

            panel.name = TooltipName;
            var rect = (RectTransform)panel.transform;
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0f, 1f);
            rect.localScale = Vector3.one;
            rect.localPosition = Vector3.zero;
            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, TooltipWidth);
            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 240f);

            label.alignment = TextAnchor.UpperLeft;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.resizeTextForBestFit = false;
            label.supportRichText = true;
            label.fontSize = TooltipFontSize;
            label.text = "Attribute details";

            var tooltip = panel.AddComponent<AttributeTooltip>();
            var serialized = new SerializedObject(tooltip);
            serialized.FindProperty("text").objectReferenceValue = label;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            panel.SetActive(false);
            return tooltip;
        }

        // ---------- 고치기 (새로 만든 것과 이미 있는 것 모두) ----------

        private static bool FixTooltip(AttributeTooltip tooltip, StatsWindow window, Canvas hudCanvas, List<string> log)
        {
            bool changed = false;
            GameObject panel = tooltip.gameObject;

            var serialized = new SerializedObject(tooltip);
            SerializedProperty windowField = serialized.FindProperty("window");
            if (windowField.objectReferenceValue == null)
            {
                windowField.objectReferenceValue = window;
                log.Add("AttributeTooltip > Window -> " + window.name);
            }

            SerializedProperty textField = serialized.FindProperty("text");
            if (textField.objectReferenceValue == null)
            {
                textField.objectReferenceValue = panel.GetComponentInChildren<Text>(true);
                log.Add("AttributeTooltip > Text filled");
            }

            changed |= serialized.ApplyModifiedPropertiesWithoutUndo();

            // 마우스를 막지 않는다
            CanvasGroup group = panel.GetComponent<CanvasGroup>();
            if (group == null)
            {
                group = panel.AddComponent<CanvasGroup>();
                changed = true;
                log.Add("added CanvasGroup");
            }

            if (group.blocksRaycasts || group.interactable)
            {
                group.blocksRaycasts = false;
                group.interactable = false;
                changed = true;
            }

            foreach (Graphic graphic in panel.GetComponentsInChildren<Graphic>(true))
            {
                if (!graphic.raycastTarget)
                    continue;

                graphic.raycastTarget = false;
                changed = true;
                log.Add("Raycast Target off: " + graphic.name);
            }

            // HUD 위에 그린다. 직접 더 높게 바꾼 값은 그대로 둔다
            Canvas canvas = panel.GetComponent<Canvas>();
            if (canvas == null)
            {
                canvas = panel.AddComponent<Canvas>();
                changed = true;
                log.Add("added Canvas (Override Sorting)");
            }

            int minimumOrder = hudCanvas.sortingOrder + 1;
            var canvasData = new SerializedObject(canvas);
            var overrideField = canvasData.FindProperty("m_OverrideSorting");
            var layerField = canvasData.FindProperty("m_SortingLayerID");
            var orderField = canvasData.FindProperty("m_SortingOrder");
            overrideField.boolValue = true;
            layerField.intValue = hudCanvas.sortingLayerID;
            if (orderField.intValue < minimumOrder)
                orderField.intValue = hudCanvas.sortingOrder + SortingAboveHud;
            changed |= canvasData.ApplyModifiedPropertiesWithoutUndo();
            return changed;
        }

        private static bool FixTriggers(StatsWindow window, AttributeTooltip tooltip, List<string> log)
        {
            bool changed = false;
            SerializedProperty rows = new SerializedObject(window).FindProperty("rows");

            for (int i = 0; i < rows.arraySize; i++)
            {
                SerializedProperty row = rows.GetArrayElementAtIndex(i);
                var label = row.FindPropertyRelative("label").objectReferenceValue as Text;
                int attribute = row.FindPropertyRelative("attribute").intValue;

                if (label == null)
                {
                    log.Add($"row {i}: no label, skipped");
                    continue;
                }

                if (!label.raycastTarget)
                {
                    label.raycastTarget = true;
                    changed = true;
                }

                AttributeTooltipTrigger trigger = label.GetComponent<AttributeTooltipTrigger>();
                if (trigger == null)
                {
                    trigger = label.gameObject.AddComponent<AttributeTooltipTrigger>();
                    changed = true;
                    log.Add($"row {i}: trigger added to '{label.name}' ({(AttributeType)attribute})");
                }

                var serialized = new SerializedObject(trigger);
                SerializedProperty tooltipField = serialized.FindProperty("tooltip");
                SerializedProperty attributeField = serialized.FindProperty("attribute");

                if (tooltipField.objectReferenceValue != tooltip)
                    tooltipField.objectReferenceValue = tooltip;
                if (attributeField.intValue != attribute)
                    attributeField.intValue = attribute;

                changed |= serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            return changed;
        }

        // ---------- 검사 (저장하지 않는다) ----------

        // 문제 목록. 비어 있으면 통과
        public static List<string> Validate(GameObject root)
        {
            var problems = new List<string>();

            StatsWindow window = root.GetComponentInChildren<StatsWindow>(true);
            if (window == null)
            {
                problems.Add("no StatsWindow");
                return problems;
            }

            AttributeTooltip[] tooltips = root.GetComponentsInChildren<AttributeTooltip>(true);
            if (tooltips.Length != 1)
            {
                problems.Add($"expected 1 AttributeTooltip, found {tooltips.Length} (run Abyss UI > Install Attribute Tooltips)");
                return problems;
            }

            AttributeTooltip tooltip = tooltips[0];
            GameObject panel = tooltip.gameObject;
            Canvas hudCanvas = TopCanvas(window.transform);

            if (tooltip.Window != window)
                problems.Add("AttributeTooltip > Window is not the StatsWindow");
            if (tooltip.Content == null || !tooltip.Content.transform.IsChildOf(panel.transform))
                problems.Add("AttributeTooltip > Text is missing or not inside the tooltip");
            if (panel.activeSelf)
                problems.Add("tooltip should be hidden (inactive) in the prefab");
            if (hudCanvas == null || !panel.transform.IsChildOf(hudCanvas.transform))
                problems.Add("tooltip is not under the HUD Canvas");

            CanvasGroup group = panel.GetComponent<CanvasGroup>();
            if (group == null || group.blocksRaycasts)
                problems.Add("tooltip CanvasGroup must exist with Blocks Raycasts off");

            foreach (Graphic graphic in panel.GetComponentsInChildren<Graphic>(true))
            {
                if (graphic.raycastTarget)
                    problems.Add("tooltip graphic has Raycast Target on: " + graphic.name);
            }

            Canvas canvas = panel.GetComponent<Canvas>();
            if (canvas == null || !canvas.overrideSorting || (hudCanvas != null && canvas.sortingOrder <= hudCanvas.sortingOrder))
                problems.Add("tooltip Canvas must override sorting above the HUD Canvas");

            SerializedProperty rows = new SerializedObject(window).FindProperty("rows");
            var seen = new HashSet<int>();

            for (int i = 0; i < rows.arraySize; i++)
            {
                SerializedProperty row = rows.GetArrayElementAtIndex(i);
                var label = row.FindPropertyRelative("label").objectReferenceValue as Text;
                int attribute = row.FindPropertyRelative("attribute").intValue;
                seen.Add(attribute);

                if (label == null)
                {
                    problems.Add($"row {i}: no label");
                    continue;
                }

                if (!label.raycastTarget)
                    problems.Add($"row {i}: label '{label.name}' Raycast Target is off");

                AttributeTooltipTrigger[] triggers = label.GetComponents<AttributeTooltipTrigger>();
                if (triggers.Length != 1)
                    problems.Add($"row {i}: expected 1 trigger on '{label.name}', found {triggers.Length}");
                else if (triggers[0].Tooltip != tooltip || (int)triggers[0].Attribute != attribute)
                    problems.Add($"row {i}: trigger on '{label.name}' has wrong tooltip or attribute");
            }

            foreach (AttributeType type in Enum.GetValues(typeof(AttributeType)))
            {
                if (!seen.Contains((int)type))
                    problems.Add("no StatsWindow row for " + type);
            }

            return problems;
        }

        // ---------- 공용 ----------

        // InventoryUIBridge의 tooltip / tooltipText (기존 Item Tooltip)
        public static bool TryItemTooltipStyle(GameObject root, out RectTransform tooltip, out Text text)
        {
            tooltip = null;
            text = null;

            InventoryUIBridge bridge = root.GetComponentInChildren<InventoryUIBridge>(true);
            if (bridge == null)
                return false;

            var serialized = new SerializedObject(bridge);
            tooltip = serialized.FindProperty("tooltip").objectReferenceValue as RectTransform;
            text = serialized.FindProperty("tooltipText").objectReferenceValue as Text;
            return tooltip != null && text != null && text.transform.IsChildOf(tooltip);
        }

        // 가장 바깥 Canvas (HUD Canvas). 비활성 오브젝트에서도 쓰도록 부모를 직접 따라 올라간다
        private static Canvas TopCanvas(Transform from)
        {
            Canvas top = null;

            for (Transform t = from; t != null; t = t.parent)
            {
                Canvas canvas = t.GetComponent<Canvas>();
                if (canvas != null)
                    top = canvas;
            }

            return top;
        }

        private static Text FirstRowLabel(StatsWindow window)
        {
            SerializedProperty rows = new SerializedObject(window).FindProperty("rows");

            for (int i = 0; i < rows.arraySize; i++)
            {
                var label = rows.GetArrayElementAtIndex(i).FindPropertyRelative("label").objectReferenceValue as Text;
                if (label != null)
                    return label;
            }

            return null;
        }
    }
}



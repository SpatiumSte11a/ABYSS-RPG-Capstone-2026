using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Abyss.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// 스킬 트리 편집 모드 검사. 에셋·프리팹은 읽기만 하고 저장하지 않는다.
// 네 직업의 14칸 트리와 편집 화면 배치 검사.
public static class SkillTreeChecks
{
    private const string HudPath = "Assets/Prefabs/AbyssHUD.prefab";
    private static int checks;

    // 네 직업 14개. 순서: root, variantA, variantB, entryA, P1, entryB, upperA, P2, upperB, specA, specB, ultA, utility, ultB
    // (프리팹 줄 순서와 같다). 기존 12개는 GUID를 그대로 쓴다.
    private static readonly (SkillClass skillClass, string[] paths)[] Expanded =
    {
        (SkillClass.Warrior, new[] { "Warrior/Slash", "Warrior/HeavySlash", "Warrior/QuickSlash", "Warrior/Strike", "Warrior/IronSkin", "Warrior/Cleave",
            "Warrior/StunningBlow", "Warrior/BattleTraining", "Warrior/GuardingSlash", "Warrior/ShatteringOpening", "Warrior/HoldingGround",
            "Warrior/Earthsplitter", "Warrior/DefensiveStance", "Warrior/SteelWhirlwind" }),
        (SkillClass.Mage, new[] { "Mage/ArcaneBolt", "Mage/TwinBolt", "Mage/FocusedBolt", "Mage/Freeze", "Mage/ArcaneMind", "Mage/KindledEmbers",
            "Mage/FlameBurst", "Mage/SpellMastery", "Mage/IceLance", "Mage/Burn", "Mage/FrostMastery",
            "Mage/MeteorShower", "Mage/Heal", "Mage/FrostStorm" }),
        (SkillClass.Archer, ArcherRogueSkillSetup.ArcherRoles),
        (SkillClass.Rogue, ArcherRogueSkillSetup.RogueRoles),
    };
    private static readonly Dictionary<string, string> PreservedGuids = new()
    {
        ["Warrior/Slash"] = "8d9a1d691b9040429ff64a6811bc3460", ["Warrior/Strike"] = "0e813a8298334dc48f88927bba2e7d07",
        ["Warrior/IronSkin"] = "cdbb6c537013465fafd0bf4bcf75bab6", ["Warrior/Cleave"] = "071724c7ce38feb489935718a52e925f",
        ["Warrior/StunningBlow"] = "601d8f7ff7144873bbbd07068dc2d53d", ["Warrior/BattleTraining"] = "c99acba1bcdcf234f877e13b0bc52acd",
        ["Mage/ArcaneBolt"] = "57e85fe3a9284a3993d4e87fcc207e68", ["Mage/Freeze"] = "4249da8a3e7047a486ba4c8e21f92825",
        ["Mage/ArcaneMind"] = "da90c866933545a7b80587334f7acdee", ["Mage/Heal"] = "32b664fda9864c15ae63d4315d0185cf",
        ["Mage/Burn"] = "3c36f198ee3f4275a202d5b6cf1b98f3", ["Mage/SpellMastery"] = "99b66975f409efc4b99b8a2271b5d9de",
    };
    private static readonly Vector2[] ExpandedAnchors =
    {
        new(0.5f, 0.93f), new(0.17f, 0.93f), new(0.83f, 0.93f), new(0.17f, 0.7325f), new(0.5f, 0.7325f), new(0.83f, 0.7325f),
        new(0.17f, 0.535f), new(0.5f, 0.535f), new(0.83f, 0.535f), new(0.34f, 0.3375f), new(0.66f, 0.3375f),
        new(0.17f, 0.14f), new(0.5f, 0.14f), new(0.83f, 0.14f)
    };

    private static void Check(bool value, string message)
    {
        checks++;
        if (!value) throw new Exception("Skill tree check failed: " + message);
    }

    private static void Set(UnityEngine.Object obj, string name, int value)
    {
        var data = new SerializedObject(obj);
        data.FindProperty(name).intValue = value;
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    [MenuItem("Abyss UI/Validate Skill Trees (Edit Mode)")]
    public static void Run()
    {
        if (EditorApplication.isPlaying) throw new Exception("Exit Play Mode before validating.");
        checks = 0;
        WarriorBranchChecks.Run();
        ArcherRogueSkillChecks.Run();

        CheckExpandedTrees();
        CheckHudLayout();
        Debug.Log("SKILL_TREE_CHECKS_PASS: " + checks + " edit-mode checks; nothing saved, no Play Mode.");
    }

    // 네 탭의 14개 노드와 이름이 콘텐츠 안에서 겹치지 않는지 검사한다.
    private static void CheckHudLayout()
    {
        var root = PrefabUtility.LoadPrefabContents(HudPath);
        try
        {
            var window = root.GetComponentInChildren<SkillTreeWindow>(true);
            var windowData = new SerializedObject(window);
            var tabs = windowData.FindProperty("tabs");
            var allNodes = Enumerable.Range(0, windowData.FindProperty("nodes").arraySize)
                .Select(i => windowData.FindProperty("nodes").GetArrayElementAtIndex(i).objectReferenceValue as SkillNodeView).ToArray();
            Check(tabs.arraySize == 4 && allNodes.Length == 56 && allNodes.All(n => n != null) && allNodes.Distinct().Count() == 56, "window: 4 tabs, 56 live nodes");
            Check(window.GetComponentsInChildren<SkillNodeView>(true).Length == 56, "no extra skill nodes in the window");

            var populate = typeof(SkillTreeLines).GetMethod("OnPopulateMesh", BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(VertexHelper) }, null);
            var rootRect = (RectTransform)root.transform;
            rootRect.localScale = Vector3.one; // 저장된 값은 0(실행 중 Canvas가 정한다). 불러온 사본만 바꾸고 저장하지 않는다
            foreach (var screen in new[] { new Vector2(1600, 900), new Vector2(1600, 686), new Vector2(1600, 1200) })
            {
                rootRect.sizeDelta = screen; // CanvasScaler: 너비 1600 기준, 화면 비율에 따라 높이만 바뀐다
                foreach (var tree in Expanded.Where(t => t.skillClass != SkillClass.Warrior).Select(t => (t.skillClass, skills: LoadPaths(t.paths), anchors: ExpandedAnchors, edges: 13)))
                {
                    var skills = tree.skills;
                    int count = skills.Length;
                    var tab = Enumerable.Range(0, tabs.arraySize).Select(tabs.GetArrayElementAtIndex)
                        .Single(t => t.FindPropertyRelative("skillClass").enumValueIndex == (int)tree.skillClass);
                    var content = (tab.FindPropertyRelative("content").objectReferenceValue as GameObject).GetComponent<RectTransform>();
                    var lines = tab.FindPropertyRelative("lines").objectReferenceValue as SkillTreeLines;
                    string c = tree.skillClass + " " + screen.y + ": ";
                    var nodes = content.GetComponentsInChildren<SkillNodeView>(true);
                    Check(nodes.Length == count && skills.All(s => nodes.Count(n => n.Skill == s) == 1), c + "tab shows exactly its " + count + " skills");
                    var lineNodes = new SerializedObject(lines).FindProperty("nodes");
                    Check(lineNodes.arraySize == count && Enumerable.Range(0, count).All(i => nodes.Contains(lineNodes.GetArrayElementAtIndex(i).objectReferenceValue)),
                        c + "lines know the " + count + " nodes");
                    Check(lines.transform.parent == content && lines.transform.GetSiblingIndex() == 0, c + "lines are drawn behind the nodes");

                    var mesh = new VertexHelper();
                    populate.Invoke(lines, new object[] { mesh });
                    Check(mesh.currentVertCount == tree.edges * 4, c + tree.edges + " edges drawn (" + mesh.currentVertCount / 4 + ")");
                    mesh.Dispose();

                    Rect area = Bounds(content);
                    Check(area.width > 200 && area.height > 300, c + "content size " + area.size);
                    var boxes = new Rect[count];
                    for (int i = 0; i < count; i++)
                    {
                        var node = nodes.Single(n => n.Skill == skills[i]);
                        var rect = (RectTransform)node.transform;
                        Check(rect.anchorMin == tree.anchors[i] && rect.anchorMax == tree.anchors[i] && rect.anchoredPosition == Vector2.zero, c + "position of " + skills[i].displayName);
                        var label = rect.Find("Label") as RectTransform;
                        Rect frame = Bounds(rect), text = Bounds(label);
                        boxes[i] = Rect.MinMaxRect(Mathf.Min(frame.xMin, text.xMin), Mathf.Min(frame.yMin, text.yMin),
                            Mathf.Max(frame.xMax, text.xMax), Mathf.Max(frame.yMax, text.yMax));
                        Check(area.Contains(boxes[i].min) && area.Contains(boxes[i].max), c + skills[i].displayName + " (with label) inside content");
                    }
                    for (int i = 0; i < count; i++)
                        for (int j = i + 1; j < count; j++)
                            Check(!boxes[i].Overlaps(boxes[j]), c + skills[i].displayName + " overlaps " + skills[j].displayName);

                }
            }
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    private static UISkillData[] LoadPaths(string[] paths) =>
        paths.Select(p => AssetDatabase.LoadAssetAtPath<UISkillData>("Assets/Data/Skills/" + p + ".asset")).ToArray();

    // 네 직업: GUID 보존, 14개(구매 13개)·비용 34, 조건(선행·하나 이상·트리 투자·변형 하나만), 자연 SP 26으로 가는 대표 경로
    private static void CheckExpandedTrees()
    {
        foreach (var path in PreservedGuids)
            Check(AssetDatabase.AssetPathToGUID("Assets/Data/Skills/" + path.Key + ".asset") == path.Value, "GUID preserved: " + path.Key);

        var scene = EditorSceneManager.NewPreviewScene();
        var root = new GameObject("Expanded tree validation");
        root.SetActive(false);
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
        try
        {
            foreach (var tree in Expanded.Where(t => t.skillClass != SkillClass.Warrior))
            {
                var s = LoadPaths(tree.paths);
                string c = tree.skillClass + ": ";
                Check(s.All(x => x != null && x.skillClass == tree.skillClass && x.requiredLevel == 1), c + "14 skills, own class, no level gate");
                Check(s[1].replaces == s[0] && s[2].replaces == s[0], c + "two variants replace the root");
                Check(s.Sum(x => x.skillPointCost) - s[2].skillPointCost == 34, c + "purchasable total 34");
                Check(s[11].prerequisites.Length == 1 && s[13].prerequisites.Length == 1, c + "ultimates have one parent (V links)");

                var go = new GameObject("Player");
                go.transform.SetParent(root.transform);
                var progression = go.AddComponent<PlayerProgression>();
                Set(progression, "level", 25);
                Set(progression, "skillPoints", 26);
                var owner = go.AddComponent<PlayerSkills>();
                var data = new SerializedObject(owner);
                data.FindProperty("progression").objectReferenceValue = progression;
                data.ApplyModifiedPropertiesWithoutUndo();

                void Learn(UISkillData skill) => Check(owner.TryLearn(skill), c + "learn " + skill.displayName + " at " + owner.TreePoints(tree.skillClass) + " SP");
                bool Blocked(UISkillData skill) => !owner.CanLearn(skill, out _);

                Check(Blocked(s[3]), c + "entry needs the root");
                Learn(s[0]);
                Check(Blocked(s[1]), c + "variant needs 3 SP in the tree");
                Learn(s[3]);                                   // 3
                Check(Blocked(s[6]) && Blocked(s[12]), c + "upper and utility need 6 SP");
                Learn(s[4]);                                   // 5
                Learn(s[7]);                                   // 7: P2 after one entry
                Learn(s[6]);                                   // 10: upper
                Check(Blocked(s[11]), c + "ultimate needs its specialty");
                Learn(s[9]);                                   // 13: specialty
                Learn(s[11]);                                  // 17: ultimate
                Learn(s[1]);                                   // 20: variant
                Check(owner.CanLearn(s[2], out string reason) == false && reason.Contains(s[1].displayName), c + "other variant is excluded");
                Check(owner.ReplacementFor(s[0]) == s[1], c + "variant replaces the root for use");
                Learn(s[12]);                                  // 22: utility
                Learn(s[5]);                                   // 24
                Check(progression.SkillPoints == 2 && owner.TreePoints(tree.skillClass) == 24, c + "pure route spends 24 of 26 SP");
                Check(Blocked(s[8]), c + "second upper needs 3 SP (only 2 left)");
            }
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
            EditorSceneManager.ClosePreviewScene(scene);
        }
    }

    // 같은 기준(프리팹 루트)의 좌표로 사각형을 구한다
    private static Rect Bounds(RectTransform rect)
    {
        var corners = new Vector3[4];
        rect.GetWorldCorners(corners);
        return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
    }
}


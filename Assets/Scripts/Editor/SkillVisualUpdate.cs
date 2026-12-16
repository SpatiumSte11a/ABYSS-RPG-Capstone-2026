using System;
using System.IO;
using System.Linq;
using Abyss.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// 이번 스킬 그림·상태 표시를 프리팹에 연결하는 일회성 도구. 게임 실행 중에는 사용하지 않는다.
public static class SkillVisualUpdate
{
    private const string Icons = "Assets/Art/AbyssDungeon/Skills_Icons(32x32)/";
    private const string Hud = "Assets/Prefabs/AbyssHUD.prefab";
    private const string Bar = "Assets/Prefabs/UnitHealthBar.prefab";

    public static void Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play Mode first.");
        var stage = PrefabStageUtility.GetCurrentPrefabStage();
        if (stage != null && (stage.assetPath == Hud || stage.assetPath == Bar))
            throw new InvalidOperationException("Close the open HUD / health bar prefab before applying.");
        ApplyIcons("Archer", ArcherRogueSkillSetup.ArcherRoles);

        var ricochet = Skill("Archer/StormVolley");
        Undo.RecordObject(ricochet, "Replace Storm Volley with Ricochet Shot");
        ricochet.displayName = "Ricochet Shot";
        ricochet.description = "Bounce an arrow between enemies.";
        ricochet.weaponSkill.shape = WeaponSkillShape.Chain;
        ricochet.weaponSkill.chainTargets = 4;
        ricochet.weaponSkill.chainJumpRange = 2;
        ricochet.weaponSkill.fanPierces = false;
        EditorUtility.SetDirty(ricochet);
        AssetDatabase.SaveAssetIfDirty(ricochet);
        UpdateNodes();
        UpdateStatusBar();
        Debug.Log("SKILL_VISUAL_UPDATE_DONE: Ricochet Shot, skill icons, root / poison / mark / exposed badges.");
    }

    private static UISkillData Skill(string role) => AssetDatabase.LoadAssetAtPath<UISkillData>("Assets/Data/Skills/" + role + ".asset");

    private static void ApplyIcons(string skillClass, string[] roles)
    {
        string folder = Icons + skillClass + "Tree";
        if (!AssetDatabase.IsValidFolder(folder)) return;
        foreach (string role in roles)
        {
            string path = folder + "/" + Path.GetFileName(role) + ".png";
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("Missing generated icon " + path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 32;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.alphaIsTransparency = true;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.SaveAndReimport();
            UISkillData skill = Skill(role);
            Undo.RecordObject(skill, "Skill icon");
            skill.icon = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            EditorUtility.SetDirty(skill);
            AssetDatabase.SaveAssetIfDirty(skill);
        }
    }

    private static void UpdateNodes()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(Hud);
        try
        {
            foreach (SkillNodeView node in root.GetComponentsInChildren<SkillNodeView>(true))
            {
                UISkillData skill = node.Skill;
                if (skill == null || (skill.skillClass != SkillClass.Archer && skill.skillClass != SkillClass.Rogue)) continue;
                var data = new SerializedObject(node);
                if (data.FindProperty("icon").objectReferenceValue is UnityEngine.UI.Image image)
                {
                    image.sprite = skill.icon;
                    image.enabled = skill.icon != null;
                }
                if (data.FindProperty("label").objectReferenceValue is UnityEngine.UI.Text text)
                    text.text = skill.displayName + (skill.IsActive ? "" : "\n<size=9>PASSIVE</size>");
                node.gameObject.name = "Node " + skill.displayName;
            }
            PrefabUtility.SaveAsPrefabAsset(root, Hud);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    private static void UpdateStatusBar()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(Bar);
        try
        {
            UnitStatusView view = root.GetComponent<HealthBarView>().Status;
            var data = new SerializedObject(view);
            var burn = data.FindProperty("burnIcon").objectReferenceValue as GameObject;
            var frozen = data.FindProperty("frozenIcon").objectReferenceValue as GameObject;
            if (burn == null || frozen == null) throw new InvalidOperationException("Original status slots are missing.");
            // 기존 화상·동결은 투명 여백이 있는 32px 그림이므로 크기를 유지한다.
            var roles = new[] { "Archer/PinningShot", "Rogue/PoisonCoating", "Archer/MarkTarget", "Rogue/PoisonBlade" };
            var names = new[] { "Root", "Poison", "Mark", "Exposed" };
            var list = data.FindProperty("badges");
            list.arraySize = roles.Length;
            for (int i = 0; i < roles.Length; i++)
            {
                Transform existing = view.transform.Find(names[i]);
                var icon = existing != null ? existing.gameObject : UnityEngine.Object.Instantiate(burn, view.transform);
                icon.name = names[i];
                Style(icon);
                icon.GetComponent<UnityEngine.UI.Image>().sprite = Skill(roles[i]).icon;
                var badge = list.GetArrayElementAtIndex(i);
                badge.FindPropertyRelative("status").enumValueIndex = i;
                badge.FindPropertyRelative("icon").objectReferenceValue = icon;
                badge.FindPropertyRelative("turns").objectReferenceValue = icon.GetComponentInChildren<UnityEngine.UI.Text>(true);
            }
            data.FindProperty("spacing").floatValue = 18;
            data.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root, Bar);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    private static void Style(GameObject icon)
    {
        var image = icon.GetComponent<UnityEngine.UI.Image>();
        image.raycastTarget = false;
        image.preserveAspect = true;
        image.color = Color.white;
        image.rectTransform.sizeDelta = new Vector2(16, 16);
        image.rectTransform.anchoredPosition = new Vector2(0, 10);
        var text = icon.GetComponentInChildren<UnityEngine.UI.Text>(true);
        if (text != null)
        {
            text.fontSize = 8;
            text.raycastTarget = false;
            text.rectTransform.anchoredPosition = new Vector2(6, -5);
            text.rectTransform.sizeDelta = new Vector2(12, 12);
            text.text = "";
        }
        icon.SetActive(false);
    }
}

using System;
using System.Linq;
using Abyss.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public static class AdrenalineDisplaySetup
{
    public static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new Exception("Stop Play Mode first.");
        const string path = "Assets/Prefabs/AbyssHUD.prefab";
        var root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            var hud = root.GetComponentInChildren<AbyssHUD>(true);
            var bridge = root.GetComponentInChildren<UnitStatsUIBridge>(true);
            var view = hud.GetComponent<PlayerBuffDisplay>();
            if (view == null) view = hud.gameObject.AddComponent<PlayerBuffDisplay>();
            var resources = hud.hpFill.transform.parent.parent;
            var row = resources.Find("Adrenaline Indicator") as RectTransform;
            if (row == null)
            {
                row = new GameObject("Adrenaline Indicator", typeof(RectTransform)).GetComponent<RectTransform>();
                row.SetParent(resources, false);
                row.anchorMin = row.anchorMax = new Vector2(0, 1);
                row.pivot = new Vector2(0, 0);
                row.anchoredPosition = new Vector2(6, 6);
                row.sizeDelta = new Vector2(344, 24);
                var icon = new GameObject("Health Buff Icon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                icon.transform.SetParent(row, false);
                icon.rectTransform.anchorMin = icon.rectTransform.anchorMax = new Vector2(0, .5f);
                icon.rectTransform.pivot = new Vector2(0, .5f);
                icon.rectTransform.anchoredPosition = Vector2.zero; icon.rectTransform.sizeDelta = new Vector2(24,24);
                icon.sprite = AssetDatabase.LoadAllAssetsAtPath("Assets/Art/AbyssDungeon/UI/Icons/Buff_Debuff_Icons/HP.png").OfType<Sprite>().OrderBy(s=>s.rect.x).First();
                icon.preserveAspect = true; icon.raycastTarget = false;
                var label = new GameObject("Remaining Turns", typeof(RectTransform), typeof(Text), typeof(Shadow)).GetComponent<Text>();
                label.transform.SetParent(row, false);
                label.rectTransform.anchorMin = Vector2.zero; label.rectTransform.anchorMax = Vector2.one;
                label.rectTransform.offsetMin = new Vector2(30,0); label.rectTransform.offsetMax = Vector2.zero;
                label.font = hud.hpText.font; label.fontSize = 12;
                label.alignment = TextAnchor.MiddleLeft; label.color = new Color(.86f,.67f,.56f);
                label.raycastTarget = false; label.horizontalOverflow = HorizontalWrapMode.Overflow;
                label.GetComponent<Shadow>().effectColor = new Color(0,0,0,.9f);
                label.GetComponent<Shadow>().effectDistance = new Vector2(1,-1);
            }
            var data = new SerializedObject(view);
            data.FindProperty("statsBridge").objectReferenceValue = bridge;
            data.FindProperty("adrenalineRow").objectReferenceValue = row.gameObject;
            data.FindProperty("adrenalineText").objectReferenceValue = row.GetComponentInChildren<Text>(true);
            data.ApplyModifiedPropertiesWithoutUndo();
            row.gameObject.SetActive(false);
            PrefabUtility.SaveAsPrefabAsset(root,path);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        // Only add display frames; do not reset any combat or learning settings.
        var skill = AssetDatabase.LoadAssetAtPath<UISkillData>("Assets/Data/Skills/Warrior/GuardingSlash.asset");
        skill.weaponSkill.buffFrames = AssetDatabase.LoadAllAssetsAtPath("Assets/Art/AbyssDungeon/Interactions/Buffs_Debuffs_Animations(32x32)/Hp_Up.png").OfType<Sprite>().OrderBy(s=>s.rect.x).ToArray();
        if (skill.weaponSkill.buffFrames.Length == 0) throw new Exception("Native HP-up frames missing.");
        EditorUtility.SetDirty(skill); AssetDatabase.SaveAssetIfDirty(skill);
        Debug.Log("ADRENALINE_DISPLAY_APPLIED: native HP-up animation and HUD turns.");
    }
}

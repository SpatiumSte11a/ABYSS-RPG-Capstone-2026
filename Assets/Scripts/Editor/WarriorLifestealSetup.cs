using System;
using System.Linq;
using Abyss.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public static class WarriorLifestealSetup
{
    private const string SkillPath="Assets/Data/Skills/Warrior/Bloodthirst.asset";
    private const string IconPath="Assets/Art/AbyssDungeon/Skills_Icons(32x32)/WarriorRework/WarriorBloodthirstIcon.png";
    public static void Apply()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)throw new Exception("Stop Play Mode first.");
        AssetDatabase.ImportAsset(IconPath,ImportAssetOptions.ForceSynchronousImport);
        var importer=AssetImporter.GetAtPath(IconPath) as TextureImporter;if(importer==null)throw new Exception("Reviewed Claude icon missing.");
        importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Single;importer.spritePixelsPerUnit=32;importer.filterMode=FilterMode.Point;importer.mipmapEnabled=false;importer.alphaIsTransparency=true;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.SaveAndReimport();
        var skill=AssetDatabase.LoadAssetAtPath<UISkillData>(SkillPath);
        if(skill==null){skill=ScriptableObject.CreateInstance<UISkillData>();AssetDatabase.CreateAsset(skill,SkillPath);}
        skill.skillId="warrior.bloodthirst";skill.displayName="Bloodthirst";skill.description="Gain life steal from direct attacks for five turns.";
        skill.skillClass=SkillClass.Warrior;skill.kind=SkillKind.Active;skill.effect=SkillEffect.Lifesteal;
        skill.icon=AssetDatabase.LoadAssetAtPath<Sprite>(IconPath);skill.requiredLevel=1;skill.skillPointCost=2;skill.treePointsRequired=10;
        var training=AssetDatabase.LoadAssetAtPath<UISkillData>("Assets/Data/Skills/Warrior/BattleTraining.asset");
        skill.prerequisites=Array.Empty<UISkillData>();skill.anyPrerequisites=Array.Empty<UISkillData>();skill.replaces=null;
        skill.anyWeapon=false;skill.power=0;skill.range=0;skill.manaCost=10;skill.cooldownTurns=8;skill.previewOnly=false;skill.passive=SkillPassive.None;
        skill.weaponSkill=new WeaponSkillSettings{buffTurns=5,lifestealPercent=20,
            buffFrames=AssetDatabase.LoadAllAssetsAtPath("Assets/Art/AbyssDungeon/Interactions/Buffs_Debuffs_Animations(32x32)/Hp_Up.png").OfType<Sprite>().OrderBy(s=>s.rect.x).ToArray()};
        skill.previewEffect=AssetDatabase.LoadAssetAtPath<SkillEffectView>("Assets/Prefabs/Effects/Skills/HealPreview.prefab");skill.previewColor=new Color(.72f,.35f,.4f);
        EditorUtility.SetDirty(skill);AssetDatabase.SaveAssetIfDirty(skill);
        var catalog=AssetDatabase.LoadAssetAtPath<PlayerSaveCatalog>("Assets/GameData/PlayerSaveCatalog.asset");
        if(catalog==null)throw new Exception("Save catalog missing.");
        if(!catalog.TryGetId(skill,out _))
        {
            var entries=catalog.Entries.ToList();entries.Add(new PlayerSaveCatalog.Entry{id=AssetDatabase.AssetPathToGUID(SkillPath),asset=skill});
            catalog.SetEntries(entries.ToArray());EditorUtility.SetDirty(catalog);AssetDatabase.SaveAssetIfDirty(catalog);
        }
        const string hudPath="Assets/Prefabs/AbyssHUD.prefab";var root=PrefabUtility.LoadPrefabContents(hudPath);
        try
        {
            var window=root.GetComponentInChildren<SkillTreeWindow>(true);var data=new SerializedObject(window);var tabs=data.FindProperty("tabs");
            GameObject content=null;SkillTreeLines lines=null;
            for(int i=0;i<tabs.arraySize;i++){var tab=tabs.GetArrayElementAtIndex(i);if(tab.FindPropertyRelative("skillClass").enumValueIndex!=(int)SkillClass.Warrior)continue;content=tab.FindPropertyRelative("content").objectReferenceValue as GameObject;lines=tab.FindPropertyRelative("lines").objectReferenceValue as SkillTreeLines;}
            if(content==null||lines==null)throw new Exception("Warrior tab missing.");
            var node=content.GetComponentsInChildren<SkillNodeView>(true).FirstOrDefault(n=>n.Skill==skill||n.Skill!=null&&n.Skill.name=="DefensiveStance");
            if(node==null)throw new Exception("Original empty center node missing.");
            node.gameObject.SetActive(true);node.gameObject.name="Node Bloodthirst";var nodeData=new SerializedObject(node);nodeData.FindProperty("skill").objectReferenceValue=skill;
            if(nodeData.FindProperty("icon").objectReferenceValue is Image icon){icon.sprite=skill.icon;icon.rectTransform.sizeDelta=new Vector2(32,32);icon.preserveAspect=true;}
            if(nodeData.FindProperty("label").objectReferenceValue is Text label)label.text=skill.displayName;
            nodeData.ApplyModifiedPropertiesWithoutUndo();var rect=(RectTransform)node.transform;rect.anchorMin=rect.anchorMax=new Vector2(.5f,.14f);rect.anchoredPosition=Vector2.zero;
            AddNode(data.FindProperty("nodes"),node);data.ApplyModifiedPropertiesWithoutUndo();
            var lineData=new SerializedObject(lines);AddNode(lineData.FindProperty("nodes"),node);lineData.ApplyModifiedPropertiesWithoutUndo();
            var hud=root.GetComponentInChildren<AbyssHUD>(true);var display=hud.GetComponent<PlayerBuffDisplay>();if(display==null)throw new Exception("Buff display missing.");
            var resources=hud.hpFill.transform.parent.parent;var row=resources.Find("Lifesteal Indicator") as RectTransform;
            if(row==null)
            {
                row=new GameObject("Lifesteal Indicator",typeof(RectTransform)).GetComponent<RectTransform>();row.SetParent(resources,false);
                row.anchorMin=row.anchorMax=new Vector2(0,1);row.pivot=new Vector2(0,0);row.anchoredPosition=new Vector2(6,58);row.sizeDelta=new Vector2(344,24);
                var badge=new GameObject("Lifesteal Icon",typeof(RectTransform),typeof(Image)).GetComponent<Image>();badge.transform.SetParent(row,false);
                badge.rectTransform.anchorMin=badge.rectTransform.anchorMax=new Vector2(0,.5f);badge.rectTransform.pivot=new Vector2(0,.5f);badge.rectTransform.sizeDelta=new Vector2(24,24);badge.sprite=skill.icon;badge.preserveAspect=true;badge.raycastTarget=false;
                var text=new GameObject("Remaining Turns",typeof(RectTransform),typeof(Text),typeof(Shadow)).GetComponent<Text>();text.transform.SetParent(row,false);
                text.rectTransform.anchorMin=Vector2.zero;text.rectTransform.anchorMax=Vector2.one;text.rectTransform.offsetMin=new Vector2(30,0);text.rectTransform.offsetMax=Vector2.zero;
                text.font=hud.hpText.font;text.fontSize=12;text.alignment=TextAnchor.MiddleLeft;text.color=new Color(.8f,.52f,.57f);text.raycastTarget=false;text.horizontalOverflow=HorizontalWrapMode.Overflow;
                text.GetComponent<Shadow>().effectColor=new Color(0,0,0,.9f);text.GetComponent<Shadow>().effectDistance=new Vector2(1,-1);
            }
            var displayData=new SerializedObject(display);displayData.FindProperty("lifestealRow").objectReferenceValue=row.gameObject;displayData.FindProperty("lifestealText").objectReferenceValue=row.GetComponentInChildren<Text>(true);displayData.ApplyModifiedPropertiesWithoutUndo();row.gameObject.SetActive(false);
            PrefabUtility.SaveAsPrefabAsset(root,hudPath);
        }
        finally{PrefabUtility.UnloadPrefabContents(root);}
        Debug.Log("WARRIOR_LIFESTEAL_SETUP_PASS: Bloodthirst in bottom center, five turns, direct damage life steal, save catalog and HUD connected.");
    }
    private static void AddNode(SerializedProperty list,SkillNodeView node)
    {
        for(int i=0;i<list.arraySize;i++)if(list.GetArrayElementAtIndex(i).objectReferenceValue==node)return;
        int index=list.arraySize;list.arraySize++;list.GetArrayElementAtIndex(index).objectReferenceValue=node;
    }
}



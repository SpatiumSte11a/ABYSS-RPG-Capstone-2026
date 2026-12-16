using System;
using System.Linq;
using Abyss.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public static class MageBranchOrderSetup
{
    public static readonly string[] Roles={"ArcaneBolt","TwinBolt","FocusedBolt","Freeze","ArcaneMind","KindledEmbers","FlameBurst","SpellMastery","IceLance","Burn","FrostMastery","MeteorShower","Heal","FrostStorm"};
    private static UISkillData Load(string name)=>AssetDatabase.LoadAssetAtPath<UISkillData>("Assets/Data/Skills/Mage/"+name+".asset");
    [MenuItem("Abyss UI/Apply Mage Branch Order")]
    public static void Apply()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)throw new Exception("Stop Play Mode first.");
        var all=Roles.Select(Load).ToArray();if(all.Any(s=>s==null))throw new Exception("Mage skill missing.");
        foreach(int role in new[]{3,5,6,8,9,10,11,13})
        {
            var skill=all[role];skill.skillPointCost=ArcherRogueSkillSetup.Costs[role];skill.treePointsRequired=ArcherRogueSkillSetup.TreePoints[role];
            skill.prerequisites=role switch{3 or 5=>new[]{all[0]},6=>new[]{all[3]},8=>new[]{all[5]},9=>new[]{all[6]},10=>new[]{all[8]},11=>new[]{all[6]},13=>new[]{all[8]},_=>Array.Empty<UISkillData>()};
            skill.anyPrerequisites=Array.Empty<UISkillData>();EditorUtility.SetDirty(skill);AssetDatabase.SaveAssetIfDirty(skill);
        }
        // Central skills keep their effects, costs and position; either branch entrance still unlocks them.
        foreach(int role in new[]{7,12}){all[role].anyPrerequisites=new[]{all[3],all[5]};EditorUtility.SetDirty(all[role]);AssetDatabase.SaveAssetIfDirty(all[role]);}
        const string path="Assets/Prefabs/AbyssHUD.prefab";var root=PrefabUtility.LoadPrefabContents(path);
        try
        {
            var window=root.GetComponentInChildren<SkillTreeWindow>(true);var data=new SerializedObject(window);var tabs=data.FindProperty("tabs");GameObject content=null;SkillTreeLines lines=null;
            for(int i=0;i<tabs.arraySize;i++){var tab=tabs.GetArrayElementAtIndex(i);if(tab.FindPropertyRelative("skillClass").enumValueIndex!=(int)SkillClass.Mage)continue;content=tab.FindPropertyRelative("content").objectReferenceValue as GameObject;lines=tab.FindPropertyRelative("lines").objectReferenceValue as SkillTreeLines;}
            if(content==null||lines==null)throw new Exception("Mage tab missing.");
            var nodes=content.GetComponentsInChildren<SkillNodeView>(true);var ordered=all.Select(s=>nodes.Single(n=>n.Skill==s)).ToArray();
            for(int role=0;role<ordered.Length;role++)
            {
                var node=ordered[role];var rect=(RectTransform)node.transform;rect.anchorMin=rect.anchorMax=ArcherRogueSkillSetup.Anchors[role];rect.anchoredPosition=Vector2.zero;
                node.gameObject.name="Node "+all[role].displayName;var nodeData=new SerializedObject(node);
                if(nodeData.FindProperty("icon").objectReferenceValue is Image icon)icon.sprite=all[role].icon;
                if(nodeData.FindProperty("label").objectReferenceValue is Text label)label.text=all[role].displayName+(all[role].IsActive?"":"\n<size=9>PASSIVE</size>");
            }
            var lineData=new SerializedObject(lines);var list=lineData.FindProperty("nodes");list.arraySize=ordered.Length;for(int i=0;i<ordered.Length;i++)list.GetArrayElementAtIndex(i).objectReferenceValue=ordered[i];lineData.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root,path);
        }
        finally{PrefabUtility.UnloadPrefabContents(root);}
        Debug.Log("MAGE_ORDER_APPLIED: Frost Field -> Lightning Strike -> Fireball -> Meteor Fall / Mana Drain -> Ice Lance -> Arcane Pulse -> Frost Storm.");
    }
}

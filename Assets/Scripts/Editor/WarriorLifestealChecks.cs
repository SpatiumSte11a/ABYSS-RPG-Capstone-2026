using System;
using System.Linq;
using System.Reflection;
using Abyss.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

public static class WarriorLifestealChecks
{
    private const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic;
    private static void Link(UnityEngine.Object obj,string name,UnityEngine.Object value){var data=new SerializedObject(obj);data.FindProperty(name).objectReferenceValue=value;data.ApplyModifiedPropertiesWithoutUndo();}
    private static void HP(UnitStats stats,int value)=>typeof(UnitStats).GetProperty("CurrentHealth").SetValue(stats,value);
    public static void Run()
    {
        if(EditorApplication.isPlaying)throw new Exception("Exit Play Mode first.");
        int count=0;void Check(bool ok,string why){count++;if(!ok)throw new Exception("Bloodthirst: "+why);}
        var scene=EditorSceneManager.NewPreviewScene();var root=new GameObject("Bloodthirst checks");UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root,scene);
        var enemies=EnemyController.AllEnemies.ToArray();
        try
        {
            var p=new GameObject("Player");p.transform.SetParent(root.transform);var stats=p.AddComponent<UnitStats>();
            var data=new SerializedObject(stats);data.FindProperty("maxHealth").intValue=200;data.ApplyModifiedPropertiesWithoutUndo();typeof(UnitStats).GetMethod("Awake",Hidden).Invoke(stats,null);
            var player=p.AddComponent<PlayerController>();var owner=p.AddComponent<PlayerSkills>();Link(owner,"player",player);Link(owner,"stats",stats);
            var e=new GameObject("Enemy");e.SetActive(false);e.transform.SetParent(root.transform);var target=e.AddComponent<UnitStats>();
            data=new SerializedObject(target);data.FindProperty("maxHealth").intValue=10000;data.ApplyModifiedPropertiesWithoutUndo();typeof(UnitStats).GetMethod("Awake",Hidden).Invoke(target,null);e.AddComponent<EnemyController>();
            var skill=AssetDatabase.LoadAssetAtPath<UISkillData>("Assets/Data/Skills/Warrior/Bloodthirst.asset");
            Check(skill!=null&&skill.IsActive&&skill.effect==SkillEffect.Lifesteal&&PlayerSkills.IsConnected(skill),"active gameplay connected");
            Check(skill.weaponSkill.buffTurns==5&&skill.weaponSkill.lifestealPercent==20&&skill.manaCost==10&&skill.cooldownTurns==8,"configured duration, percent and costs");
            Check(skill.prerequisites.Length==0&&skill.anyPrerequisites.Length==0&&skill.treePointsRequired==10,"no prerequisite skills; tree investment retained");
            Check(skill.icon!=null&&skill.icon.texture.width==32&&skill.icon.texture.filterMode==FilterMode.Point,"Claude pixel icon imported");
            Check(!skill.anyWeapon&&!skill.HasTargetedGameplay,"warrior weapon rules and instant self buff");
            HP(stats,20);WarriorLifestealStatus.Apply(owner,skill);var buff=p.GetComponent<WarriorLifestealStatus>();
            Check(buff.TurnsLeft==5&&buff.Percent==20,"activation applies buff");
            int actual=target.ApplyCalculatedDamage(50);Check(WarriorLifestealStatus.OnDirectDamage(stats,target,actual)==10&&stats.CurrentHealth==30,"fifty actual damage heals ten");
            Check(WarriorLifestealStatus.OnDirectDamage(stats,target,0)==0&&stats.CurrentHealth==30,"miss or full block cannot heal");
            int before=stats.CurrentHealth;target.ApplyCalculatedDamage(50);Check(stats.CurrentHealth==before,"unreported ground or poison damage cannot heal");
            WarriorLifestealStatus.Apply(owner,skill);before=stats.CurrentHealth;
            for(int i=0;i<5;i++)WarriorLifestealStatus.OnDirectDamage(stats,target,target.ApplyCalculatedDamage(1));
            Check(stats.CurrentHealth==before+1,"small multi-hits accumulate fractional healing without minimum-one abuse");
            HP(stats,199);WarriorLifestealStatus.OnDirectDamage(stats,target,target.ApplyCalculatedDamage(50));Check(stats.CurrentHealth==200,"healing capped at maximum HP");
            WarriorLifestealStatus.OnDirectDamage(stats,target,target.ApplyCalculatedDamage(100));HP(stats,100);
            Check(WarriorLifestealStatus.OnDirectDamage(stats,target,target.ApplyCalculatedDamage(5))==1&&stats.CurrentHealth==101,"full-HP hits do not bank healing");
            WarriorLifestealStatus.Apply(owner,skill);Check(buff.Percent==20&&buff.TurnsLeft==5,"refresh replaces rather than stacks");
            buff.Tick();Check(buff.TurnsLeft==5,"casting action does not consume a turn");
            for(int i=4;i>=0;i--){buff.Tick();Check(buff.TurnsLeft==i,"duration decrements once per subsequent action");}
            before=stats.CurrentHealth;Check(WarriorLifestealStatus.OnDirectDamage(stats,target,50)==0&&stats.CurrentHealth==before&&buff.Percent==0,"expiry stops life steal");
            WarriorLifestealStatus.Apply(owner,skill);Check(WarriorLifestealStatus.OnDirectDamage(stats,stats,10)==0,"self damage never heals");
            HP(stats,0);Check(WarriorLifestealStatus.OnDirectDamage(stats,target,100)==0&&stats.CurrentHealth==0,"dead attacker cannot revive through delayed damage");HP(stats,100);
            var catalog=AssetDatabase.LoadAssetAtPath<PlayerSaveCatalog>("Assets/GameData/PlayerSaveCatalog.asset");
            Check(catalog.TryGetId(skill,out var id)&&catalog.TryGet<UISkillData>(id,out var restored)&&restored==skill,"save catalog round trip");
            var hud=PrefabUtility.LoadPrefabContents("Assets/Prefabs/AbyssHUD.prefab");
            try
            {
                var window=hud.GetComponentInChildren<SkillTreeWindow>(true);var all=window.GetComponentsInChildren<SkillNodeView>(true);var node=all.Single(n=>n.Skill==skill);var rect=(RectTransform)node.transform;
                Check(node.gameObject.activeSelf&&rect.anchorMin==new Vector2(.5f,.14f)&&rect.anchorMax==rect.anchorMin,"new skill occupies bottom center");
                Check(all.Count(n=>n.Skill!=null&&n.Skill.skillClass==SkillClass.Warrior&&n.gameObject.activeSelf)==14,"fourteen visible warrior skills");
                foreach(string name in new[]{"Earthsplitter","SteelWhirlwind"})
                {var ultimate=AssetDatabase.LoadAssetAtPath<UISkillData>("Assets/Data/Skills/Warrior/"+name+".asset");Check(ultimate.prerequisites.Length==1&&!ultimate.prerequisites.Any(p=>p.name=="BattleTraining"),"branch ultimate does not require Battle Training");}
                var display=hud.GetComponentInChildren<PlayerBuffDisplay>(true);var fields=new SerializedObject(display);var row=fields.FindProperty("lifestealRow").objectReferenceValue as GameObject;
                Check(row!=null&&!row.activeSelf&&row.GetComponentsInChildren<Graphic>(true).All(g=>!g.raycastTarget),"HUD hidden by default and click-through");
                WarriorLifestealStatus.Apply(owner,skill);display.Refresh(stats);Check(display.ShownLifestealTurns==5&&row.activeSelf,"HUD reads actual five-turn status");buff.Tick();buff.Tick();display.Refresh(stats);Check(display.ShownLifestealTurns==4,"HUD refreshes remaining turns");display.Refresh(null);Check(!row.activeSelf,"map unbind clears stale status");
            }
            finally{PrefabUtility.UnloadPrefabContents(hud);}
            string tooltip=SkillTooltipText.Build(skill,1,"",p);Check(tooltip.Contains("20%")&&tooltip.Contains("5 turns")&&tooltip.Contains("MP  10"),"tooltip matches actual settings");
            buff.enabled=false;before=stats.CurrentHealth;Check(WarriorLifestealStatus.OnDirectDamage(stats,target,50)==0&&stats.CurrentHealth==before,"disabled status clears healing");
            Debug.Log("WARRIOR_LIFESTEAL_CHECKS_PASS: "+count+" assertions.");
        }
        finally{EnemyController.AllEnemies.Clear();EnemyController.AllEnemies.AddRange(enemies);UnityEngine.Object.DestroyImmediate(root);EditorSceneManager.ClosePreviewScene(scene);}
    }
}


using System;
using System.Reflection;
using Abyss.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class VitalStabChecks
{
    public static void Run()
    {
        int count=0;void Check(bool ok,string why){count++;if(!ok)throw new Exception("Vital Stab: "+why);}
        var scene=EditorSceneManager.NewPreviewScene();
        var root=new GameObject("Vital Stab checks");root.SetActive(false);UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root,scene);
        var rng=UnityEngine.Random.state;var flags=BindingFlags.Instance|BindingFlags.NonPublic;
        try
        {
            UnitStats Unit(string name,int attack,int defense)
            {
                var go=new GameObject(name);go.transform.SetParent(root.transform);
                var stats=go.AddComponent<UnitStats>();typeof(UnitStats).GetField("attack",flags).SetValue(stats,attack);typeof(UnitStats).GetField("defense",flags).SetValue(stats,defense);
                typeof(UnitStats).GetMethod("Awake",flags).Invoke(stats,null);return stats;
            }
            var attacker=Unit("Attacker",100,0);var defender=Unit("Defender",10,100);
            var skill=AssetDatabase.LoadAssetAtPath<UISkillData>("Assets/Data/Skills/Rogue/Ambush.asset");
            Check(skill.weaponSkill.guaranteedCritical&&!skill.weaponSkill.guaranteedHit&&skill.weaponSkill.armorIgnorePercent==0,"Asset critical only, no armor bypass or guaranteed hit");
            int hits=0;
            for(int i=0;i<100;i++)
            {
                var hit=WeaponSkillDamage.Resolve(skill,attacker,defender);
                if(!hit.hit)continue;
                hits++;Check(hit.critical,"Every landed Vital Stab is critical");
                Check(hit.damage==124,"AGI scaling and 1.5x critical, armor100 still halves damage");
            }
            Check(hits>50,"Enough landed hits");
            Check(!CombatSystem.ResolveAttack(attacker,defender,1,-1000,0,1,false,true).hit,"Forced critical cannot bypass miss");
            var live=new GameObject("Dodge fixture");UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(live,scene);
            try
            {
                var target=live.AddComponent<UnitStats>();typeof(UnitStats).GetMethod("Awake",flags).Invoke(target,null);RogueEvasionStatus.Apply(target,100,3);
                var dodge=CombatSystem.ResolveAttack(attacker,target,1,20,0,1,false,true);
                Check(dodge.dodged&&!dodge.hit&&!dodge.critical,"Forced critical cannot bypass dodge");
            }finally{UnityEngine.Object.DestroyImmediate(live);}
            Check(CombatSystem.ResolveAttack(attacker,defender,1,-1000,0,1,true,true).hit,"Existing guaranteed-hit option still works independently");
            Check(SkillTooltipText.Build(skill,1,null).Contains("Critical  guaranteed on hit")&&!SkillTooltipText.Build(skill,1,null).Contains("Armor ignored"),"Tooltip matches critical without armor bypass");
        }
        finally{UnityEngine.Object.DestroyImmediate(root);EditorSceneManager.ClosePreviewScene(scene);UnityEngine.Random.state=rng;}
        Debug.Log("VITAL_STAB_CHECKS_PASS: "+count);
    }
}

using System;
using System.Linq;
using System.Reflection;
using Abyss.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

public static class AdrenalineDisplayChecks
{
    public static void Run()
    {
        int count = 0;
        void Check(bool value,string reason) { count++; if (!value) throw new Exception("Adrenaline display: " + reason); }
        var scene = EditorSceneManager.NewPreviewScene();
        var ownerObject = new GameObject("Adrenaline display test player");
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(ownerObject,scene);
        var row = new GameObject("Test indicator",typeof(RectTransform));
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(row,scene);
        var label = new GameObject("Label",typeof(RectTransform),typeof(Text)).GetComponent<Text>(); label.transform.SetParent(row.transform);
        var view = ownerObject.AddComponent<PlayerBuffDisplay>();
        try
        {
            var stats = ownerObject.AddComponent<UnitStats>();
            typeof(UnitStats).GetMethod("Awake",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(stats,null);
            var owner = ownerObject.AddComponent<PlayerSkills>();
            var ownerData = new SerializedObject(owner);ownerData.FindProperty("stats").objectReferenceValue=stats;ownerData.ApplyModifiedPropertiesWithoutUndo();
            var data = new SerializedObject(view);
            data.FindProperty("adrenalineRow").objectReferenceValue=row;
            data.FindProperty("adrenalineText").objectReferenceValue=label;data.ApplyModifiedPropertiesWithoutUndo();
            view.Refresh(stats);Check(!row.activeSelf && label.text=="", "inactive buff is hidden");
            var skill = AssetDatabase.LoadAssetAtPath<UISkillData>("Assets/Data/Skills/Warrior/GuardingSlash.asset");
            Check(skill.weaponSkill.buffFrames.Length>1 && skill.weaponSkill.buffFrames.All(s=>s!=null),"native health-up frames configured");
            int originalHealth=stats.MaxHealth;
            WarriorBuffStatus.Apply(owner,skill);
            var buff = ownerObject.GetComponent<WarriorBuffStatus>();
            view.Refresh(stats);Check(row.activeSelf && view.ShownTurns==5 && label.text.Contains("HP +30% / MP 0"),"five-turn active benefit display");
            var tick=typeof(WarriorBuffStatus).GetMethod("CountDown",BindingFlags.Instance|BindingFlags.NonPublic);
            tick.Invoke(buff,null);view.Refresh(stats);Check(view.ShownTurns==5,"casting action does not consume a displayed turn");
            tick.Invoke(buff,null);view.Refresh(stats);Check(view.ShownTurns==4 && label.text.Contains("4T"),"display reads actual remaining turns");
            WarriorBuffStatus.Apply(owner,skill);view.Refresh(stats);Check(view.ShownTurns==5 && stats.MaxHealth==Mathf.RoundToInt(originalHealth*1.3f),"refresh does not stack health or display a duplicate");
            tick.Invoke(buff,null);for(int i=0;i<5;i++)tick.Invoke(buff,null);
            view.Refresh(stats);Check(!row.activeSelf && label.text=="" && stats.MaxHealth==originalHealth,"expiry removes display and health bonus together");
            WarriorBuffStatus.Apply(owner,skill);view.Refresh(stats);view.Refresh(null);Check(!row.activeSelf,"unbound/map-change HUD hides old player buff");
            typeof(UnitStats).GetProperty("CurrentHealth").SetValue(stats,0);view.Refresh(stats);Check(!row.activeSelf,"death hides active buff indicator");
            var hud=PrefabUtility.LoadPrefabContents("Assets/Prefabs/AbyssHUD.prefab");
            try
            {
                var configured=hud.GetComponentInChildren<PlayerBuffDisplay>(true);Check(configured!=null,"HUD prefab contains display component");
                var setup=new SerializedObject(configured);var indicator=setup.FindProperty("adrenalineRow").objectReferenceValue as GameObject;
                Check(indicator!=null && !indicator.activeSelf && indicator.transform.parent.name=="Player Resources","indicator is hidden by default under existing resource UI layer");
                Check(setup.FindProperty("statsBridge").objectReferenceValue!=null && setup.FindProperty("adrenalineText").objectReferenceValue!=null,"display references are connected");
                Check(indicator.GetComponentsInChildren<Graphic>(true).All(g=>!g.raycastTarget),"indicator never blocks mouse input");
            }
            finally {PrefabUtility.UnloadPrefabContents(hud);}
            Debug.Log("ADRENALINE_DISPLAY_CHECKS_PASS: "+count+" assertions.");
        }
        finally {UnityEngine.Object.DestroyImmediate(row);UnityEngine.Object.DestroyImmediate(ownerObject);EditorSceneManager.ClosePreviewScene(scene);}
    }
}

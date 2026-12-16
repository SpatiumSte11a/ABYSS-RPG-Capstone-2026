using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class FireballSpreadChecks
{
    public static void Run()
    {
        int checks=0;
        void Check(bool value,string why){checks++;if(!value)throw new Exception("Fireball spread: "+why);}
        var center=Vector3Int.zero;
        var rng=UnityEngine.Random.state;
        Func<Vector3Int,bool> valid=c=>c!=Vector3Int.right;
        var plan=new FireballImpactPlan(center,1,30000,60,valid,92831);
        float ratio=(float)plan.Cells.Count(c=>c==center)/plan.Cells.Count;
        Check(Mathf.Abs(ratio-.6f)<.01f,"60% fixed center distribution");
        Check(plan.Cells.All(valid),"No impacts on blocked tiles");
        Check(plan.Cells.SequenceEqual(new FireballImpactPlan(center,1,30000,60,valid,92831).Cells),"One deterministic plan for visuals and damage");
        Check(new FireballImpactPlan(center,1,200,100,valid,4).Cells.All(c=>c==center),"100% center setting");
        Check(new FireballImpactPlan(center,1,200,0,valid,4).Cells.All(c=>c!=center),"0% center setting");
        Check(new FireballImpactPlan(center,1,5,0,c=>c==center,4).Cells.All(c=>c==center),"No valid neighbors fall back to center");
        Check(UnityEngine.Random.state.Equals(rng),"Planning does not consume combat random state");
        var settings=AssetDatabase.LoadAssetAtPath<FireballSettings>("Assets/GameData/Balance/FireballSettings.asset");
        Check(settings!=null && Mathf.Approximately(settings.centerHitChancePercent,60),"Actual Fireball config60%");
        Check(settings!=null && settings.missileCount==5,"Still five missiles");
        Debug.Log("FIREBALL_SPREAD_CHECKS_PASS: "+checks+", observed center ratio="+ratio);
    }
}

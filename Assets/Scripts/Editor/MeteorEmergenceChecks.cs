using System;
using System.Reflection;
using UnityEngine;
using UnityEditor;

public static class MeteorEmergenceChecks
{
    static void Check(bool ok, string message) { if (!ok) throw new Exception(message); }
    public static void Run()
    {
        Check(!EditorApplication.isPlaying, "Edit mode required");
        var root=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Effects/Skills/MeteorMissile.prefab");
        var view=root.GetComponent<MeteorFlightView>();
        Check(view!=null && Mathf.Approximately(view.Duration(.9f),1.15f), "Emergence duration");
        var so=new SerializedObject(view);
        var source=root.GetComponent<SpriteRenderer>().sprite;
        Check(so.FindProperty("visual").objectReferenceValue==root.GetComponent<SpriteRenderer>(), "Renderer binding");
        Check(so.FindProperty("frontPaddingPixels").floatValue==4.5f, "Head edge padding");
        var make=typeof(MeteorFlightView).GetMethod("MakeSlice",BindingFlags.Static|BindingFlags.NonPublic);
        foreach(int width in new[]{1,12,64}) {
            var slice=(Sprite)make.Invoke(null,new object[]{source,width});
            try {
                Check(slice.rect.width==width && slice.rect.xMax==source.rect.xMax, "Crop anchors front edge");
                Check(slice.pivot.x==width && slice.pivot.y==source.rect.height/2, "Crop pivot");
                Check(slice.pixelsPerUnit==source.pixelsPerUnit, "Native pixel scale");
            } finally { UnityEngine.Object.DestroyImmediate(slice); }
        }
        Check(root.GetComponent<SpriteRenderer>().sprite==source, "Original sprite preserved");
        var progress=typeof(MeteorFlightView).GetMethod("FallProgress",BindingFlags.Instance|BindingFlags.NonPublic);
        float previous=0,previousStep=0;
        for(int i=1;i<=4;i++) {
            float p=(float)progress.Invoke(view,new object[]{i*.25f});
            Check(p-previous>previousStep, "Flight accelerates");
            previousStep=p-previous;previous=p;
        }
        Check(Mathf.Approximately(previous,1), "Flight reaches target");
        Debug.Log("Meteor emergence checks passed: crop geometry, renderer, duration, acceleration.");
    }
}

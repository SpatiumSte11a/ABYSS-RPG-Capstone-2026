using System;
using System.Linq;
using Abyss.UI;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

public static class WarriorHitVfxSetup
{
    private const string Art="Assets/Art/AbyssDungeon/Effects/Skills/WarriorRework/";
    public static void Apply()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)throw new Exception("Stop Play Mode first.");
        Sprite[] execution=Slice("WarriorExecutionBuried",128,16,new Vector2(.5f,28f/128f));
        const string folder="Assets/Prefabs/Effects/Skills/Weapon/";
        const string quickPath=folder+"WarriorQuickSlashSwingPolishedFX.prefab";
        const string executionPath=folder+"WarriorExecutionJudgmentClaudeFX.prefab";
        var executionRoot=PrefabUtility.LoadPrefabContents(executionPath);
        try{Configure(executionRoot,execution,16,false,false);PrefabUtility.SaveAsPrefabAsset(executionRoot,executionPath);}
        finally{PrefabUtility.UnloadPrefabContents(executionRoot);}
        var skill=AssetDatabase.LoadAssetAtPath<UISkillData>("Assets/Data/Skills/Warrior/QuickSlash.asset");
        skill.weaponSkill.swingEffect=AssetDatabase.LoadAssetAtPath<SkillEffectView>(quickPath);skill.weaponSkill.tint=new Color(1f,.92f,.8f);EditorUtility.SetDirty(skill);AssetDatabase.SaveAssetIfDirty(skill);
        Debug.Log("WARRIOR_HIT_VFX_APPLIED: Quick Slash one continuous spiral sweep across three cells; Execution painted ground burial and hold. No damage or impact timing changes.");
    }
    private static void Configure(GameObject root,Sprite[] sprites,float fps,bool align,bool embed)
    {
        var view=root.GetComponent<SkillEffectView>();var data=new SerializedObject(view);var frames=data.FindProperty("frames");frames.arraySize=sprites.Length;
        for(int i=0;i<sprites.Length;i++)frames.GetArrayElementAtIndex(i).objectReferenceValue=sprites[i];
        data.FindProperty("framesPerSecond").floatValue=fps;data.FindProperty("useElapsedTime").boolValue=true;
        data.FindProperty("alignToDirection").boolValue=align;data.FindProperty("embedBladeInGround").boolValue=embed;
        data.FindProperty("projectile").boolValue=false;data.FindProperty("directedProjectile").boolValue=false;
        data.FindProperty("keepOverheadArc").boolValue=false;
        foreach(string name in new[]{"swingRight","swingLeft","swingUp","swingDown"})data.FindProperty(name).arraySize=0;
        data.ApplyModifiedPropertiesWithoutUndo();var renderer=root.GetComponentInChildren<SpriteRenderer>();renderer.sprite=sprites[0];renderer.flipX=renderer.flipY=false;
    }
    private static Sprite[] Slice(string name,int size,int count,Vector2 pivot)
    {
        string path=Art+name+".png";AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
        var importer=AssetImporter.GetAtPath(path) as TextureImporter;if(importer==null)throw new Exception("Reviewed Claude artwork missing: "+path);
        importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Multiple;importer.spritePixelsPerUnit=32;
        importer.filterMode=FilterMode.Point;importer.mipmapEnabled=false;importer.alphaIsTransparency=true;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.SaveAndReimport();
        var factory=new SpriteDataProviderFactories();factory.Init();var provider=factory.GetSpriteEditorDataProviderFromObject(importer);
        if(provider==null)throw new Exception("Sprite provider missing.");provider.InitSpriteEditorDataProvider();var capability=provider.GetDataProvider<ISpriteFrameEditCapability>();
        if(capability==null||!capability.GetEditCapability().HasCapability(EEditCapability.CreateAndDeleteSprite)||!capability.GetEditCapability().HasCapability(EEditCapability.EditPivot))throw new Exception("Sprite editing capability unavailable.");
        var old=provider.GetSpriteRects();var rects=new SpriteRect[count];
        for(int i=0;i<count;i++){string frame=name+"_"+i.ToString("00");var existing=old.FirstOrDefault(r=>r.name==frame);rects[i]=new SpriteRect{name=frame,rect=new Rect(i*size,0,size,size),alignment=SpriteAlignment.Custom,pivot=pivot,spriteID=existing!=null?existing.spriteID:UnityEngine.GUID.Generate()};}
        provider.SetSpriteRects(rects);var ids=provider.GetDataProvider<ISpriteNameFileIdDataProvider>();if(ids==null)throw new Exception("Sprite ID provider missing.");ids.SetNameFileIdPairs(rects.Select(r=>new SpriteNameFileIdPair(r.name,r.spriteID)));provider.Apply();importer.SaveAndReimport();
        return AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().OrderBy(s=>s.rect.x).ToArray();
    }
}

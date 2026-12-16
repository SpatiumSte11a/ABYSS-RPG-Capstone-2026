using System;
using System.Linq;
using Abyss.UI;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

public static class QuickSlashNativeSetup
{
    public static void Apply()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)throw new Exception("Stop Play Mode first.");
        const string path="Assets/Art/AbyssDungeon/Effects/Skills/WarriorRework/WarriorQuickSpiral.png";
        AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);var importer=AssetImporter.GetAtPath(path) as TextureImporter;
        if(importer==null)throw new Exception("Reviewed Claude spiral missing.");
        importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Multiple;importer.spritePixelsPerUnit=32;importer.filterMode=FilterMode.Point;importer.mipmapEnabled=false;importer.alphaIsTransparency=true;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.SaveAndReimport();
        var factory=new SpriteDataProviderFactories();factory.Init();var provider=factory.GetSpriteEditorDataProviderFromObject(importer);
        if(provider==null)throw new Exception("Sprite data provider missing.");provider.InitSpriteEditorDataProvider();var capability=provider.GetDataProvider<ISpriteFrameEditCapability>();
        if(capability==null||!capability.GetEditCapability().HasCapability(EEditCapability.CreateAndDeleteSprite)||!capability.GetEditCapability().HasCapability(EEditCapability.EditPivot))throw new Exception("Sprite editing capability unavailable.");
        var old=provider.GetSpriteRects();var rects=new SpriteRect[12];
        for(int i=0;i<12;i++){string name="WarriorQuickSpiral_"+i.ToString("00");var prior=old.FirstOrDefault(r=>r.name==name);rects[i]=new SpriteRect{name=name,rect=new Rect(i*128,0,128,128),alignment=SpriteAlignment.Custom,pivot=new Vector2(.25f,.5f),spriteID=prior!=null?prior.spriteID:UnityEngine.GUID.Generate()};}
        provider.SetSpriteRects(rects);var ids=provider.GetDataProvider<ISpriteNameFileIdDataProvider>();if(ids==null)throw new Exception("Sprite ID provider missing.");ids.SetNameFileIdPairs(rects.Select(r=>new SpriteNameFileIdPair(r.name,r.spriteID)));provider.Apply();importer.SaveAndReimport();
        var sprites=AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().OrderBy(s=>s.rect.x).ToArray();
        const string target="Assets/Prefabs/Effects/Skills/Weapon/WarriorQuickSpiralNativeFX.prefab";
        var root=PrefabUtility.LoadPrefabContents("Assets/Prefabs/Effects/Skills/Weapon/WarriorQuickSlashSwingPolishedFX.prefab");
        try
        {
            root.name="WarriorQuickSpiralNativeFX";root.transform.localScale=Vector3.one;root.transform.rotation=Quaternion.identity;
            var fit=root.GetComponent<QuickSlashSweepVfx>();if(fit!=null)UnityEngine.Object.DestroyImmediate(fit);
            var data=new SerializedObject(root.GetComponent<SkillEffectView>());var frames=data.FindProperty("frames");frames.arraySize=12;
            for(int i=0;i<12;i++)frames.GetArrayElementAtIndex(i).objectReferenceValue=sprites[i];
            data.FindProperty("framesPerSecond").floatValue=48;data.FindProperty("alignToDirection").boolValue=true;data.FindProperty("keepOverheadArc").boolValue=false;data.FindProperty("embedBladeInGround").boolValue=false;
            data.FindProperty("useElapsedTime").boolValue=true;data.FindProperty("projectile").boolValue=false;data.FindProperty("directedProjectile").boolValue=false;
            foreach(var name in new[]{"swingRight","swingLeft","swingUp","swingDown"})data.FindProperty(name).arraySize=0;
            data.ApplyModifiedPropertiesWithoutUndo();var renderer=root.GetComponentInChildren<SpriteRenderer>();renderer.sprite=sprites[0];renderer.flipX=renderer.flipY=false;renderer.color=Color.white;
            PrefabUtility.SaveAsPrefabAsset(root,target);
        }
        finally{PrefabUtility.UnloadPrefabContents(root);}
        var skill=AssetDatabase.LoadAssetAtPath<UISkillData>("Assets/Data/Skills/Warrior/QuickSlash.asset");skill.weaponSkill.swingEffect=AssetDatabase.LoadAssetAtPath<SkillEffectView>(target);skill.weaponSkill.tint=Color.white;EditorUtility.SetDirty(skill);AssetDatabase.SaveAssetIfDirty(skill);
        Debug.Log("QUICK_NATIVE_SPIRAL_APPLIED: native three-cell artwork, one continuous sweep, no anisotropic scaling.");
    }
}

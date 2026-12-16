using System;
using System.Linq;
using Abyss.UI;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.UI;

public static class ArcherBranchSetup
{
    public static readonly string[] Roles={"Shoot","FocusedShot","DoubleShot","MarkTarget","KeenEye","PinningShot","RetreatingShot","CriticalAim","ScatterShot","PiercingShot","StormVolley","RepellingShot","Focus","Multishot"};
    private const string Art="Assets/Art/AbyssDungeon/Effects/Skills/ArcherRework/";
    private static UISkillData Load(string name)=>AssetDatabase.LoadAssetAtPath<UISkillData>("Assets/Data/Skills/Archer/"+name+".asset");
    private static SkillEffectView Effect(string name)=>AssetDatabase.LoadAssetAtPath<SkillEffectView>("Assets/Prefabs/Effects/Skills/Weapon/Archer"+name+"Pixelfx.prefab");
    public static void Apply()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)throw new Exception("Stop Play Mode first.");
        ImportIcon("ArcherSniperIcon");ImportIcon("ArcherSmokeLeapIcon");
        Sprite[] smoke=ImportSmoke();
        var all=Roles.Select(Load).ToArray();if(all.Any(s=>s==null))throw new Exception("Missing original archer skill.");
        string[] ids={"MarkTarget","RetreatingShot","PiercingShot","RepellingShot","PinningShot","ScatterShot","StormVolley","Multishot"};
        string[] names={"Precision Shot","Retreating Shot","Piercing Shot","Snipe","Binding Arrow","Arrow Rain","Ricochet Shot","Smoke Leap"};
        string[] descriptions={"Fire a highly accurate arrow at one enemy.","Step back and shoot the enemy.","Fire an arrow through enemies in a line.","Prepare without moving, then fire a powerful shot next turn.","Pin the enemy in place with an arrow.","Rain arrows over the selected area.","Bounce an arrow between up to four enemies.","Leap up to three tiles and leave a 3x3 smoke screen."};
        int[] powers={140,100,130,320,90,110,150,0},mp={6,7,9,18,7,15,14,12},cd={2,3,3,6,3,5,5,6},range={5,4,5,7,4,4,5,3};
        string[] fx={"Shoot","RetreatingShot","PiercingShot","FocusedShot","PinningShot","ScatterShot","StormVolley",null};
        var extra=new[]{WeaponSkillExtra.None,WeaponSkillExtra.Retreat,WeaponSkillExtra.None,WeaponSkillExtra.Sniper,WeaponSkillExtra.Root,WeaponSkillExtra.None,WeaponSkillExtra.None,WeaponSkillExtra.SmokeLeap};
        for(int i=0;i<ids.Length;i++)
        {
            var skill=Load(ids[i]);skill.displayName=names[i];skill.description=descriptions[i];skill.kind=SkillKind.Active;
            skill.effect=SkillEffect.WeaponAttack;skill.previewOnly=false;skill.anyWeapon=false;skill.power=powers[i];skill.manaCost=mp[i];skill.cooldownTurns=cd[i];skill.range=range[i];skill.areaRadius=i==5?1:0;
            skill.armorBreakPercent=skill.armorBreakTurns=skill.guardPercent=0;skill.passive=SkillPassive.None;skill.fireball=null;skill.frost=null;
            skill.weaponSkill=new WeaponSkillSettings{
                requiredWeapon=WeaponRequirement.Ranged,primaryAttribute=AttributeType.PER,primaryPercentPerPoint=i==7?0:i==3?1.5f:1f,
                shape=i==2?WeaponSkillShape.Line:i==5||i==7?WeaponSkillShape.GroundArea:i==6?WeaponSkillShape.Chain:WeaponSkillShape.Single,
                hits=1,extra=extra[i],accuracyBonus=i==0?30:i==3?10:0,
                projectileEffect=fx[i]!=null?Effect(fx[i]+"Flight"):null,impactEffect=fx[i]!=null?Effect(fx[i]+"Impact"):null,
                projectileFromSky=i==5,statusTurns=i==4?1:0,chainTargets=4,chainJumpRange=2,
                moveSteps=i==7?3:i==1?1:0,smokeTurns=2,smokeFrames=i==7?smoke:Array.Empty<Sprite>(),
                impactDelay=.18f,recoveryDelay=.25f,tint=Color.white
            };
            if(i==3)skill.icon=AssetDatabase.LoadAssetAtPath<Sprite>(Art+"ArcherSniperIcon.png");
            if(i==7)skill.icon=AssetDatabase.LoadAssetAtPath<Sprite>(Art+"ArcherSmokeLeapIcon.png");
        }
        // Role-based learning order; base/upgrade/central effects and their numbers remain intact.
        for(int role=0;role<all.Length;role++)
        {
            var skill=all[role];skill.requiredLevel=1;skill.skillPointCost=ArcherRogueSkillSetup.Costs[role];skill.treePointsRequired=ArcherRogueSkillSetup.TreePoints[role];
            skill.replaces=role==1||role==2?all[0]:null;
            skill.anyPrerequisites=role==7||role==12?new[]{all[3],all[5]}:Array.Empty<UISkillData>();
            skill.prerequisites=role switch{1 or 2 or 3 or 4 or 5=>new[]{all[0]},6=>new[]{all[3]},8=>new[]{all[5]},9=>new[]{all[6]},10=>new[]{all[8]},11=>new[]{all[6]},13=>new[]{all[8]},_=>Array.Empty<UISkillData>()};
            EditorUtility.SetDirty(skill);AssetDatabase.SaveAssetIfDirty(skill);
        }
        const string hudPath="Assets/Prefabs/AbyssHUD.prefab";var root=PrefabUtility.LoadPrefabContents(hudPath);
        try
        {
            var window=root.GetComponentInChildren<SkillTreeWindow>(true);var data=new SerializedObject(window);var tabs=data.FindProperty("tabs");
            GameObject content=null;SkillTreeLines lines=null;
            for(int i=0;i<tabs.arraySize;i++){var tab=tabs.GetArrayElementAtIndex(i);if(tab.FindPropertyRelative("skillClass").enumValueIndex!=(int)SkillClass.Archer)continue;content=tab.FindPropertyRelative("content").objectReferenceValue as GameObject;lines=tab.FindPropertyRelative("lines").objectReferenceValue as SkillTreeLines;}
            if(content==null||lines==null)throw new Exception("Archer tab missing.");
            var nodes=content.GetComponentsInChildren<SkillNodeView>(true);var ordered=all.Select(s=>nodes.First(n=>n.Skill==s)).ToArray();
            for(int i=0;i<ordered.Length;i++)
            {
                var node=ordered[i];var rect=(RectTransform)node.transform;rect.anchorMin=rect.anchorMax=ArcherRogueSkillSetup.Anchors[i];rect.anchoredPosition=Vector2.zero;
                node.gameObject.name="Node "+all[i].displayName;var item=new SerializedObject(node);
                if(item.FindProperty("icon").objectReferenceValue is Image icon)icon.sprite=all[i].icon;
                if(item.FindProperty("label").objectReferenceValue is Text label)label.text=all[i].displayName+(all[i].IsActive?"":"\n<size=9>PASSIVE</size>");
            }
            var lineData=new SerializedObject(lines);var list=lineData.FindProperty("nodes");list.arraySize=ordered.Length;for(int i=0;i<ordered.Length;i++)list.GetArrayElementAtIndex(i).objectReferenceValue=ordered[i];lineData.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root,hudPath);
        }
        finally{PrefabUtility.UnloadPrefabContents(root);}
        Debug.Log("ARCHER_BRANCH_SETUP_PASS: requested eight branch skills; original basic upgrades and central skills retained.");
    }
    private static TextureImporter Import(string name,SpriteImportMode mode)
    {
        string path=Art+name+".png";AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
        var importer=AssetImporter.GetAtPath(path) as TextureImporter;if(importer==null)throw new Exception("Reviewed art missing: "+path);
        importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=mode;importer.spritePixelsPerUnit=32;importer.filterMode=FilterMode.Point;importer.mipmapEnabled=false;importer.alphaIsTransparency=true;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.SaveAndReimport();return importer;
    }
    private static void ImportIcon(string name)=>Import(name,SpriteImportMode.Single);
    private static Sprite[] ImportSmoke()
    {
        var importer=Import("ArcherSmokeLoop",SpriteImportMode.Multiple);var factory=new SpriteDataProviderFactories();factory.Init();var provider=factory.GetSpriteEditorDataProviderFromObject(importer);
        if(provider==null)throw new Exception("Sprite provider missing.");provider.InitSpriteEditorDataProvider();
        var edit=provider.GetDataProvider<ISpriteFrameEditCapability>();if(edit==null||!edit.GetEditCapability().HasCapability(EEditCapability.CreateAndDeleteSprite)||!edit.GetEditCapability().HasCapability(EEditCapability.EditPivot))throw new Exception("Sprite slicing capability unavailable.");
        var old=provider.GetSpriteRects();var rects=new SpriteRect[8];for(int i=0;i<8;i++){string name="ArcherSmokeLoop_"+i.ToString("00");var prior=old.FirstOrDefault(s=>s.name==name);rects[i]=new SpriteRect{name=name,rect=new Rect(i*64,0,64,64),alignment=SpriteAlignment.Custom,pivot=new Vector2(.5f,.5f),spriteID=prior!=null?prior.spriteID:UnityEngine.GUID.Generate()};}
        provider.SetSpriteRects(rects);var ids=provider.GetDataProvider<ISpriteNameFileIdDataProvider>();if(ids==null)throw new Exception("Sprite ID provider missing.");ids.SetNameFileIdPairs(rects.Select(r=>new SpriteNameFileIdPair(r.name,r.spriteID)));provider.Apply();importer.SaveAndReimport();
        return AssetDatabase.LoadAllAssetsAtPath(Art+"ArcherSmokeLoop.png").OfType<Sprite>().OrderBy(s=>s.rect.x).ToArray();
    }
}

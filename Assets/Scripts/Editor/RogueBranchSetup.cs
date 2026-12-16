using System;
using System.Linq;
using Abyss.UI;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.UI;

public static class RogueBranchSetup
{
    public static readonly string[] Roles={"PoisonBlade","DeepCut","QuickCut","TwinFang","SwiftStep","PoisonCoating","Ambush","ExploitWeakness","BlindingDust","RetreatingSlash","DisruptingStrike","Silence","EmergencyEvasion","VenomStrike"};
    private const string Art="Assets/Art/AbyssDungeon/Effects/Skills/RogueRework/";
    private static UISkillData Load(string name)=>AssetDatabase.LoadAssetAtPath<UISkillData>("Assets/Data/Skills/Rogue/"+name+".asset");
    private static SkillEffectView Effect(string name)=>AssetDatabase.LoadAssetAtPath<SkillEffectView>("Assets/Prefabs/Effects/Skills/Weapon/Rogue"+name+"Pixelfx.prefab");
    public static void Apply()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)throw new Exception("Stop Play Mode first.");
        string[] artNames={"RogueDoubleStab","RogueVitalStab","RogueFlurry","RogueAssassinate","RogueShadowApproach","RogueSmoke","RogueEvasiveStep","RogueShadowSwap"};
        foreach(var name in artNames)ImportIcon(name);
        Sprite[] smoke=AssetDatabase.LoadAssetAtPath<UISkillData>("Assets/Data/Skills/Archer/Multishot.asset").weaponSkill.smokeFrames;
        if(smoke==null||smoke.Length!=8)throw new Exception("Shared reviewed smoke frames missing.");
        var dash=CreateEffect("RogueShadowDash",ImportSheet("RogueShadowDash"),.36f);
        var swap=CreateEffect("RogueShadowSwapFx",ImportSheet("RogueShadowSwapFx"),.42f);
        var evadeFrames=AssetDatabase.LoadAllAssetsAtPath("Assets/Art/AbyssDungeon/Interactions/Buffs_Debuffs_Animations(32x32)/Spd_Up.png").OfType<Sprite>().OrderBy(f=>f.rect.x).ToArray();
        if(evadeFrames.Length==0)throw new Exception("Native evasion buff frames missing.");
        var all=Roles.Select(Load).ToArray();if(all.Any(s=>s==null))throw new Exception("Missing original rogue skill.");
        string[] ids={"TwinFang","Ambush","RetreatingSlash","Silence","PoisonCoating","BlindingDust","DisruptingStrike","VenomStrike"};
        string[] names={"Double Stab","Vital Stab","Focused Flurry","Assassinate","Shadow Approach","Smoke","Evasive Step","Shadow Swap"};
        string[] descriptions={"Stab one enemy twice.","Stab the enemy's vital spot.","Cut one enemy five times.","Strike harder against a weakened or isolated enemy.","Rush beside the enemy and stab once.","Cover a 3x3 area in poisonous smoke.","Move to a free tile in the 5x5 area around you and increase dodge.","Swap places with an enemy within two tiles. It is stunned for 2 turns and nearby enemies attack it instead of you."};
        int[] powers={90,150,60,240,120,0,0,0},mp={6,8,12,18,6,10,8,12},cd={2,3,5,6,3,4,4,6},range={1,1,1,1,4,3,2,2};
        string[] fx={"TwinFang","Ambush","RetreatingSlash","Silence"};
        var extra=new[]{WeaponSkillExtra.None,WeaponSkillExtra.None,WeaponSkillExtra.None,WeaponSkillExtra.Assassinate,WeaponSkillExtra.ShadowApproach,WeaponSkillExtra.Smoke,WeaponSkillExtra.EvasiveStep,WeaponSkillExtra.ShadowSwap};
        for(int i=0;i<ids.Length;i++)
        {
            var skill=Load(ids[i]);skill.displayName=names[i];skill.description=descriptions[i];skill.kind=SkillKind.Active;
            skill.effect=SkillEffect.WeaponAttack;skill.previewOnly=false;skill.anyWeapon=false;skill.power=powers[i];skill.manaCost=mp[i];skill.cooldownTurns=cd[i];skill.range=range[i];skill.areaRadius=i==5?1:0;
            skill.armorBreakPercent=skill.armorBreakTurns=skill.guardPercent=0;skill.passive=SkillPassive.None;skill.fireball=null;skill.frost=null;
            skill.previewEffect=null;
            skill.icon=AssetDatabase.LoadAssetAtPath<Sprite>(Art+artNames[i]+".png");
            skill.weaponSkill=new WeaponSkillSettings{
                requiredWeapon=WeaponRequirement.Melee,primaryAttribute=AttributeType.AGI,primaryPercentPerPoint=i>=5?0:i==3?1.5f:1f,
                shape=i==5||i==6?WeaponSkillShape.GroundArea:WeaponSkillShape.Single,
                hits=i==0?2:i==2?5:1,extra=extra[i],armorIgnorePercent=0,guaranteedCritical=i==1,
                swingEffect=i<4?Effect(fx[i]+"Swing"):i==4?Effect("TwinFangSwing"):i==7?swap:dash,impactEffect=i<4?Effect(fx[i]+"Impact"):i==4?Effect("TwinFangImpact"):null,
                movementEffect=i==4?dash:null,
                swingAtTarget=false,swingOffset=.6f,finisherMultiplier=i==2?1.4f:1f,
                lowHealthThreshold=30,lowHealthBonusPercent=60,
                moveSteps=i==4?3:i==6?2:0,smokeTurns=2,smokeAccuracyPenalty=30,smokeFrames=i==5?smoke:Array.Empty<Sprite>(),
                dodgeBonusPercent=20,statusTurns=i==6?2:i==5?3:i==7?2:0,poisonDamage=i==5?3:0,statusEffect=i==5?AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Effects/Debuffs/PoisonEffect.prefab"):null,buffFrames=i==6?evadeFrames:Array.Empty<Sprite>(),
                impactDelay=i==3?.27f:i==2?.04f:.16f,finisherImpactDelay=i==2?.06f:0f,combo=i==2?new WeaponSkillSettings.ComboStyle{enabled=true}:i==0?new WeaponSkillSettings.ComboStyle{enabled=true,intervals=new[]{.08f},hitStop=0f,finisherHitStop=0f,finisherShake=.08f,finisherShakeTime=.14f,finisherLength=1.5f,finisherLife=.22f,afterimageFromHit=9}:new WeaponSkillSettings.ComboStyle(),flourish=new WeaponSkillSettings.FlourishStyle{preStrikeGlint=i==1,afterimageTrail=i==6,swapTrail=i==7,color=i==1?new Color(1f,.86f,.45f):new Color(.72f,.55f,1f)},hitInterval=i==2?.12f:.18f,recoveryDelay=i==2?.12f:.25f,tint=Color.white
            };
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
            for(int i=0;i<tabs.arraySize;i++){var tab=tabs.GetArrayElementAtIndex(i);if(tab.FindPropertyRelative("skillClass").enumValueIndex!=(int)SkillClass.Rogue)continue;content=tab.FindPropertyRelative("content").objectReferenceValue as GameObject;lines=tab.FindPropertyRelative("lines").objectReferenceValue as SkillTreeLines;}
            if(content==null||lines==null)throw new Exception("Rogue tab missing.");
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
        SetupEvasionHUD();
        Debug.Log("ROGUE_BRANCH_SETUP_PASS: eight branch skills; original basic upgrades and central skills retained.");
    }
    private static SkillEffectView CreateEffect(string name,Sprite[] frames,float duration)
    {
        string path="Assets/Prefabs/Effects/Skills/Weapon/"+name+".prefab";
        var go=new GameObject(name);
        try
        {
            var visual=go.AddComponent<SpriteRenderer>();visual.sprite=frames[0];visual.sortingLayerName="Effects";visual.sortingOrder=150;
            var view=go.AddComponent<SkillEffectView>();var data=new SerializedObject(view);
            data.FindProperty("visual").objectReferenceValue=visual;var list=data.FindProperty("frames");list.arraySize=frames.Length;
            for(int i=0;i<frames.Length;i++)list.GetArrayElementAtIndex(i).objectReferenceValue=frames[i];
            data.FindProperty("framesPerSecond").floatValue=frames.Length/duration;data.FindProperty("useElapsedTime").boolValue=true;
            data.ApplyModifiedPropertiesWithoutUndo();return PrefabUtility.SaveAsPrefabAsset(go,path).GetComponent<SkillEffectView>();
        }
        finally{UnityEngine.Object.DestroyImmediate(go);}
    }
    private static void SetupEvasionHUD()
    {
        const string path="Assets/Prefabs/AbyssHUD.prefab";var root=PrefabUtility.LoadPrefabContents(path);
        try
        {
            var hud=root.GetComponentInChildren<AbyssHUD>(true);var view=hud.GetComponent<PlayerBuffDisplay>();
            if(view==null)throw new Exception("Existing buff HUD missing.");
            var resources=hud.hpFill.transform.parent.parent;var row=resources.Find("Evasion Indicator") as RectTransform;
            if(row==null)
            {
                row=new GameObject("Evasion Indicator",typeof(RectTransform)).GetComponent<RectTransform>();row.SetParent(resources,false);
                row.anchorMin=row.anchorMax=new Vector2(0,1);row.pivot=new Vector2(0,0);row.anchoredPosition=new Vector2(6,32);row.sizeDelta=new Vector2(344,24);
                var icon=new GameObject("Evasion Icon",typeof(RectTransform),typeof(Image)).GetComponent<Image>();icon.transform.SetParent(row,false);
                icon.rectTransform.anchorMin=icon.rectTransform.anchorMax=new Vector2(0,.5f);icon.rectTransform.pivot=new Vector2(0,.5f);icon.rectTransform.sizeDelta=new Vector2(24,24);
                icon.sprite=Load("DisruptingStrike").icon;icon.preserveAspect=true;icon.raycastTarget=false;
                var label=new GameObject("Remaining Turns",typeof(RectTransform),typeof(Text),typeof(Shadow)).GetComponent<Text>();label.transform.SetParent(row,false);
                label.rectTransform.anchorMin=Vector2.zero;label.rectTransform.anchorMax=Vector2.one;label.rectTransform.offsetMin=new Vector2(30,0);label.rectTransform.offsetMax=Vector2.zero;
                label.font=hud.hpText.font;label.fontSize=12;label.alignment=TextAnchor.MiddleLeft;label.color=new Color(.67f,.75f,.86f);label.raycastTarget=false;label.horizontalOverflow=HorizontalWrapMode.Overflow;
                label.GetComponent<Shadow>().effectColor=new Color(0,0,0,.9f);label.GetComponent<Shadow>().effectDistance=new Vector2(1,-1);
            }
            var data=new SerializedObject(view);data.FindProperty("evasionRow").objectReferenceValue=row.gameObject;data.FindProperty("evasionText").objectReferenceValue=row.GetComponentInChildren<Text>(true);data.ApplyModifiedPropertiesWithoutUndo();
            row.gameObject.SetActive(false);PrefabUtility.SaveAsPrefabAsset(root,path);
        }
        finally{PrefabUtility.UnloadPrefabContents(root);}
    }
    private static TextureImporter Import(string name,SpriteImportMode mode)
    {
        string path=Art+name+".png";AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
        var importer=AssetImporter.GetAtPath(path) as TextureImporter;if(importer==null)throw new Exception("Reviewed art missing: "+path);
        importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=mode;importer.spritePixelsPerUnit=32;importer.filterMode=FilterMode.Point;importer.mipmapEnabled=false;importer.alphaIsTransparency=true;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.SaveAndReimport();return importer;
    }
    private static void ImportIcon(string name)=>Import(name,SpriteImportMode.Single);
    private static Sprite[] ImportSheet(string sheet)
    {
        var importer=Import(sheet,SpriteImportMode.Multiple);var factory=new SpriteDataProviderFactories();factory.Init();var provider=factory.GetSpriteEditorDataProviderFromObject(importer);
        if(provider==null)throw new Exception("Sprite provider missing.");provider.InitSpriteEditorDataProvider();
        var edit=provider.GetDataProvider<ISpriteFrameEditCapability>();if(edit==null||!edit.GetEditCapability().HasCapability(EEditCapability.CreateAndDeleteSprite)||!edit.GetEditCapability().HasCapability(EEditCapability.EditPivot))throw new Exception("Sprite slicing capability unavailable.");
        var old=provider.GetSpriteRects();var rects=new SpriteRect[8];for(int i=0;i<8;i++){string name=sheet+"_"+i.ToString("00");var prior=old.FirstOrDefault(s=>s.name==name);rects[i]=new SpriteRect{name=name,rect=new Rect(i*64,0,64,64),alignment=SpriteAlignment.Custom,pivot=new Vector2(.5f,.5f),spriteID=prior!=null?prior.spriteID:UnityEngine.GUID.Generate()};}
        provider.SetSpriteRects(rects);var ids=provider.GetDataProvider<ISpriteNameFileIdDataProvider>();if(ids==null)throw new Exception("Sprite ID provider missing.");ids.SetNameFileIdPairs(rects.Select(r=>new SpriteNameFileIdPair(r.name,r.spriteID)));provider.Apply();importer.SaveAndReimport();
        return AssetDatabase.LoadAllAssetsAtPath(Art+sheet+".png").OfType<Sprite>().OrderBy(s=>s.rect.x).ToArray();
    }
}


using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

// 메뉴 AbyssRPG > Build Dungeon Floor 4 (Desert)
// 던전 4층(사막: 리자드맨·드래곤)을 1층(고블린)과 같은 방식으로 만든다. 다시 실행하면 같은 결과로 덮어쓴다.
//  1) 몬스터: 리자드맨 5종(고블린 돌격병 Gob4 바탕), 드래곤 4종 + 보스 1(고블린 보스 Gob5 바탕).
//     1·2층과 다른 전용 스킬: 리자드는 꼬리 휩쓸기(TailSweep)·독침(VenomSpit), 드래곤은 화염 숨결(FlameBreath)·날개 강하(WingDive).
//  2) 타일: 1층 방 프리팹의 초록 타일(Tiles(32x32_Slice) 위쪽)을 같은 자리의 주황 타일(Tiles_Desert_Ice 위쪽)로 바꾼 복사본.
//     방 크기·문 정보(RoomPresetData)는 1층과 같이 쓴다. 1층의 박스·통·상자는 지우고, 주황 박스·통(Variants/Desert)을
//     방마다 2~5개, 주황 보물상자를 몇 방에만 빈 칸에 한 칸씩 랜덤으로 놓는다 (방 이름으로 정한 난수).
//  3) 씬 DungeonFloor04_Desert: 1층 씬을 복사해 생성기·타일·몬스터·조명을 바꾸고, 보스가 쓰러진 자리에 마을 포탈이 열린다.
//  4) 2층(DungeonTest): 네크로맨서가 쓰러진 자리에 4층 계단(+ 마을 포탈)이 생기도록 DemoBossExits를 붙인다.
// 몬스터 수치·AI 확률은 만든 뒤 각 프리팹 Inspector에서 고칠 수 있다 (다시 실행하면 아래 값으로 돌아간다).
public static class DesertFloorBuilder
{
    public const string SceneName = "DungeonFloor04_Desert";
    public const string ScenePath = "Assets/Scenes/" + SceneName + ".unity";
    public const string DisplayName = "Floor 4 - Lizard & Dragon Desert";

    private const string SourceScene = "Assets/Scenes/DungeonFloor01_Goblins.unity";
    private const string Floor2Scene = "Assets/Scenes/DungeonTest.unity";
    private const string SheetA = "Assets/Art/AbyssDungeon/Tilesets/Tiles(32x32_Slice).png";
    private const string SheetB = "Assets/Art/AbyssDungeon/Tilesets/Tiles_Desert_Ice.png";
    private const int SheetHalf = 416; // 두 시트 모두 위 절반(0~415px)이 같은 배치: A 초록 ↔ B 주황

    private const string LizardFolder = "Assets/Prefabs/Enemies/Lizards";
    private const string DragonFolder = "Assets/Prefabs/Enemies/Dragons";
    private const string RuleFolder = "Assets/Data/Enemies/RuleSets";
    private const string DataFolder = "Assets/Data/DungeonFloors/Desert";
    private const string RoomFolder = "Assets/Prefabs/Dungeon/RoomPrefabs/DesertFloor";

    // (프리팹 이름, 그림 이름, HP, 공격, 방어, 경험치)
    private static readonly (string name, string art, int hp, int atk, int def, int xp)[] Lizards =
    {
        ("LizardSword", "ReptileSwords", 50, 16, 4, 260),
        ("LizardSpear", "RepSpear", 46, 17, 4, 260),
        ("LizardBrute", "RepBrute", 66, 18, 6, 320),
        ("LizardTrident", "RepTrident", 54, 17, 5, 280),
        ("LizardMaiden", "RepMaiden", 44, 15, 4, 260),
    };

    private static readonly (string name, string art, int hp, int atk, int def, int xp)[] Dragons =
    {
        ("Dragon1", "Dragon1", 58, 18, 5, 330),
        ("Dragon2", "Dragon2", 62, 18, 5, 330),
        ("Dragon3", "Dragon3", 68, 19, 6, 360),
        ("Dragon4", "Dragon4", 74, 20, 6, 400),
    };

    private static readonly (string name, string art, int hp, int atk, int def, int xp) Boss =
        ("DragonBoss", "Dragon5", 170, 21, 7, 900);

    [MenuItem("AbyssRPG/Build Dungeon Floor 4 (Desert)")]
    private static void BuildFromMenu()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (!EditorUtility.DisplayDialog("Build Dungeon Floor 4",
                "Creates or REPLACES Floor 4 (desert) monsters, rooms and " + ScenePath +
                ", and adds Floor 4 stairs to " + Floor2Scene + ".", "Build", "Cancel"))
            return;
        Debug.Log(Build());
    }

    public static string Build()
    {
        string previous = SceneManager.GetActiveScene().path;
        var log = new System.Text.StringBuilder();
        DesertProps.Clear();
        EnsureFolder(LizardFolder);
        EnsureFolder(DragonFolder);
        EnsureFolder(DataFolder);
        EnsureFolder(RoomFolder);

        EnemyRuleSet lizardRules = RuleSet("LizardRuleSet", EnemyRuleId.Search, EnemyRuleId.Investigate, EnemyRuleId.Patrol,
            EnemyRuleId.HoldWhenHidden, EnemyRuleId.TailSweep, EnemyRuleId.VenomSpit, EnemyRuleId.MeleeAttack,
            EnemyRuleId.Surround, EnemyRuleId.Chase);
        EnemyRuleSet dragonRules = RuleSet("DragonRuleSet", EnemyRuleId.Search, EnemyRuleId.Investigate, EnemyRuleId.Patrol,
            EnemyRuleId.HoldWhenHidden, EnemyRuleId.FlameBreath, EnemyRuleId.WingDive, EnemyRuleId.MeleeAttack,
            EnemyRuleId.Surround, EnemyRuleId.Chase);
        EnemyRuleSet bossRules = RuleSet("DragonBossRuleSet", EnemyRuleId.Search, EnemyRuleId.Investigate, EnemyRuleId.Patrol,
            EnemyRuleId.HoldWhenHidden, EnemyRuleId.FireBarrage, EnemyRuleId.Inferno, EnemyRuleId.FlameBreath, EnemyRuleId.WingDive,
            EnemyRuleId.MeleeAttack, EnemyRuleId.Surround, EnemyRuleId.Chase);

        CreatureSounds lizardSounds = Sounds("Lizard", "Goblin", s =>
        {
            s.meleeAttack = SfxId.SwingSpear;
            s.alert = SfxId.GoblinAlert;
        });
        CreatureSounds dragonSounds = Sounds("Dragon", "SkeletonGeneral", s =>
        {
            s.meleeAttack = SfxId.GeneralSlam;
            s.rangedAttack = SfxId.FireballCast;
            s.hit = SfxId.HitFlesh;
            s.alert = SfxId.CreatureAlert;
            s.death = SfxId.BodyFall;
        });

        foreach (var l in Lizards) DeathSequence(l.art, "Assets/Art/AbyssDungeon/Units/Reptiles/" + l.art + ".png");
        foreach (var d in Dragons) DeathSequence(d.art, "Assets/Art/AbyssDungeon/Units/Dragons/" + d.art + ".png");
        DeathSequence(Boss.art, "Assets/Art/AbyssDungeon/Units/Dragons/" + Boss.art + ".png");
        AssetDatabase.SaveAssets();

        var lizardPrefabs = new List<EnemyController>();
        foreach (var l in Lizards)
            lizardPrefabs.Add(MakeLizard(l, lizardRules, lizardSounds));
        var dragonPrefabs = new List<EnemyController>();
        foreach (var d in Dragons)
            dragonPrefabs.Add(MakeDragon(d, dragonRules, dragonSounds, false));
        EnemyController bossPrefab = MakeDragon(Boss, bossRules, dragonSounds, true);
        AddFireBarrage(bossPrefab);
        foreach (string n in new[] { "LizardSword", "LizardSpear", "LizardTrident", "LizardMaiden" })
            ArenaMinion(LizardFolder, n, ArenaLizardTint);
        foreach (var d in Dragons)
            ArenaMinion(DragonFolder, d.name, ArenaDragonTint);
        LizardChief(lizardSounds);
        log.AppendLine($"monsters: {lizardPrefabs.Count} lizards, {dragonPrefabs.Count} dragons + boss, boss-room set (chief, boss, 8 tinted minions)");

        MakeDesertPropsSingleCell();
        Dictionary<TileBase, TileBase> toDesert = DesertTileMap();
        DungeonTileSet tileSet = DesertTileSet(toDesert);
        RoomPresetLibrary library = DesertRooms(toDesert, out int rooms, out int swapped);
        GridPathGenerator generator = DesertGenerator(library);
        log.AppendLine($"rooms: {rooms} prefabs, {swapped} tiles turned orange");
        log.AppendLine(CleanDesertChestRules());
        log.AppendLine(SetupDesertQuest());

        AssetDatabase.SaveAssets();
        BuildScene();
        AddToBuildSettings(ScenePath);
        log.AppendLine("scene: " + ScenePath);

        log.AppendLine(AddFloor2Stairs());

        AssetDatabase.SaveAssets();
        if (!string.IsNullOrEmpty(previous)) EditorSceneManager.OpenScene(previous, OpenSceneMode.Single);
        return log.ToString();
    }

    // ================================================================ 몬스터

    private static EnemyController MakeLizard((string name, string art, int hp, int atk, int def, int xp) info,
        EnemyRuleSet rules, CreatureSounds sounds)
    {
        string path = LizardFolder + "/" + info.name + ".prefab";
        CopyPrefab("Assets/Prefabs/Enemies/Goblins/Gob4.prefab", path);
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            root.name = info.name;
            SetCommon(root, info, rules, sounds,
                "Assets/Art/AbyssDungeon/Units/Reptiles/" + info.art + ".png",
                "Assets/Animations/Enemies/Reptiles/" + info.art + "/" + info.art + "_0.controller");

            // 1·2층 스킬(고블린 돌진, 네크로맨서 독 구름)은 빼고 리자드 전용 스킬을 붙인다
            RemoveComponent<ChargeSettings>(root);
            RemoveComponent<PoisonCloudSettings>(root);
            AddLizardSkills(root);
            UnitAttackEffects attackEffects = root.GetComponent<UnitAttackEffects>();
            Set(attackEffects, ("staffOverheadPrefab",
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Effects/Interactions/MagicEffect.prefab")));
            if (info.name == "LizardSpear" || info.name == "LizardTrident")
                Set(attackEffects, ("spearOverheadPrefab",
                    AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Effects/SpearBasicAttackEffect.prefab")));
            if (info.name == "LizardTrident")
            {
                Set(root.GetComponent<EnemyController>(), ("meleeAttackRange", 2));
                RemoveComponent<PresentationCombatSettings>(root);
            }

            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        return AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<EnemyController>();
    }

    private static EnemyController MakeDragon((string name, string art, int hp, int atk, int def, int xp) info,
        EnemyRuleSet rules, CreatureSounds sounds, bool boss)
    {
        string path = DragonFolder + "/" + info.name + ".prefab";
        CopyPrefab("Assets/Prefabs/Enemies/Goblins/Gob5.prefab", path);
        string controller = DragonController(info.art);
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            root.name = info.name;
            SetCommon(root, info, rules, sounds, "Assets/Art/AbyssDungeon/Units/Dragons/" + info.art + ".png", controller);

            // 고블린 보스 전용(퀘스트 처치 수, 무리 회복, 거리 두기)은 뺀다
            RemoveComponent<EnemyQuestId>(root);
            RemoveComponent<PackHealSettings>(root);
            RemoveComponent<KeepDistanceSettings>(root);
            // 1·2층 스킬(돌진, 번개, 십자 화염구)은 빼고 드래곤 전용 스킬을 붙인다.
            // 보스의 화염구 설정은 화염 폭격이 불덩이 그림을 가져다 쓰려고 남긴다 (규칙에는 없어서 쓰지 않는다)
            RemoveComponent<ChargeSettings>(root);
            RemoveComponent<LightningSettings>(root);
            if (!boss)
            {
                RemoveComponent<EnemyFireballSettings>(root);
                RemoveComponent<BossRageSettings>(root);
            }
            AddDragonSkills(root, boss);
            if (boss)
            {
                // 보스는 조금 크게
                Transform visual = root.transform.Find("Visual");
                if (visual != null) visual.localScale = Vector3.one * 1.3f;
            }

            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        return AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<EnemyController>();
    }

    private static void SetCommon(GameObject root, (string name, string art, int hp, int atk, int def, int xp) info,
        EnemyRuleSet rules, CreatureSounds sounds, string sheet, string controllerPath)
    {
        Set(root.GetComponent<UnitStats>(), ("maxHealth", info.hp), ("attack", info.atk), ("defense", info.def));
        Set(root.GetComponent<EnemyController>(), ("ruleSet", rules), ("detectionRange", 6));
        Set(root.GetComponent<EnemyExperienceReward>(), ("experience", info.xp));
        Set(root.GetComponent<UnitSounds>(), ("sounds", sounds));
        // 유닛 그림으로 만든 쓰러지는 모션 (DeathSequence)
        Set(root.GetComponent<UnitDeathMotion>(), ("sequence",
            AssetDatabase.LoadAssetAtPath<UnitDeathSequence>(DeathDataFolder + "/Death_" + info.art + ".asset")));

        Transform visual = root.transform.Find("Visual");
        Sprite first = Sprites(sheet).FirstOrDefault();
        if (visual != null && visual.TryGetComponent(out SpriteRenderer renderer) && first != null) renderer.sprite = first;
        RuntimeAnimatorController controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(controllerPath);
        if (visual != null && visual.TryGetComponent(out Animator animator) && controller != null) animator.runtimeAnimatorController = controller;
    }

    // ================================================================ 4층 전용 스킬

    private static GameObject Fx(string name) =>
        AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Effects/Skills/" + name + ".prefab");

    // 리자드: 붙으면 꼬리 휩쓸기(주변 8칸), 일직선으로 떨어져 있으면 독침(줄 + 중독)
    private static void AddLizardSkills(GameObject root)
    {
        TailSweepSettings sweep = root.GetComponent<TailSweepSettings>();
        if (sweep == null) sweep = root.AddComponent<TailSweepSettings>();
        Set(sweep, ("chance", 0.45f), ("radius", 1), ("damageScale", 1.4f), ("cooldownTurns", 3),
            ("sweepEffect", Fx("Weapon/WarriorSweepFX")));

        VenomSpitSettings spit = root.GetComponent<VenomSpitSettings>();
        if (spit == null) spit = root.AddComponent<VenomSpitSettings>();
        Set(spit, ("chance", 0.4f), ("minRange", 2), ("maxRange", 5), ("damageScale", 0.8f),
            ("poisonDamagePerTurn", 3), ("poisonTurns", 3), ("cooldownTurns", 4),
            ("missileEffect", VenomMissile()), ("impactEffect", Fx("Weapon/RogueVenomStrikeImpactPixelfx")));
    }

    // 드래곤: 가까우면 화염 숨결(앞쪽 부채꼴), 떨어져 있으면 날개 강하(+자 칸에 내리꽂기)
    private static void AddDragonSkills(GameObject root, bool boss)
    {
        FlameBreathSettings breath = root.GetComponent<FlameBreathSettings>();
        if (breath == null) breath = root.AddComponent<FlameBreathSettings>();
        Set(breath, ("chance", boss ? 0.5f : 0.45f), ("length", boss ? 4 : 3), ("damageScale", boss ? 1.6f : 1.4f),
            ("cooldownTurns", 4), ("flameEffect", Fx("MageFlameBurst")));

        WingDiveSettings dive = root.GetComponent<WingDiveSettings>();
        if (dive == null) dive = root.AddComponent<WingDiveSettings>();
        Set(dive, ("chance", 0.4f), ("minRange", 3), ("maxRange", 6), ("damageScale", boss ? 1.7f : 1.5f),
            ("cooldownTurns", 5), ("landEffect", Fx("Weapon/HeavyImpact")));
    }

    // 화염구 미사일을 복사해 초록 독침으로 칠한 미사일
    private static GameObject VenomMissile()
    {
        const string path = "Assets/Prefabs/Effects/Skills/VenomSpitMissile.prefab";
        CopyKeepGuid("Assets/Prefabs/Effects/Skills/FireballMissile.prefab", path);
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            root.name = "VenomSpitMissile";
            foreach (SpriteRenderer renderer in root.GetComponentsInChildren<SpriteRenderer>(true))
                renderer.color = new Color(0.45f, 1f, 0.3f, renderer.color.a);
            foreach (ParticleSystem particles in root.GetComponentsInChildren<ParticleSystem>(true))
            {
                ParticleSystem.MainModule main = particles.main;
                main.startColor = new Color(0.45f, 1f, 0.3f);
            }
            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        return AssetDatabase.LoadAssetAtPath<GameObject>(path);
    }

    // 석화 덮개: 그림 모양만 쓰고 정점 색(하얀색)으로 칠하는 단색 머티리얼
    private static Material StoneOverlayMaterial()
    {
        string path = DataFolder + "/StoneSkinOverlay.mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find("GUI/Text Shader"));
            AssetDatabase.CreateAsset(material, path);
        }
        return material;
    }

    private static Sprite DefenseIcon() =>
        AssetDatabase.LoadAllAssetsAtPath("Assets/Art/AbyssDungeon/UI/Icons/Buff_Debuff_Icons/Def.png")
            .OfType<Sprite>().FirstOrDefault(sprite => sprite.name == "Def_0");

    // 드래곤은 대기 애니메이션이 없어서, 리자드맨 대기 애니메이션과 같은 박자로 만든다
    private static string DragonController(string art)
    {
        string folder = "Assets/Animations/Enemies/Dragons/" + art;
        EnsureFolder(folder);
        string clipPath = folder + "/" + art + "Idle.anim";
        string controllerPath = folder + "/" + art + "_0.controller";

        AnimationClip template = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/Animations/Enemies/Reptiles/ReptileSwords/ReptileSwordsIdle.anim");
        EditorCurveBinding binding = AnimationUtility.GetObjectReferenceCurveBindings(template)[0];
        ObjectReferenceKeyframe[] keys = AnimationUtility.GetObjectReferenceCurve(template, binding);
        Sprite[] frames = Sprites("Assets/Art/AbyssDungeon/Units/Dragons/" + art + ".png");
        var newKeys = new ObjectReferenceKeyframe[keys.Length];
        for (int i = 0; i < keys.Length; i++)
        {
            int index = keys[i].value is Sprite s ? FrameIndex(s.name) : i;
            newKeys[i] = new ObjectReferenceKeyframe { time = keys[i].time, value = frames[Mathf.Clamp(index, 0, frames.Length - 1)] };
        }

        // 이미 있으면 같은 파일을 고쳐 쓴다 (GUID 유지)
        AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
        bool created = clip == null;
        if (created) clip = new AnimationClip();
        else clip.ClearCurves();
        clip.frameRate = template.frameRate;
        AnimationUtility.SetObjectReferenceCurve(clip, binding, newKeys);
        AnimationUtility.SetAnimationClipSettings(clip, AnimationUtility.GetAnimationClipSettings(template));
        if (created) AssetDatabase.CreateAsset(clip, clipPath);
        else EditorUtility.SetDirty(clip);
        if (AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath) == null)
            AnimatorController.CreateAnimatorControllerAtPathWithClip(controllerPath, clip);
        return controllerPath;
    }

    private static int FrameIndex(string spriteName)
    {
        int underscore = spriteName.LastIndexOf('_');
        return underscore >= 0 && int.TryParse(spriteName.Substring(underscore + 1), out int n) ? n : 0;
    }

    private static Sprite[] Sprites(string sheet) =>
        AssetDatabase.LoadAllAssetsAtPath(sheet).OfType<Sprite>().OrderBy(s => FrameIndex(s.name)).ToArray();

    private static EnemyRuleSet RuleSet(string name, params EnemyRuleId[] ids)
    {
        string path = RuleFolder + "/" + name + ".asset";
        EnemyRuleSet set = AssetDatabase.LoadAssetAtPath<EnemyRuleSet>(path);
        if (set == null)
        {
            set = ScriptableObject.CreateInstance<EnemyRuleSet>();
            AssetDatabase.CreateAsset(set, path);
        }
        var so = new SerializedObject(set);
        SerializedProperty rules = so.FindProperty("rules");
        rules.arraySize = ids.Length;
        for (int i = 0; i < ids.Length; i++) rules.GetArrayElementAtIndex(i).enumValueIndex = (int)ids[i];
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(set);
        return set;
    }

    private static CreatureSounds Sounds(string name, string copyFrom, Action<CreatureSounds> edit)
    {
        string path = "Assets/GameData/Sounds/" + name + ".asset";
        if (AssetDatabase.LoadAssetAtPath<CreatureSounds>(path) == null)
            AssetDatabase.CopyAsset("Assets/GameData/Sounds/" + copyFrom + ".asset", path);
        CreatureSounds sounds = AssetDatabase.LoadAssetAtPath<CreatureSounds>(path);
        edit(sounds);
        EditorUtility.SetDirty(sounds);
        return sounds;
    }

    // ================================================================ 죽는 모션 (전용 그림이 없어서 유닛 그림으로 만든다)

    private const string DeathArtFolder = "Assets/Art/AbyssDungeon/Units/Death";
    private const string DeathDataFolder = "Assets/Data/UnitDeaths";

    // 대기 그림 첫 장을 발을 축으로 8프레임 동안 바닥에 납작하게 무너뜨리고, 마지막에는 어둡게 + 피 웅덩이를 남긴다.
    // 프레임 크기(48x48)와 기준점은 원래 시트와 같아서 시체가 유닛이 서 있던 자리에 그대로 눕는다.
    private static UnitDeathSequence DeathSequence(string art, string unitSheet)
    {
        string pngPath = DeathArtFolder + "/Death_" + art + ".png";
        string assetPath = DeathDataFolder + "/Death_" + art + ".asset";

        Sprite firstSprite = Sprites(unitSheet).FirstOrDefault();
        if (firstSprite == null) return null;
        Texture2D source = ReadPixels(unitSheet);
        Rect r = firstSprite.rect;
        const int size = 48;
        var src = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                src[y * size + x] = source.GetPixel((int)r.x + x, (int)r.y + y);
        UnityEngine.Object.DestroyImmediate(source);

        int minX = size, maxX = -1, minY = size, maxY = -1;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                if (src[y * size + x].a > 0.1f)
                {
                    minX = Mathf.Min(minX, x); maxX = Mathf.Max(maxX, x);
                    minY = Mathf.Min(minY, y); maxY = Mathf.Max(maxY, y);
                }
        if (maxX < 0) return null;
        float pivotX = (minX + maxX) / 2f, pivotY = minY;
        float height = maxY - minY + 1, width = maxX - minX + 1;

        // 1·2층 시체처럼 발밑을 축으로 뒤(왼쪽)로 기울며 바닥에 납작하게 무너진다:
        // 키는 줄고(scaleY) 옆으로 퍼지고(scaleX) 위쪽이 뒤로 밀린다(shear). 마지막엔 어둡게 + 피 웅덩이.
        float[] progress = { 0f, 0.12f, 0.3f, 0.5f, 0.7f, 0.88f, 1f, 1f };
        float[] darken = { 0f, 0f, 0f, 0.03f, 0.08f, 0.18f, 0.3f, 0.38f };
        float[] pool = { 0f, 0f, 0f, 0f, 0f, 3f, 5f, 6f };
        float maxShear = -Mathf.Min(0.7f, (pivotX - 4f) / height); // 그림이 칸(48px) 밖으로 나가지 않을 만큼만
        var sheet = new Texture2D(size * progress.Length, size, TextureFormat.RGBA32, false);
        var clear = new Color[sheet.width * sheet.height];
        sheet.SetPixels(clear);

        for (int f = 0; f < progress.Length; f++)
        {
            float t = Mathf.SmoothStep(0f, 1f, progress[f]);
            float scaleY = Mathf.Lerp(1f, 0.36f, t);
            float scaleX = Mathf.Lerp(1f, 1.3f, t);
            float shear = maxShear * t;
            float recenter = -shear * height * scaleY * 0.5f; // 기운 만큼 오른쪽으로 되돌려 칸 가운데에 눕힌다

            // 피 웅덩이 (몸보다 먼저 그려 몸 아래에 깔린다): 납작한 타원
            if (pool[f] > 0f)
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float dx = (x - pivotX) / (pool[f] * 2.4f), dy = (y - (pivotY + 2f)) / (pool[f] * 0.75f);
                        if (dx * dx + dy * dy <= 1f)
                            sheet.SetPixel(f * size + x, y, new Color(0.32f, 0.04f, 0.05f, 0.85f));
                    }

            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    // 거꾸로 계산: 이 칸은 원래 그림의 어느 점인지
                    float dy = (y - pivotY) / scaleY;
                    int sy = Mathf.RoundToInt(pivotY + dy);
                    int sx = Mathf.RoundToInt(pivotX + (x - pivotX - shear * dy * scaleY - recenter) / scaleX);
                    if (sx < 0 || sy < 0 || sx >= size || sy >= size) continue;
                    Color c = src[sy * size + sx];
                    if (c.a <= 0.1f) continue;
                    c.r *= 1f - darken[f]; c.g *= 1f - darken[f]; c.b *= 1f - darken[f];
                    sheet.SetPixel(f * size + x, y, c);
                }
        }
        sheet.Apply();
        EnsureFolder(DeathArtFolder);
        bool isNew = !File.Exists(pngPath);
        File.WriteAllBytes(pngPath, sheet.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(sheet);

        // 새 파일이면 리자드 시트(384x48, 8장)와 같은 가져오기 설정으로 자른다
        if (isNew || !File.Exists(pngPath + ".meta"))
        {
            string template = File.ReadAllText("Assets/Art/AbyssDungeon/Units/Reptiles/ReptileSwords.png.meta");
            template = System.Text.RegularExpressions.Regex.Replace(template, @"(?m)^guid: \w+", "guid: " + Guid.NewGuid().ToString("N"));
            File.WriteAllText(pngPath + ".meta", template.Replace("ReptileSwords", "Death_" + art));
        }
        AssetDatabase.ImportAsset(pngPath, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);

        EnsureFolder(DeathDataFolder);
        UnitDeathSequence sequence = AssetDatabase.LoadAssetAtPath<UnitDeathSequence>(assetPath);
        if (sequence == null)
        {
            sequence = ScriptableObject.CreateInstance<UnitDeathSequence>();
            AssetDatabase.CreateAsset(sequence, assetPath);
        }
        var so = new SerializedObject(sequence);
        Sprite[] frames = Sprites(pngPath);
        SerializedProperty list = so.FindProperty("frames");
        list.arraySize = frames.Length;
        for (int i = 0; i < frames.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = frames[i];
        so.FindProperty("framesPerSecond").floatValue = 10f;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(sequence);
        return sequence;
    }

    // ================================================================ 보스방 몬스터 (특이한 피부색 + 우두머리 스킬)

    private const string ArenaFolder = "Assets/Prefabs/Enemies/BossArena";
    private static readonly Color ArenaLizardTint = new Color(0.72f, 0.5f, 1f);     // 보라빛 비늘
    private static readonly Color LizardChiefTint = new Color(1f, 0.45f, 0.85f);    // 분홍빛 우두머리
    private static readonly Color ArenaDragonTint = new Color(1f, 0.5f, 0.35f);     // 진홍 비늘
    private static readonly Color DragonBossTint = new Color(1f, 0.3f, 0.28f);      // 짙은 붉은 보스

    // 일반 프리팹을 복사해 색만 바꾼 보스방 부하
    private static EnemyController ArenaMinion(string sourceFolder, string sourceName, Color tint)
    {
        EnsureFolder(ArenaFolder);
        string path = ArenaFolder + "/Arena_" + sourceName + ".prefab";
        CopyPrefab(sourceFolder + "/" + sourceName + ".prefab", path);
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            root.name = "Arena_" + sourceName;
            Tint(root, tint, 1f);
            UnitStats stats = root.GetComponent<UnitStats>();
            var so = new SerializedObject(stats);
            so.FindProperty("maxHealth").intValue = Mathf.RoundToInt(so.FindProperty("maxHealth").intValue * 1.2f);
            so.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        return LoadEnemy(ArenaFolder, "Arena_" + sourceName);
    }

    // 리자드 우두머리: 브루트를 바탕으로 크고 단단하게, 돌 피부 스킬
    private static EnemyController LizardChief(CreatureSounds sounds)
    {
        EnsureFolder(ArenaFolder);
        string path = ArenaFolder + "/LizardChief.prefab";
        CopyPrefab(LizardFolder + "/LizardBrute.prefab", path);
        EnemyRuleSet rules = RuleSet("LizardChiefRuleSet", EnemyRuleId.Search, EnemyRuleId.Investigate, EnemyRuleId.Patrol,
            EnemyRuleId.HoldWhenHidden, EnemyRuleId.StoneSkin, EnemyRuleId.TailSweep, EnemyRuleId.VenomSpit,
            EnemyRuleId.MeleeAttack, EnemyRuleId.Surround, EnemyRuleId.Chase);
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            root.name = "LizardChief";
            Set(root.GetComponent<UnitStats>(), ("maxHealth", 150), ("attack", 18), ("defense", 6));
            Set(root.GetComponent<EnemyController>(), ("ruleSet", rules), ("detectionRange", 8));
            Set(root.GetComponent<EnemyExperienceReward>(), ("experience", 700));
            Set(root.GetComponent<UnitSounds>(), ("sounds", sounds));
            Tint(root, LizardChiefTint, 1.25f);

            StoneSkinSettings stone = root.GetComponent<StoneSkinSettings>();
            if (stone == null) stone = root.AddComponent<StoneSkinSettings>();
            GameObject buff = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Enemies/Goblins/Gob5.prefab")
                .GetComponent<PackHealSettings>() is PackHealSettings heal ? (GameObject)new SerializedObject(heal).FindProperty("castEffect").objectReferenceValue : null;
            // 3턴 무적 + 매 턴 5% 회복, 굳는 순간 리자드 3마리 소환 (소환은 보스방 DesertBossArena가 한다)
            Set(stone, ("chance", 0.6f), ("triggerDistance", 4), ("turns", 3), ("cooldownTurns", 7),
                ("damageReductionPercent", 100f), ("healPercent", 5f), ("healPerTurnPercent", 5f), ("summonCount", 3), ("castEffect", buff),
                ("overlayMaterial", StoneOverlayMaterial()), ("headIcon", DefenseIcon()), ("headIconHeight", 2.3f), ("headIconScale", 2.5f));
            if (root.GetComponent<BossRageSettings>() == null)
                CopyComponent<BossRageSettings>("Assets/Prefabs/Enemies/Goblins/Gob5.prefab", root);
            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        return LoadEnemy(ArenaFolder, "LizardChief");
    }

    // 드래곤 보스: 화염 폭격(플레이어를 쫓아 5번, 그동안 무적)과 지옥불 파동 추가
    private static void AddFireBarrage(EnemyController boss)
    {
        string path = AssetDatabase.GetAssetPath(boss);
        EnemyRuleSet rules = RuleSet("DragonBossRuleSet", EnemyRuleId.Search, EnemyRuleId.Investigate, EnemyRuleId.Patrol,
            EnemyRuleId.HoldWhenHidden, EnemyRuleId.FireBarrage, EnemyRuleId.Inferno, EnemyRuleId.FlameBreath, EnemyRuleId.WingDive,
            EnemyRuleId.MeleeAttack, EnemyRuleId.Surround, EnemyRuleId.Chase);
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            Set(root.GetComponent<EnemyController>(), ("ruleSet", rules), ("detectionRange", 8));
            Tint(root, DragonBossTint, 1.3f);
            var fireball = new SerializedObject(root.GetComponent<EnemyFireballSettings>());
            FireBarrageSettings barrage = root.GetComponent<FireBarrageSettings>();
            if (barrage == null) barrage = root.AddComponent<FireBarrageSettings>();
            Set(barrage, ("chance", 0.55f), ("maxRange", 8), ("volleys", 5), ("radius", 2), ("damageScale", 1.2f),
                ("cooldownTurns", 6), ("impactsPerVolley", 7),
                ("castEffect", fireball.FindProperty("castEffect").objectReferenceValue),
                ("missileEffect", fireball.FindProperty("missileEffect").objectReferenceValue),
                ("impactEffect", AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Effects/Skills/MageFlameBurst.prefab")));

            // 퀘스트: 마렌 장로의 '드래곤 우두머리 사냥'이 이 보스의 죽음을 센다
            EnemyQuestId questId = root.GetComponent<EnemyQuestId>();
            if (questId == null) questId = root.AddComponent<EnemyQuestId>();
            Set(questId, ("enemyId", DesertQuestTarget), ("stats", root.GetComponent<UnitStats>()));

            // 지옥불 파동: 1x1 → 3x3 → 5x5 → 7x7 → 11x11로 한 턴에 한 겹씩 번진다. 맞으면 최대 체력의 65%를 잃는다
            InfernoSettings inferno = root.GetComponent<InfernoSettings>();
            if (inferno == null) inferno = root.AddComponent<InfernoSettings>();
            Set(inferno, ("chance", 0.45f), ("triggerDistance", 4), ("damagePercentOfMaxHealth", 65f), ("cooldownTurns", 10),
                ("castEffect", fireball.FindProperty("castEffect").objectReferenceValue),
                ("flameEffect", AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Effects/Skills/MageFlameBurst.prefab")));
            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    // ================================================================ 마렌 장로 퀘스트: 2층 보스 다음에 4층 드래곤 보스

    private const string QuestFolder = "Assets/GameData/Quests";
    private const string DesertQuestTarget = "dragon_boss";

    // 스켈레톤 우두머리 사냥(2층)을 보고하면 같은 장로가 '드래곤 우두머리 사냥'(4층)을 준다.
    // 엔딩 화면은 이제 마지막 퀘스트인 드래곤 사냥 보상 때 뜬다. 다시 빌드해도 같은 에셋(GUID)을 고쳐 쓴다.
    private static string SetupDesertQuest()
    {
        QuestData skeleton = AssetDatabase.LoadAssetAtPath<QuestData>(QuestFolder + "/SkeletonBossHunt.asset");
        if (skeleton == null) return "quest: SkeletonBossHunt.asset missing, desert quest skipped";
        // 3층 골렘 퀘스트(GolemBossQuestInstaller)가 있으면 그 다음에 이어 붙인다: 해골 → 골렘 → 드래곤
        QuestData golem = AssetDatabase.LoadAssetAtPath<QuestData>(QuestFolder + "/GolemBossHunt.asset");
        QuestData previous = golem != null ? golem : skeleton;

        string path = QuestFolder + "/DesertBossHunt.asset";
        QuestData quest = AssetDatabase.LoadAssetAtPath<QuestData>(path);
        if (quest == null)
        {
            quest = ScriptableObject.CreateInstance<QuestData>();
            AssetDatabase.CreateAsset(quest, path);
        }
        quest.questId = "desert_boss_hunt";
        quest.displayName = "Dragon Boss Hunt";
        quest.description = "Defeat the great dragon ruling the Lizard & Dragon Desert on the fourth dungeon floor and report to Village Chief DEV Hyeongwoo.";
        quest.objectives = new[]
        {
            new QuestObjective { type = QuestObjectiveType.KillEnemy, targetId = DesertQuestTarget, requiredAmount = 1, description = "Defeat the dragon boss" }
        };
        quest.prerequisite = previous;
        quest.nextQuest = null;
        quest.showEndingOnReward = true;
        quest.experience = 1500;
        quest.gold = 400;
        quest.items = System.Array.Empty<QuestItemReward>();
        quest.returnToNpc = true;
        quest.offerText = "Beneath the crypt lies a scorching desert ruled by lizards and dragons. Slay the great dragon before its flames reach our village.";
        quest.inProgressText = "Defeat the great dragon on the fourth dungeon floor, then return to me.";
        quest.readyText = "The great dragon has fallen! Even the abyss will remember your name.";
        quest.completedText = golem != null
            ? "All four dungeon rulers have fallen. The village owes you everything, hero."
            : "All three dungeon rulers have fallen. The village owes you everything, hero.";
        EditorUtility.SetDirty(quest);

        // 바로 앞 퀘스트(골렘, 없으면 해골)를 보고하면 이 퀘스트로 이어지고, 엔딩은 4층 퀘스트로 옮긴다
        previous.nextQuest = quest;
        previous.showEndingOnReward = false;
        if (previous == skeleton)
            skeleton.completedText = "The necromancer is gone. But something even hotter stirs on the floor below.";
        EditorUtility.SetDirty(previous);
        AssetDatabase.SaveAssets();

        // 저장 파일이 새 퀘스트를 기억할 수 있게 저장 카탈로그를 다시 채운다
        PlayerSaveCatalogBuilder.Rebuild();
        return "quest: DEV Hyeongwoo (Village Chief) now offers Dragon Boss Hunt after " + previous.displayName + " (ending moved to the dragon quest)";
    }

    private static void Tint(GameObject root, Color tint, float scale)
    {
        Transform visual = root.transform.Find("Visual");
        if (visual == null) return;
        if (visual.TryGetComponent(out SpriteRenderer renderer)) renderer.color = tint;
        visual.localScale = Vector3.one * scale;
    }

    // ================================================================ 사막 소품: 1층처럼 방마다 조금씩 사막 장식, 상자는 2층처럼

    private const string PropFolder = DataFolder + "/Props";
    private const string DesertTileFolder = "Assets/Tilemaps/Tiles/NewBiomes";

    // 주황 박스·통·보물상자 (Data/PropTiles/Variants/Desert). 모두 그림이 한 칸 안에 들어가고, 한 칸만 막는다.
    // 보물상자 Small/Medium/Large는 Player의 chest01/02/03 Variants에 이미 등록돼 있어 1층 상자와 같은 보상 규칙을 쓴다.
    private const string DesertVariantFolder = "Assets/Data/PropTiles/Variants/Desert";
    private static readonly string[] DesertBreakables =
    {
        "Desert_Box_Medium_PropTile", "Desert_Box_Small_PropTile",
        "Desert_Barrel_Large_Closed_PropTile", "Desert_Barrel_Small_Closed_PropTile",
        "Desert_Barrel_Large_Open_PropTile", "Desert_Barrel_Small_Open_PropTile",
    };
    // 방 7~8개 중 하나 꼴로 보물상자 하나 (Small : Medium : Large = 4 : 1 : 9, 예전 Chest01~03 비율)
    private const double ChestRoomChance = 0.14;
    private static readonly (string name, int weight)[] ChestKinds =
        { ("Desert_Chest_Small_PropTile", 4), ("Desert_Chest_Medium_PropTile", 1), ("Desert_Chest_Large_PropTile", 9) };
    // 일반 방에 흩어 놓는 박스·통 수 (시작 방은 1~2개, 보스 방은 없음)
    private const int MinBreakables = 2, MaxBreakables = 5;

    // 사막 장식 수치 (1층 GoblinRoomDecorProfile 기본값을 참고해서 조금 적게)
    private const double StructureChance = 0.4;     // 일반 방에 큰 구조물(오두막·피라미드·바위 동굴)이 하나 놓일 확률
    private const int MinObstacles = 1, MaxObstacles = 3; // 일반 방의 1칸짜리 장애물(마른 나무·바위·석주·횃불) 수
    private const double SmallDecorChance = 0.02;   // 칸마다 작은 장식(선인장·막대)이 놓일 확률 (지나갈 수 있음)
    private const int DoorClearance = 3;            // 문에서 이만큼(칸) 안쪽은 비워 둔다

    // 사막 시트 그림 번호 (Tiles_Desert_Ice_번호). 아래 줄이 바닥에 닿는 칸, 위 줄은 그 위 칸
    private static readonly int[][][] DesertStructures =
    {
        new[] { new[] { 46 }, new[] { 70 } },                 // 작은 오두막
        new[] { new[] { 47 }, new[] { 71 } },                 // 문 달린 오두막
        new[] { new[] { 53 }, new[] { 77 } },                 // 벽돌 오두막
        new[] { new[] { 48, 49 }, new[] { 72, 73 } },         // 넓은 오두막
        new[] { new[] { 50, 51, 52 }, new[] { 74, 75, 76 } }, // 피라미드
        new[] { new[] { 123, 124, 125 } },                    // 바위 동굴
    };
    // 1칸 장애물: (바닥 칸 그림, 위 칸 그림 또는 -1)
    private static readonly (int bottom, int top)[] DesertObstacles =
    {
        (126, 106), (127, 107), (128, -1), // 마른 나무
        (164, -1),                         // 둥근 바위
        (108, 94),                         // 석주
        (129, -1),                         // 횃불
    };
    // 지나갈 수 있는 작은 장식: 선인장 셋, 작은 막대
    private static readonly int[] DesertSmallDecor = { 147, 148, 149, 132 };

    // 사막 시트에서 '물건'인 그림. 1층 타일을 모양으로 바꿀 때 이 그림이 바닥·벽·장식으로 섞여 들어가지 않게 뺀다
    // (오두막·피라미드·나무상자 46~58, 70~81 / 계단·문·석주·보물상자 90~97 / 나무·석주 106~108 / 동굴·나무·횃불 123~132 / 선인장 147~149 / 바위 164)
    private static readonly (int from, int to)[] ObjectSprites =
        { (46, 58), (70, 81), (90, 97), (106, 108), (123, 132), (147, 149), (164, 164) };

    private static readonly Dictionary<TileBase, PropTile> DesertProps = new();

    private static bool IsObjectSprite(Sprite sprite)
    {
        if (sprite == null || !sprite.name.StartsWith("Tiles_Desert_Ice_")) return false;
        if (!int.TryParse(sprite.name.Substring("Tiles_Desert_Ice_".Length), out int index)) return false;
        return ObjectSprites.Any(range => index >= range.from && index <= range.to);
    }

    private static Tile DesertTile(int index) =>
        AssetDatabase.LoadAssetAtPath<Tile>(DesertTileFolder + "/Tiles_Desert_Ice_" + index + ".asset");

    // 사막 그림 타일을 지나갈 수 없는 장식 PropTile로 만든다 (Data/DungeonFloors/Desert/Props/<그림>_Block)
    private static PropTile DesertProp(Tile tile)
    {
        if (DesertProps.TryGetValue(tile, out PropTile cached)) return cached;

        EnsureFolder(PropFolder);
        string path = PropFolder + "/" + tile.name + "_Block.asset";
        PropTile prop = AssetDatabase.LoadAssetAtPath<PropTile>(path);
        if (prop == null)
        {
            prop = ScriptableObject.CreateInstance<PropTile>();
            AssetDatabase.CreateAsset(prop, path);
        }
        prop.sprite = tile.sprite;
        prop.color = tile.color;
        prop.colliderType = Tile.ColliderType.None;
        prop.blocksMovement = true;
        prop.blocksVision = false;
        prop.interaction = PropInteractionKind.None;
        prop.hitsToBreak = 1;
        EditorUtility.SetDirty(prop);
        DesertProps[tile] = prop;
        return prop;
    }

    // 방 하나의 소품을 정리한다 (방 이름으로 정한 난수라 다시 빌드해도 같은 결과)
    private static void MakeDesertProps(RoomPreset room, string roomName)
    {
        if (room == null || room.props == null) return;
        var random = new System.Random(StableHash(roomName));

        // 1층에서 복사해 온 풀·꽃·나무·천막·건물과 초록 박스·통·상자(2칸짜리 포함)는 모두 지운다
        ClearTiles(room.groundDecor);
        ClearTiles(room.overlays);
        ClearTiles(room.opaqueProps);
        ClearTiles(room.props);

        DecorateDesertRoom(room, random);

        // 주황 박스·통과 보물상자를 빈 칸에 한 칸씩 랜덤으로 놓는다
        RoomType type = room.data != null ? room.data.roomType : RoomType.Normal;
        if (type == RoomType.Boss) return;
        int count = type == RoomType.Start ? random.Next(1, 3) : random.Next(MinBreakables, MaxBreakables + 1);
        for (int i = 0; i < count; i++)
            PlaceSingleCellProp(room, random, DesertPropTile(DesertBreakables[random.Next(DesertBreakables.Length)]));

        if (type != RoomType.Start && random.NextDouble() < ChestRoomChance)
            PlaceSingleCellProp(room, random, DesertPropTile(PickChest(random)));
    }

    private static PropTile DesertPropTile(string name) =>
        AssetDatabase.LoadAssetAtPath<PropTile>(DesertVariantFolder + "/" + name + ".asset");

    private static string PickChest(System.Random random)
    {
        int roll = random.Next(ChestKinds.Sum(kind => kind.weight));
        foreach (var (name, weight) in ChestKinds)
        {
            if (roll < weight) return name;
            roll -= weight;
        }
        return ChestKinds[0].name;
    }

    // 사막 박스·통·상자가 정확히 한 칸만 차지하게 한다.
    // 사막 박스 Medium/Small은 그림이 한 칸 안에 다 들어가는데 위 칸(0,1)까지 막도록 설정돼 있어서 비운다.
    private static void MakeDesertPropsSingleCell()
    {
        foreach (string name in DesertBreakables.Concat(ChestKinds.Select(kind => kind.name)))
        {
            PropTile tile = DesertPropTile(name);
            if (tile == null) { Debug.LogWarning("DesertFloorBuilder: missing " + name); continue; }
            tile.additionalFootprintCells = new Vector2Int[0];
            tile.groupPart = PropGroupPart.Single;
            EditorUtility.SetDirty(tile);
        }
    }

    private static void ClearTiles(Tilemap tilemap)
    {
        if (tilemap == null) return;
        tilemap.ClearAllTiles();
    }

    // 1층(GoblinRoomAutoDecorEditor)과 같은 방식: 큰 장애물을 먼저 놓고 길이 막히면 되돌린 뒤, 작은 장식을 흩뿌린다
    private static void DecorateDesertRoom(RoomPreset room, System.Random random)
    {
        var doors = new List<Vector3Int>();
        foreach (Vector2Int direction in DungeonMap.Directions4)
            if (room.HasDoor(direction) && room.TryGetDoorCell(direction, out Vector3Int door)) doors.Add(door);

        // 시작 방과 보스 방은 싸울 자리를 넓게 비워 둔다 (작은 장식만)
        bool normalRoom = room.data == null || room.data.roomType == RoomType.Normal || room.data.roomType == RoomType.Branch;
        if (normalRoom)
        {
            if (random.NextDouble() < StructureChance)
                TryPlaceStamp(room, random, doors, DesertStructures[random.Next(DesertStructures.Length)], true, 20);

            int obstacles = random.Next(MinObstacles, MaxObstacles + 1);
            for (int i = 0; i < obstacles; i++)
            {
                (int bottom, int top) = DesertObstacles[random.Next(DesertObstacles.Length)];
                int[][] rows = top >= 0 ? new[] { new[] { top }, new[] { bottom } } : new[] { new[] { bottom } };
                TryPlaceStamp(room, random, doors, rows, false, 12);
            }
        }

        foreach (Vector2Int position in room.SourceBounds.allPositionsWithin)
        {
            Vector3Int cell = (Vector3Int)position;
            if (!OpenFloor(room, cell) || NearDoor(cell, doors, 1)) continue;
            if (random.NextDouble() < SmallDecorChance)
                room.groundDecor.SetTile(cell, DesertTile(DesertSmallDecor[random.Next(DesertSmallDecor.Length)]));
        }
    }

    // rows[0]이 맨 위 줄. 맨 아래 줄은 막는 소품(Props)으로 놓는다. 위 줄은 건물이면(blockAllRows) 역시 막고,
    // 나무·석주의 윗부분이면 그 위에 겹쳐 그리는 장식(Overlays, 지나갈 수 있음)으로 놓는다.
    // 놓을 칸과 그 둘레 1칸이 모두 빈 바닥이어야 하고, 놓은 뒤 방의 길이 끊기면 되돌린다.
    private static bool TryPlaceStamp(RoomPreset room, System.Random random, List<Vector3Int> doors, int[][] rows, bool blockAllRows, int tries)
    {
        RectInt bounds = room.SourceBounds;
        int width = rows[rows.Length - 1].Length;
        int height = rows.Length;
        Vector2 center = bounds.center;

        for (int attempt = 0; attempt < tries; attempt++)
        {
            var origin = new Vector3Int(random.Next(bounds.xMin + 2, bounds.xMax - 1 - width), random.Next(bounds.yMin + 2, bounds.yMax - 1 - height), 0);
            if (Mathf.Abs(origin.x - center.x) + Mathf.Abs(origin.y - center.y) < 4f) continue;

            bool free = true;
            for (int x = -1; x <= width && free; x++)
                for (int y = -1; y <= height && free; y++)
                {
                    Vector3Int cell = origin + new Vector3Int(x, y, 0);
                    free = OpenFloor(room, cell) && !room.overlays.HasTile(cell) && !NearDoor(cell, doors, DoorClearance);
                }
            if (!free) continue;

            var placedProps = new List<Vector3Int>();
            var placedOverlays = new List<Vector3Int>();
            for (int row = 0; row < height; row++)
                for (int x = 0; x < rows[row].Length; x++)
                {
                    Tile tile = DesertTile(rows[row][x]);
                    if (tile == null) continue;
                    Vector3Int cell = origin + new Vector3Int(x, height - 1 - row, 0);
                    if (row == height - 1 || blockAllRows) { room.props.SetTile(cell, DesertProp(tile)); placedProps.Add(cell); }
                    else { room.overlays.SetTile(cell, tile); placedOverlays.Add(cell); }
                }

            if (RoomPresetValidator.ValidatePreset(room, out _)) return true;
            foreach (Vector3Int cell in placedProps) room.props.SetTile(cell, null);
            foreach (Vector3Int cell in placedOverlays) room.overlays.SetTile(cell, null);
        }
        return false;
    }

    private static bool NearDoor(Vector3Int cell, List<Vector3Int> doors, int radius) =>
        doors.Any(door => Mathf.Abs(cell.x - door.x) + Mathf.Abs(cell.y - door.y) <= radius);

    // 빈 바닥 칸 하나에 한 칸짜리 소품(박스·통·상자)을 놓는다.
    // 그 칸과 둘레 8칸이 모두 비어 있어야 해서 소품끼리 붙어 2칸짜리처럼 보이지 않고, 문 앞은 비워 둔다.
    // 놓은 뒤 방의 길이 끊기면 되돌리고 다른 칸을 고른다.
    private static bool PlaceSingleCellProp(RoomPreset room, System.Random random, PropTile tile)
    {
        if (tile == null) return false;
        var doors = new List<Vector3Int>();
        foreach (Vector2Int direction in DungeonMap.Directions4)
            if (room.HasDoor(direction) && room.TryGetDoorCell(direction, out Vector3Int door)) doors.Add(door);

        var candidates = new List<Vector3Int>();
        foreach (Vector2Int position in room.SourceBounds.allPositionsWithin)
        {
            Vector3Int cell = (Vector3Int)position;
            if (NearDoor(cell, doors, DoorClearance) || room.overlays.HasTile(cell)) continue;
            bool free = true;
            for (int x = -1; x <= 1 && free; x++)
                for (int y = -1; y <= 1 && free; y++)
                    free = OpenFloor(room, cell + new Vector3Int(x, y, 0));
            if (free) candidates.Add(cell);
        }

        for (int attempt = 0; attempt < 12 && candidates.Count > 0; attempt++)
        {
            int index = random.Next(candidates.Count);
            Vector3Int cell = candidates[index];
            candidates.RemoveAt(index);
            room.props.SetTile(cell, tile);
            if (RoomPresetValidator.ValidatePreset(room, out _)) return true;
            room.props.SetTile(cell, null);
        }
        return false;
    }

    private static bool OpenFloor(RoomPreset room, Vector3Int cell) =>
        room.floor != null && room.floor.HasTile(cell) &&
        (room.walls == null || !room.walls.HasTile(cell)) &&
        !room.props.HasTile(cell) &&
        (room.opaqueProps == null || !room.opaqueProps.HasTile(cell));

    private static int StableHash(string text)
    {
        unchecked
        {
            int hash = 17;
            foreach (char c in text) hash = hash * 31 + c;
            return hash;
        }
    }

    // 예전 빌드가 플레이어에 등록한 사막 전용 상자(오두막 그림)를 지운다. 이제 상자는 2층과 같은 Chest01~03이라
    // 플레이어의 기본 상자 규칙(음식·장비 + HP·MP에 따른 물약)을 그대로 쓴다
    private static string CleanDesertChestRules()
    {
        const string playerPath = "Assets/Prefabs/Player/Player.prefab";
        GameObject root = PrefabUtility.LoadPrefabContents(playerPath);
        int removed = 0;
        try
        {
            var so = new SerializedObject(root.GetComponent<PlayerPropInteractor>());
            so.FindProperty("extraChestTiles").arraySize = 0;
            SerializedProperty loot = so.FindProperty("chestLoot");
            for (int i = loot.arraySize - 1; i >= 0; i--)
            {
                UnityEngine.Object chest = loot.GetArrayElementAtIndex(i).FindPropertyRelative("chest").objectReferenceValue;
                if (chest != null && AssetDatabase.GetAssetPath(chest).StartsWith(PropFolder))
                {
                    loot.DeleteArrayElementAtIndex(i);
                    removed++;
                }
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root, playerPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        return $"chests: Chest01~03 like floor 2 (removed {removed} old desert chest loot rules)";
    }

    // ================================================================ 사막 타일·방

    // 시트 A 위쪽(초록) 타일 → 시트 B 위쪽(주황)에서 모양이 가장 닮은 타일.
    // 두 시트는 거의 같은 배치지만 주황 쪽 견본 방이 한 줄 짧고 장식 위치도 조금 달라서, 같은 자리만 보면 빈칸·엉뚱한 타일이 생긴다.
    // 그래서 칸마다 투명도와 밝기 무늬를 비교해 가장 비슷한 칸을 고른다 (같은 자리가 충분히 비슷하면 같은 자리를 쓴다).
    private static Dictionary<TileBase, TileBase> DesertTileMap()
    {
        Texture2D pixelsA = ReadPixels(SheetA);
        Texture2D pixelsB = ReadPixels(SheetB);
        var greens = new List<Tile>();
        var deserts = new List<(Tile tile, string key, float[] feature)>();
        foreach (string guid in AssetDatabase.FindAssets("t:Tile", new[] { "Assets/Tilemaps/Tiles" }))
        {
            Tile tile = AssetDatabase.LoadAssetAtPath<Tile>(AssetDatabase.GUIDToAssetPath(guid));
            if (tile == null || tile.sprite == null) continue;
            string key = PixelKey(tile, out int imageY);
            if (imageY >= SheetHalf) continue;
            if (key.StartsWith(SheetA + ":")) greens.Add(tile);
            else if (key.StartsWith(SheetB + ":") && !IsObjectSprite(tile.sprite) && !deserts.Any(d => d.key == key))
                deserts.Add((tile, key.Substring(SheetB.Length), Feature(pixelsB, tile)));
        }

        var map = new Dictionary<TileBase, TileBase>();
        foreach (Tile green in greens)
        {
            float[] feature = Feature(pixelsA, green);
            string samePlace = PixelKey(green, out _).Substring(SheetA.Length);
            Tile best = null, same = null;
            float bestScore = float.MaxValue, sameScore = float.MaxValue;
            foreach (var desert in deserts)
            {
                float score = Difference(feature, desert.feature);
                if (score < bestScore) { bestScore = score; best = desert.tile; }
                if (desert.key == samePlace) { sameScore = score; same = desert.tile; }
            }
            Tile chosen = same != null && sameScore <= bestScore * 1.15f + 0.02f ? same : best;
            if (chosen != null) map[green] = chosen;
        }
        UnityEngine.Object.DestroyImmediate(pixelsA);
        UnityEngine.Object.DestroyImmediate(pixelsB);
        return map;
    }

    // 시트를 읽기 전용 설정을 건드리지 않고 파일에서 바로 읽는다
    private static Texture2D ReadPixels(string sheet)
    {
        var texture = new Texture2D(2, 2);
        texture.LoadImage(File.ReadAllBytes(sheet));
        return texture;
    }

    // 32x32 칸: 앞 1024개는 투명도, 뒤 1024개는 칸 안에서 0~1로 늘린 밝기
    private static float[] Feature(Texture2D pixels, Tile tile)
    {
        Rect rect = tile.sprite.rect;
        var feature = new float[2048];
        float min = 1f, max = 0f;
        for (int y = 0; y < 32; y++)
            for (int x = 0; x < 32; x++)
            {
                Color c = pixels.GetPixel((int)rect.x + x, (int)rect.y + y);
                float lum = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
                feature[y * 32 + x] = c.a;
                feature[1024 + y * 32 + x] = lum;
                if (c.a > 0.5f) { min = Mathf.Min(min, lum); max = Mathf.Max(max, lum); }
            }
        float range = Mathf.Max(0.05f, max - min);
        for (int i = 1024; i < 2048; i++) feature[i] = Mathf.Clamp01((feature[i] - min) / range);
        return feature;
    }

    private static float Difference(float[] a, float[] b)
    {
        float alpha = 0f, shape = 0f;
        int both = 0;
        for (int i = 0; i < 1024; i++)
        {
            alpha += Mathf.Abs(a[i] - b[i]);
            if (a[i] > 0.5f && b[i] > 0.5f) { shape += Mathf.Abs(a[1024 + i] - b[1024 + i]); both++; }
        }
        return alpha / 1024f * 2f + (both > 0 ? shape / both : 1f);
    }

    private static string PixelKey(Tile tile, out int imageY)
    {
        Texture2D texture = tile.sprite.texture;
        Rect rect = tile.sprite.rect;
        imageY = texture.height - (int)rect.y - (int)rect.height;
        return AssetDatabase.GetAssetPath(texture) + ":" + (int)rect.x + ":" + imageY;
    }

    private static DungeonTileSet DesertTileSet(Dictionary<TileBase, TileBase> toDesert)
    {
        string path = DataFolder + "/DesertOrangeTiles.asset";
        CopyKeepGuid("Assets/Data/DungeonFloors/Goblins/GoblinGreenTiles.asset", path);
        DungeonTileSet set = AssetDatabase.LoadAssetAtPath<DungeonTileSet>(path);
        var so = new SerializedObject(set);
        SerializedProperty it = so.GetIterator();
        while (it.Next(true))
            if (it.propertyType == SerializedPropertyType.ObjectReference && it.objectReferenceValue is TileBase tile &&
                toDesert.TryGetValue(tile, out TileBase desert))
                it.objectReferenceValue = desert;
        so.ApplyModifiedPropertiesWithoutUndo();
        return set;
    }

    private static RoomPresetLibrary DesertRooms(Dictionary<TileBase, TileBase> toDesert, out int rooms, out int swapped)
    {
        GridPathGenerator goblinGenerator = AssetDatabase.LoadAssetAtPath<GridPathGenerator>("Assets/Data/DungeonFloors/Goblins/GoblinFloorGenerator.asset");
        RoomPresetLibrary goblinLibrary = (RoomPresetLibrary)new SerializedObject(goblinGenerator).FindProperty("roomLibrary").objectReferenceValue;
        SerializedProperty sourceList = new SerializedObject(goblinLibrary).FindProperty("roomPrefabs");

        string libraryPath = DataFolder + "/DesertRoomLibrary.asset";
        CopyKeepGuid(AssetDatabase.GetAssetPath(goblinLibrary), libraryPath);
        RoomPresetLibrary library = AssetDatabase.LoadAssetAtPath<RoomPresetLibrary>(libraryPath);
        var librarySo = new SerializedObject(library);
        SerializedProperty list = librarySo.FindProperty("roomPrefabs");

        rooms = 0;
        swapped = 0;
        for (int i = 0; i < sourceList.arraySize; i++)
        {
            RoomPreset source = sourceList.GetArrayElementAtIndex(i).objectReferenceValue as RoomPreset;
            if (source == null) continue;
            string sourcePath = AssetDatabase.GetAssetPath(source);
            string name = Path.GetFileNameWithoutExtension(sourcePath);
            name = name.StartsWith("G1_") ? "D3_" + name.Substring(3) : "D3_" + name;
            string path = RoomFolder + "/" + name + ".prefab";
            CopyPrefab(sourcePath, path);

            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                root.name = name;
                foreach (Tilemap tilemap in root.GetComponentsInChildren<Tilemap>(true))
                    foreach (Vector3Int cell in tilemap.cellBounds.allPositionsWithin)
                    {
                        TileBase tile = tilemap.GetTile(cell);
                        if (tile != null && toDesert.TryGetValue(tile, out TileBase desert))
                        {
                            tilemap.SetTile(cell, desert);
                            swapped++;
                        }
                    }
                MakeDesertProps(root.GetComponent<RoomPreset>(), name);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }

            list.GetArrayElementAtIndex(i).objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<RoomPreset>();
            rooms++;
        }
        librarySo.ApplyModifiedPropertiesWithoutUndo();
        return library;
    }

    private static GridPathGenerator DesertGenerator(RoomPresetLibrary library)
    {
        string path = DataFolder + "/DesertFloorGenerator.asset";
        CopyKeepGuid("Assets/Data/DungeonFloors/Goblins/GoblinFloorGenerator.asset", path);
        GridPathGenerator generator = AssetDatabase.LoadAssetAtPath<GridPathGenerator>(path);
        Set(generator, ("roomLibrary", library));
        return generator;
    }

    // ================================================================ 4층 씬

    private static void BuildScene()
    {
        CopyKeepGuid(SourceScene, ScenePath);
        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

        // 씬 파일을 다시 읽으면 앞에서 불러 둔 에셋 참조가 끊어진다. 씬을 연 다음에 경로로 불러서 넣는다
        GridPathGenerator generator = AssetDatabase.LoadAssetAtPath<GridPathGenerator>(DataFolder + "/DesertFloorGenerator.asset");
        DungeonTileSet tileSet = AssetDatabase.LoadAssetAtPath<DungeonTileSet>(DataFolder + "/DesertOrangeTiles.asset");
        List<EnemyController> lizards = Lizards.Select(l => LoadEnemy(LizardFolder, l.name)).ToList();
        List<EnemyController> dragons = Dragons.Select(d => LoadEnemy(DragonFolder, d.name)).ToList();
        EnemyController boss = LoadEnemy(DragonFolder, Boss.name);

        // 맵 크기는 1층과 같은 Easy 배치(방 8개 안팎). 대신 방마다 몬스터 무리를 크게 넣어 어렵게 한다
        DungeonBuilder builder = UnityEngine.Object.FindAnyObjectByType<DungeonBuilder>();
        Set(builder, ("generator", generator), ("tileSet", tileSet));

        EntitySpawner spawner = UnityEngine.Object.FindAnyObjectByType<EntitySpawner>();
        var spawnerSo = new SerializedObject(spawner);
        SetList(spawnerSo.FindProperty("lizardPrefabs"), lizards);
        SetList(spawnerSo.FindProperty("dragonPrefabs"), dragons);
        spawnerSo.FindProperty("dragonBossPrefab").objectReferenceValue = boss;
        spawnerSo.ApplyModifiedPropertiesWithoutUndo();

        // 보스가 쓰러진 자리에 마을로 돌아가는 포탈 (4층이 지금은 마지막 층)
        ScenePortal portal = UnityEngine.Object.FindObjectsByType<ScenePortal>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(p => p.name == "Passage_To_Floor_02");
        if (portal != null)
        {
            portal.name = "Portal_ReturnToTown_AfterDragon";
            Set(portal, ("targetScene", "Town"), ("targetSpawnId", "Start"));
        }

        DungeonEntityPlacer placer = UnityEngine.Object.FindAnyObjectByType<DungeonEntityPlacer>();
        var placerSo = new SerializedObject(placer);
        placerSo.FindProperty("faction").enumValueIndex = (int)EnemyFaction.Dragon;
        SerializedProperty roomFactions = placerSo.FindProperty("roomFactions");
        roomFactions.arraySize = 2;
        roomFactions.GetArrayElementAtIndex(0).enumValueIndex = (int)EnemyFaction.Lizard;
        roomFactions.GetArrayElementAtIndex(1).enumValueIndex = (int)EnemyFaction.Dragon;
        // 몬스터는 방마다 3~4마리, 방 구석구석으로 서로 멀리 떨어뜨려 놓는다 (개체가 강하다)
        placerSo.FindProperty("minPackSize").intValue = 3;
        placerSo.FindProperty("maxPackSize").intValue = 4;
        placerSo.FindProperty("spreadSpacing").intValue = 4;
        // 보스 방은 DesertBossArena가 맡는다 (Placer는 보스·포탈을 다루지 않는다)
        placerSo.FindProperty("spawnBoss").boolValue = false;
        placerSo.FindProperty("bossEscortCount").intValue = 0;
        placerSo.FindProperty("nextFloorPortal").objectReferenceValue = null;
        placerSo.ApplyModifiedPropertiesWithoutUndo();

        DesertBossArena arena = placer.GetComponent<DesertBossArena>();
        if (arena == null) arena = placer.gameObject.AddComponent<DesertBossArena>();
        var arenaSo = new SerializedObject(arena);
        arenaSo.FindProperty("dungeonBuilder").objectReferenceValue = builder;
        arenaSo.FindProperty("entitySpawner").objectReferenceValue = spawner;
        arenaSo.FindProperty("exitPortal").objectReferenceValue = portal;
        arenaSo.FindProperty("lizardChief").objectReferenceValue = LoadEnemy(ArenaFolder, "LizardChief");
        SetList(arenaSo.FindProperty("lizardMinions"), new[] { "LizardSword", "LizardSpear", "LizardTrident", "LizardMaiden" }
            .Select(n => LoadEnemy(ArenaFolder, "Arena_" + n)).ToList());
        arenaSo.FindProperty("dragonBoss").objectReferenceValue = boss;
        SetList(arenaSo.FindProperty("dragonMinions"), Dragons.Select(d => LoadEnemy(ArenaFolder, "Arena_" + d.name)).ToList());
        // 처음엔 리자드 우두머리 혼자. 부하는 우두머리가 돌 피부를 쓸 때 소환된다
        arenaSo.FindProperty("minionsPerPack").intValue = 0;
        arenaSo.FindProperty("dragonMinionCount").intValue = 3;
        arenaSo.FindProperty("maxAliveLizards").intValue = 8;
        arenaSo.FindProperty("summonEffect").objectReferenceValue = Fx("Weapon/HeavyImpact");
        var tileSetSo = new SerializedObject(tileSet);
        arenaSo.FindProperty("rubbleTile").objectReferenceValue = tileSetSo.FindProperty("wall.face").objectReferenceValue;
        arenaSo.FindProperty("collapseEffect").objectReferenceValue = new SerializedObject(
            AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Enemies/Goblins/Gob4.prefab").GetComponent<ChargeSettings>())
            .FindProperty("hitEffect").objectReferenceValue;
        arenaSo.ApplyModifiedPropertiesWithoutUndo();

        // 1층의 고블린 보스 출구(계단 + 마을 포탈)는 4층에서는 쓰지 않는다
        DemoBossExits exits = placer.GetComponent<DemoBossExits>();
        if (exits != null) UnityEngine.Object.DestroyImmediate(exits);

        // 1층 씬에만 있는 처음 안내(함정·박스 튜토리얼, 화살표, 안내창)는 지운다
        DestroyRoots<DungeonTrapTutorial>();
        DestroyRoots<DungeonLootTutorial>();
        DestroyRoots<TutorialMarker>();
        DestroyRoots<Abyss.UI.TutorialHint>();

        // 맵 이름 배너 (1층 씬에 직접 적혀 있던 이름을 바꾼다)
        foreach (Abyss.UI.MapNameDisplay display in UnityEngine.Object.FindObjectsByType<Abyss.UI.MapNameDisplay>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            Set(display, ("mapName", DisplayName));

        // 사막의 따뜻한 빛
        foreach (UnityEngine.Rendering.Universal.Light2D light in UnityEngine.Object.FindObjectsByType<UnityEngine.Rendering.Universal.Light2D>(FindObjectsSortMode.None))
            if (light.lightType == UnityEngine.Rendering.Universal.Light2D.LightType.Global)
                light.color = new Color(1f, 0.9f, 0.76f);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    // ================================================================ 2층 계단

    private static string AddFloor2Stairs()
    {
        Scene scene = EditorSceneManager.OpenScene(Floor2Scene, OpenSceneMode.Single);
        DungeonEntityPlacer placer = UnityEngine.Object.FindAnyObjectByType<DungeonEntityPlacer>();
        DungeonBuilder builder = UnityEngine.Object.FindAnyObjectByType<DungeonBuilder>();
        EntitySpawner spawner = UnityEngine.Object.FindAnyObjectByType<EntitySpawner>();
        if (placer == null || builder == null || spawner == null) return "floor 2: placer/builder/spawner missing (skipped)";

        var placerSo = new SerializedObject(placer);
        ScenePortal portal = placerSo.FindProperty("nextFloorPortal").objectReferenceValue as ScenePortal;
        if (portal == null) return "floor 2: no boss portal (skipped)";
        portal.name = "Passage_To_Floor_03";
        placerSo.FindProperty("portalOpenedMessage").stringValue = "The stairs to Floor 3 are open.";
        placerSo.ApplyModifiedPropertiesWithoutUndo();

        DemoBossExits exits = placer.GetComponent<DemoBossExits>();
        if (exits == null) exits = placer.gameObject.AddComponent<DemoBossExits>();
        var so = new SerializedObject(exits);
        so.FindProperty("dungeonBuilder").objectReferenceValue = builder;
        so.FindProperty("entitySpawner").objectReferenceValue = spawner;
        so.FindProperty("nextFloorPortal").objectReferenceValue = portal;
        so.FindProperty("townPortalPrefab").objectReferenceValue =
            AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/World/Portal.prefab").GetComponent<ScenePortal>();
        so.FindProperty("stairsOverlay").objectReferenceValue = builder.GroundDecor;
        so.FindProperty("stairsTile").objectReferenceValue =
            AssetDatabase.LoadAssetAtPath<TileBase>("Assets/Tilemaps/Tiles/Old Tiles/Tiles(32x32_Slice)_295.asset");
        so.FindProperty("markGoblinBossCleared").boolValue = false;
        // 2층 계단은 3층(골렘)으로 간다. 4층(사막)은 3층 석문 계단에서 간다 (GolemFloorBuilder)
        so.FindProperty("nextFloorScene").stringValue = GolemFloorBuilder.SceneName;
        so.FindProperty("openedMessage").stringValue = "Floor 3 stairs and the Town return portal are now open.";
        so.FindProperty("sign.prefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<FloatingText>("Assets/Prefabs/FloatingText.prefab");
        so.FindProperty("nextFloorSignText").stringValue = "Floor 3 Stairs";
        so.FindProperty("townSignText").stringValue = "To Town";
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        return "floor 2: stairs to " + GolemFloorBuilder.SceneName + " where the Necromancer falls";
    }

    // ================================================================ 도우미

    private static EnemyController LoadEnemy(string folder, string name) =>
        AssetDatabase.LoadAssetAtPath<GameObject>(folder + "/" + name + ".prefab").GetComponent<EnemyController>();

    private static void CopyPrefab(string from, string to) => CopyKeepGuid(from, to);

    // 처음에는 복사하고, 이미 있으면 내용만 덮어써서 GUID(.meta)를 그대로 둔다.
    // 지우고 다시 만들면 GUID가 바뀌어 씬·버전 관리의 참조가 끊어진다
    private static void CopyKeepGuid(string from, string to)
    {
        if (!File.Exists(to))
        {
            if (!AssetDatabase.CopyAsset(from, to)) throw new Exception("Could not copy " + from + " to " + to);
            return;
        }
        File.Copy(from, to, true);
        AssetDatabase.ImportAsset(to, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
        UnityEngine.Object main = AssetDatabase.LoadMainAssetAtPath(to);
        string name = Path.GetFileNameWithoutExtension(to);
        if (main != null && !(main is SceneAsset) && main.name != name)
        {
            main.name = name;
            EditorUtility.SetDirty(main);
        }
    }

    private static T CopyComponent<T>(string fromPrefab, GameObject target) where T : Component
    {
        T source = AssetDatabase.LoadAssetAtPath<GameObject>(fromPrefab).GetComponent<T>();
        T added = target.AddComponent<T>();
        EditorUtility.CopySerialized(source, added);
        return added;
    }

    private static void DestroyRoots<T>() where T : Component
    {
        foreach (T found in UnityEngine.Object.FindObjectsByType<T>(FindObjectsInactive.Include))
            if (found != null) UnityEngine.Object.DestroyImmediate(found.gameObject);
    }

    private static void RemoveComponent<T>(GameObject root) where T : Component
    {
        T found = root.GetComponent<T>();
        if (found != null) UnityEngine.Object.DestroyImmediate(found, true);
    }

    private static void Set(UnityEngine.Object target, params (string field, object value)[] values)
    {
        if (target == null) return;
        var so = new SerializedObject(target);
        foreach (var (field, value) in values)
        {
            SerializedProperty p = so.FindProperty(field);
            if (p == null) { Debug.LogWarning($"{target.name}: no field '{field}'"); continue; }
            switch (value)
            {
                case int i when p.propertyType == SerializedPropertyType.Enum: p.enumValueIndex = i; break;
                case int i: p.intValue = i; break;
                case float f: p.floatValue = f; break;
                case bool b: p.boolValue = b; break;
                case string s: p.stringValue = s; break;
                default: p.objectReferenceValue = value as UnityEngine.Object; break;
            }
        }
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetList<T>(SerializedProperty list, IList<T> values) where T : UnityEngine.Object
    {
        list.arraySize = values.Count;
        for (int i = 0; i < values.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
    }

    private static void AddToBuildSettings(string path)
    {
        var scenes = EditorBuildSettings.scenes.ToList();
        if (scenes.Any(s => s.path == path)) return;
        scenes.Add(new EditorBuildSettingsScene(path, true));
        EditorBuildSettings.scenes = scenes.ToArray();
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}

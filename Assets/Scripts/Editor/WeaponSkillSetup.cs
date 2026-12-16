using System;
using System.IO;
using System.Linq;
using Abyss.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// 전사·궁수·도적 액티브 스킬 12개를 실제 무기 스킬로 연결하는 일회성 설정 도구.
// - 이미 무기 스킬 모양(shape)이 정해진 스킬 에셋은 건너뛴다. 디자이너가 바꾼 수치를 덮어쓰지 않는다.
// - 연출 프리팹·활 아이템은 같은 경로에 없을 때만 만든다. 목록과 참조는 비어 있을 때만 추가·연결한다.
// - 에셋 GUID, skillId, 선행 스킬, 시작 스킬, 핫바는 바꾸지 않는다.
public static class WeaponSkillSetup
{
    private const string EffectFolder = "Assets/Prefabs/Effects/Skills/Weapon";
    private const string SwordSheet = "Assets/Art/AbyssDungeon/Interaction_Animations/Sword(64x64).png";
    private const string PulseSheet = "Assets/Art/AbyssDungeon/Interaction_Animations/Pulse(32x32).png";
    private const string WeaponSheet = "Assets/Art/AbyssDungeon/Items/Weapons/SelectedWeapons.png";
    private const string RendererSource = "Assets/Prefabs/Effects/Skills/MeleePreview.prefab";
    private const string HudPath = "Assets/Prefabs/AbyssHUD.prefab";
    private const string PlayerPath = "Assets/Prefabs/Player/Player.prefab";
    private const string BowEquipmentPath = "Assets/GameData/Equipment/Weapons/Bow_Bronze.asset";
    private const string BowItemPath = "Assets/GameData/Items/Weapons/Bow_Bronze.asset";

    private static readonly Color WarriorTint = new(1f, 0.92f, 0.8f);
    private static readonly Color ArcherTint = new(1f, 0.96f, 0.82f);
    private static readonly Color PiercingTint = new(0.75f, 0.9f, 1f);
    private static readonly Color RogueTint = new(0.82f, 0.62f, 1f);

    private sealed class Effects
    {
        public SkillEffectView sweep, thrust, overhead, heavyImpact, smallImpact, arrow, dagger, rogueSlash, rogueFan;
    }

    [MenuItem("Abyss UI/Setup Warrior Archer Rogue Skills (one-time)")]
    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play Mode first.");
        // 이 도구가 고치는 프리팹이 프리팹 편집 화면에 열려 있으면(저장 여부와 무관하게) 멈춘다.
        // 열린 화면이 나중에 저장되면서 적용 결과를 덮어쓰는 일을 막는다.
        var stage = PrefabStageUtility.GetCurrentPrefabStage();
        if (stage != null && (stage.assetPath == HudPath || stage.assetPath == PlayerPath || stage.assetPath.StartsWith(EffectFolder + "/")))
            throw new InvalidOperationException("Close the open prefab first (save it if needed), then run setup again: " + stage.assetPath);

        replacedProjectiles = 0;
        var effects = CreateEffects();
        int skills = ConfigureSkills(effects);
        int icons = FixSkillIcons();
        bool hud = ConnectHud();
        bool bow = AddBow();
        string report = "WEAPON_SKILL_SETUP_DONE: configured " + skills + " skill assets (already configured ones skipped), " +
            icons + " skill icons replaced, HUD " + (hud ? "updated" : "unchanged") + ", bow " + (bow ? "added" : "unchanged") +
            ", projectile placeholders replaced " + replacedProjectiles + ".";
        Directory.CreateDirectory("Logs");
        File.WriteAllText("Logs/weapon-skill-setup.txt", report);
        Debug.Log(report);
    }

    // ---------- Effects ----------
    private static Sprite Frame(string sheet, string name)
    {
        var sprite = AssetDatabase.LoadAllAssetsAtPath(sheet).OfType<Sprite>().FirstOrDefault(s => s.name == name);
        if (sprite == null) throw new InvalidOperationException("Missing sprite " + name + " in " + sheet);
        return sprite;
    }

    private static Sprite[] SwordFrames(params int[] indexes) => indexes.Select(i => Frame(SwordSheet, "Sword(64x64)_" + i)).ToArray();
    private static Sprite[] PulseFrames(params int[] indexes) => indexes.Select(i => Frame(PulseSheet, "Pulse(32x32)_" + i)).ToArray();

    private static Effects CreateEffects()
    {
        if (!AssetDatabase.IsValidFolder(EffectFolder))
            AssetDatabase.CreateFolder("Assets/Prefabs/Effects/Skills", "Weapon");
        return new Effects
        {
            // 넓게 휘두르기: 칼 궤적 프레임을 방향으로 돌린다
            sweep = Animation("WarriorSweep", SwordFrames(3, 4, 5, 6), 20, 1.25f, align: true, slide: false),
            // 찌르기: 수평 칼 프레임을 앞으로 밀어낸다
            thrust = Animation("WarriorThrust", SwordFrames(6, 6, 6, 6, 7), 22, 1.1f, align: true, slide: true),
            // 내려찍기: 대상 위에서 칼을 크게 들어 내리친다(회전 없음)
            overhead = Animation("WarriorOverhead", SwordFrames(0, 1, 2, 3, 4, 5), 16, 1.6f, align: false, slide: false),
            heavyImpact = Animation("HeavyImpact", PulseFrames(0, 1, 2, 3, 4, 5), 14, 2.4f, align: false, slide: false),
            smallImpact = Animation("SmallImpact", PulseFrames(0, 1, 2, 3), 20, 1f, align: false, slide: false),
            // 도적: 작고 빠른 베기
            rogueSlash = Animation("RogueSlash", SwordFrames(4, 5, 6), 26, 0.9f, align: true, slide: false),
            rogueFan = Animation("RogueFan", SwordFrames(3, 4, 5), 26, 1.05f, align: true, slide: false),
            // 화살·단검 그림은 왼쪽 아래→오른쪽 위(45도)를 향하므로 그림만 -45도 돌려 진행 방향과 맞춘다.
            // 예전 임시 그림(창·검 아이콘)이 남아 있으면 같은 프리팹 안에서 교체한다.
            arrow = Projectile("ArrowProjectile", ArrowSprite(), Frame(WeaponSheet, "Spears_Bronze"), 13f, 0.75f),
            dagger = Projectile("DaggerProjectile", Frame(WeaponSheet, "Daggers_Bronze"), Frame(WeaponSheet, "Swords_Bronze"), 11f, 0.6f),
        };
    }

    // ---------- Native 32x32 sprites from Codex source art ----------
    private const string ArrowSpritePath = "Assets/Art/AbyssDungeon/Effects/ArrowProjectile.png";
    private const string ArrowSourcePath = "C:/Users/heojo/My project/output/weapon-effects/ArrowProjectile-source.png";
    private const string WarriorIconSourcePath = "C:/Users/heojo/My project/output/weapon-effects/WarriorIcons-source.png";
    private const string IconFolder = "Assets/Art/AbyssDungeon/Skills_Icons(32x32)";
    private const string CleaveIconPath = IconFolder + "/WarriorCleave.png";
    private const string OverheadIconPath = IconFolder + "/WarriorOverhead.png";
    private const int NativeSize = 32;

    // 화살: 원본 전체에서 그림 영역을 26x26에 맞춘다
    private static Sprite ArrowSprite() => NativeSprite(ArrowSourcePath, 0, 1, ArrowSpritePath, 26);

    // 전사 아이콘 시트(가로 2칸): 왼쪽=Cleave 회전 베기, 오른쪽=Crushing Blow 내려찍기. 기존 아이콘과 비슷한 24px로 맞춘다
    private static Sprite CleaveIcon() => NativeSprite(WarriorIconSourcePath, 0, 2, CleaveIconPath, 24);
    private static Sprite OverheadIcon() => NativeSprite(WarriorIconSourcePath, 1, 2, OverheadIconPath, 24);

    // Codex가 만든 큰 그림을 32x32 한 장으로 가져온다. 이미 있으면 그대로 쓴다(수동 수정 보존).
    // 가로 cellCount칸으로 똑같이 나눈 cell번째 칸에서 그림 영역만 잘라 fit x fit에 최근접 샘플링으로 맞추고
    // 32x32 가운데에 둔다. 픽셀을 새로 그리지 않는다. 원본은 Assets에 복사하지 않는다.
    private static Sprite NativeSprite(string sourcePath, int cell, int cellCount, string assetPath, int fit)
    {
        if (!File.Exists(assetPath))
        {
            if (!File.Exists(sourcePath)) throw new FileNotFoundException("Source bitmap is missing: " + sourcePath);
            var source = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            var result = new Texture2D(NativeSize, NativeSize, TextureFormat.RGBA32, false);
            try
            {
                source.LoadImage(File.ReadAllBytes(sourcePath));
                Color32[] pixels = source.GetPixels32();
                int width = source.width, height = source.height;
                int cellWidth = width / cellCount, cellStart = cell * cellWidth;
                int minX = width, minY = height, maxX = -1, maxY = -1;
                for (int y = 0; y < height; y++)
                    for (int x = cellStart; x < cellStart + cellWidth; x++)
                    {
                        if (pixels[y * width + x].a <= 16) continue;
                        minX = Mathf.Min(minX, x); maxX = Mathf.Max(maxX, x);
                        minY = Mathf.Min(minY, y); maxY = Mathf.Max(maxY, y);
                    }
                if (maxX < 0) throw new InvalidOperationException("Source cell is empty: " + sourcePath + " #" + cell);
                // 가로세로 비율을 지키도록 긴 변 기준 정사각형으로 자른다
                float size = Mathf.Max(maxX - minX + 1, maxY - minY + 1);
                float left = (minX + maxX + 1) * 0.5f - size * 0.5f, bottom = (minY + maxY + 1) * 0.5f - size * 0.5f;
                result.SetPixels32(new Color32[NativeSize * NativeSize]);
                int margin = (NativeSize - fit) / 2;
                for (int y = 0; y < fit; y++)
                    for (int x = 0; x < fit; x++)
                    {
                        int sx = Mathf.FloorToInt(left + (x + 0.5f) * size / fit);
                        int sy = Mathf.FloorToInt(bottom + (y + 0.5f) * size / fit);
                        if (sx < cellStart || sy < 0 || sx >= cellStart + cellWidth || sy >= height) continue;
                        Color32 color = pixels[sy * width + sx];
                        // 확대 원본의 흐린 가장자리는 픽셀 아트처럼 완전 투명/불투명으로 나눈다
                        color = color.a >= 128 ? new Color32(color.r, color.g, color.b, 255) : new Color32(0, 0, 0, 0);
                        result.SetPixel(x + margin, y + margin, color);
                    }
                result.Apply();
                File.WriteAllBytes(assetPath, result.EncodeToPNG());
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(source);
                UnityEngine.Object.DestroyImmediate(result);
            }
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(assetPath);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 32;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        if (sprite == null) throw new InvalidOperationException("Sprite import failed: " + assetPath);
        return sprite;
    }

    private static void CopyRenderer(SpriteRenderer renderer)
    {
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(RendererSource).GetComponent<SpriteRenderer>();
        renderer.sharedMaterial = source.sharedMaterial;
        renderer.sortingLayerID = source.sortingLayerID;
        renderer.sortingOrder = source.sortingOrder;
    }

    private static SkillEffectView Animation(string name, Sprite[] frames, float fps, float scale, bool align, bool slide)
    {
        string path = EffectFolder + "/" + name + ".prefab";
        var existing = AssetDatabase.LoadAssetAtPath<SkillEffectView>(path);
        if (existing != null) return existing;
        var root = new GameObject(name);
        try
        {
            root.transform.localScale = Vector3.one * scale;
            var renderer = root.AddComponent<SpriteRenderer>();
            renderer.sprite = frames[0];
            CopyRenderer(renderer);
            var view = root.AddComponent<SkillEffectView>();
            var data = new SerializedObject(view);
            data.FindProperty("visual").objectReferenceValue = renderer;
            SetFrames(data, frames);
            data.FindProperty("framesPerSecond").floatValue = fps;
            data.FindProperty("projectile").boolValue = slide;
            data.FindProperty("alignToDirection").boolValue = align;
            data.ApplyModifiedPropertiesWithoutUndo();
            return PrefabUtility.SaveAsPrefabAsset(root, path).GetComponent<SkillEffectView>();
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }
    }

    private static int replacedProjectiles;

    // 이미 있는 프리팹은 그대로 두되, 그림이 예전 임시 그림(placeholder)이거나 비어 있을 때만 같은 프리팹 안에서 교체한다.
    // 프리팹 GUID와 이 프리팹을 참조하는 스킬 연결은 그대로 유지된다.
    private static SkillEffectView Projectile(string name, Sprite sprite, Sprite placeholder, float speed, float scale)
    {
        string path = EffectFolder + "/" + name + ".prefab";
        var existing = AssetDatabase.LoadAssetAtPath<SkillEffectView>(path);
        if (existing != null)
        {
            var contents = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var data = new SerializedObject(contents.GetComponent<SkillEffectView>());
                var renderer = data.FindProperty("visual").objectReferenceValue as SpriteRenderer;
                if (renderer == null || (renderer.sprite != null && renderer.sprite != placeholder)) return existing;
                renderer.sprite = sprite;
                SetFrames(data, new[] { sprite });
                data.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(contents, path);
                replacedProjectiles++;
            }
            finally { PrefabUtility.UnloadPrefabContents(contents); }
            return AssetDatabase.LoadAssetAtPath<SkillEffectView>(path);
        }
        var root = new GameObject(name);
        try
        {
            var visual = new GameObject("Visual");
            visual.transform.SetParent(root.transform, false);
            visual.transform.localRotation = Quaternion.Euler(0, 0, -45);
            visual.transform.localScale = Vector3.one * scale;
            var renderer = visual.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            CopyRenderer(renderer);
            var view = root.AddComponent<SkillEffectView>();
            var data = new SerializedObject(view);
            data.FindProperty("visual").objectReferenceValue = renderer;
            SetFrames(data, new[] { sprite });
            data.FindProperty("directedProjectile").boolValue = true;
            data.FindProperty("flightSpeed").floatValue = speed;
            data.ApplyModifiedPropertiesWithoutUndo();
            return PrefabUtility.SaveAsPrefabAsset(root, path).GetComponent<SkillEffectView>();
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }
    }

    private static void SetFrames(SerializedObject data, Sprite[] frames)
    {
        var list = data.FindProperty("frames");
        list.arraySize = frames.Length;
        for (int i = 0; i < frames.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = frames[i];
    }

    // ---------- Skills ----------
    private sealed class Plan
    {
        public string path, name, description;
        public WeaponSkillShape shape;
        public int power, range, mana, cooldown, hits = 1, areaRadius;
        public WeaponRequirement weapon;
        public AttributeType primary;
        public SkillEffectView swing, projectile, impact;
        public bool swingAtTarget, fromSky;
        public float scaling = 1f; // 주 능력치 1포인트당 피해 %
        public float swingOffset = 0.6f, impactDelay = 0.18f, hitInterval = 0.2f, finisher = 1f;
        public Color tint = Color.white;
    }

    private static int ConfigureSkills(Effects fx)
    {
        Plan Warrior(string file, string name) => new Plan
        { path = "Assets/Data/Skills/Warrior/" + file + ".asset", name = name, description = SkillDescriptionUpdate.Short("Assets/Data/Skills/Warrior/" + file + ".asset"),
          weapon = WeaponRequirement.Melee, primary = AttributeType.STR, tint = WarriorTint, impact = fx.smallImpact };
        Plan Archer(string file, string name) => new Plan
        { path = "Assets/Data/Skills/Archer/" + file + ".asset", name = name, description = SkillDescriptionUpdate.Short("Assets/Data/Skills/Archer/" + file + ".asset"),
          weapon = WeaponRequirement.Ranged, primary = AttributeType.PER, tint = ArcherTint,
          projectile = fx.arrow, impact = fx.smallImpact, range = 4 };
        Plan Rogue(string file, string name) => new Plan
        { path = "Assets/Data/Skills/Rogue/" + file + ".asset", name = name, description = SkillDescriptionUpdate.Short("Assets/Data/Skills/Rogue/" + file + ".asset"),
          weapon = WeaponRequirement.Melee, primary = AttributeType.AGI, tint = RogueTint, impact = fx.smallImpact };

        var plans = new[]
        {
            Set(Warrior("Slash", "Slash"),
                p => { p.shape = WeaponSkillShape.FrontArc; p.power = 120; p.range = 1; p.scaling = 1f; p.mana = 4; p.cooldown = 1; p.swing = fx.sweep; }),
            Set(Warrior("Strike", "Piercing Thrust"),
                p => { p.shape = WeaponSkillShape.Line; p.power = 140; p.range = 2; p.scaling = 1.2f; p.mana = 6; p.cooldown = 2; p.swing = fx.thrust; p.swingOffset = 1.3f; }),
            Set(Warrior("Cleave", "Cleave"),
                p => { p.shape = WeaponSkillShape.Around; p.power = 100; p.range = 1; p.scaling = 0.8f; p.mana = 10; p.cooldown = 3; p.swing = fx.sweep; p.swingOffset = 0.55f; }),
            Set(Warrior("StunningBlow", "Crushing Blow"),
                p => { p.shape = WeaponSkillShape.Single; p.power = 200; p.range = 1; p.scaling = 1.5f; p.mana = 12; p.cooldown = 4; p.swing = fx.overhead; p.swingAtTarget = true;
                       p.impact = fx.heavyImpact; p.impactDelay = 0.32f; }),

            Set(Archer("Shoot", "Aimed Shot"),
                p => { p.shape = WeaponSkillShape.Single; p.power = 140; p.scaling = 1.2f; p.mana = 4; p.cooldown = 1; }),
            Set(Archer("DoubleShot", "Double Shot"),
                p => { p.shape = WeaponSkillShape.Single; p.power = 85; p.hits = 2; p.scaling = 0.9f; p.mana = 7; p.cooldown = 2; p.hitInterval = 0.12f; }),
            Set(Archer("PiercingShot", "Piercing Shot"),
                p => { p.shape = WeaponSkillShape.Line; p.power = 110; p.scaling = 1f; p.mana = 10; p.cooldown = 3; p.tint = PiercingTint; }),
            Set(Archer("ScatterShot", "Arrow Rain"),
                p => { p.shape = WeaponSkillShape.GroundArea; p.areaRadius = 1; p.power = 80; p.scaling = 0.7f; p.mana = 12; p.cooldown = 4; p.fromSky = true; }),

            Set(Rogue("PoisonBlade", "Weak Point Slash"),
                p => { p.shape = WeaponSkillShape.Single; p.power = 150; p.range = 1; p.scaling = 1.3f; p.mana = 4; p.cooldown = 1; p.swing = fx.rogueSlash; p.swingAtTarget = true; }),
            Set(Rogue("TwinFang", "Twin Fang"),
                p => { p.shape = WeaponSkillShape.Single; p.power = 90; p.hits = 2; p.scaling = 0.9f; p.range = 1; p.mana = 7; p.cooldown = 2; p.swing = fx.rogueSlash; p.swingAtTarget = true; p.hitInterval = 0.15f; }),
            Set(Rogue("BlindingDust", "Throwing Knife"),
                p => { p.shape = WeaponSkillShape.Single; p.power = 110; p.range = 3; p.scaling = 1f; p.mana = 8; p.cooldown = 2; p.projectile = fx.dagger; }),
            // 궁극기: 90% 두 번 + 마지막 270%(3배). 전용 연출 프리팹은 스킬 에셋에 직접 연결되어 있다
            Set(Rogue("Silence", "Shadow Execution"),
                p => { p.shape = WeaponSkillShape.Single; p.power = 90; p.hits = 3; p.finisher = 3f; p.range = 1; p.scaling = 1.5f; p.mana = 16; p.cooldown = 5;
                       p.swing = fx.rogueSlash; p.swingAtTarget = true; p.hitInterval = 0.12f; }),
        };

        int configured = 0;
        foreach (var plan in plans)
        {
            var skill = AssetDatabase.LoadAssetAtPath<UISkillData>(plan.path);
            if (skill == null) throw new InvalidOperationException("Missing skill asset " + plan.path);
            if (!skill.IsActive) throw new InvalidOperationException("Expected an active skill: " + plan.path);
            if (skill.IsWeaponSkill) continue; // 이미 설정됨. 수동 수정 보존
            Apply(skill, plan);
            configured++;
        }
        return configured;
    }

    private static Plan Set(Plan plan, Action<Plan> configure) { configure(plan); return plan; }

    private static void Apply(UISkillData skill, Plan plan)
    {
        Undo.RecordObject(skill, "Configure weapon skill");
        skill.displayName = plan.name;
        skill.description = plan.description;
        skill.effect = SkillEffect.WeaponAttack;
        skill.power = plan.power;
        skill.range = plan.range;
        skill.manaCost = plan.mana;
        skill.cooldownTurns = plan.cooldown;
        skill.areaRadius = plan.areaRadius;
        skill.previewOnly = false;
        skill.previewHits = 1;
        skill.previewColor = plan.tint;
        var s = skill.weaponSkill ?? new WeaponSkillSettings();
        s.shape = plan.shape;
        s.hits = plan.hits;
        s.requiredWeapon = plan.weapon;
        s.primaryAttribute = plan.primary;
        s.primaryPercentPerPoint = plan.scaling;
        s.swingEffect = plan.swing;
        s.swingAtTarget = plan.swingAtTarget;
        s.swingOffset = plan.swingOffset;
        s.projectileEffect = plan.projectile;
        s.projectileFromSky = plan.fromSky;
        s.impactEffect = plan.impact;
        s.tint = plan.tint;
        s.impactDelay = plan.impactDelay;
        s.hitInterval = plan.hitInterval;
        s.finisherMultiplier = plan.finisher;
        skill.weaponSkill = s;
        EditorUtility.SetDirty(skill);
        AssetDatabase.SaveAssetIfDirty(skill); // 바꾼 에셋만 저장한다
    }

    // 효과에 맞지 않는 예전 아이콘 교체. 예전 아이콘 그대로일 때만 바꾼다(수동으로 고른 아이콘은 보존).
    private static int FixSkillIcons()
    {
        Sprite Icon(string file) => AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/AbyssDungeon/Skills_Icons(32x32)/" + file + ".png");
        var changes = new (string skill, Sprite oldIcon, Sprite newIcon)[]
        {
            ("Rogue/PoisonBlade", Icon("Slash"), Icon("Strike")),                           // Weak Point Slash: 정확한 찌르기
            ("Rogue/TwinFang", Icon("Strike"), Frame(WeaponSheet, "Daggers_Silver")),        // Twin Fang: 단검 두 자루
            ("Rogue/BlindingDust", Icon("Shoot"), Frame(WeaponSheet, "Daggers_Bronze")),     // Throwing Knife: 활 아이콘 대신 단검
            ("Rogue/Silence", Icon("Strike"), Icon("Slash")),                               // 예전 Blade Fan 단계. 지금은 전용 아이콘이라 바뀌지 않는다
            ("Warrior/Cleave", Icon("Pierce"), CleaveIcon()),                      // Cleave: 화살 아이콘 대신 회전 베기
            ("Warrior/StunningBlow", Icon("Paralyze"), OverheadIcon()),             // Crushing Blow: 기절(번개) 대신 내려찍기
        };
        int changed = 0;
        foreach (var change in changes)
        {
            var skill = AssetDatabase.LoadAssetAtPath<UISkillData>("Assets/Data/Skills/" + change.skill + ".asset");
            if (skill == null || change.oldIcon == null || change.newIcon == null || skill.icon != change.oldIcon) continue;
            Undo.RecordObject(skill, "Update skill icon");
            skill.icon = change.newIcon;
            EditorUtility.SetDirty(skill);
            AssetDatabase.SaveAssetIfDirty(skill);
            changed++;
        }
        return changed;
    }

    // ---------- HUD ----------
    private static bool ConnectHud()
    {
        var root = PrefabUtility.LoadPrefabContents(HudPath);
        try
        {
            var preview = root.GetComponentInChildren<SkillPreview>(true);
            if (preview == null) throw new InvalidOperationException("SkillPreview is missing in " + HudPath);
            bool changed = false;
            var controller = preview.GetComponent<WeaponSkillController>();
            if (controller == null)
            {
                controller = preview.gameObject.AddComponent<WeaponSkillController>();
                changed = true;
            }
            var previewData = new SerializedObject(preview);
            var controllerData = new SerializedObject(controller);
            changed |= LinkIfEmpty(previewData, "weaponController", controller);
            changed |= LinkIfEmpty(controllerData, "hud", root.GetComponentInChildren<AbyssHUD>(true));
            changed |= LinkIfEmpty(controllerData, "inputBlocker", previewData.FindProperty("inputBlocker").objectReferenceValue);
            previewData.ApplyModifiedPropertiesWithoutUndo();
            controllerData.ApplyModifiedPropertiesWithoutUndo();
            if (changed) PrefabUtility.SaveAsPrefabAsset(root, HudPath);
            return changed;
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    private static bool LinkIfEmpty(SerializedObject data, string field, UnityEngine.Object value)
    {
        var property = data.FindProperty(field);
        if (property.objectReferenceValue != null || value == null) return false;
        property.objectReferenceValue = value;
        return true;
    }

    // ---------- Bow (궁수 스킬 시험용) ----------
    private static bool AddBow()
    {
        bool changed = false;
        var bow = AssetDatabase.LoadAssetAtPath<EquipmentItemData>(BowEquipmentPath);
        if (bow == null)
        {
            bow = ScriptableObject.CreateInstance<EquipmentItemData>();
            bow.itemName = "Bronze Bow";
            bow.slot = EquipmentSlot.Weapon;
            bow.bonusAttribute = AttributeType.PER;
            bow.attributeBonus = 1;
            bow.attackType = AttackType.Ranged;
            bow.weaponFamily = WeaponFamily.Bow;
            bow.baseDamage = 12;
            bow.attackRange = 4;
            AssetDatabase.CreateAsset(bow, BowEquipmentPath);
            changed = true;
        }
        var item = AssetDatabase.LoadAssetAtPath<ItemData>(BowItemPath);
        if (item == null)
        {
            item = ScriptableObject.CreateInstance<ItemData>();
            item.displayName = "Bronze Bow";
            item.icon = Frame(WeaponSheet, "BowsAndArrows_Bronze");
            item.description = "A simple bronze-tipped bow. Required for Archer skills.";
            item.category = ItemCategory.Equipment;
            item.maxStack = 1;
            item.equipment = bow;
            AssetDatabase.CreateAsset(item, BowItemPath);
            changed = true;
        }

        var root = PrefabUtility.LoadPrefabContents(PlayerPath);
        try
        {
            bool prefabChanged = false;
            var actions = new SerializedObject(root.GetComponent<InventoryActions>());
            var returns = actions.FindProperty("equipmentItems");
            if (!Contains(returns, item, null))
            {
                returns.arraySize++;
                returns.GetArrayElementAtIndex(returns.arraySize - 1).objectReferenceValue = item;
                actions.ApplyModifiedPropertiesWithoutUndo();
                prefabChanged = true;
            }
            var starter = new SerializedObject(root.GetComponent<InventoryTestItems>());
            var entries = starter.FindProperty("items");
            if (!Contains(entries, item, "item"))
            {
                entries.arraySize++;
                var entry = entries.GetArrayElementAtIndex(entries.arraySize - 1);
                entry.FindPropertyRelative("item").objectReferenceValue = item;
                entry.FindPropertyRelative("count").intValue = 1;
                starter.ApplyModifiedPropertiesWithoutUndo();
                prefabChanged = true;
            }
            if (prefabChanged) PrefabUtility.SaveAsPrefabAsset(root, PlayerPath);
            return changed || prefabChanged;
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    private static bool Contains(SerializedProperty list, UnityEngine.Object value, string relative)
    {
        for (int i = 0; i < list.arraySize; i++)
        {
            var element = list.GetArrayElementAtIndex(i);
            if (relative != null) element = element.FindPropertyRelative(relative);
            if (element.objectReferenceValue == value) return true;
        }
        return false;
    }
}

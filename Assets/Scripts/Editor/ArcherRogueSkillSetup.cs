using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Abyss.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// 궁수·도적 트리를 전사·마법사와 같은 14칸으로 만드는 일회성 설치 도구. Unity MCP나 메뉴에서 Install()을 부른다.
//  - 기존 12개 에셋은 GUID·skillId를 그대로 두고 트리 연결만 바꾼다. 게임 수치는 아직 바꾸지 않은 트리(패시브가 비어 있음)에만 한 번 넣는다.
//  - 새 16개 에셋은 같은 클래스의 기존 에셋을 복제해서 만든다(연출 참조 재사용, 아이콘은 아직 안 쓰는 기존 그림). 이미 있으면 트리 연결만 맞추고 수치는 덮어쓰지 않는다.
//  - AbyssHUD 프리팹: 궁수·도적 탭에만 노드를 기존 노드 복제로 추가하고, 위치·크기는 같은 역할의 전사 노드와 맞춘다.
//    노드에 저장된 이름표·아이콘도 스킬에 맞춘다. 전사·마법사는 읽기만 한다.
//  - 저장: 바꾼 스킬 에셋, AbyssHUD 프리팹, 저장 카탈로그만 저장한다(AssetDatabase.SaveAssets 안 씀).
//  - 저장 카탈로그에는 없는 새 스킬만 뒤에 추가한다(기존 순서 유지).
// 다시 실행해도 결과가 같다. 이 도구가 다루는 궁수·도적 에셋과 노드만 바꾼다.
public static class ArcherRogueSkillSetup
{
    private const string HudPath = "Assets/Prefabs/AbyssHUD.prefab";
    private const string CatalogPath = "Assets/GameData/PlayerSaveCatalog.asset";
    private const string SkillFolder = "Assets/Data/Skills/";
    private const string IconFolder = "Assets/Art/AbyssDungeon/Skills_Icons(32x32)/";
    private const string EffectFolder = "Assets/Prefabs/Effects/";

    // 역할 순서(SkillTreeChecks.Expanded와 같다):
    // 0 root, 1 왼쪽 변형, 2 오른쪽 변형, 3 왼쪽 입구, 4 패시브1, 5 오른쪽 입구, 6 왼쪽 상위, 7 패시브2, 8 오른쪽 상위,
    // 9 왼쪽 특화, 10 오른쪽 특화, 11 왼쪽 궁극기, 12 공용, 13 오른쪽 궁극기
    public static readonly string[] ArcherRoles =
    {
        "Archer/Shoot", "Archer/FocusedShot", "Archer/DoubleShot", "Archer/MarkTarget", "Archer/KeenEye", "Archer/PinningShot",
        "Archer/RetreatingShot", "Archer/CriticalAim", "Archer/ScatterShot", "Archer/PiercingShot", "Archer/StormVolley",
        "Archer/RepellingShot", "Archer/Focus", "Archer/Multishot"
    };
    public static readonly string[] RogueRoles =
    {
        "Rogue/PoisonBlade", "Rogue/DeepCut", "Rogue/QuickCut", "Rogue/TwinFang", "Rogue/SwiftStep", "Rogue/PoisonCoating",
        "Rogue/Ambush", "Rogue/ExploitWeakness", "Rogue/BlindingDust", "Rogue/RetreatingSlash", "Rogue/DisruptingStrike",
        "Rogue/Silence", "Rogue/EmergencyEvasion", "Rogue/VenomStrike"
    };
    private static readonly string[] WarriorRoles =
    {
        "Warrior/Slash", "Warrior/HeavySlash", "Warrior/QuickSlash", "Warrior/Strike", "Warrior/IronSkin", "Warrior/Cleave",
        "Warrior/StunningBlow", "Warrior/BattleTraining", "Warrior/GuardingSlash", "Warrior/ShatteringOpening", "Warrior/HoldingGround",
        "Warrior/Earthsplitter", "Warrior/DefensiveStance", "Warrior/SteelWhirlwind"
    };
    public static readonly Vector2[] Anchors =
    {
        new(0.5f, 0.93f), new(0.17f, 0.93f), new(0.83f, 0.93f), new(0.17f, 0.7325f), new(0.5f, 0.7325f), new(0.83f, 0.7325f),
        new(0.17f, 0.535f), new(0.5f, 0.535f), new(0.83f, 0.535f), new(0.34f, 0.3375f), new(0.66f, 0.3375f),
        new(0.17f, 0.14f), new(0.5f, 0.14f), new(0.83f, 0.14f)
    };
    // 전사 트리와 같은 비용·트리 투자 조건(역할별)
    public static readonly int[] Costs = { 1, 3, 3, 2, 2, 2, 3, 2, 3, 3, 3, 4, 2, 4 };
    public static readonly int[] TreePoints = { 0, 3, 3, 1, 1, 1, 6, 5, 6, 8, 8, 12, 6, 12 };
    public static readonly SkillKind[] Kinds =
    {
        SkillKind.Active, SkillKind.Active, SkillKind.Active, SkillKind.Active, SkillKind.Passive, SkillKind.Active, SkillKind.Active,
        SkillKind.Passive, SkillKind.Active, SkillKind.Active, SkillKind.Active, SkillKind.Active, SkillKind.Active, SkillKind.Active
    };

    private static readonly List<string> report = new();

    [MenuItem("Abyss UI/Setup Archer Rogue Skill Trees (one-time)")]
    public static void Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play Mode first.");
        var stage = PrefabStageUtility.GetCurrentPrefabStage();
        if (stage != null && stage.assetPath == HudPath)
            throw new InvalidOperationException("Close the open AbyssHUD prefab first (save it if needed), then run setup again.");
        report.Clear();

        UISkillData[] archer = BuildTree(SkillClass.Archer, ArcherRoles);
        UISkillData[] rogue = BuildTree(SkillClass.Rogue, RogueRoles);
        // 이 도구가 바꾼 28개 스킬 에셋만 저장한다(프로젝트 전체 SaveAssets 대신)
        foreach (UISkillData skill in archer.Concat(rogue)) AssetDatabase.SaveAssetIfDirty(skill);
        InstallNodes(SkillClass.Archer, archer);
        InstallNodes(SkillClass.Rogue, rogue);
        AddToCatalog(archer.Concat(rogue));

        string text = "ARCHER_ROGUE_SETUP_DONE:\n" + string.Join("\n", report);
        Directory.CreateDirectory("Logs");
        File.WriteAllText("Logs/archer-rogue-skill-setup.txt", text);
        Debug.Log(text);
    }

    // ---------- 스킬 에셋 ----------

    private static UISkillData[] BuildTree(SkillClass skillClass, string[] roles)
    {
        var skills = new UISkillData[roles.Length];
        // 기존 패시브가 아직 비어 있으면 이 트리를 처음 바꾸는 것이다. 그때만 기존 에셋의 게임 수치를 넣는다
        bool convertExisting = Load(roles[4]) is UISkillData firstPassive && firstPassive.passive == SkillPassive.None;
        for (int i = 0; i < roles.Length; i++)
        {
            UISkillData skill = Load(roles[i]);
            bool created = skill == null;
            if (created) skill = CreateFromTemplate(roles[i], skillClass);
            Undo.RecordObject(skill, "Archer / Rogue skill tree");
            if (created || convertExisting)
            {
                Configure(roles[i], skill);
                report.Add((created ? "created " : "converted ") + roles[i] + " (" + skill.displayName + ")");
            }
            skills[i] = skill;
        }
        for (int i = 0; i < skills.Length; i++) Link(skills, i, skillClass);
        foreach (UISkillData skill in skills) EditorUtility.SetDirty(skill);
        return skills;
    }

    private static UISkillData Load(string role) => AssetDatabase.LoadAssetAtPath<UISkillData>(SkillFolder + role + ".asset");

    // 같은 클래스의 기존 에셋을 복제한다(궁수: Aimed Shot, 도적: Weak Point Slash). 아이콘·연출 참조가 그대로 들어온다
    private static UISkillData CreateFromTemplate(string role, SkillClass skillClass)
    {
        UISkillData template = Load(skillClass == SkillClass.Archer ? "Archer/Shoot" : "Rogue/PoisonBlade");
        if (template == null) throw new InvalidOperationException("Template skill is missing for " + role);
        UISkillData copy = UnityEngine.Object.Instantiate(template);
        copy.name = Path.GetFileName(role);
        AssetDatabase.CreateAsset(copy, SkillFolder + role + ".asset");
        return copy;
    }

    // 트리 연결: 전사 트리와 같은 모양. 변형은 루트를 대신하고 둘 중 하나만, 패시브2·공용은 두 입구 중 하나, 궁극기는 자기 갈래 둘
    private static void Link(UISkillData[] s, int role, SkillClass skillClass)
    {
        UISkillData skill = s[role];
        skill.skillClass = skillClass;
        skill.kind = Kinds[role];
        skill.requiredLevel = 1;
        skill.skillPointCost = Costs[role];
        skill.treePointsRequired = TreePoints[role];
        skill.replaces = role == 1 || role == 2 ? s[0] : null;
        skill.anyPrerequisites = role == 7 || role == 12 ? new[] { s[3], s[5] } : Array.Empty<UISkillData>();
        skill.prerequisites = role switch
        {
            1 or 2 or 3 or 4 or 5 => new[] { s[0] },
            6 => new[] { s[3] },
            8 => new[] { s[5] },
            9 => new[] { s[6] },
            10 => new[] { s[8] },
            // 궁극기는 갈래 첫 스킬 하나만 필요하다(V자 연결, 삼각형 없음)
            11 => new[] { s[6] },
            13 => new[] { s[8] },
            _ => Array.Empty<UISkillData>()
        };
        skill.previewOnly = false;
    }

    // ---------- 게임 수치(임시 값, Inspector에서 조절) ----------

    private static void Configure(string role, UISkillData skill)
    {
        WeaponSkillSettings w = skill.weaponSkill ??= new WeaponSkillSettings();
        bool archer = role.StartsWith("Archer/");
        switch (role)
        {
            // 설명은 한 문장. 수치·추가 효과는 툴팁 효과 줄(SkillTooltipText)이 보여준다.
            // 기존 12개는 SkillDescriptionUpdate 표의 현재 문구를 그대로 쓴다(그 도구가 다시 덮어쓰지 않게)
            case "Archer/Shoot":
                Text(skill, "archer.shoot", "Aimed Shot", Short(role));
                break;
            case "Archer/FocusedShot":
                Attack(skill, "archer.focusedshot", "Focused Shot", "Fire a fully drawn arrow at the enemy.",
                    200, 4, 7, 3, 1.4f, Atlas("Icons.png", "Icons_5"));
                break;
            case "Archer/DoubleShot":
                Text(skill, "archer.doubleshot", "Rapid Shot", Short(role));
                break;
            case "Archer/PiercingShot":
                Text(skill, "archer.piercingshot", "Piercing Shot", Short(role));
                break;
            // 패시브 4개는 PassiveReworkDataSetup과 같은 값이다(첫 패시브는 클래스 무기, 두 번째는 무기 상관없음)
            case "Archer/KeenEye":
                Passive(skill, "Precise Aim", Short(role), SkillPassive.WeaponAccuracy, 8);
                break;
            case "Archer/MarkTarget":
                Attack(skill, "archer.marktarget", "Mark Target", "Mark an enemy for your arrows.",
                    0, 4, 3, 3, 0f, Atlas("Icons.png", "Icons_27"));
                w.extra = WeaponSkillExtra.Mark; w.accuracyBonus = 15; w.statusTurns = 2;
                w.statusEffect = Effect("Debuffs/Luck_DownEffect");
                break;
            case "Archer/PinningShot":
                Attack(skill, "archer.pinningshot", "Pinning Shot", "Pin the enemy in place with an arrow.",
                    90, 4, 6, 3, 1f, Icon("Paralyze.png"));
                w.extra = WeaponSkillExtra.Root; w.statusTurns = 1;
                w.statusEffect = Effect("Debuffs/Spd_DownEffect");
                break;
            case "Archer/CriticalAim":
                Passive(skill, "Keen Eye", PassiveReworkDataSetup.KeenEyeDescription, SkillPassive.VisionRange, 1);
                break;
            case "Archer/RetreatingShot":
                Attack(skill, "archer.retreatingshot", "Retreating Shot", "Shoot the enemy, then step back.",
                    100, 4, 6, 3, 1f, Atlas("Icons.png", "Icons_89"));
                w.extra = WeaponSkillExtra.Retreat;
                break;
            case "Archer/RepellingShot":
                Attack(skill, "archer.repellingshot", "Repelling Shot", "Knock the enemy back with an arrow.",
                    110, 2, 7, 3, 1f, Atlas("Icons.png", "Icons_23"));
                w.pushOnHit = true;
                break;
            case "Archer/Multishot":
                Attack(skill, "archer.multishot", "Multishot", "Fire three arrows in a fan.",
                    90, 4, 9, 3, 0.9f, Atlas("Icons.png", "Icons_1"));
                w.shape = WeaponSkillShape.Fan; w.fanPierces = false;
                break;
            case "Archer/StormVolley":
                // 에셋 이름·skillId·GUID·트리 칸은 예전 Storm Volley 그대로 두고 내용만 Ricochet Shot으로 바꾼다
                Attack(skill, "archer.stormvolley", "Ricochet Shot", "Fire an arrow that ricochets between nearby enemies.",
                    150, 5, 16, 6, 1.2f, Atlas("Icons.png", "Icons_25"));
                w.shape = WeaponSkillShape.Chain; w.chainTargets = 4; w.chainJumpRange = 2;
                break;
            case "Archer/Focus":
                Utility(skill, "archer.focus", "Focus", "Steady your breath for the next shot.", SkillEffect.Focus, 4, 3, Atlas("Icons.png", "Icons_13"));
                w.accuracyBonus = 20;
                w.statusEffect = Effect("Buffs/Luck_UpEffect");
                break;
            case "Archer/ScatterShot":
                Text(skill, "archer.scattershot", "Arrow Rain", Short(role));
                skill.power = 110; skill.manaCost = 16; skill.cooldownTurns = 6; w.primaryPercentPerPoint = 0.9f;
                break;

            case "Rogue/PoisonBlade":
                Text(skill, "rogue.poisonblade", "Weak Point Slash", Short(role));
                SetExpose(w);
                break;
            case "Rogue/DeepCut":
                Attack(skill, "rogue.deepcut", "Deep Cut", "Cut deep into the enemy's weak spot.",
                    210, 1, 7, 3, 1.5f, Atlas("Icons.png", "Icons_3"));
                SetExpose(w);
                break;
            case "Rogue/QuickCut":
                Attack(skill, "rogue.quickcut", "Quick Cut", "Cut quickly at the enemy's weak spot.",
                    110, 1, 2, 0, 1.1f, Atlas("Icons.png", "Icons_19"));
                SetExpose(w);
                break;
            case "Rogue/TwinFang":
                Text(skill, "rogue.twinfang", "Twin Fang", Short(role));
                break;
            case "Rogue/SwiftStep":
                Passive(skill, "Light Foot", Short(role), SkillPassive.WeaponDodge, 8);
                break;
            case "Rogue/PoisonCoating":
                Utility(skill, "rogue.poisoncoating", "Poison Coating", "Coat your dagger with poison.",
                    SkillEffect.PoisonCoating, 5, 4, Icon("Poison.png"));
                w.charges = 3; w.statusTurns = 3; w.poisonDamage = 3; w.primaryAttribute = AttributeType.AGI; w.primaryPercentPerPoint = 2f;
                w.statusEffect = Effect("Debuffs/PoisonEffect");
                break;
            case "Rogue/Ambush":
                Attack(skill, "rogue.ambush", "Ambush", "Dash to the enemy and strike.",
                    130, 4, 6, 3, 1.2f, Icon("Silence.png"));
                w.extra = WeaponSkillExtra.Ambush; w.moveSteps = 3;
                break;
            case "Rogue/ExploitWeakness":
                Passive(skill, "Relentless Pursuit", PassiveReworkDataSetup.PursuitDescription, SkillPassive.SameTargetStreak, 5);
                break;
            case "Rogue/BlindingDust":
                Text(skill, "rogue.blindingdust", "Throwing Knife", Short(role));
                break;
            case "Rogue/RetreatingSlash":
                Attack(skill, "rogue.retreatingslash", "Retreating Slash", "Slash the enemy, then step back.",
                    120, 1, 5, 2, 1.1f, Atlas("Icons.png", "Icons_90"));
                w.extra = WeaponSkillExtra.Retreat;
                break;
            case "Rogue/DisruptingStrike":
                Attack(skill, "rogue.disruptingstrike", "Disrupting Strike", "Strike to break the enemy's attack.",
                    100, 1, 5, 3, 1f, Atlas("Icons.png", "Icons_15"));
                w.interruptWindUp = true;
                break;
            case "Rogue/Silence":
                Text(skill, "rogue.silence", "Shadow Execution", Short(role));
                skill.power = 260; skill.range = 1; skill.manaCost = 16; skill.cooldownTurns = 5;
                w.hits = 1; w.finisherMultiplier = 1f; w.primaryPercentPerPoint = 1.5f;
                if (w.finisherSwingEffect != null) w.swingEffect = w.finisherSwingEffect;
                if (w.finisherImpactDelay > 0) w.impactDelay = w.finisherImpactDelay;
                w.extra = WeaponSkillExtra.Execute; w.exposedBonusPercent = 50; w.lowHealthBonusPercent = 50; w.lowHealthThreshold = 35;
                break;
            case "Rogue/EmergencyEvasion":
                Utility(skill, "rogue.emergencyevasion", "Emergency Evasion", "Brace to slip the next hit.",
                    SkillEffect.Guard, 5, 4, Atlas("Icons.png", "Icons_67"));
                skill.guardPercent = 60;
                break;
            case "Rogue/VenomStrike":
                Attack(skill, "rogue.venomstrike", "Venom Strike", "Strike to burst the enemy's poison.",
                    140, 1, 8, 4, 1.2f, Atlas("Icons.png", "Icons_17"));
                w.extra = WeaponSkillExtra.VenomBurst; w.venomBurstPercent = 50;
                w.statusEffect = Effect("Debuffs/PoisonEffect");
                break;
            default:
                throw new InvalidOperationException("No plan for " + role);
        }
        w.requiredWeapon = archer ? WeaponRequirement.Ranged : WeaponRequirement.Melee;
        if (skill.IsActive) skill.anyWeapon = false;
    }

    private static void SetExpose(WeaponSkillSettings w)
    {
        w.extra = WeaponSkillExtra.Expose; w.statusTurns = 2; w.armorReductionPercent = 15;
        w.statusEffect = Effect("Debuffs/Def_DownEffect");
    }

    private static void Text(UISkillData skill, string id, string name, string description)
    {
        skill.skillId = id;
        skill.displayName = name;
        skill.description = description;
        skill.isTestData = true;
    }

    // 무기 공격 스킬(복제한 에셋의 연출을 그대로 쓰고, 추가 효과 값은 비운 뒤 넣는다)
    private static void Attack(UISkillData skill, string id, string name, string description, int power, int range, int mana, int cooldown, float scaling, Sprite icon)
    {
        Text(skill, id, name, description);
        WeaponSkillSettings w = skill.weaponSkill;
        ClearExtras(w);
        skill.effect = SkillEffect.WeaponAttack;
        skill.power = power; skill.range = range; skill.manaCost = mana; skill.cooldownTurns = cooldown;
        skill.guardPercent = 0; skill.armorBreakPercent = 0; skill.armorBreakTurns = 0;
        w.shape = WeaponSkillShape.Single; w.hits = 1; w.finisherMultiplier = 1f; w.primaryPercentPerPoint = scaling;
        if (icon != null) skill.icon = icon;
    }

    // 대상 선택 없는 자기 강화(PlayerSkills.TryUse가 처리). 무기 스킬 모양은 없다
    private static void Utility(UISkillData skill, string id, string name, string description, SkillEffect effect, int mana, int cooldown, Sprite icon)
    {
        Text(skill, id, name, description);
        ClearExtras(skill.weaponSkill);
        skill.weaponSkill.shape = WeaponSkillShape.None;
        skill.effect = effect;
        skill.power = 0; skill.range = 0; skill.manaCost = mana; skill.cooldownTurns = cooldown;
        skill.previewEffect = null;
        if (icon != null) skill.icon = icon;
    }

    private static void Passive(UISkillData skill, string name, string description, SkillPassive passive, int power)
    {
        skill.displayName = name;
        skill.description = description;
        skill.effect = SkillEffect.None;
        skill.passive = passive;
        skill.power = power;
        skill.manaCost = 0; skill.cooldownTurns = 0; skill.range = 0;
        if (skill.weaponSkill != null) skill.weaponSkill.shape = WeaponSkillShape.None;
    }

    private static void ClearExtras(WeaponSkillSettings w)
    {
        w.extra = WeaponSkillExtra.None; w.fanPierces = false; w.pushOnHit = false; w.interruptWindUp = false;
        w.statusTurns = 0; w.accuracyBonus = 0; w.armorReductionPercent = 0; w.exposedBonusPercent = 0; w.lowHealthBonusPercent = 0;
        w.lowHealthThreshold = 0; w.venomBurstPercent = 0; w.moveSteps = 0; w.charges = 0; w.poisonDamage = 0; w.statusEffect = null;
    }

    // 기존 12개 스킬의 현재 짧은 설명(SkillDescriptionUpdate.Table의 next)
    private static string Short(string role) =>
        SkillDescriptionUpdate.Short(SkillFolder + role + ".asset") ?? throw new InvalidOperationException("No short description for " + role);

    // 새 스킬 아이콘은 아직 어떤 스킬도 쓰지 않는 기존 32x32 그림만 쓴다(새 그림 없음). 없으면 복제 원본 아이콘이 남으니 보고한다
    private static Sprite Icon(string file) => Reported(AssetDatabase.LoadAssetAtPath<Sprite>(IconFolder + file), file);

    private static Sprite Atlas(string file, string name) =>
        Reported(AssetDatabase.LoadAllAssetsAtPath(IconFolder + file).OfType<Sprite>().FirstOrDefault(s => s.name == name), file + " / " + name);

    private static Sprite Reported(Sprite sprite, string label)
    {
        if (sprite == null) report.Add("WARNING missing icon " + label + " (template icon kept)");
        return sprite;
    }

    private static GameObject Effect(string path)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(EffectFolder + path + ".prefab");
        if (prefab == null) report.Add("WARNING missing effect prefab " + path);
        return prefab;
    }

    // ---------- HUD 노드 ----------

    private static void InstallNodes(SkillClass skillClass, UISkillData[] skills)
    {
        UISkillData[] warrior = WarriorRoles.Select(Load).ToArray();
        GameObject root = PrefabUtility.LoadPrefabContents(HudPath);
        try
        {
            var window = root.GetComponentInChildren<SkillTreeWindow>(true);
            var windowData = new SerializedObject(window);
            SerializedProperty tabs = windowData.FindProperty("tabs");
            (Transform content, SkillTreeLines lines) Tab(SkillClass c)
            {
                for (int i = 0; i < tabs.arraySize; i++)
                {
                    SerializedProperty tab = tabs.GetArrayElementAtIndex(i);
                    if (tab.FindPropertyRelative("skillClass").enumValueIndex != (int)c) continue;
                    var go = tab.FindPropertyRelative("content").objectReferenceValue as GameObject;
                    return (go != null ? go.transform : null, tab.FindPropertyRelative("lines").objectReferenceValue as SkillTreeLines);
                }
                return (null, null);
            }
            var (content, lines) = Tab(skillClass);
            var (warriorContent, _) = Tab(SkillClass.Warrior);
            if (content == null || lines == null || warriorContent == null) throw new InvalidOperationException("Skill tree tabs are missing in " + HudPath);

            SkillNodeView[] existing = content.GetComponentsInChildren<SkillNodeView>(true);
            SkillNodeView[] warriorNodes = warriorContent.GetComponentsInChildren<SkillNodeView>(true);
            if (existing.Length == 0) throw new InvalidOperationException(skillClass + " tab has no node to copy.");
            var nodes = new SkillNodeView[skills.Length];
            int added = 0;
            for (int i = 0; i < skills.Length; i++)
            {
                nodes[i] = existing.FirstOrDefault(n => n.Skill == skills[i]);
                if (nodes[i] == null)
                {
                    nodes[i] = UnityEngine.Object.Instantiate(existing[0].gameObject, content).GetComponent<SkillNodeView>();
                    var nodeData = new SerializedObject(nodes[i]);
                    nodeData.FindProperty("skill").objectReferenceValue = skills[i];
                    nodeData.ApplyModifiedPropertiesWithoutUndo();
                    added++;
                }
                nodes[i].gameObject.name = "Node " + skills[i].displayName;
                SkillNodeView warriorNode = warriorNodes.FirstOrDefault(n => n.Skill == warrior[i]);
                if (warriorNode == null) throw new InvalidOperationException("Warrior node missing for role " + i);
                CopyLayout(warriorNode, nodes[i], Anchors[i]);
                ShowStatic(nodes[i], skills[i]);
            }

            // 선은 노드 뒤에(첫 자식), 14개 노드를 안다
            SetList(new SerializedObject(lines), "nodes", nodes);
            lines.transform.SetSiblingIndex(0);
            // 창의 전체 노드 목록에는 새 노드만 뒤에 더한다
            SerializedProperty all = windowData.FindProperty("nodes");
            foreach (SkillNodeView node in nodes)
            {
                if (Enumerable.Range(0, all.arraySize).Any(i => all.GetArrayElementAtIndex(i).objectReferenceValue == node)) continue;
                all.arraySize++;
                all.GetArrayElementAtIndex(all.arraySize - 1).objectReferenceValue = node;
            }
            windowData.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root, HudPath);
            report.Add(skillClass + " HUD tab: " + added + " nodes added, 14 nodes placed on the Warrior / Mage positions");
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    // 위치는 역할 고정 앵커, 크기와 이름표(Label) 배치·글자 크기는 같은 역할의 전사 노드와 같게
    private static void CopyLayout(SkillNodeView from, SkillNodeView to, Vector2 anchor)
    {
        var source = (RectTransform)from.transform;
        var target = (RectTransform)to.transform;
        target.anchorMin = target.anchorMax = anchor;
        target.anchoredPosition = Vector2.zero;
        target.sizeDelta = source.sizeDelta;
        target.pivot = source.pivot;
        var sourceLabel = source.Find("Label") as RectTransform;
        var targetLabel = target.Find("Label") as RectTransform;
        if (sourceLabel == null || targetLabel == null) return;
        targetLabel.anchorMin = sourceLabel.anchorMin;
        targetLabel.anchorMax = sourceLabel.anchorMax;
        targetLabel.pivot = sourceLabel.pivot;
        targetLabel.anchoredPosition = sourceLabel.anchoredPosition;
        targetLabel.sizeDelta = sourceLabel.sizeDelta;
        if (sourceLabel.TryGetComponent(out Text sourceText) && targetLabel.TryGetComponent(out Text targetText))
            targetText.fontSize = sourceText.fontSize;
    }

    // 프리팹에 저장되는 이름표·아이콘을 SkillNodeView.Display와 같은 모양으로 맞춘다(재생 전 프리팹 편집 화면이 예전 이름·복제 원본 아이콘으로 남지 않게).
    // 상태 색은 실행 중 Display가 정하므로 건드리지 않는다.
    private static void ShowStatic(SkillNodeView node, UISkillData skill)
    {
        var data = new SerializedObject(node);
        if (data.FindProperty("icon").objectReferenceValue is Image icon)
        {
            icon.sprite = skill.icon;
            icon.enabled = skill.icon != null;
        }
        if (data.FindProperty("label").objectReferenceValue is Text label)
            label.text = skill.displayName + (skill.IsActive ? "" : "\n<size=9>PASSIVE</size>");
    }

    private static void SetList(SerializedObject data, string field, UnityEngine.Object[] values)
    {
        SerializedProperty list = data.FindProperty(field);
        list.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    // ---------- 저장 카탈로그 ----------

    private static void AddToCatalog(IEnumerable<UISkillData> skills)
    {
        var catalog = AssetDatabase.LoadAssetAtPath<PlayerSaveCatalog>(CatalogPath);
        if (catalog == null) { report.Add("WARNING " + CatalogPath + " missing: save catalog not updated"); return; }
        var entries = catalog.Entries.ToList();
        int added = 0;
        foreach (UISkillData skill in skills)
        {
            if (catalog.TryGetId(skill, out _)) continue;
            entries.Add(new PlayerSaveCatalog.Entry { id = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(skill)), asset = skill });
            added++;
        }
        if (added > 0)
        {
            Undo.RecordObject(catalog, "Add Archer / Rogue skills to save catalog");
            catalog.SetEntries(entries.ToArray());
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssetIfDirty(catalog);
        }
        report.Add("save catalog: " + added + " skills added");
    }
}

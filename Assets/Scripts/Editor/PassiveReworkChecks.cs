using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Abyss.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

// 패시브 재설계 편집 모드 검사(2026-11-18). Play Mode를 쓰지 않고 에셋·프리팹·씬을 저장하지 않는다.
//  1) 데이터: PassiveReworkDataSetup.ApplyDataOnly 뒤의 5개 에셋, 그대로여야 하는 Light Foot·마법사 에셋, 툴팁 문구
//  2) 규칙: 미리보기 장면의 분리된 오브젝트로 실제 PlayerController 기본 공격, WeaponSkillController 시전, FogOfWar를 돌린다.
//     패시브는 실제 에셋을 배운 목록에 넣어서 쓴다(에셋은 바꾸지 않는다). 적 턴은 첫 유닛 턴 알림에서 멈춰서 적이 움직이지 않는다.
// 정적 상태(적 목록, TurnManager.Instance, AbyssHUD), 난수 상태, Time.timeScale은 끝나면 되돌린다.
public static class PassiveReworkChecks
{
    private static readonly BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static int checks;

    private static void Check(bool value, string message)
    {
        checks++;
        if (!value) throw new Exception("Passive rework check failed: " + message);
    }

    [MenuItem("Abyss UI/Passive Rework/Validate (Edit Mode)")]
    public static void Run()
    {
        if (EditorApplication.isPlaying) throw new Exception("Exit Play Mode before validating.");
        checks = 0;
        CheckData();
        CheckRules();
        Debug.Log("PASSIVE_REWORK_CHECKS_PASS: " + checks + " edit-mode checks; nothing saved, no Play Mode.");
    }

    private static UISkillData Load(string role) => AssetDatabase.LoadAssetAtPath<UISkillData>("Assets/Data/Skills/" + role + ".asset");

    private static string Guid(UnityEngine.Object asset) => asset != null ? AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(asset)) : null;

    // ---------- 1) 데이터 ----------

    // 바뀌지 않아야 하는 트리 값(2026-11-18 현재 에셋): skillId, 트리 포인트, 선행 스킬 GUID, 하나만 필요한 선행 스킬 GUID, 아이콘 GUID. 비용은 모두 2
    private struct Node
    {
        public string role, id, icon;
        public int treePoints;
        public string[] prerequisites, anyPrerequisites;
    }

    private static readonly Node[] Nodes =
    {
        new Node { role = "Warrior/IronSkin", id = "warrior.ironskin", treePoints = 1, icon = "096d26055b404534a9dd0e2f970e1847",
            prerequisites = new[] { "8d9a1d691b9040429ff64a6811bc3460" }, anyPrerequisites = new string[0] },
        new Node { role = "Warrior/BattleTraining", id = "warrior.battletraining", treePoints = 5, icon = "19345a56dc3d2414cae8718596687832",
            prerequisites = new string[0], anyPrerequisites = new[] { "0e813a8298334dc48f88927bba2e7d07", "071724c7ce38feb489935718a52e925f" } },
        new Node { role = "Archer/KeenEye", id = "archer.keeneye", treePoints = 1, icon = "a279ec4657b4b5947996cceed8641f32",
            prerequisites = new[] { "d88f8f36d269420d9f65e2b2940e0202" }, anyPrerequisites = new string[0] },
        new Node { role = "Archer/CriticalAim", id = "archer.criticalaim", treePoints = 5, icon = "c144c3464714a6541af2e39b8a564e80",
            prerequisites = new string[0], anyPrerequisites = new[] { "0c737e482007b1d489d1afd5f0fbe180", "572a41c44fa295a4d8132650f0b520e3" } },
        new Node { role = "Rogue/SwiftStep", id = "rogue.swiftstep", treePoints = 1, icon = "6f8f7850379277e45a7481cfbb4de623",
            prerequisites = new[] { "53cad832281844c986246a77c5b522be" }, anyPrerequisites = new string[0] },
        new Node { role = "Rogue/ExploitWeakness", id = "rogue.exploitweakness", treePoints = 5, icon = "d2c85634bfb95e740bf681512a081caa",
            prerequisites = new string[0], anyPrerequisites = new[] { "1e283aadaceb075418babb54586071de", "023f6f4923db63a4a8c4d430c1135623" } },
    };

    // 이번 작업이 열지 않는 에셋의 파일 내용(2026-11-18 작업 전 SHA-256). 다르면 이 작업 또는 다른 변경이 건드린 것이다
    private static readonly Dictionary<string, string> UntouchedHashes = new()
    {
        ["Assets/Data/Skills/Mage/ArcaneBolt.asset"] = "1cf94dc5b15d8a23627218f60df64eac20a0e244c4d8a15651d71040f037e2e0",
        ["Assets/Data/Skills/Mage/Burn.asset"] = "a94488f7836718c29ba86173a69908b993ad927de86e3fbad60271a899325024",
        ["Assets/Data/Skills/Mage/FlameBurst.asset"] = "d756726c0d90f84e6250a53adc0c3f1c3717747c02ebfe17810995fdc04c1666",
        ["Assets/Data/Skills/Mage/FocusedBolt.asset"] = "a6196ba13ed8f2226d2a815b1e76244c66d08c07cd7f07a1caf35489cb5403b1",
        ["Assets/Data/Skills/Mage/Freeze.asset"] = "760ba8ed5041682a8bd2c726c83963e0501444504e6a4ca00117d7a541124694",
        ["Assets/Data/Skills/Mage/FrostMastery.asset"] = "10023e317f64e4b3192d2fcedb3a6e38bbe793e492466f81772e35b9d8fb070d",
        ["Assets/Data/Skills/Mage/FrostStorm.asset"] = "dd880b38d1d9b99210d405ea0b3b432785bab124b641593bbced28e7a5d03e2d",
        ["Assets/Data/Skills/Mage/IceLance.asset"] = "c2615934c74d82db2371348cdeb746dd99c7b141c1b2c0fe6e3166e11c5c706f",
        ["Assets/Data/Skills/Mage/KindledEmbers.asset"] = "f115cd2d40a8320210f87fefa9e3fe64522da15662b7ac2e4b67ef2fd582cd36",
        ["Assets/Data/Skills/Mage/MeteorShower.asset"] = "5db4fb135893df70f1ebbbd3001505696a19567c7957aa3e092d9408e7ab4510",
        ["Assets/Data/Skills/Mage/TwinBolt.asset"] = "25126121af408bdb44b8ba19c51f70f0feb070e0520c805e5f70726d0e441ab0",
        ["Assets/Data/Skills/Rogue/SwiftStep.asset"] = "263024b180c31cd3273a1f156972b1b976ffcd06a782503b55faa99f234b5c9c",
    };

    // 툴팁 효과 줄은 실제 수치(power)와 같아야 한다
    private static readonly Dictionary<string, string> PassiveLines = new()
    {
        ["Warrior/IronSkin"] = "Bonus  basic attacks and attack skills +10% damage while your main hand is a sword",
        ["Warrior/BattleTraining"] = "Defense  enemy direct hits -10% (any weapon, even unarmed)",
        ["Archer/KeenEye"] = "Bonus  Accuracy +8 while your main hand is a bow (basic attacks and skills)",
        ["Archer/CriticalAim"] = "Bonus  Vision +1 tile (any weapon; attack and skill range unchanged)",
        ["Rogue/SwiftStep"] = "Defense  Dodge +8 vs enemy attacks while your main hand is a dagger",
        ["Rogue/ExploitWeakness"] = "Bonus  +5% damage per consecutive attack on the same enemy, up to +20% (any weapon)",
        ["Mage/ArcaneMind"] = "Defense  10% damage to MP with a staff (remaining damage to HP)",
        ["Mage/SpellMastery"] = "Bonus  all skills cost 25% less MP (min 1, any weapon)",
    };

    private static void CheckData()
    {
        // 저장된 번호는 그대로, 새 종류는 뒤에 붙는다
        Check((int)SkillPassive.DirectHitReduction == 1 && (int)SkillPassive.ChainBonus == 2 && (int)SkillPassive.ManaReduction == 5 &&
              (int)SkillPassive.WeaponAccuracy == 8 && (int)SkillPassive.WeaponRange == 9 && (int)SkillPassive.WeaponDodge == 10 &&
              (int)SkillPassive.WeaponCrit == 11, "existing SkillPassive numbers unchanged");
        Check((int)SkillPassive.SwordDamage == 12 && (int)SkillPassive.VisionRange == 13 && (int)SkillPassive.SameTargetStreak == 14,
            "new SkillPassive values appended");

        foreach (PassiveReworkDataSetup.Plan plan in PassiveReworkDataSetup.Plans)
        {
            var skill = AssetDatabase.LoadAssetAtPath<UISkillData>(plan.path);
            string n = plan.path + ": ";
            Check(skill != null && AssetDatabase.AssetPathToGUID(plan.path) == plan.guid, n + "asset and GUID preserved");
            Check(skill.displayName == plan.displayName && skill.passive == plan.passive && skill.power == plan.power,
                n + "applied as " + plan.displayName + " " + plan.passive + " " + plan.power + " (now '" + skill.displayName + "' " + skill.passive + " " + skill.power + ")");
            Check(plan.description == null || skill.description == plan.description, n + "description");
        }
        Check(Load("Archer/KeenEye").description == "Sharpen your aim.", "Precise Aim keeps its description");
        var lightFoot = Load("Rogue/SwiftStep");
        Check(lightFoot.displayName == "Light Foot" && lightFoot.passive == SkillPassive.WeaponDodge && lightFoot.power == 8 &&
              lightFoot.description == "Move with light steps.", "Light Foot unchanged: dagger dodge +8");
        var arcaneMind = Load("Mage/ArcaneMind");
        var spellMastery = Load("Mage/SpellMastery");
        Check(arcaneMind.displayName == "Mana Ward" && arcaneMind.passive == SkillPassive.ManaShield && arcaneMind.power == 10 &&
              arcaneMind.skillClass == SkillClass.Mage, "Mana Ward: staff damage absorption 10%");
        Check(spellMastery.displayName == "Arcane Mind" && spellMastery.passive == SkillPassive.ManaReduction && spellMastery.power == 25 &&
              spellMastery.skillClass == SkillClass.Mage, "Arcane Mind: universal skill MP -25%");
        using (SHA256 sha = SHA256.Create())
        {
            foreach (var entry in UntouchedHashes)
            {
                string hash = string.Concat(sha.ComputeHash(File.ReadAllBytes(entry.Key)).Select(b => b.ToString("x2")));
                Check(hash == entry.Value, "file not modified since the rework started: " + entry.Key);
            }
        }

        var catalog = AssetDatabase.LoadAssetAtPath<PlayerSaveCatalog>("Assets/GameData/PlayerSaveCatalog.asset");
        foreach (Node node in Nodes)
        {
            var skill = Load(node.role);
            string n = node.role + ": ";
            Check(skill != null && !skill.IsActive && !skill.IsWeaponSkill && skill.skillId == node.id, n + "passive node, skill id " + node.id);
            Check(skill.skillPointCost == 2 && skill.treePointsRequired == node.treePoints && skill.requiredLevel == 1 && skill.replaces == null,
                n + "cost / tree points / level");
            Check(skill.prerequisites.Select(Guid).SequenceEqual(node.prerequisites) && skill.anyPrerequisites.Select(Guid).SequenceEqual(node.anyPrerequisites),
                n + "prerequisites unchanged");
            Check(Guid(skill.icon) == node.icon, n + "icon unchanged");
            Check(catalog != null && catalog.TryGetId(skill, out _), n + "still in the save catalog");

            // 툴팁: 이름 → 설명 → 효과 한 줄, 예전 효과 문구 없음
            string tip = SkillTooltipText.Build(skill, 0, "", null);
            var lines = Regex.Replace(tip, "<[^>]+>", "").Split('\n').Select(line => line.TrimEnd()).Where(line => line.Length > 0).ToList();
            Check(lines.Count == 3 && lines[0] == skill.displayName && lines[1] == skill.description && lines[2] == PassiveLines[node.role],
                n + "tooltip = name / description / '" + PassiveLines[node.role] + "' (got '" + (lines.Count > 2 ? lines[2] : "") + "')");
            foreach (string stale in new[] { "Long Draw", "Vital Sense", "Battle Training", "Range +", "Critical chance", "different Warrior", "sword or spear" })
                Check(tip.IndexOf(stale, StringComparison.Ordinal) < 0, n + "no stale text '" + stale + "'");
            string description = skill.description;
            Check(description.Length <= 45 && description.EndsWith(".") && description.IndexOf(". ", StringComparison.Ordinal) < 0 &&
                  !Regex.IsMatch(description, @"\d|%|planned|preview|test|debug|damage|range|tile|turn|\bMP\b|cost", RegexOptions.IgnoreCase),
                n + "short description without numbers (SkillTooltipChecks rule)");
        }
        foreach (string mage in new[] { "Mage/ArcaneMind", "Mage/SpellMastery" })
            Check(SkillTooltipText.PassiveLine(Load(mage)) == PassiveLines[mage], mage + " tooltip line unchanged");
    }

    // ---------- 2) 규칙 ----------

    private sealed class Rig
    {
        public GameObject go;
        public PlayerController player;
        public PlayerSkills owner;
        public SkillCombatEffects effects;
        public UnitStats stats;
        public EquipmentManager equipment;
        public PlayerProgression progression;
        public List<UISkillData> learned;
    }

    private static void Set(UnityEngine.Object obj, string name, int value)
    {
        var data = new SerializedObject(obj);
        data.FindProperty(name).intValue = value;
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void Link(UnityEngine.Object obj, string name, UnityEngine.Object value)
    {
        var data = new SerializedObject(obj);
        data.FindProperty(name).objectReferenceValue = value;
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void Invoke(object target, string method, params object[] args) =>
        target.GetType().GetMethod(method, Private).Invoke(target, args);

    private static void SetHealth(UnitStats unit, int health) => typeof(UnitStats).GetProperty("CurrentHealth").SetValue(unit, health);

    // 코루틴을 끝까지 돌린다. 안쪽 IEnumerator도 따라 들어간다. WaitForSeconds는 기다리지 않는다
    private static void Drive(IEnumerator routine)
    {
        var stack = new Stack<IEnumerator>();
        stack.Push(routine);
        int steps = 0;
        while (stack.Count > 0 && ++steps < 2000)
        {
            IEnumerator top = stack.Peek();
            if (!top.MoveNext()) { stack.Pop(); continue; }
            if (top.Current is IEnumerator nested) stack.Push(nested);
        }
        Check(steps < 2000, "coroutine finished");
    }

    // CombatSystem 마지막 단계와 같은 반올림(최소 1)
    private static int Rounded(float damage) => Mathf.Max(1, Mathf.FloorToInt(damage + 0.5f));

    private static void CheckRules()
    {
        var scene = EditorSceneManager.NewPreviewScene();
        var root = new GameObject("Passive rework rules");
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
        var turnObject = new GameObject("Turn manager");
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(turnObject, scene);
        var savedEnemies = EnemyController.AllEnemies.ToArray();
        var savedTurns = TurnManager.Instance;
        var hudField = typeof(AbyssHUD).GetField("activeHUD", BindingFlags.Static | BindingFlags.NonPublic);
        object savedHud = hudField.GetValue(null);
        var randomState = UnityEngine.Random.state;
        float timeScale = Time.timeScale;
        var instance = typeof(TurnManager).GetProperty("Instance");
        var created = new List<UnityEngine.Object>();
        T Make<T>() where T : ScriptableObject { var value = ScriptableObject.CreateInstance<T>(); created.Add(value); return value; }
        FogOfWar fog = null;
        try
        {
            hudField.SetValue(null, null); // 열린 HUD 창이 SkipTurn·알림에 끼어들지 않게
            EnemyController.AllEnemies.Clear();
            UnityEngine.Random.InitState(20261118);

            // 명중 100%, 회피·치명타 0%, 능력치 10(능력치 보너스 0), 방어구 없음 → 피해가 정해진다
            var balance = Make<AttributeBalance>();
            balance.baseAccuracy = 100; balance.accuracy = 0; balance.maxAccuracy = 100;
            balance.baseDodge = 0; balance.dodge = 0; balance.baseCritChance = 0; balance.critChance = 0;
            balance.baseHP = 1000; balance.baseMP = 200;
            var tile = Make<Tile>();
            EquipmentItemData Weapon(AttackType type, WeaponFamily family, int range)
            {
                var item = Make<EquipmentItemData>();
                item.itemName = "Test " + family;
                item.slot = EquipmentSlot.Weapon; item.attackType = type; item.weaponFamily = family; item.baseDamage = 100; item.attackRange = range;
                return item;
            }
            var sword = Weapon(AttackType.Melee, WeaponFamily.Sword, 1);
            var spear = Weapon(AttackType.Melee, WeaponFamily.Spear, 1);
            var dagger = Weapon(AttackType.Melee, WeaponFamily.Dagger, 1);
            var bow = Weapon(AttackType.Ranged, WeaponFamily.Bow, 4);
            var staff = Weapon(AttackType.Magic, WeaponFamily.Staff, 3);

            // 다른 검사·던전 칸과 겹치지 않는 먼 곳에 맵을 만든다
            Vector3Int origin = new Vector3Int(500, 500, 0);
            Vector3Int C(int x, int y) => origin + new Vector3Int(x, y, 0);
            var grid = root.AddComponent<Grid>();
            var floor = new GameObject("Floor", typeof(Tilemap)).GetComponent<Tilemap>(); floor.transform.SetParent(root.transform);
            var walls = new GameObject("Walls", typeof(Tilemap)).GetComponent<Tilemap>(); walls.transform.SetParent(root.transform);
            for (int y = -12; y <= 12; y++)
                for (int x = -12; x <= 12; x++) floor.SetTile(C(x, y), tile);
            walls.SetTile(C(0, 3), tile); // 북쪽 벽 한 칸: 그 뒤는 시야가 늘어도 보이지 않아야 한다
            floor.CompressBounds(); walls.CompressBounds();

            var manager = turnObject.AddComponent<TurnManager>();
            instance.SetValue(null, manager);
            // 적 턴은 돌리지 않는다: 첫 유닛 턴 알림에서 바로 멈춘다(적이 움직이거나 공격하지 않게)
            manager.UnitTurnStarted += (unit, cell) => typeof(TurnManager).GetProperty("CurrentState").SetValue(manager, TurnState.GameOver);
            void ResetTurn()
            {
                typeof(TurnManager).GetProperty("CurrentState").SetValue(manager, TurnState.PlayerTurn);
                typeof(TurnManager).GetProperty("IsProcessingTurn").SetValue(manager, false);
            }

            void Attributes(GameObject go)
            {
                var attributes = go.AddComponent<CharacterAttributes>();
                Link(attributes, "balance", balance);
                foreach (string name in new[] { "strength", "agility", "vitality", "wisdom", "perception" }) Set(attributes, name, 10);
            }
            Rig MakePlayer(string name)
            {
                var go = new GameObject(name); go.transform.SetParent(root.transform);
                Attributes(go);
                var rig = new Rig { go = go };
                rig.equipment = go.AddComponent<EquipmentManager>();
                rig.stats = go.AddComponent<UnitStats>();
                typeof(UnitStats).GetMethod("Awake", Private).Invoke(rig.stats, null);
                rig.progression = go.AddComponent<PlayerProgression>();
                rig.player = go.AddComponent<PlayerController>();
                rig.player.Initialize(grid, null, walls, floor);
                rig.player.PlaceAtCell(origin);
                rig.owner = go.AddComponent<PlayerSkills>();
                Link(rig.owner, "player", rig.player); Link(rig.owner, "stats", rig.stats); Link(rig.owner, "progression", rig.progression);
                rig.effects = go.AddComponent<SkillCombatEffects>();
                Link(rig.effects, "skills", rig.owner);
                Invoke(rig.effects, "Start"); // TurnManager.PlayerTurnEnded를 구독한다(실제 게임과 같은 행동 끝)
                var facing = go.AddComponent<UnitFacing>();
                Link(facing, "visual", go.AddComponent<SpriteRenderer>());
                typeof(PlayerController).GetField("unitFacing", Private).SetValue(rig.player, facing);
                typeof(PlayerController).GetField("attackEffects", Private).SetValue(rig.player, go.AddComponent<UnitAttackEffects>());
                rig.learned = (List<UISkillData>)typeof(PlayerSkills).GetField("learned", Private).GetValue(rig.owner);
                return rig;
            }
            var hero = MakePlayer("Hero");
            Check(hero.player.isActiveAndEnabled, "fixture: active preview-scene player reports isActiveAndEnabled in edit mode");

            EnemyController Enemy(string name, Vector3Int cell)
            {
                var go = new GameObject(name); go.transform.SetParent(root.transform);
                Attributes(go);
                go.AddComponent<EquipmentManager>();
                var unit = go.AddComponent<UnitStats>();
                typeof(UnitStats).GetMethod("Awake", Private).Invoke(unit, null);
                var enemy = go.AddComponent<EnemyController>();
                enemy.Initialize(grid, walls, floor, hero.player);
                enemy.PlaceAtCell(cell);
                EnemyController.AllEnemies.Add(enemy);
                return enemy;
            }
            Enemy("Sentinel", C(10, -10)); // 적 턴 멈춤 알림을 받는 첫 적
            var a = Enemy("Enemy A", C(1, 0));
            var b = Enemy("Enemy B", C(-1, 0));
            var c = Enemy("Enemy C", C(0, 1));
            UnitStats A = a.GetComponent<UnitStats>(), B = b.GetComponent<UnitStats>(), Cs = c.GetComponent<UnitStats>();

            var controller = root.AddComponent<WeaponSkillController>();

            // 실제 기본 공격 코루틴(PlayerController.AttackEnemy). 타격마다 실제로 깎인 HP(빗나가면 0)
            List<int> Basic(Rig rig, EnemyController enemy)
            {
                var target = enemy.GetComponent<UnitStats>();
                SetHealth(target, target.MaxHealth);
                var hits = new List<int>();
                Action<CombatResult, int> record = (result, applied) => hits.Add(result != null && result.hit ? applied : 0);
                target.HitReported += record;
                try
                {
                    var routine = (IEnumerator)typeof(PlayerController).GetMethod("AttackEnemy", Private)
                        .Invoke(rig.player, new object[] { enemy, enemy.CurrentCell - rig.player.CurrentCell });
                    Drive(routine);
                }
                finally { target.HitReported -= record; }
                ResetTurn();
                return hits;
            }
            // 실제 무기 스킬 시전(Prepare → Cast → 턴 넘김). 적마다 타격별 피해
            Dictionary<UnitStats, List<int>> Cast(Rig rig, UISkillData skill, Vector3Int selected, params UnitStats[] targets)
            {
                var hits = new Dictionary<UnitStats, List<int>>();
                var records = new List<(UnitStats, Action<CombatResult, int>)>();
                foreach (UnitStats target in targets)
                {
                    SetHealth(target, target.MaxHealth);
                    var list = hits[target] = new List<int>();
                    Action<CombatResult, int> record = (result, applied) => list.Add(result != null && result.hit ? applied : 0);
                    target.HitReported += record;
                    records.Add((target, record));
                }
                try
                {
                    controller.RestoreCooldown(skill, 0);
                    rig.stats.RestoreMana(1000);
                    Check(controller.Prepare(skill, rig.owner, selected, out List<Vector3Int> cells), skill.displayName + " starts");
                    Drive(controller.Cast(skill, rig.owner, selected, cells));
                }
                finally { foreach (var (target, record) in records) target.HitReported -= record; }
                ResetTurn();
                return hits;
            }
            UISkillData WeaponSkill(SkillClass skillClass, WeaponSkillShape shape, int power, int hits)
            {
                var skill = Make<UISkillData>();
                skill.skillId = "test." + skillClass + shape + created.Count; skill.displayName = "Test " + skillClass + " " + shape;
                skill.skillClass = skillClass; skill.kind = SkillKind.Active; skill.effect = SkillEffect.WeaponAttack;
                skill.power = power; skill.range = 1; skill.manaCost = 1; skill.cooldownTurns = 0;
                skill.weaponSkill = new WeaponSkillSettings
                {
                    shape = shape, hits = hits, requiredWeapon = WeaponRequirement.Melee, primaryAttribute = AttributeType.STR,
                    primaryPercentPerPoint = 0f, impactDelay = 0, hitInterval = 0, recoveryDelay = 0
                };
                return skill;
            }
            CalculatedStats Calc() => CharacterStatCalculator.Calculate(hero.go.GetComponent<CharacterAttributes>());

            var swordMastery = Load("Warrior/IronSkin");
            var ironSkin = Load("Warrior/BattleTraining");
            var preciseAim = Load("Archer/KeenEye");
            var keenEye = Load("Archer/CriticalAim");
            var lightFoot = Load("Rogue/SwiftStep");
            var pursuit = Load("Rogue/ExploitWeakness");
            var flurry = Load("Rogue/RetreatingSlash");
            Check(flurry != null && flurry.displayName == "Focused Flurry" && flurry.weaponSkill.hits == 5, "real Focused Flurry asset has 5 hits");

            // ---- 아무 패시브도 없으면 예전과 같다 ----
            hero.equipment.Equip(dagger);
            var daggerStrike = WeaponSkill(SkillClass.Rogue, WeaponSkillShape.Single, 100, 1);
            Check(Mathf.Approximately(hero.effects.BasicDamageScale(A), 1f) && Mathf.Approximately(hero.effects.DamageScale(daggerStrike, A), 1f) &&
                  hero.effects.VisionBonusTiles == 0, "no passives: scale 1, no vision bonus");
            for (int i = 0; i < 3; i++)
                Check(Basic(hero, a).SequenceEqual(new[] { 60, 60 }), "no passives: dagger basic stays 2 x 60 on repeated attacks (" + i + ")");
            Check(hero.stats.TakeDamage(62) == 60, "no passives: enemy direct hit 62 - defense 2 = 60");
            SetHealth(hero.stats, hero.stats.MaxHealth);

            // ---- 첫 패시브는 주무기 종류, 두 번째는 무기 상관없음 ----
            balance.baseAccuracy = 50; balance.baseDodge = 5;
            hero.learned.AddRange(new[] { swordMastery, ironSkin, preciseAim, keenEye, lightFoot, pursuit });
            foreach (var (weapon, label) in new[] { (sword, "sword"), (spear, "spear"), (dagger, "dagger"), (bow, "bow"), (staff, "staff"), ((EquipmentItemData)null, "unarmed") })
            {
                if (weapon != null) hero.equipment.Equip(weapon); else hero.equipment.Unequip(EquipmentSlot.Weapon);
                bool isBow = weapon == bow, isDagger = weapon == dagger, isSword = weapon == sword;
                Check(Mathf.Approximately(Calc().AccuracyPercent, isBow ? 58 : 50), label + ": Precise Aim +8 accuracy only with a bow");
                Check(Mathf.Approximately(Calc().DodgeChancePercent, isDagger ? 13 : 5), label + ": Light Foot +8 dodge only with a dagger");
                Check(Mathf.Approximately(hero.effects.BasicDamageScale(A), isSword ? 1.1f : 1f), label + ": Sword Mastery only with a main-hand sword");
                Check(hero.effects.VisionBonusTiles == 1 && SkillCombatEffects.VisionBonus(hero.player) == 1, label + ": Keen Eye vision +1 with any weapon");
                Check(Calc().WeaponRangeBonusTiles == 0 && Mathf.Approximately(Calc().CritChancePercent, 0), label + ": no old range / crit bonus");
            }
            hero.equipment.Equip(spear);
            hero.equipment.Equip(sword, EquipmentSlot.OffHand);
            Check(hero.equipment.HasReserveWeapon && Mathf.Approximately(hero.effects.BasicDamageScale(A), 1f), "reserve sword in the off-hand does not count");
            hero.equipment.Unequip(EquipmentSlot.OffHand);
            balance.baseAccuracy = 100; balance.baseDodge = 0;
            hero.learned.Clear();

            // ---- Sword Mastery: 주무기 검의 기본 공격과 공격 스킬 직접 피해 +10% ----
            hero.learned.Add(swordMastery);
            var warriorStrike = WeaponSkill(SkillClass.Warrior, WeaponSkillShape.Single, 100, 1);
            hero.learned.Add(warriorStrike);
            hero.equipment.Equip(sword);
            Check(Basic(hero, a).SequenceEqual(new[] { 110 }), "sword basic attack 100 -> 110");
            Check(Basic(hero, a).SequenceEqual(new[] { 110 }), "Sword Mastery does not stack over actions");
            Check(Cast(hero, warriorStrike, a.CurrentCell, A)[A].SequenceEqual(new[] { 110 }), "sword attack skill 100 -> 110");
            hero.equipment.Equip(spear);
            Check(Basic(hero, a).SequenceEqual(new[] { 100 }) && Cast(hero, warriorStrike, a.CurrentCell, A)[A].SequenceEqual(new[] { 100 }),
                "spear: no Sword Mastery on basic or skill");
            hero.equipment.Equip(dagger);
            Check(Basic(hero, a).SequenceEqual(new[] { 60, 60 }), "dagger: 2 x 60, no Sword Mastery");
            hero.equipment.Equip(bow);
            Check(Basic(hero, a).SequenceEqual(new[] { 100 }), "bow: no Sword Mastery");
            hero.equipment.Unequip(EquipmentSlot.Weapon);
            Check(Basic(hero, a).SequenceEqual(new[] { hero.stats.Attack }), "unarmed: UnitStats.Attack, no Sword Mastery");
            hero.equipment.Equip(sword);
            var guard = Make<UISkillData>();
            guard.skillClass = SkillClass.Warrior; guard.kind = SkillKind.Active; guard.effect = SkillEffect.Guard; guard.guardPercent = 50; guard.manaCost = 0;
            Check(Mathf.Approximately(hero.effects.DamageScale(guard, A), 1f), "non-attack skill gets no damage bonus");
            var heal = Make<UISkillData>();
            heal.skillClass = SkillClass.Warrior; heal.kind = SkillKind.Active; heal.effect = SkillEffect.SelfHeal; heal.power = 20; heal.manaCost = 0;
            hero.learned.Add(heal);
            SetHealth(hero.stats, hero.stats.MaxHealth - 100);
            Check(hero.owner.TryUse(heal) && hero.stats.CurrentHealth == hero.stats.MaxHealth - 100, "healing is not instant");
            var recovery = hero.stats.GetComponent<PlayerTimedBuffStatus>();
            Check(recovery.PendingHealing == 20, "healing is not boosted (+20, not +22)");
            for(int tick=0;tick<3;tick++) recovery.Tick();
            Check(hero.stats.CurrentHealth == hero.stats.MaxHealth - 80, "healing is spread over three turns");
            ResetTurn();
            SkillPoisonStatus.Apply(A, 4, 3, hero.progression, null);
            int beforeTick = A.CurrentHealth;
            Invoke(a.GetComponent<SkillPoisonStatus>(), "OnUnitTurnStarted", A, a.CurrentCell);
            Check(A.CurrentHealth == beforeTick - 4, "poison tick is not boosted by Sword Mastery");
            Check(A.ApplyCalculatedDamage(7) == 7, "ground / trap damage is not boosted");
            UnityEngine.Object.DestroyImmediate(a.GetComponent<SkillPoisonStatus>());
            hero.learned.Clear();

            // ---- Iron Skin: 무기와 상관없이 적의 직접 공격 -10%, 가드·지형 피해 규칙 유지, 옛 연계 +15% 없음 ----
            hero.learned.Add(ironSkin);
            foreach (var weapon in new[] { null, bow, sword, dagger, staff })
            {
                if (weapon != null) hero.equipment.Equip(weapon); else hero.equipment.Unequip(EquipmentSlot.Weapon);
                SetHealth(hero.stats, hero.stats.MaxHealth);
                Check(hero.stats.TakeDamage(62) == 54, "Iron Skin: direct hit 60 -> 54 with " + (weapon != null ? weapon.itemName : "no weapon"));
            }
            SetHealth(hero.stats, hero.stats.MaxHealth);
            hero.effects.GrantGuard(50);
            Check(hero.stats.TakeDamage(62) == 27 && hero.effects.GuardPercent == 0, "Iron Skin then guard: 60 x 0.9 x 0.5 = 27, guard used");
            Check(hero.stats.ApplyCalculatedDamage(20) == 20, "Iron Skin does not reduce burn / poison / ground / trap damage");
            Check(A.TakeDamage(62) == 60, "Iron Skin is not global: an enemy without the passive takes 60");
            var other = MakePlayer("Other player");
            Check(other.stats.TakeDamage(62) == 60, "Iron Skin is not global: another player without the passive takes 60");
            Invoke(other.effects, "OnDestroy"); // 편집 모드에서는 OnDestroy가 불리지 않으므로 턴 구독을 직접 푼다
            UnityEngine.Object.DestroyImmediate(other.go);
            var warriorFollow = WeaponSkill(SkillClass.Warrior, WeaponSkillShape.Single, 100, 1);
            hero.equipment.Equip(sword);
            hero.effects.BeginCast(warriorStrike);
            hero.effects.RecordHit(warriorStrike, A);
            hero.effects.FinishCast(warriorStrike);
            Invoke(hero.effects, "OnPlayerTurnEnded");
            hero.effects.BeginCast(warriorFollow);
            Check(Mathf.Approximately(hero.effects.DamageScale(warriorFollow, A), 1f), "old Battle Training chain +15% is gone from this node");
            Invoke(hero.effects, "OnPlayerTurnEnded");
            SetHealth(hero.stats, hero.stats.MaxHealth);
            hero.learned.Clear();

            // ---- Relentless Pursuit: 같은 적 연속 공격 행동 0/5/10/15/20%, 한 행동 안에서는 고정 ----
            hero.learned.Add(pursuit);
            hero.equipment.Equip(dagger);
            int[] expectedSteps = { 60, 63, 66, 69, 72, 72 };
            for (int action = 0; action < expectedSteps.Length; action++)
            {
                var hits = Basic(hero, a);
                Check(hits.Count == 2 && hits[0] == expectedSteps[action] && hits[1] == expectedSteps[action],
                    "dagger action " + (action + 1) + ": both hits " + expectedSteps[action] + " (got " + string.Join(",", hits) + ")");
                Check(hero.effects.PursuitStreak(A) == action + 1, "one action counts once, not per hit (streak " + hero.effects.PursuitStreak(A) + ")");
            }
            // 대상 바꾸기
            Check(Basic(hero, b).SequenceEqual(new[] { 60, 60 }) && hero.effects.PursuitStreak(A) == 0 && hero.effects.PursuitStreak(B) == 1,
                "switching to B starts at 0% and drops A");
            Check(Basic(hero, a).SequenceEqual(new[] { 60, 60 }), "back to A: streak was broken");
            // 공격이 아닌 행동(대기·버프·그 밖에 턴만 넘기는 행동)
            Basic(hero, a);
            Check(hero.effects.PursuitStreak(A) == 2, "A streak 2 before waiting");
            hero.player.SkipTurn(); ResetTurn();
            Check(hero.effects.PursuitStreak(A) == 0 && Basic(hero, a).SequenceEqual(new[] { 60, 60 }), "wait (skip turn) breaks the streak");
            var dodgeBuff = Make<UISkillData>();
            dodgeBuff.skillClass = SkillClass.Rogue; dodgeBuff.kind = SkillKind.Active; dodgeBuff.effect = SkillEffect.Guard; dodgeBuff.guardPercent = 20; dodgeBuff.manaCost = 0;
            hero.learned.Add(dodgeBuff);
            Check(hero.owner.TryUse(dodgeBuff), "buff skill used"); ResetTurn();
            Check(hero.effects.PursuitStreak(A) == 0 && Basic(hero, a).SequenceEqual(new[] { 60, 60 }), "buff action breaks the streak");
            typeof(SkillCombatEffects).GetProperty("GuardPercent").SetValue(hero.effects, 0);
            manager.EndPlayerTurn(); ResetTurn(); // 이동·아이템·무기 교체도 공격 행동 없이 턴만 넘긴다
            Check(hero.effects.PursuitStreak(A) == 0, "a turn without an attack action (move / item / swap) breaks the streak");
            // 전부 빗나간 행동
            Basic(hero, a); Basic(hero, a);
            balance.baseAccuracy = 0;
            Check(Basic(hero, a).SequenceEqual(new[] { 0, 0 }), "fully missed action");
            balance.baseAccuracy = 100;
            Check(hero.effects.PursuitStreak(A) == 0 && Basic(hero, a).SequenceEqual(new[] { 60, 60 }), "an entirely missed action breaks the streak");
            // 독은 쌓지도, 보너스를 받지도 않는다
            Check(hero.effects.PursuitStreak(A) == 1, "streak 1 before poison");
            SkillPoisonStatus.Apply(A, 4, 3, hero.progression, null);
            for (int tick = 0; tick < 3; tick++)
            {
                int hp = A.CurrentHealth;
                Invoke(a.GetComponent<SkillPoisonStatus>(), "OnUnitTurnStarted", A, a.CurrentCell);
                Check(A.CurrentHealth == hp - 4, "poison tick stays 4");
            }
            Check(hero.effects.PursuitStreak(A) == 1, "poison ticks do not build the streak");
            UnityEngine.Object.DestroyImmediate(a.GetComponent<SkillPoisonStatus>());
            Check(Basic(hero, a).SequenceEqual(new[] { 63, 63 }) && hero.effects.PursuitStreak(A) == 2, "next attack continues at +5%");

            // 연속 베기 5타: 같은 행동의 다섯 타격 모두 행동 전 보너스, 끝나면 1만 오른다
            hero.learned.Add(flurry);
            // SkillCombatEffects와 같은 식: 1 + 보너스% / 100
            float Scale(int percent) => 1f + percent / 100f;
            float Hit(int hitIndex, float scale) => 100f * (WeaponSkillDamage.Multiplier(flurry, hero.go, hitIndex) * scale);
            Basic(hero, b); // A와 C의 연속을 끊는다
            var fresh = Cast(hero, flurry, c.CurrentCell, Cs)[Cs];
            Check(fresh.Count == 5 && fresh.Take(4).All(h => h == 66) && fresh[4] == 92 && fresh.Sum() == 356,
                "Focused Flurry first action: 66 x 4 + 92 = 356 (got " + string.Join(",", fresh) + ")");
            Check(hero.effects.PursuitStreak(Cs) == 1, "5 hits count as one action");
            var second = Cast(hero, flurry, c.CurrentCell, Cs)[Cs];
            Check(second.Count == 5 && second.Take(4).All(h => h == Rounded(Hit(0, Scale(5)))) && second[4] == Rounded(Hit(4, Scale(5))) && second[0] == 69 && second[4] == 97,
                "Focused Flurry second action: every hit +5%, no ramp inside the cast (got " + string.Join(",", second) + ")");
            Check(hero.effects.PursuitStreak(Cs) == 2, "streak +1 after the 5-hit cast");

            // 여러 적: 직전 행동에서도 맞힌 적만 이어진다. 한 적은 맞은 횟수로 부풀지 않는다
            var around = WeaponSkill(SkillClass.Rogue, WeaponSkillShape.Around, 100, 1);
            hero.learned.Add(around);
            Basic(hero, a);
            Check(hero.effects.PursuitStreak(A) == 1 && hero.effects.PursuitStreak(Cs) == 0, "A streak 1, C dropped");
            var spread = Cast(hero, around, hero.player.CurrentCell, A, B, Cs);
            Check(spread[A].SequenceEqual(new[] { 105 }) && spread[B].SequenceEqual(new[] { 100 }) && spread[Cs].SequenceEqual(new[] { 100 }),
                "multi-target cast: A +5% (overlap), B and C +0%");
            Check(hero.effects.PursuitStreak(A) == 2 && hero.effects.PursuitStreak(B) == 1 && hero.effects.PursuitStreak(Cs) == 1, "each target +1 once");

            // 다음 턴 시작 전에 터지는 예약 공격(저격 발사)은 보너스를 받지도, 쌓지도 않는다
            typeof(TurnManager).GetProperty("IsProcessingTurn").SetValue(manager, true);
            SetHealth(A, A.MaxHealth);
            int beforeQueued = A.CurrentHealth;
            Drive(controller.ReleaseSniper(daggerStrike, hero.owner, a));
            Check(beforeQueued - A.CurrentHealth == 100, "queued shot before the player turn: no pursuit bonus (100)");
            ResetTurn();
            Check(hero.effects.PursuitStreak(A) == 2, "queued shot does not build the streak");
            Check(Basic(hero, a).SequenceEqual(new[] { 66, 66 }) && hero.effects.PursuitStreak(A) == 3,
                "the next real action still counts (+10%), even though the queued shot started an attack action");

            // 무기와 상관없음: 활·검·맨손 모두 쌓인다. Sword Mastery와는 더해진다
            // 검사 편의상 턴을 쓰지 않고 무기를 바꾼다(게임의 R 교체는 턴을 넘기므로 연속이 끊긴다)
            hero.equipment.Equip(bow);
            Check(Basic(hero, a).SequenceEqual(new[] { 115 }) && hero.effects.PursuitStreak(A) == 4, "bow continues a streak built with a dagger (+15%)");
            hero.player.SkipTurn(); ResetTurn();
            Check(Basic(hero, a).SequenceEqual(new[] { 100 }) && Basic(hero, a).SequenceEqual(new[] { 105 }), "bow: 100, then 105");
            hero.equipment.Unequip(EquipmentSlot.Weapon);
            hero.player.SkipTurn(); ResetTurn();
            float unarmed = hero.stats.Attack;
            Check(Basic(hero, a).SequenceEqual(new[] { Rounded(unarmed * (1f * Scale(0))) }) && Basic(hero, a).SequenceEqual(new[] { Rounded(unarmed * (1f * Scale(5))) }) &&
                  Basic(hero, a).SequenceEqual(new[] { Rounded(unarmed * (1f * Scale(10))) }) && hero.effects.PursuitStreak(A) == 3, "unarmed builds the streak too");
            hero.equipment.Equip(sword);
            hero.learned.Add(swordMastery);
            hero.player.SkipTurn(); ResetTurn();
            Check(Basic(hero, a).SequenceEqual(new[] { 110 }) && Basic(hero, a).SequenceEqual(new[] { 115 }), "sword: Sword Mastery 10% + pursuit 5% add up (115)");
            hero.learned.Remove(swordMastery);

            // 죽었거나 사라진 적은 지운다
            var streaks = (IDictionary)typeof(SkillCombatEffects).GetField("pursuitStreaks", Private).GetValue(hero.effects);
            hero.effects.BeginAttackAction();
            hero.effects.OnDirectHit(A);
            hero.effects.OnDirectHit(B);
            SetHealth(A, 0);
            Invoke(hero.effects, "OnPlayerTurnEnded");
            Check(streaks.Count == 1 && hero.effects.PursuitStreak(B) > 0 && hero.effects.PursuitStreak(A) == 0, "dead target removed at the end of the action");
            SetHealth(A, A.MaxHealth);
            hero.effects.BeginAttackAction();
            hero.effects.OnDirectHit(A);
            hero.effects.OnDirectHit(B);
            EnemyController.AllEnemies.Remove(b);
            UnityEngine.Object.DestroyImmediate(b.gameObject); // 맞힌 뒤 행동이 끝나기 전에 사라졌다(씬 이동 등)
            Invoke(hero.effects, "OnPlayerTurnEnded");
            Check(streaks.Count == 1 && hero.effects.PursuitStreak(A) == 1, "destroyed enemy reference cleared");
            hero.learned.Clear();
            Check(Mathf.Approximately(hero.effects.BasicDamageScale(A), 1f) && Mathf.Approximately(hero.effects.DamageScale(daggerStrike, A), 1f),
                "forgetting the passive (no learned node) removes the bonus");
            Invoke(hero.effects, "OnPlayerTurnEnded");

            // ---- Keen Eye: 실제 시야 6 → 7, 벽 뒤는 그대로, 제자리에서 배우기·복원, 새 플레이어 연결 ----
            var fogObject = new GameObject("Fog"); fogObject.transform.SetParent(root.transform);
            var fogMap = new GameObject("Fog tiles", typeof(Tilemap)).GetComponent<Tilemap>(); fogMap.transform.SetParent(root.transform);
            fog = fogObject.AddComponent<FogOfWar>();
            Link(fog, "floor", floor); Link(fog, "walls", walls); Link(fog, "fog", fogMap);
            Invoke(fog, "Start");
            Check(fog.isActiveAndEnabled && fog.EffectiveVisionRange() == 6, "fog fixture: base vision 6");
            var far = Enemy("Enemy far", C(7, 0));
            void FogUpdate() => Invoke(fog, "Update");
            hero.equipment.Equip(bow);
            int bowRange = hero.player.GetAttackRange();
            var bowShot = WeaponSkill(SkillClass.Archer, WeaponSkillShape.Single, 100, 1);
            bowShot.range = 4;
            int skillRange = WeaponSkillArea.Range(bowShot, hero.player);
            fog.BindPlayer(hero.player);
            FogUpdate();
            Check(fog.IsCellVisible(C(6, 0)) && !fog.IsCellVisible(C(7, 0)) && !far.IsVisibleToPlayer(fog), "no Keen Eye: radius 6, enemy at 7 hidden");
            Check(!far.IsVisibleToPlayer(null), "no fog fallback: enemy at 7 hidden");
            hero.learned.Add(keenEye);
            Check(fog.EffectiveVisionRange() == 7, "Keen Eye: effective vision 7");
            FogUpdate(); // 움직이지 않았다
            Check(fog.IsCellVisible(C(7, 0)) && !fog.IsCellVisible(C(8, 0)), "learned while standing still: radius 7 right away");
            Check(far.IsVisibleToPlayer(fog), "enemy at 7 becomes visible in the same update");
            Check(far.IsVisibleToPlayer(null), "no fog fallback also uses Keen Eye");
            Check(fog.IsCellVisible(C(0, 3)) && !fog.IsCellVisible(C(0, 4)) && !fog.IsCellVisible(C(0, 7)), "wall still blocks sight behind it");
            Check(hero.player.GetAttackRange() == bowRange && WeaponSkillArea.Range(bowShot, hero.player) == skillRange,
                "Keen Eye does not change basic attack or skill range");
            fog.ToggleDebugRevealAll();
            Check(fog.DebugRevealAll && !fog.IsCellVisible(C(8, 0)), "F8 reveal changes presentation only");
            fog.ToggleDebugRevealAll();
            hero.owner.Restore(new List<UISkillData>(), new List<SkillCooldown>());
            FogUpdate();
            Check(!fog.IsCellVisible(C(7, 0)) && !far.IsVisibleToPlayer(fog), "restore without Keen Eye: radius 6 again");
            hero.owner.Restore(new List<UISkillData> { keenEye }, new List<SkillCooldown>());
            FogUpdate();
            Check(fog.IsCellVisible(C(7, 0)) && far.IsVisibleToPlayer(fog), "restore with Keen Eye while standing still: radius 7");
            hero.owner.Restore(new List<UISkillData>(), new List<SkillCooldown>());
            FogUpdate();
            var scout = MakePlayer("Scout");
            scout.learned.Add(keenEye);
            var cachedCell = typeof(FogOfWar).GetField("hasLastPlayerCell", Private);
            Check((bool)cachedCell.GetValue(fog), "fog cached the hero's cell");
            fog.BindPlayer(scout.player); // 같은 칸의 새 플레이어
            Check(!(bool)cachedCell.GetValue(fog), "binding a new player drops the cached cell");
            FogUpdate();
            Check(fog.IsCellVisible(C(7, 0)) && fog.EffectiveVisionRange() == 7, "binding a new player on the same cell recomputes vision");
            fog.BindPlayer(hero.player);
            FogUpdate();
            Check(!fog.IsCellVisible(C(7, 0)) && fog.EffectiveVisionRange() == 6, "rebinding the player without Keen Eye: radius 6");
        }
        finally
        {
            if (fog != null && typeof(FogOfWar).GetField("fogTile", Private).GetValue(fog) is Tile fogTile)
            {
                if (fogTile.sprite != null)
                {
                    UnityEngine.Object.DestroyImmediate(fogTile.sprite.texture);
                    UnityEngine.Object.DestroyImmediate(fogTile.sprite);
                }
                UnityEngine.Object.DestroyImmediate(fogTile);
            }
            UnityEngine.Object.DestroyImmediate(root);
            UnityEngine.Object.DestroyImmediate(turnObject);
            EditorSceneManager.ClosePreviewScene(scene);
            foreach (var asset in created) UnityEngine.Object.DestroyImmediate(asset);
            EnemyController.AllEnemies.Clear();
            EnemyController.AllEnemies.AddRange(savedEnemies);
            instance.SetValue(null, savedTurns);
            hudField.SetValue(null, savedHud);
            UnityEngine.Random.state = randomState;
            Time.timeScale = timeScale;
        }
    }
}

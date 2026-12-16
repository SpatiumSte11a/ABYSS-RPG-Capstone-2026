using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Abyss.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

// 궁수·도적 14칸 트리 편집 모드 검사. Play Mode를 쓰지 않고, 에셋·프리팹·씬을 저장하지 않는다.
//  1) 설치 결과(28개 에셋, GUID, 연결, HUD 노드 위치, 저장 카탈로그)를 읽기만 한다. ArcherRogueSkillSetup.Install 뒤에 실행한다.
//  2) 미리보기 장면의 분리된 오브젝트로 규칙을 검사한다. 적이 죽어야 하는 검사는 Destroy 대신 PlayerController가 붙은 적을 쓴다
//     (UnitStats.Die가 PlayerController가 있으면 파괴하지 않는다). 그때는 TurnManager.Instance를 비워 GameOver를 부르지 않는다.
// 정적 상태(적 목록, TurnManager.Instance), 난수 상태, Time.timeScale은 끝나면 되돌린다.
public static class ArcherRogueSkillChecks
{
    private static readonly BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static int checks;

    private static void Check(bool value, string message)
    {
        checks++;
        if (!value) throw new Exception("Archer/Rogue check failed: " + message);
    }

    [MenuItem("Abyss UI/Validate Archer Rogue Trees (Edit Mode)")]
    public static void Run()
    {
        if (EditorApplication.isPlaying) throw new Exception("Exit Play Mode before validating.");
        checks = 0;
        CheckProjectData();
        CheckRules();
        Debug.Log("ARCHER_ROGUE_CHECKS_PASS: " + checks + " edit-mode checks; nothing saved, no Play Mode.");
    }

    private static UISkillData Load(string role) => AssetDatabase.LoadAssetAtPath<UISkillData>("Assets/Data/Skills/" + role + ".asset");

    // ---------- 1) 설치된 데이터 ----------

    private static readonly Dictionary<string, string> PreservedGuids = new()
    {
        ["Archer/Shoot"] = "d88f8f36d269420d9f65e2b2940e0202", ["Archer/DoubleShot"] = "9c84b935c28e7fd4181f51eea7fa0f27",
        ["Archer/KeenEye"] = "2f0ab828155c4dcc998a675e2268d4f3", ["Archer/PiercingShot"] = "552878f1e9a447098841c5e67148969d",
        ["Archer/ScatterShot"] = "f7b78dd5dbb2bc94cbea3590bf42425e", ["Archer/CriticalAim"] = "e059071c05d229441a3b98efb728c558",
        ["Rogue/PoisonBlade"] = "53cad832281844c986246a77c5b522be", ["Rogue/TwinFang"] = "1e283aadaceb075418babb54586071de",
        ["Rogue/SwiftStep"] = "2437180ac5fb4b52bdd639578be6ec1a", ["Rogue/BlindingDust"] = "18aa06366c2a44e98f8e407a5e1cc543",
        ["Rogue/Silence"] = "7e2ce0d744a44be09035df2871b679a6", ["Rogue/ExploitWeakness"] = "639ff1bc077739641906fdfd1beb211b",
    };

    // 역할별 선행 스킬(역할 번호). 7·12는 anyPrerequisites [3, 5]
    private static readonly int[][] Requires =
    {
        new int[0], new[] { 0 }, new[] { 0 }, new[] { 0 }, new[] { 0 }, new[] { 0 }, new[] { 3 }, new int[0], new[] { 5 },
        new[] { 6 }, new[] { 8 }, new[] { 6 }, new int[0], new[] { 8 }
    };

    private static void CheckProjectData()
    {
        foreach (var guid in PreservedGuids)
            Check(AssetDatabase.AssetPathToGUID("Assets/Data/Skills/" + guid.Key + ".asset") == guid.Value, "GUID preserved: " + guid.Key);
        Check(Load("Archer/Shoot").skillId == "archer.shoot" && Load("Rogue/PoisonBlade").skillId == "rogue.poisonblade" &&
              Load("Rogue/Silence").skillId == "rogue.silence", "old skill ids preserved");

        var catalog = AssetDatabase.LoadAssetAtPath<PlayerSaveCatalog>("Assets/GameData/PlayerSaveCatalog.asset");
        var ids = new HashSet<string>();
        foreach (var (skillClass, roles) in new[] { (SkillClass.Archer, ArcherRogueSkillSetup.ArcherRoles), (SkillClass.Rogue, ArcherRogueSkillSetup.RogueRoles) })
        {
            UISkillData[] s = roles.Select(Load).ToArray();
            string c = skillClass + ": ";
            Check(s.All(x => x != null) && s.Distinct().Count() == 14, c + "14 distinct assets");
            Check(s.Count(x => !x.IsActive) == 2, c + "exactly 2 passives");
            for (int i = 0; i < 14; i++)
            {
                UISkillData x = s[i];
                string n = c + roles[i];
                Check(x.skillClass == skillClass && x.kind == ArcherRogueSkillSetup.Kinds[i] && x.requiredLevel == 1, n + " class / kind / level");
                Check(x.skillPointCost == ArcherRogueSkillSetup.Costs[i] && x.treePointsRequired == ArcherRogueSkillSetup.TreePoints[i], n + " cost / tree points");
                int[] need = Requires[i];
                Check(x.prerequisites.Length == need.Length && need.All(r => x.prerequisites.Contains(s[r])), n + " prerequisites");
                bool any = i == 7 || i == 12;
                Check(any ? x.anyPrerequisites.Length == 2 && x.anyPrerequisites.Contains(s[3]) && x.anyPrerequisites.Contains(s[5]) : x.anyPrerequisites.Length == 0, n + " any-prerequisites");
                Check(x.replaces == (i == 1 || i == 2 ? s[0] : null), n + " replaces");
                Check(!x.previewOnly && x.icon != null && !string.IsNullOrWhiteSpace(x.description) &&
                      x.description.IndexOf("Planned", StringComparison.OrdinalIgnoreCase) < 0, n + " real, icon, description");
                Check(ids.Add(x.skillId), n + " unique skill id " + x.skillId);
                Check(catalog != null && catalog.TryGetId(x, out _), n + " in save catalog");
                if (!x.IsActive) { Check(x.passive != SkillPassive.None && x.power > 0, n + " passive connected"); continue; }
                Check(x.IsWeaponSkill || PlayerSkills.IsConnected(x), n + " active has gameplay");
                Check(!x.anyWeapon || SkillWeaponRules.IsUniversalBuff(x), n + " weapon rule or universal buff");
                if (!x.IsWeaponSkill) continue;
                WeaponSkillSettings w = x.weaponSkill;
                Check(w.primaryAttribute == (skillClass == SkillClass.Archer ? AttributeType.PER : AttributeType.AGI), n + " primary attribute only");
                Check(w.extra == WeaponSkillExtra.SmokeLeap || w.IsRogueUtility || w.swingEffect != null || w.projectileEffect != null || w.impactEffect != null, n + " has an existing effect prefab");
                Check(x.range > 0 && x.manaCost > 0, n + " range / MP");
            }
            Check(s.Sum(x => x.skillPointCost) - s[2].skillPointCost == 34, c + "purchasable total 34");
            // 궁극기는 자기 갈래만 필요하다
            Check(!s[11].prerequisites.Intersect(new[] { s[5], s[8], s[10] }).Any() && !s[13].prerequisites.Intersect(new[] { s[3], s[6], s[9] }).Any(),
                c + "branch ultimates need only their own branch");
        }
        Check(Load("Rogue/Silence").weaponSkill.hits == 1 && !Load("Rogue/Silence").weaponSkill.HasFinisher &&
              Load("Rogue/Silence").weaponSkill.extra == WeaponSkillExtra.Assassinate, "Assassinate is one conditional strike");
        CheckHud();
        CheckLearningRoutes();
    }

    private static void CheckHud()
    {
        var hud = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/AbyssHUD.prefab");
        var window = hud.GetComponentInChildren<SkillTreeWindow>(true);
        var data = new SerializedObject(window);
        var tabs = data.FindProperty("tabs");
        var allNodes = data.FindProperty("nodes");
        var windowNodes = Enumerable.Range(0, allNodes.arraySize).Select(i => allNodes.GetArrayElementAtIndex(i).objectReferenceValue).ToList();
        Check(windowNodes.All(n => n != null) && windowNodes.Distinct().Count() == windowNodes.Count && windowNodes.Count == 56, "window knows 56 distinct live nodes");
        for (int t = 0; t < tabs.arraySize; t++)
        {
            var tab = tabs.GetArrayElementAtIndex(t);
            var skillClass = (SkillClass)tab.FindPropertyRelative("skillClass").enumValueIndex;
            if (skillClass == SkillClass.Warrior) continue; // covered by WarriorBranchChecks (8-node tree)
            var content = (GameObject)tab.FindPropertyRelative("content").objectReferenceValue;
            var lines = (SkillTreeLines)tab.FindPropertyRelative("lines").objectReferenceValue;
            var nodes = content.GetComponentsInChildren<SkillNodeView>(true);
            Check(nodes.Length == 14 && nodes.All(windowNodes.Contains), skillClass + " tab: 14 nodes in the window list");
            var lineNodes = new SerializedObject(lines).FindProperty("nodes");
            Check(lineNodes.arraySize == 14 && lines.transform.GetSiblingIndex() == 0, skillClass + " lines know 14 nodes, drawn behind");
            int edges = nodes.Sum(n => n.Skill.prerequisites.Count(p => nodes.Any(o => o.Skill == p)));
            Check(edges == 11, skillClass + " 11 drawn links (" + edges + ")");
            if (skillClass != SkillClass.Archer && skillClass != SkillClass.Rogue) continue;
            string[] roles = skillClass == SkillClass.Archer ? ArcherRogueSkillSetup.ArcherRoles : ArcherRogueSkillSetup.RogueRoles;
            for (int i = 0; i < 14; i++)
            {
                var node = nodes.SingleOrDefault(n => n.Skill == Load(roles[i]));
                var rect = node != null ? (RectTransform)node.transform : null;
                Check(rect != null && rect.anchorMin == ArcherRogueSkillSetup.Anchors[i] && rect.anchorMax == ArcherRogueSkillSetup.Anchors[i] &&
                      rect.anchoredPosition == Vector2.zero, skillClass + " node position for " + roles[i]);
            }
        }
    }

    // 실제 에셋으로 배우기 경로·변형 하나만·저장 복원·핫바 등록 규칙
    private static void CheckLearningRoutes()
    {
        var scene = EditorSceneManager.NewPreviewScene();
        var root = new GameObject("Archer Rogue learning");
        root.SetActive(false);
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
        try
        {
            foreach (string[] roles in new[] { ArcherRogueSkillSetup.ArcherRoles, ArcherRogueSkillSetup.RogueRoles })
            {
                UISkillData[] s = roles.Select(Load).ToArray();
                var go = new GameObject("Player"); go.transform.SetParent(root.transform);
                var progression = go.AddComponent<PlayerProgression>();
                Set(progression, "level", 25); Set(progression, "skillPoints", 100);
                var owner = go.AddComponent<PlayerSkills>();
                Link(owner, "progression", progression);
                string c = s[0].skillClass + ": ";

                Check(!owner.CanLearn(s[3], out _), c + "entry needs the root");
                Check(owner.TryLearn(s[0]) && !owner.CanLearn(s[1], out _), c + "variant needs 3 SP in the tree");
                Check(owner.TryLearn(s[3]) && owner.TryLearn(s[1]), c + "left variant learned at 3 SP");
                Check(!owner.CanLearn(s[2], out string reason) && reason.Contains(s[1].displayName), c + "other variant excluded: " + reason);
                Check(owner.ReplacementFor(s[0]) == s[1], c + "variant replaces the root for use / hotbar");
                // 왼쪽 갈래만으로 왼쪽 궁극기까지
                foreach (int role in new[] { 4, 6, 9, 11 })
                    Check(owner.TryLearn(s[role]), c + "left branch learns " + s[role].displayName + " at " + owner.TreePoints(s[0].skillClass) + " SP");
                Check(!owner.IsLearned(s[5]) && owner.IsLearned(s[11]), c + "left ultimate without the right branch");
                foreach (int role in new[] { 5, 7, 8, 10, 12, 13 }) Check(owner.TryLearn(s[role]), c + "learn " + s[role].displayName);
                Check(owner.Learned.Count == 13, c + "13 purchasable skills learned");

                // 저장 복원(같은 에셋 목록)과 핫바 등록 규칙(사용형이고 대신해진 스킬이 아님)
                var restored = go.AddComponent<PlayerSkills>();
                restored.Restore(owner.Learned.ToList(), new List<SkillCooldown>());
                Check(s.Where(x => x != s[2]).All(restored.IsLearned) && restored.ReplacementFor(s[0]) == s[1], c + "restore keeps all learned skills and the variant");
                var assignable = restored.Learned.Where(x => x.IsActive && restored.ReplacementFor(x) == null).ToList();
                Check(assignable.Count == 10 && !assignable.Contains(s[0]), c + "10 assignable actives (root replaced, passives excluded)");
            }
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
            EditorSceneManager.ClosePreviewScene(scene);
        }
    }

    // ---------- 2) 규칙 ----------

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

    private static void ResetTurn(TurnManager manager)
    {
        typeof(TurnManager).GetProperty("CurrentState").SetValue(manager, TurnState.PlayerTurn);
        typeof(TurnManager).GetProperty("IsProcessingTurn").SetValue(manager, false);
    }

    // 코루틴을 끝까지 돌린다. 안쪽 IEnumerator(이동·밀치기)도 따라 들어간다. WaitForSeconds는 기다리지 않는다
    private static void Drive(IEnumerator routine)
    {
        var stack = new Stack<IEnumerator>();
        stack.Push(routine);
        int steps = 0;
        while (stack.Count > 0 && ++steps < 500)
        {
            IEnumerator top = stack.Peek();
            if (!top.MoveNext()) { stack.Pop(); continue; }
            if (top.Current is IEnumerator nested) stack.Push(nested);
        }
        Check(steps < 500, "coroutine finished");
    }

    private static void Invoke(object target, string method, params object[] args) =>
        target.GetType().GetMethod(method, Private).Invoke(target, args);

    private static void CheckRules()
    {
        var scene = EditorSceneManager.NewPreviewScene();
        var root = new GameObject("Archer Rogue rules");
        root.SetActive(false);
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
        var turnObject = new GameObject("Turn manager");
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(turnObject, scene);
        var savedEnemies = EnemyController.AllEnemies.ToArray();
        var savedTurns = TurnManager.Instance;
        var randomState = UnityEngine.Random.state;
        float timeScale = Time.timeScale;
        var instance = typeof(TurnManager).GetProperty("Instance");
        var created = new List<UnityEngine.Object>();
        T Make<T>() where T : ScriptableObject { var value = ScriptableObject.CreateInstance<T>(); created.Add(value); return value; }
        try
        {
            EnemyController.AllEnemies.Clear();
            var tile = Make<Tile>();
            var balance = Make<AttributeBalance>();
            balance.baseAccuracy = 100; balance.accuracy = 0; balance.maxAccuracy = 100;
            balance.baseDodge = 0; balance.dodge = 0; balance.baseCritChance = 0; balance.critChance = 0;
            balance.baseHP = 1000;
            EquipmentItemData Weapon(AttackType type, WeaponFamily family, int range)
            {
                var item = Make<EquipmentItemData>();
                item.slot = EquipmentSlot.Weapon; item.attackType = type; item.weaponFamily = family; item.baseDamage = 100; item.attackRange = range;
                return item;
            }
            var bow = Weapon(AttackType.Ranged, WeaponFamily.Bow, 4);
            var dagger = Weapon(AttackType.Melee, WeaponFamily.Dagger, 1);

            var grid = root.AddComponent<Grid>();
            var floor = new GameObject("Floor", typeof(Tilemap)).GetComponent<Tilemap>(); floor.transform.SetParent(root.transform);
            var walls = new GameObject("Walls", typeof(Tilemap)).GetComponent<Tilemap>(); walls.transform.SetParent(root.transform);
            for (int y = -6; y <= 6; y++)
                for (int x = -6; x <= 6; x++) floor.SetTile(new Vector3Int(x, y, 0), tile);
            Vector3Int C(int x, int y) => new Vector3Int(x, y, 0);

            void Attributes(GameObject go)
            {
                var attributes = go.AddComponent<CharacterAttributes>();
                Link(attributes, "balance", balance);
                foreach (string name in new[] { "strength", "agility", "vitality", "wisdom", "perception" }) Set(attributes, name, 10);
            }
            var playerObject = new GameObject("Player"); playerObject.transform.SetParent(root.transform);
            Attributes(playerObject);
            var equipment = playerObject.AddComponent<EquipmentManager>();
            equipment.Equip(bow);
            var stats = playerObject.AddComponent<UnitStats>();
            typeof(UnitStats).GetMethod("Awake", Private).Invoke(stats, null);
            var progression = playerObject.AddComponent<PlayerProgression>();
            var player = playerObject.AddComponent<PlayerController>();
            player.Initialize(grid, null, walls, floor);
            player.PlaceAtCell(Vector3Int.zero);
            var owner = playerObject.AddComponent<PlayerSkills>();
            Link(owner, "player", player); Link(owner, "stats", stats); Link(owner, "progression", progression);
            var effects = playerObject.AddComponent<SkillCombatEffects>();
            Link(effects, "skills", owner);
            var learned = (List<UISkillData>)typeof(PlayerSkills).GetField("learned", Private).GetValue(owner);

            EnemyController Enemy(Vector3Int cell, bool killable = false)
            {
                var go = new GameObject("Enemy " + cell); go.transform.SetParent(root.transform);
                Attributes(go);
                go.AddComponent<EquipmentManager>();
                var enemyStats = go.AddComponent<UnitStats>();
                typeof(UnitStats).GetMethod("Awake", Private).Invoke(enemyStats, null);
                go.AddComponent<EnemyExperienceReward>();
                // 편집 모드에서 쓰러져도 Destroy 대신 비활성화만 되게 한다(UnitStats.Die)
                if (killable) go.AddComponent<PlayerController>();
                var enemy = go.AddComponent<EnemyController>();
                enemy.Initialize(grid, walls, floor, player);
                enemy.PlaceAtCell(cell);
                EnemyController.AllEnemies.Add(enemy);
                return enemy;
            }
            void Remove(EnemyController enemy)
            {
                EnemyController.AllEnemies.Remove(enemy);
                UnityEngine.Object.DestroyImmediate(enemy.gameObject);
            }
            UISkillData Skill(SkillClass skillClass, WeaponSkillShape shape, int power, int range, int hits = 1)
            {
                var skill = Make<UISkillData>();
                skill.skillId = "test." + skillClass + shape + created.Count; skill.displayName = "Test " + shape;
                skill.skillClass = skillClass; skill.kind = SkillKind.Active; skill.effect = SkillEffect.WeaponAttack;
                skill.power = power; skill.range = range; skill.manaCost = 5; skill.cooldownTurns = 0;
                skill.weaponSkill = new WeaponSkillSettings
                {
                    shape = shape, hits = hits, requiredWeapon = skillClass == SkillClass.Archer ? WeaponRequirement.Ranged : WeaponRequirement.Melee,
                    primaryAttribute = skillClass == SkillClass.Archer ? AttributeType.PER : AttributeType.AGI,
                    impactDelay = 0, hitInterval = 0, recoveryDelay = 0
                };
                learned.Add(skill);
                return skill;
            }
            UISkillData Passive(SkillClass skillClass, SkillPassive type, int power)
            {
                var skill = Make<UISkillData>();
                skill.skillClass = skillClass; skill.kind = SkillKind.Passive; skill.passive = type; skill.power = power;
                return skill;
            }

            var manager = turnObject.AddComponent<TurnManager>();
            instance.SetValue(null, manager);
            int turnEnds = 0;
            manager.PlayerTurnEnded += () => turnEnds++;
            var controller = root.AddComponent<WeaponSkillController>();

            // ---- 무기 패시브: 주무기가 맞을 때만, 바꾸면 바로 꺼진다 ----
            CalculatedStats Calc() => CharacterStatCalculator.Calculate(playerObject.GetComponent<CharacterAttributes>());
            balance.baseAccuracy = 50; balance.baseDodge = 5; balance.baseCritChance = 5;
            learned.Add(Passive(SkillClass.Archer, SkillPassive.WeaponAccuracy, 8));
            learned.Add(Passive(SkillClass.Rogue, SkillPassive.WeaponDodge, 8));
            learned.Add(Passive(SkillClass.Rogue, SkillPassive.WeaponCrit, 5));
            Check(Mathf.Approximately(Calc().AccuracyPercent, 58) && Mathf.Approximately(Calc().DodgeChancePercent, 5) && Mathf.Approximately(Calc().CritChancePercent, 5),
                "bow: Keen Eye +8 accuracy, dagger passives off");
            equipment.Equip(dagger);
            Check(Mathf.Approximately(Calc().AccuracyPercent, 50) && Mathf.Approximately(Calc().DodgeChancePercent, 13) && Mathf.Approximately(Calc().CritChancePercent, 10),
                "dagger: Light Foot +8 dodge, Vital Sense +5 crit, Keen Eye off");
            equipment.Unequip(EquipmentSlot.Weapon);
            Check(Mathf.Approximately(Calc().DodgeChancePercent, 5) && Mathf.Approximately(Calc().AccuracyPercent, 50), "no weapon: all weapon passives off");
            equipment.Equip(bow);
            balance.baseAccuracy = 100; balance.baseDodge = 0; balance.baseCritChance = 0;

            // ---- Long Draw: 활 기본 공격과 대상 지정 궁수 스킬 사거리 +1, 한 번만 ----
            var fixedRange = Skill(SkillClass.Archer, WeaponSkillShape.Single, 100, 4);
            var weaponRange = Skill(SkillClass.Archer, WeaponSkillShape.Single, 100, 0);
            Check(player.GetAttackRange() == 4 && WeaponSkillArea.Range(fixedRange, player) == 4 && WeaponSkillArea.Range(weaponRange, player) == 4, "ranges before Long Draw");
            learned.Add(Passive(SkillClass.Archer, SkillPassive.WeaponRange, 1));
            Check(player.GetAttackRange() == 5 && player.CanBasicAttackCell(C(5, 0)) && !player.CanBasicAttackCell(C(6, 0)), "basic bow range 5");
            Check(WeaponSkillArea.Range(fixedRange, player) == 5 && WeaponSkillArea.Range(weaponRange, player) == 5, "fixed range +1 once, weapon range +1 once");
            var line = Skill(SkillClass.Archer, WeaponSkillShape.Line, 100, 4);
            Check(WeaponSkillArea.ShapeText(line, player) == "Straight line, 5 tiles, walls stop it" &&
                  WeaponSkillArea.AffectedCells(line, player, C(1, 0), null).Count == WeaponSkillArea.Range(line, player),
                "Line label length matches the Long Draw range and affected cells");
            equipment.Equip(dagger);
            Check(player.GetAttackRange() == 1 && WeaponSkillArea.Range(fixedRange, player) == 4, "Long Draw off without a bow");
            equipment.Equip(bow);
            learned.RemoveAll(s => s.kind == SkillKind.Passive);

            // ---- 적 직접 공격 회피: TakeDamage만 굴리고, 바닥·독(ApplyCalculatedDamage)은 피하지 않는다 ----
            balance.baseDodge = 100;
            int hp = stats.CurrentHealth;
            Check(stats.TakeDamage(20) == 0 && stats.CurrentHealth == hp, "100% dodge avoids an enemy direct hit");
            Check(stats.ApplyCalculatedDamage(7) == 7 && stats.CurrentHealth == hp - 7, "ground / poison damage cannot be dodged");
            balance.baseDodge = 0;
            Check(stats.TakeDamage(20) > 0, "0% dodge: direct hit lands");
            typeof(UnitStats).GetProperty("CurrentHealth").SetValue(stats, stats.MaxHealth);

            // ---- Fan: 세 줄기, 벽·첫 적에서 멈춤, 적은 한 번만 ----
            var multishot = Skill(SkillClass.Archer, WeaponSkillShape.Fan, 90, 3);
            var volley = Skill(SkillClass.Archer, WeaponSkillShape.Fan, 150, 3);
            volley.weaponSkill.fanPierces = true;
            Check(WeaponSkillArea.AffectedCells(multishot, player, C(1, 0), null).Count == 9, "empty fan = 3 rays x 3 tiles");
            var front = Enemy(C(2, 0));
            var behind = Enemy(C(3, 0));
            walls.SetTile(C(2, 2), tile);
            var fan = WeaponSkillArea.AffectedCells(multishot, player, C(1, 0), null);
            Check(fan.Contains(C(2, 0)) && !fan.Contains(C(3, 0)) && fan.Contains(C(1, 1)) && !fan.Contains(C(2, 2)) && !fan.Contains(C(3, 3)),
                "multishot ray stops at the first enemy; wall stops the diagonal ray");
            var pierce = controller.AffectedCells(volley, owner, C(1, 0));
            var hitList = controller.TargetsIn(pierce.Concat(pierce).ToList());
            Check(pierce.Contains(C(3, 0)) && hitList.Count == 2 && hitList.Distinct().Count() == 2, "piercing fan (fanPierces) pierces; each enemy once");
            Check(WeaponSkillController.RayEnds(pierce, C(0, 0)).Count == 3, "one projectile per ray, landing on its last affected tile");
            Check(!WeaponSkillArea.CanSelect(multishot, player, C(2, 1), null), "off-line tile not selectable");
            walls.SetTile(C(2, 2), null);
            Remove(front); Remove(behind);

            // ---- Mark Target: 피해 없음, 표식 2행동, 활 공격 명중 +15 ----
            var mark = Skill(SkillClass.Archer, WeaponSkillShape.Single, 0, 4);
            mark.weaponSkill.extra = WeaponSkillExtra.Mark; mark.weaponSkill.accuracyBonus = 15; mark.weaponSkill.statusTurns = 2;
            var marked = Enemy(C(3, 0));
            var markedStats = marked.GetComponent<UnitStats>();
            int mana = stats.CurrentMana;
            Check(!controller.Prepare(mark, owner, C(2, 2), out _) && stats.CurrentMana == mana, "mark on an empty tile spends nothing");
            int markedHp = markedStats.CurrentHealth;
            Check(controller.Prepare(mark, owner, C(3, 0), out var cells), "mark starts");
            Drive(controller.Cast(mark, owner, C(3, 0), cells));
            ResetTurn(manager);
            Check(markedStats.CurrentHealth == markedHp && SkillTargetStatus.MarkBonus(markedStats) == 15 && turnEnds == 1, "mark: no damage, +15, one turn");
            Check(Mathf.Approximately(SkillCombatEffects.SituationalAccuracy(stats, markedStats), 15), "bow attacks on the marked enemy +15");
            equipment.Equip(dagger);
            Check(SkillCombatEffects.SituationalAccuracy(stats, markedStats) == 0, "mark bonus only with a bow");
            equipment.Equip(bow);
            manager.EndPlayerTurn(); ResetTurn(manager);
            Check(marked.GetComponent<SkillTargetStatus>().MarkTurns == 1, "mark lasts: 1 action left");
            manager.EndPlayerTurn(); ResetTurn(manager);
            Check(SkillTargetStatus.MarkBonus(markedStats) == 0, "mark expires after 2 more actions");

            // Focus now lasts three turns across weapons and multiple attacks.
            var focus = Make<UISkillData>();
            focus.skillClass = SkillClass.Archer; focus.kind = SkillKind.Active; focus.effect = SkillEffect.Focus; focus.manaCost = 4; focus.anyWeapon = true;
            focus.weaponSkill = new WeaponSkillSettings { accuracyBonus = 20, buffTurns = 3 };
            learned.Add(focus);
            int endsBefore = turnEnds;
            Check(owner.TryUse(focus) && stats.GetComponent<PlayerTimedBuffStatus>().AccuracyPercent == 20 && turnEnds == endsBefore + 1, "Focus costs one turn and MP");
            var timedFocus = stats.GetComponent<PlayerTimedBuffStatus>();
            Check(timedFocus.FocusTurns == 3, "Casting turn preserves three-turn duration");
            ResetTurn(manager);
            equipment.Equip(dagger);
            effects.BeginAttackAction();
            Check(stats.GetComponent<PlayerTimedBuffStatus>().AccuracyPercent == 20, "Focus works with dagger");
            Invoke(effects, "OnPlayerTurnEnded");
            equipment.Equip(bow);
            effects.BeginAttackAction();
            Check(stats.GetComponent<PlayerTimedBuffStatus>().AccuracyPercent == 20, "Multiple attacks do not consume Focus");
            for(int i=0;i<3;i++) timedFocus.Tick();
            Check(stats.GetComponent<PlayerTimedBuffStatus>().AccuracyPercent == 0, "Focus expires after three turns");
            Remove(marked);

            // ---- Pinning Shot 속박: 이동·돌진만 막고, 대상 턴 하나가 지나면 끝난다 ----
            var pinned = Enemy(C(2, 0));
            var pinnedStats = pinned.GetComponent<UnitStats>();
            RootedStatus.Apply(pinnedStats, 1);
            var rooted = pinned.GetComponent<RootedStatus>();
            Check(pinned.HoldIfRooted(EnemyAction.MoveTo(C(3, 0))).Type == EnemyActionType.Wait &&
                  pinned.HoldIfRooted(EnemyAction.Charge(C(1, 0), true, 1f)).Type == EnemyActionType.Wait, "rooted: move and charge become wait");
            Check(pinned.HoldIfRooted(EnemyAction.MeleeAttack()).Type == EnemyActionType.MeleeAttack &&
                  pinned.HoldIfRooted(EnemyAction.SpellHit(1f)).Type == EnemyActionType.SpellHit, "rooted: attacks and spells still allowed");
            Invoke(rooted, "OnRoundCompleted");
            Check(RootedStatus.IsRooted(pinned), "root waits for the target's own turn");
            Invoke(rooted, "OnUnitTurnStarted", pinnedStats, pinned.CurrentCell); // 공격만 하거나 얼어서 쉬어도 이 이벤트는 온다
            Check(RootedStatus.IsRooted(pinned), "root active during that turn");
            Invoke(rooted, "OnRoundCompleted");
            Check(!RootedStatus.IsRooted(pinned) && pinned.GetComponent<FrozenStatus>() == null, "root expires after one target turn, no freeze used");
            Remove(pinned);

            // ---- Poison Coating: 성공한 단검 타격만, 겹치지 않고 갱신, 턴마다 피해 ----
            var coating = Make<UISkillData>();
            coating.skillClass = SkillClass.Rogue; coating.effect = SkillEffect.PoisonCoating;
            coating.weaponSkill = new WeaponSkillSettings { charges = 3, statusTurns = 3, poisonDamage = 3, primaryAttribute = AttributeType.AGI, primaryPercentPerPoint = 2f };
            int poisonDamage = WeaponSkillDamage.PoisonDamage(coating, playerObject);
            Check(poisonDamage == 4, "poison per turn = 3 x (1 + AGI 10 x 2%) = 4 (" + poisonDamage + ")");
            var victim = Enemy(C(1, 0));
            var victimStats = victim.GetComponent<UnitStats>();
            effects.GrantPoisonCoating(coating);
            effects.OnDirectHit(victimStats);
            Check(!SkillPoisonStatus.IsPoisoned(victimStats) && effects.PoisonCharges == 3, "bow hit does not use the coating");
            equipment.Equip(dagger);
            effects.OnDirectHit(stats);
            Check(effects.PoisonCharges == 3 && !SkillPoisonStatus.IsPoisoned(stats), "caster is never poisoned");
            effects.OnDirectHit(victimStats); // 기본 공격·무기 스킬이 명중 뒤 부르는 같은 함수
            var poison = victim.GetComponent<SkillPoisonStatus>();
            Check(poison.Damage == 4 && poison.TurnsLeft == 3 && effects.PoisonCharges == 2, "dagger hit poisons: 4 x 3 turns, one charge used");
            int victimHp = victimStats.CurrentHealth;
            Invoke(poison, "OnUnitTurnStarted", victimStats, victim.CurrentCell);
            Check(victimStats.CurrentHealth == victimHp - 4 && poison.TurnsLeft == 2, "tick on the victim's turn");
            Invoke(poison, "OnUnitTurnStarted", stats, player.CurrentCell);
            Check(victimStats.CurrentHealth == victimHp - 4 && poison.TurnsLeft == 2, "other units' turns do not tick");
            effects.OnDirectHit(victimStats);
            Check(poison.Damage == 4 && poison.TurnsLeft == 3 && effects.PoisonCharges == 1, "re-poison refreshes, does not stack");

            // ---- Venom Strike: 명중했을 때만 남은 독의 50%를 바로, 독 끝 ----
            var venom = Skill(SkillClass.Rogue, WeaponSkillShape.Single, 100, 1);
            venom.weaponSkill.extra = WeaponSkillExtra.VenomBurst; venom.weaponSkill.venomBurstPercent = 50;
            balance.baseAccuracy = 0;
            int beforeMiss = victimStats.CurrentHealth;
            var missResult = WeaponSkillController.ApplyHit(venom, owner, victim);
            Check(!missResult.hit && SkillPoisonStatus.RemainingDamage(victimStats) == 12 && victimStats.CurrentHealth == beforeMiss && effects.PoisonCharges == 1,
                "missed Venom Strike keeps the poison and the coating charge");
            balance.baseAccuracy = 100;
            // 한 번 틱해서 남은 독을 8로 줄인다. 코팅 갱신이 먼저여야 폭발이 4가 아니라 6이 된다
            Invoke(poison, "OnUnitTurnStarted", victimStats, victim.CurrentCell);
            Check(SkillPoisonStatus.RemainingDamage(victimStats) == 8, "poison ticked down to 8 before Venom Strike");
            int beforeVenom = victimStats.CurrentHealth;
            var venomResult = WeaponSkillController.ApplyHit(venom, owner, victim);
            int expectedVenom = venomResult.damage + 6;
            // 코팅이 먼저 독을 갱신(4 x 3 = 12, 코팅 1회 소모)하고, 독 폭발이 갱신된 독의 50%를 주고 독을 끝낸다
            Check(venomResult.hit && beforeVenom - victimStats.CurrentHealth == expectedVenom, "hit + 50% of refreshed 12 poison (6)");
            Check(effects.PoisonCharges == 0, "successful dagger hit uses the coating charge");
            Check(!SkillPoisonStatus.IsPoisoned(victimStats) && poison.TurnsLeft == 0 && SkillPoisonStatus.RemainingDamage(victimStats) == 0,
                "Venom Strike ends the poison even with an active coating");
            Remove(victim);

            // ---- 독으로 쓰러뜨리면 경험치 한 번 ----
            var dying = Enemy(C(1, 1), killable: true);
            var dyingStats = dying.GetComponent<UnitStats>();
            SkillPoisonStatus.Apply(dyingStats, 4, 3, progression, null);
            typeof(UnitStats).GetProperty("CurrentHealth").SetValue(dyingStats, 3);
            int xp = progression.CurrentXP;
            int reward = dying.GetComponent<EnemyExperienceReward>().Experience;
            var dyingPoison = dying.GetComponent<SkillPoisonStatus>();
            instance.SetValue(null, null); // Die가 GameOver를 부르지 않게
            Invoke(dyingPoison, "OnUnitTurnStarted", dyingStats, dying.CurrentCell);
            Invoke(dyingPoison, "OnUnitTurnStarted", dyingStats, dying.CurrentCell);
            instance.SetValue(null, manager);
            Check(dyingStats.IsDead && progression.CurrentXP == xp + reward && dyingPoison.TurnsLeft == 0, "poison kill gives XP once, poison ends");
            Remove(dying);

            // ---- 노출과 처형: 노출은 단검 방어 감소, 처형은 명중했을 때만 노출을 쓴다 ----
            var weakPoint = Skill(SkillClass.Rogue, WeaponSkillShape.Single, 150, 1);
            weakPoint.weaponSkill.extra = WeaponSkillExtra.Expose; weakPoint.weaponSkill.statusTurns = 2; weakPoint.weaponSkill.armorReductionPercent = 15;
            var execution = Skill(SkillClass.Rogue, WeaponSkillShape.Single, 260, 1);
            var e = execution.weaponSkill;
            e.extra = WeaponSkillExtra.Execute; e.exposedBonusPercent = 50; e.lowHealthBonusPercent = 50; e.lowHealthThreshold = 35;
            var target = Enemy(C(1, 0));
            var targetStats = target.GetComponent<UnitStats>();
            Check(Mathf.Approximately(SkillHitEffects.TargetScale(execution, targetStats), 1f), "execution: no bonus on a healthy, unexposed target");
            SkillHitEffects.Apply(weakPoint, targetStats);
            Check(SkillTargetStatus.IsExposedUnit(targetStats) && SkillCombatEffects.ExposedArmorPercent(stats, targetStats) == 15 &&
                Mathf.Approximately(CombatSystem.ReducedArmor(100f, stats, targetStats), 85f), "exposed: dagger ignores 15% armor");
            equipment.Equip(bow);
            Check(SkillCombatEffects.ExposedArmorPercent(stats, targetStats) == 0 && Mathf.Approximately(CombatSystem.ReducedArmor(100f, stats, targetStats), 100f), "exposed armor only for dagger attacks");
            equipment.Equip(dagger);
            Check(Mathf.Approximately(SkillHitEffects.TargetScale(execution, targetStats), 1.5f), "execution +50% vs exposed");
            typeof(UnitStats).GetProperty("CurrentHealth").SetValue(targetStats, targetStats.MaxHealth * 30 / 100);
            Check(Mathf.Approximately(SkillHitEffects.TargetScale(execution, targetStats), 2f), "execution +50% more at 30% HP (bounded x2)");
            typeof(UnitStats).GetProperty("CurrentHealth").SetValue(targetStats, targetStats.MaxHealth);
            balance.baseAccuracy = 0;
            WeaponSkillController.ApplyHit(execution, owner, target);
            Check(SkillTargetStatus.IsExposedUnit(targetStats), "missed execution keeps the exposure");
            balance.baseAccuracy = 100;
            var executed = WeaponSkillController.ApplyHit(execution, owner, target);
            Check(executed.hit && !SkillTargetStatus.IsExposedUnit(targetStats), "execution hit uses the exposure");
            Remove(target);

            // ---- 안전한 이동: 물러나기 ----
            var near = Enemy(C(1, 0));
            Check(SkillMovement.TryFindRetreat(player, C(1, 0), out var back) && back == C(-1, 0), "retreat straight away from the threat");
            walls.SetTile(C(-1, 0), tile);
            Check(!SkillMovement.TryFindRetreat(player, C(1, 0), out _), "wall behind: no sideways step that does not increase distance");
            walls.SetTile(C(-1, 0), null);
            var blocker = Enemy(C(-1, 0));
            Check(!SkillMovement.TryFindRetreat(player, C(1, 0), out _), "occupied tile behind: no retreat");
            Remove(blocker);
            Check(SkillMovement.TryFindRetreat(player, C(1, 1), out back) && back == C(-1, 0), "diagonal threat: cardinal step that increases distance");

            var retreatShot = Skill(SkillClass.Archer, WeaponSkillShape.Single, 100, 4);
            retreatShot.weaponSkill.extra = WeaponSkillExtra.Retreat;
            equipment.Equip(bow);
            walls.SetTile(C(-1, 0), tile);
            mana = stats.CurrentMana;
            endsBefore = turnEnds;
            Check(!controller.Prepare(retreatShot, owner, C(1, 0), out _) && stats.CurrentMana == mana && turnEnds == endsBefore && !controller.IsCasting,
                "no retreat tile: rejected before MP / turn");
            walls.SetTile(C(-1, 0), null);
            var nearStats = near.GetComponent<UnitStats>();
            int nearHp = nearStats.CurrentHealth;
            Check(controller.Prepare(retreatShot, owner, C(1, 0), out cells), "retreating shot starts");
            var late = Enemy(C(-1, 0)); // 시전 중에 칸이 막히면 겹치지 않는다
            Drive(controller.Cast(retreatShot, owner, C(1, 0), cells));
            ResetTurn(manager);
            Check(player.CurrentCell == Vector3Int.zero && nearHp > nearStats.CurrentHealth && turnEnds == endsBefore + 1 && stats.CurrentMana == mana - 5,
                "tile blocked during the cast: shot lands, no overlap, one turn and MP");
            Remove(late);
            Check(controller.Prepare(retreatShot, owner, C(1, 0), out cells), "second retreating shot starts");
            Drive(controller.Cast(retreatShot, owner, C(1, 0), cells));
            ResetTurn(manager);
            Check(player.CurrentCell == C(-1, 0) && turnEnds == endsBefore + 2, "shot, then one step back; turn once");
            player.PlaceAtCell(Vector3Int.zero);
            Remove(near);

            // ---- 기습: 최대 3걸음, 벽·유닛을 지나지 않고, 도착했을 때만 공격 ----
            equipment.Equip(dagger);
            var ambush = Skill(SkillClass.Rogue, WeaponSkillShape.Single, 130, 4);
            ambush.weaponSkill.extra = WeaponSkillExtra.Ambush; ambush.weaponSkill.moveSteps = 3;
            var prey = Enemy(C(3, 0));
            Check(SkillMovement.TryFindAmbushPath(player, C(3, 0), 3, out var path) && path.Count == 2 && path[1] == C(2, 0), "ambush path: 2 steps to the free side");
            var guard = Enemy(C(2, 0));
            Check(SkillMovement.TryFindAmbushPath(player, C(3, 0), 3, out path) && path.Count == 3 && path.Last() != C(2, 0) &&
                  EnemyController.GridDistance(path.Last(), C(3, 0)) == 1, "occupied destination skipped; path stays within 3 steps");
            Check(path.All(step => EnemyController.GetEnemyAtCell(step) == null), "path never crosses a unit");
            Remove(guard);
            for (int y = -6; y <= 6; y++) walls.SetTile(C(1, y), tile);
            Check(!SkillMovement.TryFindAmbushPath(player, C(3, 0), 3, out _), "wall line: no path");
            for (int y = -6; y <= 6; y++) walls.SetTile(C(1, y), null);
            Check(!SkillMovement.TryFindAmbushPath(player, C(5, 0), 3, out _), "too far: no path beyond 3 steps");
            var preyStats = prey.GetComponent<UnitStats>();
            int preyHp = preyStats.CurrentHealth;
            endsBefore = turnEnds;
            Check(controller.Prepare(ambush, owner, C(3, 0), out cells), "ambush starts");
            Drive(controller.Cast(ambush, owner, C(3, 0), cells));
            ResetTurn(manager);
            Check(player.CurrentCell == C(2, 0) && preyHp > preyStats.CurrentHealth && turnEnds == endsBefore + 1, "ambush: walked 2 steps, struck once, one turn");
            player.PlaceAtCell(Vector3Int.zero);
            Remove(prey);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
            UnityEngine.Object.DestroyImmediate(turnObject);
            EditorSceneManager.ClosePreviewScene(scene);
            foreach (var asset in created) UnityEngine.Object.DestroyImmediate(asset);
            EnemyController.AllEnemies.Clear();
            EnemyController.AllEnemies.AddRange(savedEnemies);
            instance.SetValue(null, savedTurns);
            UnityEngine.Random.state = randomState;
            Time.timeScale = timeScale;
        }
    }
}


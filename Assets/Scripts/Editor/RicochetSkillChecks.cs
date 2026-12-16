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

// Ricochet Shot(WeaponSkillShape.Chain) 편집 모드 검사. ArcherRogueSkillChecks와 같은 방식이다.
// Play Mode를 쓰지 않고, 에셋·프리팹·씬을 저장하지 않는다. 미리보기 장면의 분리된 오브젝트만 쓴다.
// 정적 상태(적 목록, TurnManager.Instance), 난수 상태, Time.timeScale은 끝나면 되돌린다.
//  - Run: 규칙 검사(테스트용 스킬 데이터). 프로젝트 에셋과 상관없이 실행할 수 있다.
//  - RunAsset: Archer/StormVolley 에셋이 Ricochet Shot 값으로 바뀐 뒤에 읽기만 하는 검사.
public static class RicochetSkillChecks
{
    private static readonly BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static int checks;

    private static void Check(bool value, string message)
    {
        checks++;
        if (!value) throw new Exception("Ricochet check failed: " + message);
    }

    [MenuItem("Abyss UI/Validate Ricochet Shot Rules (Edit Mode)")]
    public static void Run()
    {
        if (EditorApplication.isPlaying) throw new Exception("Exit Play Mode before validating.");
        checks = 0;
        CheckRules();
        Debug.Log("RICOCHET_CHECKS_PASS: " + checks + " edit-mode checks; nothing saved, no Play Mode.");
    }

    // 에셋은 설치 도구가 다시 바꾸지 않는다(이미 설치된 트리). Inspector에서 값을 바꾼 뒤 실행한다
    [MenuItem("Abyss UI/Validate Ricochet Shot Asset (Edit Mode)")]
    public static void RunAsset()
    {
        checks = 0;
        const string path = "Assets/Data/Skills/Archer/StormVolley.asset";
        var skill = AssetDatabase.LoadAssetAtPath<UISkillData>(path);
        Check(skill != null && Array.IndexOf(ArcherRogueSkillSetup.ArcherRoles, "Archer/StormVolley") == 11, "asset and tree slot 11 (left ultimate)");
        WeaponSkillSettings w = skill.weaponSkill;
        Check(skill.skillId == "archer.stormvolley" && skill.displayName == "Ricochet Shot", "same skill id, new name");
        Check(w.shape == WeaponSkillShape.Chain && w.chainTargets == 4 && w.chainJumpRange == 2 && w.hits == 1 && !w.fanPierces, "chain 4 targets, 2-tile jumps");
        Check(skill.manaCost == 16 && skill.cooldownTurns == 6 && skill.power == 150 && skill.range == 5, "MP 16 / CD 6 / power 150 / range 5");
        Check(w.primaryAttribute == AttributeType.PER && Mathf.Approximately(w.primaryPercentPerPoint, 1.2f), "PER x 1.2%");
        Check(w.projectileEffect != null && Mathf.Approximately(new SerializedObject(w.projectileEffect).FindProperty("flightSpeed").floatValue, 13f),
            "existing arrow projectile, flight speed 13");
        Debug.Log("RICOCHET_ASSET_CHECKS_PASS: " + checks + " checks, read only.");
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

    private static void ResetTurn(TurnManager manager)
    {
        typeof(TurnManager).GetProperty("CurrentState").SetValue(manager, TurnState.PlayerTurn);
        typeof(TurnManager).GetProperty("IsProcessingTurn").SetValue(manager, false);
    }

    // 코루틴을 끝까지 돌린다(안쪽 IEnumerator 포함, WaitForSeconds는 기다리지 않는다). onStep에 지금까지 MoveNext 횟수를 알린다
    private static void Drive(IEnumerator routine, Action<int> onStep = null)
    {
        var stack = new Stack<IEnumerator>();
        stack.Push(routine);
        int steps = 0;
        while (stack.Count > 0 && ++steps < 500)
        {
            onStep?.Invoke(steps);
            IEnumerator top = stack.Peek();
            if (!top.MoveNext()) { stack.Pop(); continue; }
            if (top.Current is IEnumerator nested) stack.Push(nested);
        }
        Check(steps < 500, "coroutine finished");
    }

    private static void CheckRules()
    {
        var scene = EditorSceneManager.NewPreviewScene();
        var root = new GameObject("Ricochet rules");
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
            // 항상 명중, 회피·치명타 없음
            balance.baseAccuracy = 100; balance.accuracy = 0; balance.maxAccuracy = 100;
            balance.baseDodge = 0; balance.dodge = 0; balance.baseCritChance = 0; balance.critChance = 0;
            balance.baseHP = 1000;
            var bow = Make<EquipmentItemData>();
            bow.slot = EquipmentSlot.Weapon; bow.attackType = AttackType.Ranged; bow.weaponFamily = WeaponFamily.Bow; bow.baseDamage = 100; bow.attackRange = 4;

            var grid = root.AddComponent<Grid>();
            var floor = new GameObject("Floor", typeof(Tilemap)).GetComponent<Tilemap>(); floor.transform.SetParent(root.transform);
            var walls = new GameObject("Walls", typeof(Tilemap)).GetComponent<Tilemap>(); walls.transform.SetParent(root.transform);
            for (int y = -8; y <= 8; y++)
                for (int x = -8; x <= 8; x++) floor.SetTile(new Vector3Int(x, y, 0), tile);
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

            EnemyController Enemy(Vector3Int cell)
            {
                var go = new GameObject("Enemy " + cell); go.transform.SetParent(root.transform);
                Attributes(go);
                go.AddComponent<EquipmentManager>();
                var enemyStats = go.AddComponent<UnitStats>();
                typeof(UnitStats).GetMethod("Awake", Private).Invoke(enemyStats, null);
                go.AddComponent<EnemyExperienceReward>();
                var enemy = go.AddComponent<EnemyController>();
                enemy.Initialize(grid, walls, floor, player);
                enemy.PlaceAtCell(cell);
                EnemyController.AllEnemies.Add(enemy);
                return enemy;
            }
            void RemoveAll()
            {
                foreach (EnemyController enemy in EnemyController.AllEnemies.ToArray()) UnityEngine.Object.DestroyImmediate(enemy.gameObject);
                EnemyController.AllEnemies.Clear();
                walls.ClearAllTiles();
            }

            // 실제 Ricochet Shot과 같은 모양·수치(연출만 없음). 연출이 없으면 구간마다 impactDelay를 기다린다
            var ricochet = Make<UISkillData>();
            ricochet.skillId = "test.ricochet"; ricochet.displayName = "Test Ricochet";
            ricochet.skillClass = SkillClass.Archer; ricochet.kind = SkillKind.Active; ricochet.effect = SkillEffect.WeaponAttack;
            ricochet.power = 150; ricochet.range = 5; ricochet.manaCost = 5; ricochet.cooldownTurns = 6;
            ricochet.weaponSkill = new WeaponSkillSettings
            {
                shape = WeaponSkillShape.Chain, hits = 1, requiredWeapon = WeaponRequirement.Ranged,
                primaryAttribute = AttributeType.PER, primaryPercentPerPoint = 1.2f,
                chainTargets = 4, chainJumpRange = 2, impactDelay = 0.1f, hitInterval = 0, recoveryDelay = 0
            };
            learned.Add(ricochet);
            List<Vector3Int> Chain(Vector3Int selected, Func<Vector3Int, bool> visible = null) =>
                WeaponSkillArea.AffectedCells(ricochet, player, selected, visible);
            bool Same(List<Vector3Int> cells, params Vector3Int[] expected) => cells.SequenceEqual(expected);

            var manager = turnObject.AddComponent<TurnManager>();
            instance.SetValue(null, manager);
            int turnEnds = 0;
            manager.PlayerTurnEnded += () => turnEnds++;
            var controller = root.AddComponent<WeaponSkillController>();
            ResetTurn(manager);

            // ---- 고른 적에서 시작, 가장 가까운 적, 같은 거리는 x·y가 작은 칸, 최대 4명 ----
            Enemy(C(3, 0)); Enemy(C(4, 1)); Enemy(C(5, 0)); Enemy(C(5, 2));
            Enemy(C(6, 3));  // 다섯 번째 후보: 4명 제한으로 빠진다
            Enemy(C(3, -3)); // 첫 대상에서 3칸: 튕길 수 없다
            Check(Same(Chain(C(3, 0)), C(3, 0), C(4, 1), C(5, 0), C(5, 2)),
                "chain from (3,0): nearest (4,1), tie (5,0) before (5,2), stops at 4");
            Check(Same(Chain(C(4, 1)), C(4, 1), C(3, 0), C(5, 0), C(5, 2)), "chain starts from the chosen enemy; tie broken by x first");
            Check(Same(Chain(C(3, -3)), C(3, -3)), "no live enemy within 2 tiles: single hit, no chain");
            Check(!WeaponSkillArea.CanSelect(ricochet, player, C(2, 0), null) && Chain(C(2, 0)).Count == 0, "empty tile cannot start the chain");
            Check(WeaponSkillArea.InReach(ricochet, player, C(2, 0), null), "range still shown on empty floor like a single target");
            Check(!WeaponSkillArea.CanSelect(ricochet, player, C(6, 3), null) && Chain(C(6, 3)).Count == 0, "first enemy beyond range 5 rejected");
            Check(WeaponSkillArea.ShapeText(ricochet, player).StartsWith("Ricochets up to 4 enemies") &&
                  WeaponSkillArea.SelectionHint(ricochet) == "Choose a visible enemy in range.", "chain label and hint (not a fan or area)");
            RemoveAll();

            // ---- Long Draw는 첫 사거리에만 한 번, 튕기는 거리에는 더하지 않는다 ----
            var longDraw = Make<UISkillData>();
            longDraw.skillClass = SkillClass.Archer; longDraw.kind = SkillKind.Passive; longDraw.passive = SkillPassive.WeaponRange; longDraw.power = 1;
            learned.Add(longDraw);
            Enemy(C(6, 0)); Enemy(C(6, 3));
            Check(WeaponSkillArea.Range(ricochet, player) == 6 && WeaponSkillArea.CanSelect(ricochet, player, C(6, 0), null), "Long Draw: range 5 + 1 once");
            Check(Same(Chain(C(6, 0)), C(6, 0)), "Long Draw does not extend the 2-tile jump (enemy 3 tiles away skipped)");
            learned.Remove(longDraw);
            Check(WeaponSkillArea.Range(ricochet, player) == 5, "range back to 5 without Long Draw");
            RemoveAll();

            // ---- 벽·시야: 첫 화살과 구간마다 막힌다 ----
            Enemy(C(3, 0)); Enemy(C(5, 0)); Enemy(C(1, 2));
            walls.SetTile(C(4, 0), tile);
            var occluded = Chain(C(3, 0));
            Check(Same(occluded, C(3, 0), C(1, 2)), "wall between (3,0) and (5,0) blocks that leg; open enemy taken instead");
            Check(Same(Chain(C(3, 0), cell => cell != C(1, 2)), C(3, 0)), "hidden (fog) enemy is never a chain target");
            walls.SetTile(C(2, 0), tile);
            Check(!WeaponSkillArea.CanSelect(ricochet, player, C(3, 0), null) && Chain(C(3, 0)).Count == 0, "wall between caster and first enemy: cannot start");
            RemoveAll();

            // ---- 같은 적 두 번 없음, 시전자 칸 없음 ----
            var nearA = Enemy(C(1, 0));
            var nearB = Enemy(C(2, 1));
            var pair = Chain(C(1, 0));
            Check(Same(pair, C(1, 0), C(2, 1)), "two enemies: chain ends after both, never bounces back");
            Check(!pair.Contains(player.CurrentCell), "caster tile is never in the chain");
            var hitCount = new Dictionary<UnitStats, int>();
            void Watch(UnitStats unit) { unit.HitReported += (result, applied) => hitCount[unit] = hitCount.GetValueOrDefault(unit) + 1; }
            Watch(stats); Watch(nearA.GetComponent<UnitStats>()); Watch(nearB.GetComponent<UnitStats>());
            int casterHp = stats.CurrentHealth;
            Check(controller.Prepare(ricochet, owner, C(1, 0), out var cells), "short chain starts");
            Drive(controller.Cast(ricochet, owner, C(1, 0), cells));
            ResetTurn(manager);
            Check(hitCount.GetValueOrDefault(nearA.GetComponent<UnitStats>()) == 1 && hitCount.GetValueOrDefault(nearB.GetComponent<UnitStats>()) == 1,
                "each enemy hit exactly once");
            Check(hitCount.GetValueOrDefault(stats) == 0 && stats.CurrentHealth == casterHp, "caster takes no damage");
            controller.RestoreCooldown(ricochet, 0);
            RemoveAll();

            // ---- 미리보기 = 시전 칸(시전 때 고정), 실제 피해 순서, 쓰러진 대상은 건너뛰고 늘리지 않음, MP·턴·대기 한 번 ----
            var first = Enemy(C(3, 0));
            var second = Enemy(C(4, 1));
            var third = Enemy(C(5, 0));
            var fourth = Enemy(C(5, 2));
            var spare = Enemy(C(6, 3)); // 경로가 늘어나면 맞을 후보
            var preview = controller.AffectedCells(ricochet, owner, C(3, 0));
            int mana = stats.CurrentMana;
            int endsBefore = turnEnds;
            Check(controller.Prepare(ricochet, owner, C(3, 0), out cells), "ricochet starts");
            Check(cells.SequenceEqual(preview) && Same(cells, C(3, 0), C(4, 1), C(5, 0), C(5, 2)), "cast uses the same ordered cells as the preview");
            int manaAfterPrepare = stats.CurrentMana;
            Check(manaAfterPrepare == mana - owner.ManaCost(ricochet) && controller.IsCasting, "MP spent once at the start");

            // 시전 뒤에 바뀐 상황: 더 가까운 새 적, 세 번째 대상 쓰러짐. 고정된 칸만 쓴다
            var late = Enemy(C(4, -1));
            Check(!Chain(C(3, 0)).SequenceEqual(cells), "a fresh preview would now differ (late enemy is closer)");
            var thirdStats = third.GetComponent<UnitStats>();
            typeof(UnitStats).GetProperty("CurrentHealth").SetValue(thirdStats, 0);

            var order = new List<(EnemyController enemy, int step)>();
            int currentStep = 0;
            foreach (EnemyController enemy in new[] { first, second, third, fourth, spare, late })
            {
                EnemyController captured = enemy;
                enemy.GetComponent<UnitStats>().HitReported += (result, applied) => order.Add((captured, currentStep));
            }
            int[] hpBefore = new[] { first, second, fourth }.Select(e => e.GetComponent<UnitStats>().CurrentHealth).ToArray();
            casterHp = stats.CurrentHealth;
            Drive(controller.Cast(ricochet, owner, C(3, 0), cells), step => currentStep = step);

            Check(order.Select(o => o.enemy).SequenceEqual(new[] { first, second, fourth }), "hits land in chain order; dead third skipped");
            Check(order[0].step < order[1].step && order[1].step < order[2].step, "one hit per leg arrival (separate waits, not all at once)");
            Check(new[] { first, second, fourth }.Select((e, i) => e.GetComponent<UnitStats>().CurrentHealth < hpBefore[i]).All(x => x), "live targets took damage");
            Check(thirdStats.CurrentHealth == 0 && !order.Any(o => o.enemy == third), "dead target gets no hit");
            Check(!order.Any(o => o.enemy == spare || o.enemy == late), "path not extended: spare and late enemies untouched");
            Check(stats.CurrentHealth == casterHp, "caster unharmed by the chain");
            Check(turnEnds == endsBefore + 1 && stats.CurrentMana == manaAfterPrepare && !controller.IsCasting, "one turn, no extra MP, casting finished");
            Check(controller.CooldownLeft(ricochet) == ricochet.cooldownTurns, "cooldown set once (6)");
            ResetTurn(manager);
            Check(!controller.Prepare(ricochet, owner, C(3, 0), out _) && stats.CurrentMana == manaAfterPrepare && turnEnds == endsBefore + 1,
                "on cooldown: rejected before MP / turn");
            RemoveAll();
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

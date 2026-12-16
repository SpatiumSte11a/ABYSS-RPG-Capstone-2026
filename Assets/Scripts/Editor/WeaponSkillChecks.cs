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

// 전사·궁수·도적 무기 스킬 편집 모드 검사. 별도 미리보기 장면만 쓰고 Play Mode, 씬 저장, 에셋 수정은 하지 않는다.
// 적이 죽으면 UnitStats가 Destroy를 부르므로(편집 모드 불가) 처치 피해는 여기서 검사하지 않는다.
public static class WeaponSkillChecks
{
    private static readonly BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static int checks;

    private static void Check(bool value, string message)
    {
        checks++;
        if (!value) throw new Exception("Weapon skill check failed: " + message);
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

    // 턴 종료 후 적 턴 코루틴은 편집 모드에서 진행되지 않을 수 있으므로 다음 검사를 위해 내 턴으로 되돌린다.
    private static void ResetTurn(TurnManager manager)
    {
        typeof(TurnManager).GetProperty("CurrentState").SetValue(manager, TurnState.PlayerTurn);
        typeof(TurnManager).GetProperty("IsProcessingTurn").SetValue(manager, false);
    }

    private static bool Same(IEnumerable<Vector3Int> cells, params Vector3Int[] expected) =>
        cells.Count() == expected.Length && !cells.Except(expected).Any();

    // 배치 모드용: 기존 지팡이·파이어볼·얼음 검사도 그대로 함께 실행한다.
    public static void RunWithExistingChecks()
    {
        StaffAttackChecks.Run();
        Abyss.UI.Editor.FireballChecks.Run();
        Abyss.UI.Editor.FrostChecks.Run();
        Run();
    }

    [MenuItem("Abyss UI/Validate Weapon Skills (Edit Mode)")]
    public static void Run()
    {
        if (EditorApplication.isPlaying) throw new Exception("Exit Play Mode before validating.");
        checks = 0;
        var scene = EditorSceneManager.NewPreviewScene();
        var root = new GameObject("Weapon skill validation");
        root.SetActive(false);
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
        // TurnManager는 턴 종료 코루틴을 실행해야 하므로 켜 둔다. 적은 꺼진 root 아래에 있어 적 턴은 바로 끝난다.
        var turnObject = new GameObject("Turn manager");
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(turnObject, scene);
        var savedEnemies = EnemyController.AllEnemies.ToArray();
        var savedTurns = TurnManager.Instance;
        var randomState = UnityEngine.Random.state;
        var created = new List<UnityEngine.Object>();
        T Make<T>() where T : ScriptableObject { var value = ScriptableObject.CreateInstance<T>(); created.Add(value); return value; }
        var instanceProperty = typeof(TurnManager).GetProperty("Instance");
        try
        {
            EnemyController.AllEnemies.Clear();
            var tile = Make<Tile>();
            var balance = Make<AttributeBalance>();
            balance.baseAccuracy = 100; balance.accuracy = 0; balance.maxAccuracy = 100;
            balance.baseDodge = 0; balance.dodge = 0; balance.baseCritChance = 0; balance.critChance = 0;
            balance.baseHP = 10000; // 편집 모드에서 적이 죽지 않게(사망 시 Destroy 호출) 충분히 크게
            var weapon = Make<EquipmentItemData>();
            weapon.slot = EquipmentSlot.Weapon; weapon.attackType = AttackType.Melee; weapon.baseDamage = 100; weapon.attackRange = 1;
            weapon.weaponFamily = WeaponFamily.Spear; // 임시 스킬은 기본 클래스(전사)라 검/창이 필요하다
            var ring = Make<EquipmentItemData>();
            ring.slot = EquipmentSlot.Ring; ring.bonusAttribute = AttributeType.STR; ring.attributeBonus = 5;

            var grid = root.AddComponent<Grid>();
            var floorObject = new GameObject("Floor", typeof(Tilemap)); floorObject.transform.SetParent(root.transform);
            var wallObject = new GameObject("Walls", typeof(Tilemap)); wallObject.transform.SetParent(root.transform);
            var floor = floorObject.GetComponent<Tilemap>();
            var walls = wallObject.GetComponent<Tilemap>();
            for (int y = -6; y <= 6; y++)
                for (int x = -6; x <= 6; x++) floor.SetTile(new Vector3Int(x, y, 0), tile);

            var playerObject = new GameObject("Player"); playerObject.transform.SetParent(root.transform);
            var attributes = playerObject.AddComponent<CharacterAttributes>();
            Link(attributes, "balance", balance);
            foreach (string name in new[] { "strength", "agility", "vitality", "wisdom", "perception" }) Set(attributes, name, 10);
            var equipment = playerObject.AddComponent<EquipmentManager>();
            equipment.Equip(weapon);
            var stats = playerObject.AddComponent<UnitStats>();
            typeof(UnitStats).GetMethod("Awake", Private).Invoke(stats, null);
            var progression = playerObject.AddComponent<PlayerProgression>();
            var player = playerObject.AddComponent<PlayerController>();
            player.Initialize(grid, null, walls, floor);
            player.PlaceAtCell(Vector3Int.zero);
            var owner = playerObject.AddComponent<PlayerSkills>();
            Link(owner, "player", player); Link(owner, "stats", stats); Link(owner, "progression", progression);

            EnemyController MakeEnemy(Vector3Int cell)
            {
                var go = new GameObject("Enemy " + cell); go.transform.SetParent(root.transform);
                var enemyAttributes = go.AddComponent<CharacterAttributes>();
                Link(enemyAttributes, "balance", balance);
                foreach (string name in new[] { "strength", "agility", "vitality", "wisdom", "perception" }) Set(enemyAttributes, name, 10);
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

            UISkillData Skill(WeaponSkillShape shape, int power, int range, int radius = 0, int hits = 1)
            {
                var skill = Make<UISkillData>();
                skill.skillId = "test." + shape;
                skill.displayName = "Test " + shape;
                skill.kind = SkillKind.Active;
                skill.effect = SkillEffect.WeaponAttack;
                skill.power = power; skill.range = range; skill.areaRadius = radius;
                skill.manaCost = 5; skill.cooldownTurns = 2;
                skill.weaponSkill = new WeaponSkillSettings
                {
                    shape = shape, hits = hits, requiredWeapon = WeaponRequirement.Melee,
                    primaryAttribute = AttributeType.STR,
                    impactDelay = 0, hitInterval = 0, recoveryDelay = 0
                };
                return skill;
            }

            Vector3Int C(int x, int y) => new Vector3Int(x, y, 0);
            var front = Skill(WeaponSkillShape.FrontArc, 120, 1);
            var thrust = Skill(WeaponSkillShape.Line, 140, 2);
            var pierce = Skill(WeaponSkillShape.Line, 110, 4);
            var around = Skill(WeaponSkillShape.Around, 100, 1);
            var single = Skill(WeaponSkillShape.Single, 140, 4);
            var rain = Skill(WeaponSkillShape.GroundArea, 80, 4, 1);
            var twin = Skill(WeaponSkillShape.Single, 75, 1, 0, 2);

            // ---- 범위 모양 ----
            Check(Same(WeaponSkillArea.AffectedCells(front, player, C(1, 0), null), C(1, 0), C(1, 1), C(1, -1)), "front arc right = 3 tiles");
            Check(Same(WeaponSkillArea.AffectedCells(front, player, C(1, 1), null), C(1, 1), C(1, 0), C(0, 1)), "front arc diagonal = 3 tiles");
            Check(WeaponSkillArea.CanSelect(front, player, C(-1, -1), null) && !WeaponSkillArea.CanSelect(front, player, C(2, 0), null), "front arc selects adjacent only");
            Check(Same(WeaponSkillArea.AffectedCells(thrust, player, C(2, 0), null), C(1, 0), C(2, 0)), "thrust hits first two tiles");
            Check(Same(WeaponSkillArea.AffectedCells(thrust, player, C(-1, 1), null), C(-1, 1), C(-2, 2)), "diagonal thrust");
            Check(!WeaponSkillArea.CanSelect(thrust, player, C(3, 0), null) && !WeaponSkillArea.CanSelect(thrust, player, C(2, 1), null), "thrust rejects far / off-line tiles");
            Check(WeaponSkillArea.AffectedCells(around, player, Vector3Int.zero, null).Count == 8 && WeaponSkillArea.CanSelect(around, player, Vector3Int.zero, null), "cleave 8 tiles, self click valid");
            Check(Same(WeaponSkillArea.AffectedCells(pierce, player, C(0, 1), null), C(0, 1), C(0, 2), C(0, 3), C(0, 4)), "piercing line 4 tiles");
            Check(WeaponSkillArea.AffectedCells(rain, player, C(3, 0), null).Count == 9, "arrow rain 3x3");
            Check(WeaponSkillArea.CanSelect(rain, player, C(4, 4), null) && !WeaponSkillArea.CanSelect(rain, player, C(5, 0), null), "ground range 4 square");
            Check(!WeaponSkillArea.CanSelect(single, player, C(2, 0), null), "single target needs an enemy");
            Check(WeaponSkillArea.InReach(single, player, C(2, 0), null), "single target range still shown on empty floor");

            // ---- 벽·시야 ----
            walls.SetTile(C(2, 0), tile);
            Check(Same(WeaponSkillArea.AffectedCells(pierce, player, C(1, 0), null), C(1, 0)), "wall stops piercing line");
            Check(!WeaponSkillArea.CanSelect(pierce, player, C(3, 0), null), "tile behind wall not selectable");
            Check(!WeaponSkillArea.CanSelect(rain, player, C(3, 0), null), "ground target behind wall rejected");
            Check(!WeaponSkillArea.AffectedCells(rain, player, C(2, 1), null).Contains(C(2, 0)), "wall tile excluded from rain");
            walls.SetTile(C(2, 0), null);
            walls.SetTile(C(1, 0), tile);
            Check(WeaponSkillArea.AffectedCells(around, player, Vector3Int.zero, null).Count == 7, "wall excluded from cleave");
            Check(!WeaponSkillArea.CanSelect(thrust, player, C(1, 0), null), "thrust into wall rejected");
            walls.SetTile(C(1, 0), null);
            Func<Vector3Int, bool> hideFarRight = cell => cell.x < 3;
            Check(Same(WeaponSkillArea.AffectedCells(pierce, player, C(1, 0), hideFarRight), C(1, 0), C(2, 0)), "hidden tiles stop the line");

            // ---- 피해 계산 ----
            // 보너스 = 장비 포함 전체 주 능력치 x 스킬 계수%. 10을 빼지 않고, 보조 능력치는 스킬 피해에 직접 들어가지 않는다
            Check(Mathf.Approximately(WeaponSkillDamage.ScalingPercent(front, playerObject), 10), "primary 10 already gives 10%");
            Set(attributes, "strength", 20); Set(attributes, "vitality", 15);
            float withoutRing = WeaponSkillDamage.ScalingPercent(front, playerObject);
            equipment.Equip(ring); // STR 20 + 5 = 25
            Check(WeaponSkillDamage.EffectiveAttribute(playerObject, AttributeType.STR) == 25, "equipment STR counted");
            Check(Mathf.Approximately(WeaponSkillDamage.ScalingPercent(front, playerObject), 25), "full STR 25 x 1% = 25%");
            Check(Mathf.Approximately(WeaponSkillDamage.ScalingPercent(front, playerObject) - withoutRing, 5), "ring +5 STR adds exactly 5%");
            front.weaponSkill.primaryPercentPerPoint = 1.2f;
            Check(Mathf.Approximately(WeaponSkillDamage.ScalingPercent(front, playerObject), 30), "skill coefficient used: STR 25 x 1.2% = 30%");
            front.weaponSkill.primaryPercentPerPoint = 1f;
            // 클래스별 주 능력치만 오르고, 예전 보조 능력치(VIT/AGI/STR)는 바꿔도 스킬 배율이 그대로다
            float ScalingAfterRaising(AttributeType type)
            {
                string field = type == AttributeType.STR ? "strength" : type == AttributeType.AGI ? "agility" : type == AttributeType.VIT ? "vitality" : "perception";
                int value = attributes.GetAttribute(type);
                Set(attributes, field, value + 7);
                float scaling = WeaponSkillDamage.ScalingPercent(front, playerObject);
                Set(attributes, field, value);
                return scaling;
            }
            var classes = new[] { (AttributeType.STR, AttributeType.VIT), (AttributeType.PER, AttributeType.AGI), (AttributeType.AGI, AttributeType.STR) };
            foreach (var (primary, formerSecondary) in classes)
            {
                front.weaponSkill.primaryAttribute = primary;
                float baseScaling = WeaponSkillDamage.ScalingPercent(front, playerObject);
                Check(Mathf.Approximately(ScalingAfterRaising(formerSecondary), baseScaling), "former secondary " + formerSecondary + " adds nothing for " + primary);
                Check(Mathf.Approximately(ScalingAfterRaising(primary), baseScaling + 7), "primary " + primary + " +7 adds 7%");
            }
            front.weaponSkill.primaryAttribute = AttributeType.STR;
            var dummy = MakeEnemy(C(5, 5));
            var dummyStats = dummy.GetComponent<UnitStats>();
            var skillResult = WeaponSkillDamage.Resolve(front, stats, dummyStats);
            Check(skillResult.hit && skillResult.damage == 150, "skill damage = weapon 100 x 120% x (1 + 25%) = 150, STR bonus not doubled");
            var calculated = CharacterStatCalculator.Calculate(attributes);
            Check(CombatSystem.ResolveAttack(stats, dummyStats).damage == Mathf.Max(1, Mathf.FloorToInt(100 * (1 + calculated.PhysicalDamageBonusPercent / 100f) + 0.5f)), "basic attack keeps STR formula");
            balance.baseAccuracy = 70; balance.baseDodge = 20; balance.baseCritChance = 30;
            for (int seed = 1; seed <= 20; seed++)
            {
                UnityEngine.Random.InitState(seed);
                var a = CombatSystem.ResolveAttack(stats, dummyStats);
                UnityEngine.Random.InitState(seed);
                var b = CombatSystem.ResolveAttack(stats, dummyStats, null);
                Check(a.hit == b.hit && a.dodged == b.dodged && a.critical == b.critical && a.blocked == b.blocked && a.damage == b.damage, "basic attack identical through overload (seed " + seed + ")");
            }
            balance.baseAccuracy = 100; balance.baseDodge = 0; balance.baseCritChance = 0;
            var armor = Make<EquipmentItemData>();
            armor.slot = EquipmentSlot.Body; armor.armor = 100;
            dummy.GetComponent<EquipmentManager>().Equip(armor);
            Check(WeaponSkillDamage.Resolve(front, stats, dummyStats).damage == 75, "armor 100 halves skill damage (150 -> 75)");
            EnemyController.AllEnemies.Remove(dummy);

            // ---- 사용 조건·비용·턴·재사용 대기 ----
            var manager = turnObject.AddComponent<TurnManager>();
            instanceProperty.SetValue(null, manager);
            int turnEnds = 0;
            manager.PlayerTurnEnded += () => turnEnds++;
            var controller = root.AddComponent<WeaponSkillController>();
            var learned = (List<UISkillData>)typeof(PlayerSkills).GetField("learned", Private).GetValue(owner);
            learned.AddRange(new[] { front, thrust, pierce, around, single, rain, twin });

            var left = MakeEnemy(C(1, 0));
            var diagonal = MakeEnemy(C(1, 1));
            var behind = MakeEnemy(C(-1, 0));
            Check(Same(controller.TargetsIn(controller.AffectedCells(front, owner, C(1, 0))).Select(e => e.CurrentCell), C(1, 0), C(1, 1)), "front arc targets match area");
            Check(controller.TargetsIn(new List<Vector3Int> { C(1, 0), C(1, 0) }).Count == 1, "each enemy selected once");

            int mana = stats.CurrentMana;
            Check(!controller.Prepare(front, owner, C(3, 3), out _) && stats.CurrentMana == mana && !controller.IsCasting, "invalid tile spends nothing");
            weapon.attackType = AttackType.Ranged;
            Check(!controller.CanUse(front, owner, out string reason) && reason == front.displayName + " requires a sword or spear.", "warrior skill rejects a ranged spear with reason");
            Check(!controller.Prepare(front, owner, C(1, 0), out _) && stats.CurrentMana == mana, "wrong weapon spends nothing");
            weapon.attackType = AttackType.Melee;

            // ---- 클래스별 무기 종류(SkillWeaponRules) ----
            // 근접이어도 종류가 다르거나(단검) 분류하지 않은 무기는 전사 스킬에 맞지 않는다. MP·턴·대기·시전 상태 변화 없음
            foreach (var family in new[] { WeaponFamily.Dagger, WeaponFamily.Unspecified, WeaponFamily.Bow, WeaponFamily.Staff })
            {
                weapon.weaponFamily = family;
                Check(!controller.Prepare(front, owner, C(1, 0), out _) && stats.CurrentMana == mana && !controller.IsCasting &&
                      turnEnds == 0 && controller.CooldownLeft(front) == 0, "warrior skill rejects melee " + family + " before MP / turn / cooldown");
            }
            weapon.weaponFamily = WeaponFamily.Sword;
            Check(controller.CanUse(front, owner, out _), "sword allowed for warrior");
            weapon.weaponFamily = WeaponFamily.Spear;
            equipment.Unequip(EquipmentSlot.Weapon);
            Check(!controller.CanUse(front, owner, out reason) && reason.Contains("requires a sword or spear"), "bare hands rejected (no melee default)");
            var shield = Make<EquipmentItemData>();
            shield.slot = EquipmentSlot.OffHand; shield.isShield = true; shield.attackType = AttackType.Melee; shield.weaponFamily = WeaponFamily.Sword;
            equipment.Equip(shield);
            Check(equipment.OffHand == shield && !controller.CanUse(front, owner, out _), "off-hand item alone does not satisfy the rule");
            equipment.Equip(weapon);
            Check(controller.CanUse(front, owner, out _), "main-hand spear with shield allowed");
            equipment.Unequip(EquipmentSlot.OffHand);

            // 클래스마다 맞는 무기만 허용한다. 단검은 이 임시 무기에만 지정한다(실제 단검 아이템은 아직 없음)
            var classSkill = Skill(WeaponSkillShape.Single, 100, 4);
            learned.Add(classSkill);
            var classWeapons = new[]
            {
                (SkillClass.Warrior, AttackType.Melee, WeaponFamily.Spear), (SkillClass.Rogue, AttackType.Melee, WeaponFamily.Dagger),
                (SkillClass.Archer, AttackType.Ranged, WeaponFamily.Bow), (SkillClass.Mage, AttackType.Magic, WeaponFamily.Staff)
            };
            foreach (var (skillClass, _, _) in classWeapons)
            {
                classSkill.skillClass = skillClass;
                foreach (var (otherClass, otherType, otherFamily) in classWeapons)
                {
                    weapon.attackType = otherType; weapon.weaponFamily = otherFamily;
                    bool allowed = controller.CanUse(classSkill, owner, out reason);
                    Check(allowed == (otherClass == skillClass) && (allowed || reason == classSkill.displayName + " requires " + SkillWeaponRules.RequiredWeaponText(skillClass) + "."),
                        skillClass + " skill with " + otherFamily + " → " + (allowed ? "allowed" : reason));
                }
            }
            classSkill.skillClass = SkillClass.Warrior;
            weapon.attackType = AttackType.Melee; weapon.weaponFamily = WeaponFamily.Spear;
            Check(stats.CurrentMana == mana && turnEnds == 0 && !controller.IsCasting, "class checks spent nothing");

            int leftHp = left.GetComponent<UnitStats>().CurrentHealth, diagonalHp = diagonal.GetComponent<UnitStats>().CurrentHealth, behindHp = behind.GetComponent<UnitStats>().CurrentHealth;
            int xp = progression.CurrentXP;
            Check(controller.Prepare(front, owner, C(1, 0), out var cells) && controller.IsCasting, "valid cast starts");
            Check(stats.CurrentMana == mana - front.manaCost, "MP spent once");
            Check(!controller.CanUse(front, owner, out _) && !controller.Prepare(around, owner, Vector3Int.zero, out _), "no double casting while effects play");
            Check(stats.CurrentMana == mana - front.manaCost, "blocked cast spends nothing");
            var routine = controller.Cast(front, owner, C(1, 0), cells);
            int steps = 0;
            while (routine.MoveNext() && ++steps < 50) { }
            ResetTurn(manager);
            Check(leftHp - left.GetComponent<UnitStats>().CurrentHealth == 150, "chosen tile hit exactly once (150)");
            Check(diagonalHp - diagonal.GetComponent<UnitStats>().CurrentHealth == 150, "side tile hit exactly once (150)");
            Check(behind.GetComponent<UnitStats>().CurrentHealth == behindHp, "enemy outside arc untouched");
            Check(progression.CurrentXP == xp, "no XP without a kill");
            Check(turnEnds == 1 && !controller.IsCasting, "turn ended once, casting finished");
            Check(controller.CooldownLeft(front) == front.cooldownTurns && stats.CurrentMana == mana - front.manaCost, "cooldown started once, MP not spent again");
            Check(!controller.Prepare(front, owner, C(1, 0), out _), "cooldown blocks reuse");
            typeof(WeaponSkillController).GetMethod("TickCooldowns", Private).Invoke(controller, null);
            Check(controller.CooldownLeft(front) == front.cooldownTurns - 1, "cooldown ticks one per player turn");

            // 두 번 타격: 같은 대상에게 두 번, 각각 75%
            int before = left.GetComponent<UnitStats>().CurrentHealth;
            int diagonalBefore = diagonal.GetComponent<UnitStats>().CurrentHealth;
            Check(controller.Prepare(twin, owner, C(1, 0), out cells), "twin fang starts");
            routine = controller.Cast(twin, owner, C(1, 0), cells);
            steps = 0;
            while (routine.MoveNext() && ++steps < 50) { }
            ResetTurn(manager);
            int perHit = Mathf.FloorToInt(100 * 0.75f * 1.25f + 0.5f);
            Check(before - left.GetComponent<UnitStats>().CurrentHealth == perHit * 2, "two hits applied, 75% each");
            Check(diagonal.GetComponent<UnitStats>().CurrentHealth == diagonalBefore, "single target hits only the chosen enemy");
            Check(turnEnds == 2 && stats.CurrentMana == mana - front.manaCost - twin.manaCost, "multi-hit skill ends turn once and spends MP once");

            // 마지막 타격 배율(Shadow Execution과 같은 90%, 90%, 270%). 기본값 1인 스킬은 모든 타격이 같다
            var execution = Skill(WeaponSkillShape.Single, 90, 1, 0, 3);
            execution.weaponSkill.finisherMultiplier = 3f;
            learned.Add(execution);
            float scale = 1f + WeaponSkillDamage.ScalingPercent(execution, playerObject) / 100f;
            float[] strikes = new[] { 0, 1, 2 }.Select(i => WeaponSkillDamage.Multiplier(execution, playerObject, i)).ToArray();
            Check(Mathf.Approximately(strikes[0], 0.9f * scale) && Mathf.Approximately(strikes[1], 0.9f * scale) && Mathf.Approximately(strikes[2], 2.7f * scale),
                "finisher multipliers 90% / 90% / 270% x primary scaling");
            Check(Mathf.Approximately(strikes.Sum(), 4.5f * scale), "nominal total 450% before scaling");
            Check(Mathf.Approximately(WeaponSkillDamage.Multiplier(twin, playerObject, 1), WeaponSkillDamage.Multiplier(twin, playerObject)) &&
                  !twin.weaponSkill.HasFinisher && Mathf.Approximately(new WeaponSkillSettings().finisherMultiplier, 1f), "default finisher 1: every hit equal");
            ResetTurn(manager);
            before = left.GetComponent<UnitStats>().CurrentHealth;
            mana = stats.CurrentMana;
            Check(controller.Prepare(execution, owner, C(1, 0), out cells), "finisher skill starts");
            routine = controller.Cast(execution, owner, C(1, 0), cells);
            steps = 0;
            while (routine.MoveNext() && ++steps < 50) { }
            ResetTurn(manager);
            int expectedExecution = strikes.Sum(m => Mathf.FloorToInt(100 * m + 0.5f));
            Check(before - left.GetComponent<UnitStats>().CurrentHealth == expectedExecution, "three independent hits, last one 3x (" + expectedExecution + ")");
            Check(turnEnds == 3 && stats.CurrentMana == mana - execution.manaCost && controller.CooldownLeft(execution) == execution.cooldownTurns,
                "finisher skill: MP once, turn once, cooldown once");

            // 대상이 마지막 타격 전에 쓰러지면 남은 타격은 피해 없이 건너뛰고 정상 종료한다(편집 모드라 Die 대신 HP만 0으로)
            var execution2 = Skill(WeaponSkillShape.Single, 90, 1, 0, 3);
            execution2.weaponSkill.finisherMultiplier = 3f;
            learned.Add(execution2);
            var leftStats = left.GetComponent<UnitStats>();
            int leftBefore = leftStats.CurrentHealth;
            mana = stats.CurrentMana;
            xp = progression.CurrentXP;
            Check(controller.Prepare(execution2, owner, C(1, 0), out cells), "second finisher cast starts");
            routine = controller.Cast(execution2, owner, C(1, 0), cells);
            routine.MoveNext(); // 첫 타격 후 다음 타격 대기
            Check(leftBefore - leftStats.CurrentHealth == Mathf.FloorToInt(100 * strikes[0] + 0.5f), "first strike applied");
            typeof(UnitStats).GetProperty("CurrentHealth").SetValue(leftStats, 0);
            Check(WeaponSkillController.ApplyHit(execution2, owner, left, 2) == null, "dead target cannot be hit again");
            // 시전자 오브젝트에 EnemyController가 잘못 붙어 있어도 직접 피해·경험치는 시전자에게 가지 않는다
            var selfEnemy = playerObject.AddComponent<EnemyController>();
            int selfHealth = stats.CurrentHealth;
            Check(WeaponSkillController.ApplyHit(execution2, owner, selfEnemy) == null && stats.CurrentHealth == selfHealth && progression.CurrentXP == xp,
                "direct skill hit skips its own caster");
            UnityEngine.Object.DestroyImmediate(selfEnemy);
            steps = 0;
            while (routine.MoveNext() && ++steps < 50) { }
            ResetTurn(manager);
            Check(steps < 50 && leftStats.CurrentHealth == 0 && progression.CurrentXP == xp && !controller.IsCasting && turnEnds == 4 &&
                  stats.CurrentMana == mana - execution2.manaCost, "target down before the finisher: no more damage or XP, turn and MP once");
            typeof(UnitStats).GetProperty("CurrentHealth").SetValue(leftStats, leftBefore);

            // 시전 중 플레이어가 죽으면 피해·턴 종료 없이 정리한다
            int aroundHp = behind.GetComponent<UnitStats>().CurrentHealth;
            around.weaponSkill.impactDelay = 0.1f; // 실제 에셋처럼 휘두른 뒤 타격까지 대기가 있게
            Check(controller.Prepare(around, owner, Vector3Int.zero, out cells), "cleave starts");
            routine = controller.Cast(around, owner, Vector3Int.zero, cells);
            routine.MoveNext(); // 휘두르기 후 타격 대기
            typeof(UnitStats).GetProperty("CurrentHealth").SetValue(stats, 0);
            steps = 0;
            while (routine.MoveNext() && ++steps < 50) { }
            Check(behind.GetComponent<UnitStats>().CurrentHealth == aroundHp && turnEnds == 4 && !controller.IsCasting && controller.CooldownLeft(around) == 0,
                "owner death cancels damage, turn end and cooldown; casting cleaned up");
            typeof(UnitStats).GetProperty("CurrentHealth").SetValue(stats, stats.MaxHealth);

            // ---- 발사체 타격 시각: 관통 화살은 지나가는 칸마다 가까운 적부터 한 번씩 ----
            var arrowObject = new GameObject("Test arrow"); arrowObject.transform.SetParent(root.transform);
            var arrowView = arrowObject.AddComponent<SkillEffectView>();
            var arrowData = new SerializedObject(arrowView);
            arrowData.FindProperty("visual").objectReferenceValue = arrowObject.AddComponent<SpriteRenderer>();
            arrowData.FindProperty("directedProjectile").boolValue = true;
            arrowData.FindProperty("flightSpeed").floatValue = 10f;
            arrowData.FindProperty("stopDistance").floatValue = 0f;
            arrowData.ApplyModifiedPropertiesWithoutUndo();
            pierce.weaponSkill.projectileEffect = arrowView;
            single.weaponSkill.projectileEffect = arrowView;
            rain.weaponSkill.projectileEffect = arrowView;
            rain.weaponSkill.projectileFromSky = true;
            var near = MakeEnemy(C(0, -1));
            var far = MakeEnemy(C(0, -3));
            var down = C(0, -2);
            Vector3 casterPoint = playerObject.transform.position;
            var lineCells = controller.AffectedCells(pierce, owner, down);
            Check(Same(lineCells, C(0, -1), C(0, -2), C(0, -3), C(0, -4)), "piercing path = 4 tiles down");
            var schedule = WeaponSkillController.HitSchedule(pierce.weaponSkill, casterPoint, grid.GetCellCenterWorld(down),
                controller.TargetsIn(lineCells), grid);
            Check(schedule.Count == 2 && schedule[0].enemy == near && schedule[1].enemy == far, "near target scheduled before far target");
            Check(Mathf.Abs(schedule[0].time - 0.1f) < 0.001f && Mathf.Abs(schedule[1].time - 0.3f) < 0.001f,
                "hit times follow the visual arrow speed and path (1 and 3 tiles at speed 10)");
            float lineEnd = WeaponSkillController.ProjectileLandings(pierce.weaponSkill, grid.GetCellCenterWorld(down), lineCells, grid)
                .Max(to => arrowView.Duration(casterPoint, to));
            Check(Mathf.Abs(lineEnd - 0.4f) < 0.001f, "visual arrow continues to the last tile");
            var singleSchedule = WeaponSkillController.HitSchedule(single.weaponSkill, casterPoint, grid.GetCellCenterWorld(C(1, 0)), new List<EnemyController> { left }, grid);
            Check(singleSchedule.Count == 1 && Mathf.Abs(singleSchedule[0].time - 0.1f) < 0.001f, "single shot hits on arrow arrival");
            var rainSchedule = WeaponSkillController.HitSchedule(rain.weaponSkill, casterPoint, grid.GetCellCenterWorld(C(1, 0)), new List<EnemyController> { left, diagonal }, grid);
            float skyTime = WeaponSkillController.SkyOffset.magnitude / 10f;
            Check(rainSchedule.All(h => Mathf.Abs(h.time - skyTime) < 0.001f), "arrow rain hits when each falling arrow lands");

            int expectedPierce = Mathf.FloorToInt(100f * WeaponSkillDamage.Multiplier(pierce, playerObject) + 0.5f);
            var nearStats = near.GetComponent<UnitStats>();
            var farStats = far.GetComponent<UnitStats>();
            int nearHp = nearStats.CurrentHealth, farHp = farStats.CurrentHealth, endsBefore = turnEnds;
            ResetTurn(manager);
            Check(controller.Prepare(pierce, owner, down, out cells), "piercing shot starts");
            routine = controller.Cast(pierce, owner, down, cells);
            Check(routine.MoveNext() && routine.Current is WaitForSeconds && nearStats.CurrentHealth == nearHp && farStats.CurrentHealth == farHp,
                "no damage before the arrow reaches the first target");
            Check(routine.MoveNext() && nearStats.CurrentHealth == nearHp - expectedPierce && farStats.CurrentHealth == farHp,
                "near target hit when the arrow passes it; far target not yet");
            Check(routine.MoveNext() && farStats.CurrentHealth == farHp - expectedPierce && nearStats.CurrentHealth == nearHp - expectedPierce,
                "far target hit later; near target not hit again");
            Check(turnEnds == endsBefore && controller.IsCasting, "turn not ended before the arrow finishes");
            steps = 0;
            while (routine.MoveNext() && ++steps < 50) { }
            Check(nearHp - nearStats.CurrentHealth == expectedPierce && farHp - farStats.CurrentHealth == expectedPierce, "each target hit exactly once");
            Check(turnEnds == endsBefore + 1 && !controller.IsCasting && controller.CooldownLeft(pierce) == pierce.cooldownTurns, "turn and cooldown once after last impact");

            // 화살이 닿기 전에 먼 대상이 사라져도 멈추지 않고 끝난다
            var pierceAgain = Skill(WeaponSkillShape.Line, 110, 4);
            pierceAgain.weaponSkill.projectileEffect = arrowView;
            learned.Add(pierceAgain);
            ResetTurn(manager);
            nearHp = nearStats.CurrentHealth;
            Check(controller.Prepare(pierceAgain, owner, down, out cells), "second piercing shot starts");
            routine = controller.Cast(pierceAgain, owner, down, cells);
            routine.MoveNext();
            routine.MoveNext(); // 가까운 적 타격
            EnemyController.AllEnemies.Remove(far);
            UnityEngine.Object.DestroyImmediate(far.gameObject);
            steps = 0;
            while (routine.MoveNext() && ++steps < 50) { }
            Check(steps < 50 && !controller.IsCasting && turnEnds == endsBefore + 2 && nearHp - nearStats.CurrentHealth == expectedPierce,
                "destroyed target skipped without hanging; turn ends once");
            EnemyController.AllEnemies.Remove(near);
            ResetTurn(manager);

            // ---- 선택 취소 ----
            var preview = root.AddComponent<SkillPreview>();
            var blocker = new GameObject("Blocker"); blocker.transform.SetParent(root.transform);
            Link(preview, "inputBlocker", blocker);
            Link(preview, "weaponController", controller);
            ResetTurn(manager);
            preview.Begin(single, owner);
            Check(preview.IsSelecting && preview.UsesWeaponArea && preview.Range == 4, "weapon skill selection starts with skill range");
            walls.SetTile(C(0, 2), tile);
            var hidden = MakeEnemy(C(0, 3));
            root.SetActive(true); // CanTarget은 활성 적만 고른다. 편집 모드라 Update는 돌지 않는다
            Check(preview.CanTarget(left) && preview.CanTarget(behind) && !preview.CanTarget(hidden), "eligible enemies: in range and visible, not behind walls");
            root.SetActive(false);
            preview.Begin(single, owner);
            Check(!preview.IsSelecting && !blocker.activeSelf, "same skill toggles selection off");
            preview.Begin(front, owner);
            Check(!preview.IsSelecting, "skill on cooldown is not selected");
            preview.Begin(around, owner);
            Check(preview.IsSelecting && preview.Range == 1, "cleave selection range 1");
            Check(preview.Cancel() && !preview.IsSelecting, "cancel clears selection");
            weapon.attackType = AttackType.Magic;
            Check(preview.UnavailableReason(single, owner) == single.displayName + " requires a sword or spear.", "unavailable reason explains weapon");
            weapon.attackType = AttackType.Melee;

            // 선택 중 무기를 바꾸면 실제 시전(Prepare)에서 MP·턴·대기 없이 거절된다. 같은 스킬을 다시 누르면 그래도 취소된다
            ResetTurn(manager);
            mana = stats.CurrentMana;
            int endsBeforeSwap = turnEnds;
            preview.Begin(around, owner);
            Check(preview.IsSelecting, "cleave selection before swapping weapon");
            weapon.weaponFamily = WeaponFamily.Dagger;
            Check(!controller.TryCast(around, owner, Vector3Int.zero) && !controller.IsCasting && stats.CurrentMana == mana &&
                  turnEnds == endsBeforeSwap && controller.CooldownLeft(around) == 0, "weapon swapped during selection: cast rejected before MP / turn / cooldown");
            preview.Begin(around, owner);
            Check(!preview.IsSelecting && !blocker.activeSelf, "same skill still cancels after the weapon stopped matching");
            preview.Begin(around, owner);
            Check(!preview.IsSelecting, "wrong weapon: target selection does not start");
            weapon.weaponFamily = WeaponFamily.Spear;

            // ---- 마법사: 지팡이가 아니면 파이어볼·얼음·Arcane Bolt(실제 시전)와 Heal 모두 시작하지 않는다 ----
            var burn = AssetDatabase.LoadAssetAtPath<UISkillData>("Assets/Data/Skills/Mage/Burn.asset");
            var freeze = AssetDatabase.LoadAssetAtPath<UISkillData>("Assets/Data/Skills/Mage/Freeze.asset");
            var bolt = AssetDatabase.LoadAssetAtPath<UISkillData>("Assets/Data/Skills/Mage/ArcaneBolt.asset");
            var heal = AssetDatabase.LoadAssetAtPath<UISkillData>("Assets/Data/Skills/Mage/Heal.asset");
            var mageSkills = new[] { burn, freeze, bolt, heal };
            Check(mageSkills.All(s => s != null && s.skillClass == SkillClass.Mage && s.IsActive), "mage active skill assets");
            learned.AddRange(mageSkills);
            var fireballController = root.AddComponent<FireballController>();
            var frostController = root.AddComponent<FrostController>();
            Link(preview, "fireballController", fireballController);
            Link(preview, "frostController", frostController);
            int previews = 0;
            preview.PreviewRequested += (s, e) => previews++;
            ResetTurn(manager);
            mana = stats.CurrentMana;
            int endsBeforeMage = turnEnds;
            // 직접 호출해도 지팡이 없이는 MP·턴·대기·시전 상태가 바뀌지 않는다(지금은 창 장착)
            Check(!fireballController.TryCast(burn, owner, C(1, 0)) && !fireballController.IsCasting && fireballController.LastPlan == null &&
                  fireballController.CooldownLeft(burn) == 0, "fireball direct cast rejected with a spear");
            Check(!frostController.TryCast(freeze, owner, C(1, 0)) && !frostController.IsCasting && frostController.CooldownLeft(freeze) == 0, "frost direct cast rejected with a spear");
            Check(!fireballController.CanUse(burn, owner, out reason) && reason == burn.displayName + " requires a staff.", "fireball reason names the staff");
            foreach (var mage in mageSkills.Where(s => !s.anyWeapon))
            {
                preview.Begin(mage, owner);
                Check(!preview.IsSelecting && previews == 0 && !blocker.activeSelf, "no target selection or preview without a staff: " + mage.displayName);
                Check(preview.UnavailableReason(mage, owner) == mage.displayName + " requires a staff.", "hotbar reason uses the shared rule: " + mage.displayName);
            }
            Check(SkillWeaponRules.UnavailableReason(heal, owner) == null, "Heal remains a shared any-weapon utility");
            Check(!owner.TryUse(heal), "full HP: shared Heal still rejects without spending resources");
            Check(stats.CurrentMana == mana && turnEnds == endsBeforeMage, "mage rejections spent no MP or turn");
            // 근접으로 잘못 설정한 지팡이도 맞지 않는다
            weapon.weaponFamily = WeaponFamily.Staff;
            Check(SkillWeaponRules.UnavailableReason(burn, owner) != null, "staff family with melee attack type rejected");
            weapon.attackType = AttackType.Magic;
            Check(mageSkills.All(s => SkillWeaponRules.UnavailableReason(s, owner) == null), "magic staff passes the rule for all mage skills");
            Check(fireballController.CanUse(burn, owner, out reason) || !reason.Contains("requires"), "fireball no longer blocked by weapon with a staff");
            Check(SkillWeaponRules.UnavailableReason(single, owner) != null, "staff does not satisfy warrior skills");
            preview.Begin(bolt, owner);
            Check(preview.IsSelecting && preview.UsesWeaponArea && preview.Range == 4 && previews == 0, "Arcane Bolt real target selection starts with a staff");
            preview.Begin(bolt, owner);
            Check(!preview.IsSelecting && stats.CurrentMana == mana && turnEnds == endsBeforeMage && controller.CooldownLeft(bolt) == 0,
                "Arcane Bolt toggles off: cancel spends nothing");

            // ---- Heal: 대상 선택 없이 PlayerSkills가 실제로 회복한다. 성공했을 때만 MP·턴·대기를 한 번씩 ----
            Check(!heal.previewOnly && heal.effect == SkillEffect.SelfHeal && !heal.HasTargetedGameplay && heal.power == 35 && heal.manaCost == 12 &&
                  heal.cooldownTurns == 3 && !heal.anyWeapon && heal.prerequisites.Length == 0 && System.Array.IndexOf(heal.anyPrerequisites, freeze) >= 0,
                "Heal data: real, HP 35, MP 12, cooldown 3, staff utility after Fireball or Frost Field");
            var healthProperty = typeof(UnitStats).GetProperty("CurrentHealth");
            var manaProperty = typeof(UnitStats).GetProperty("CurrentMana");
            var countDown = typeof(PlayerSkills).GetMethod("CountDownCooldowns", Private);
            int manaBeforeHeal = stats.CurrentMana;
            int restored = 0;
            Action<int> onRestored = amount => restored += amount;
            stats.HealthRestored += onRestored;
            manaProperty.SetValue(stats, 40);
            ResetTurn(manager);
            int endsBeforeHeal = turnEnds;
            Check(stats.CurrentHealth == stats.MaxHealth && !owner.CanUse(heal, out reason) && reason == "HP is already full." && !owner.TryUse(heal) &&
                  stats.CurrentMana == 40 && turnEnds == endsBeforeHeal && owner.CooldownLeft(heal) == 0 && restored == 0, "full HP: Heal rejected, no MP / turn / cooldown");
            healthProperty.SetValue(stats, stats.MaxHealth - 50);
            Check(owner.CanUse(heal, out _) && owner.TryUse(heal) && stats.CurrentHealth == stats.MaxHealth - 15 && restored == 35, "low HP: heals 35, event shows 35");
            Check(stats.CurrentMana == 28 && turnEnds == endsBeforeHeal + 1 && owner.CooldownLeft(heal) == 3, "Heal: MP 12 once, turn once, cooldown 3");
            ResetTurn(manager);
            Check(!owner.CanUse(heal, out reason) && reason == "Heal is on cooldown." && !owner.TryUse(heal) && stats.CurrentMana == 28 &&
                  turnEnds == endsBeforeHeal + 1 && owner.CooldownLeft(heal) == 3, "cooldown blocks Heal, no extra cost");
            for (int i = 0; i < 3; i++) countDown.Invoke(owner, null);
            // 대상 선택 함수(SkillPreview.Begin)로 직접 불러도 TryUse 한 번으로 처리하고 무료 미리보기는 없다
            healthProperty.SetValue(stats, stats.MaxHealth - 10);
            restored = 0;
            preview.Begin(heal, owner);
            Check(stats.CurrentHealth == stats.MaxHealth && restored == 10 && stats.CurrentMana == 16 && turnEnds == endsBeforeHeal + 2 &&
                  owner.CooldownLeft(heal) == 3 && previews == 0 && !preview.IsSelecting && !blocker.activeSelf, "partial heal via Begin: +10 only, cost once, no preview");
            for (int i = 0; i < 3; i++) countDown.Invoke(owner, null);
            ResetTurn(manager);
            healthProperty.SetValue(stats, stats.MaxHealth - 50);
            manaProperty.SetValue(stats, heal.manaCost - 1);
            preview.Begin(heal, owner);
            Check(!owner.TryUse(heal) && stats.CurrentHealth == stats.MaxHealth - 50 && stats.CurrentMana == heal.manaCost - 1 && turnEnds == endsBeforeHeal + 2 &&
                  owner.CooldownLeft(heal) == 0 && previews == 0, "low MP: Heal rejected, nothing spent");
            manaProperty.SetValue(stats, 40);
            weapon.attackType = AttackType.Melee;
            Check(!heal.anyWeapon && SkillWeaponRules.UnavailableReason(heal, owner) != null && !owner.CanUse(heal, out reason) , "Heal requires a staff even for a self buff");
            weapon.attackType = AttackType.Magic;
            stats.HealthRestored -= onRestored;
            healthProperty.SetValue(stats, stats.MaxHealth);
            manaProperty.SetValue(stats, manaBeforeHeal);
            ResetTurn(manager);

            // ---- Arcane Bolt: 무기 스킬 공통 처리로 실제 마법 피해(지팡이 피해 x 200% x (1 + WIS x 2%), 마법 저항) ----
            var boltSettings = bolt.weaponSkill;
            var meteor = AssetDatabase.LoadAssetAtPath<SkillEffectView>("Assets/Prefabs/Effects/Skills/ArcaneMeteorPreview.prefab");
            Check(bolt.IsWeaponSkill && !bolt.previewOnly && boltSettings.shape == WeaponSkillShape.Single && boltSettings.hits == 1 &&
                  bolt.power == 200 && bolt.range == 4 && bolt.manaCost == 4 && bolt.cooldownTurns == 1 &&
                  boltSettings.primaryAttribute == AttributeType.WIS && Mathf.Approximately(boltSettings.primaryPercentPerPoint, 2f) && !boltSettings.HasFinisher,
                "Arcane Bolt data: 200%, WIS 2%, 1 hit, range 4, MP 4, cooldown 1");
            Check(boltSettings.projectileEffect == meteor && boltSettings.impactEffect == null && boltSettings.swingEffect == null,
                "Arcane Bolt uses the meteor (its own arrival impact), no second impact");
            var meteorData = new SerializedObject(meteor);
            Check(Mathf.Approximately(meteorData.FindProperty("flightSpeed").floatValue, 10f) && Mathf.Approximately(meteorData.FindProperty("stopDistance").floatValue, 0.2f) &&
                  Mathf.Approximately(meteor.transform.localScale.x, 1.5f) && meteorData.FindProperty("arrivalEffect").objectReferenceValue != null, "meteor visual unchanged");
            Check(Mathf.Approximately(WeaponSkillDamage.Multiplier(bolt, playerObject), 2f * (1f + WeaponSkillDamage.EffectiveAttribute(playerObject, AttributeType.WIS) * 0.02f)),
                "bolt multiplier = 200% x (1 + full WIS x 2%)");
            float boltBase = WeaponSkillDamage.Multiplier(bolt, playerObject);
            Set(attributes, "strength", 40); Set(attributes, "agility", 30);
            Check(Mathf.Approximately(WeaponSkillDamage.Multiplier(bolt, playerObject), boltBase), "STR / AGI do not change Arcane Bolt");
            Set(attributes, "strength", 20); Set(attributes, "agility", 10);
            var wisRing = Make<EquipmentItemData>();
            wisRing.slot = EquipmentSlot.Ring; wisRing.bonusAttribute = AttributeType.WIS; wisRing.attributeBonus = 5;
            equipment.Equip(wisRing);
            Check(equipment.GetItem(EquipmentSlot.Ring2) == wisRing && Mathf.Approximately(WeaponSkillDamage.Multiplier(bolt, playerObject), boltBase + 2f * 0.1f), "equipment WIS +5 adds 10% to the scaling");
            equipment.Unequip(EquipmentSlot.Ring2);

            // 대상: 사거리 4, 벽 너머·안 보이는·죽은 적·빈 칸은 거절
            var boltFar = MakeEnemy(C(5, 0));
            var boltDead = MakeEnemy(C(-2, -2));
            typeof(UnitStats).GetProperty("CurrentHealth").SetValue(boltDead.GetComponent<UnitStats>(), 0);
            Check(controller.CanTargetCell(bolt, owner, C(1, 0)) && !controller.CanTargetCell(bolt, owner, C(5, 0)) && !controller.CanTargetCell(bolt, owner, C(4, 0)),
                "bolt: enemy in range only, empty floor rejected");
            Check(!controller.CanTargetCell(bolt, owner, C(0, 3)), "bolt: enemy behind a wall rejected");
            Check(!WeaponSkillArea.CanSelect(bolt, player, C(1, 0), cell => cell != C(1, 0)), "bolt: hidden tile rejected");
            Check(!controller.CanTargetCell(bolt, owner, C(-2, -2)), "bolt: dead enemy rejected");
            ResetTurn(manager);
            mana = stats.CurrentMana;
            int endsBeforeBolt = turnEnds;
            Check(!controller.Prepare(bolt, owner, C(5, 0), out _) && !controller.Prepare(bolt, owner, C(0, 3), out _) && stats.CurrentMana == mana && !controller.IsCasting,
                "invalid bolt targets spend nothing");
            weapon.attackType = AttackType.Melee;
            Check(!controller.Prepare(bolt, owner, C(1, 0), out _) && stats.CurrentMana == mana && controller.CooldownLeft(bolt) == 0, "melee staff: bolt rejected before MP");
            weapon.attackType = AttackType.Magic;

            // 실제 시전: 발사체가 닿을 때 한 번 피해, MP 한 번, 턴 한 번, 대기 1턴
            var boltTarget = left.GetComponent<UnitStats>();
            var armorTarget = Make<EquipmentItemData>();
            armorTarget.slot = EquipmentSlot.Body; armorTarget.armor = 100;
            left.GetComponent<EquipmentManager>().Equip(armorTarget); // 마법은 방어구 대신 마법 저항을 쓴다
            float resistance = CharacterStatCalculator.Calculate(left.GetComponent<CharacterAttributes>()).MagicResistancePercent;
            int expectedBolt = Mathf.Max(1, Mathf.FloorToInt(100 * boltBase * (1f - Mathf.Clamp(resistance, 0, 100) / 100f) + 0.5f));
            int boltHp = boltTarget.CurrentHealth;
            xp = progression.CurrentXP;
            Check(controller.Prepare(bolt, owner, C(1, 0), out cells) && stats.CurrentMana == mana - bolt.manaCost, "bolt cast starts, MP 4 spent");
            routine = controller.Cast(bolt, owner, C(1, 0), cells);
            Check(routine.MoveNext() && routine.Current is WaitForSeconds && boltTarget.CurrentHealth == boltHp, "no bolt damage before the meteor arrives");
            steps = 0;
            while (routine.MoveNext() && ++steps < 50) { }
            Check(boltHp - boltTarget.CurrentHealth == expectedBolt, "bolt hits once with magic resistance, armor ignored (" + expectedBolt + ")");
            Check(turnEnds == endsBeforeBolt + 1 && stats.CurrentMana == mana - bolt.manaCost && controller.CooldownLeft(bolt) == 1 && !controller.IsCasting &&
                  progression.CurrentXP == xp, "bolt: turn once, MP once, cooldown 1, no XP without a kill");
            ResetTurn(manager);
            Check(!controller.Prepare(bolt, owner, C(1, 0), out _) && stats.CurrentMana == mana - bolt.manaCost, "cooldown blocks the next bolt");
            typeof(WeaponSkillController).GetMethod("TickCooldowns", Private).Invoke(controller, null);
            Check(controller.CooldownLeft(bolt) == 0 && controller.CanUse(bolt, owner, out _), "bolt ready after one player turn");
            left.GetComponent<EquipmentManager>().Unequip(EquipmentSlot.Body);
            EnemyController.AllEnemies.Remove(boltFar);
            EnemyController.AllEnemies.Remove(boltDead);
            string boltTip = SkillTooltipText.Build(bolt, 0, "", playerObject);
            Check(boltTip.Contains("Damage  Weapon 100 x 200%") && boltTip.Contains("x (1 + WIS x 2%)") && !boltTip.Contains("planned") && boltTip.Contains("Range  4 tiles"),
                "bolt tooltip: real formula and range");
            weapon.attackType = AttackType.Melee; weapon.weaponFamily = WeaponFamily.Spear;

            // ---- 툴팁 ----
            // 간단한 툴팁: 실제 공식(무기 피해 x 배율 x (1 + 주 능력치 x 스킬 계수%))만 보여준다
            string tip = SkillTooltipText.Build(front, 1, "STATUS", playerObject);
            Check(tip.Contains("Damage  Weapon 100 x 120%") && tip.Contains("x (1 + STR x 1%)") && !tip.Contains("above") && !tip.Contains("VIT") &&
                  !tip.Contains("Current bonus") && !tip.Contains("Melee weapon") && !tip.Contains("STATUS") &&
                  !tip.Contains("not connected") && !tip.Contains("PREVIEW ONLY") && !tip.Contains("Range"), "tooltip shows the real formula only (melee: no range)");
            Check(SkillTooltipText.Build(twin, 1, "").Contains("Damage  Weapon x 75% x 2 hits"), "tooltip shows per-hit formula x hits without owner");
            front.weaponSkill.primaryPercentPerPoint = 1.2f;
            Check(SkillTooltipText.Build(front, 1, "", playerObject).Contains("x (1 + STR x 1.2%)"), "tooltip shows the skill's own coefficient");
            front.weaponSkill.primaryPercentPerPoint = 1f;

            CheckProjectAssets();
            Debug.Log("WEAPON_SKILL_CHECKS_PASS: " + checks + " edit-mode checks; preview scene only, no Play Mode.");
        }
        finally
        {
            UnityEngine.Random.state = randomState;
            instanceProperty.SetValue(null, savedTurns);
            EnemyController.AllEnemies.Clear();
            EnemyController.AllEnemies.AddRange(savedEnemies.Where(e => e != null));
            UnityEngine.Object.DestroyImmediate(root);
            UnityEngine.Object.DestroyImmediate(turnObject);
            foreach (var value in created) UnityEngine.Object.DestroyImmediate(value);
            EditorSceneManager.ClosePreviewScene(scene);
        }
    }

    // 아이콘만 바꿨을 때 쓰는 빠른 검사. 전사 아이콘 두 개의 파일·임포트·연결만 읽는다.
    [MenuItem("Abyss UI/Validate Warrior Skill Icons")]
    public static void RunWarriorIconChecks()
    {
        checks = 0;
        CheckWarriorIcons();
        Debug.Log("WARRIOR_ICON_CHECKS_PASS: " + checks + " asset checks; no scene or Play Mode used.");
    }

    private static void CheckWarriorIcons()
    {
        const string folder = "Assets/Art/AbyssDungeon/Skills_Icons(32x32)/";
        var cleave = AssetDatabase.LoadAssetAtPath<UISkillData>("Assets/Data/Skills/Warrior/Cleave.asset");
        var blow = AssetDatabase.LoadAssetAtPath<UISkillData>("Assets/Data/Skills/Warrior/StunningBlow.asset");
        Check(cleave.icon == AssetDatabase.LoadAssetAtPath<Sprite>(folder + "WarriorTree/Cleave.png"), "Push Strike uses its effect-specific icon");
        Check(blow.icon == AssetDatabase.LoadAssetAtPath<Sprite>(folder + "WarriorTree/StunningBlow.png"), "Crushing Blow uses its effect-specific icon");
        Check(cleave.skillId == "warrior.cleave" && blow.skillId == "warrior.stunningblow" &&
              AssetDatabase.AssetPathToGUID("Assets/Data/Skills/Warrior/Cleave.asset") == "071724c7ce38feb489935718a52e925f" &&
              AssetDatabase.AssetPathToGUID("Assets/Data/Skills/Warrior/StunningBlow.asset") == "601d8f7ff7144873bbbd07068dc2d53d", "warrior skill GUIDs / IDs preserved");
        Check(cleave.power == 100 && cleave.manaCost == 10 && cleave.cooldownTurns == 3 && cleave.weaponSkill.shape == WeaponSkillShape.Single && cleave.weaponSkill.pushOnHit &&
              blow.power == 200 && blow.manaCost == 12 && blow.cooldownTurns == 4 && blow.weaponSkill.shape == WeaponSkillShape.Single, "warrior stats unchanged");
        var warriorIcons = new[] { "Slash", "Strike", "Cleave", "StunningBlow" }
            .Select(n => AssetDatabase.LoadAssetAtPath<UISkillData>("Assets/Data/Skills/Warrior/" + n + ".asset").icon).ToArray();
        Check(warriorIcons.All(icon => icon != null) && warriorIcons.Distinct().Count() == 4, "four warrior active icons are distinct");
        Check(AssetDatabase.LoadAssetAtPath<Sprite>(folder + "Pierce.png") != null && AssetDatabase.LoadAssetAtPath<Sprite>(folder + "Paralyze.png") != null, "original icons kept");
        Check(AssetDatabase.FindAssets("WarriorIcons-source").Length == 0, "no duplicate source sheet in Assets");
        foreach (string file in new[] { "WarriorTree/Cleave.png", "WarriorTree/StunningBlow.png" })
        {
            string path = folder + file;
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            Check(importer != null && importer.textureType == TextureImporterType.Sprite && importer.spriteImportMode == SpriteImportMode.Single &&
                  importer.spritePixelsPerUnit == 32 && importer.filterMode == FilterMode.Point && !importer.mipmapEnabled &&
                  importer.textureCompression == TextureImporterCompression.Uncompressed && importer.alphaIsTransparency, "icon import settings: " + file);
            var texture = new Texture2D(2, 2);
            try
            {
                texture.LoadImage(System.IO.File.ReadAllBytes(path));
                var pixels = texture.GetPixels32();
                int minX = 32, minY = 32, maxX = -1, maxY = -1, partial = 0;
                for (int i = 0; i < pixels.Length; i++)
                {
                    if (pixels[i].a > 0 && pixels[i].a < 255) partial++;
                    if (pixels[i].a == 0) continue;
                    minX = Mathf.Min(minX, i % 32); maxX = Mathf.Max(maxX, i % 32);
                    minY = Mathf.Min(minY, i / 32); maxY = Mathf.Max(maxY, i / 32);
                }
                int longest = Mathf.Max(maxX - minX + 1, maxY - minY + 1);
                Check(texture.width == 32 && texture.height == 32 && pixels[0].a == 0 && partial == 0, "native 32x32, transparent, crisp alpha: " + file);
                Check(longest >= 22 && longest <= 27 && minX >= 2 && minY >= 2 && maxX <= 29 && maxY <= 29, "content 22-27px padded: " + file + " (" + longest + "px)");
            }
            finally { UnityEngine.Object.DestroyImmediate(texture); }
        }
    }

    // Codex 아틀라스(연출 64x64 4x4, 아이콘 32x32)와 스킬 연결을 읽기만 한다
    private static void CheckSkillArt(string[] weaponSkillPaths, SkillEffectView oldArrow)
    {
        foreach (string path in new[] { "Assets/Art/AbyssDungeon/Effects/Skills/WarriorSkillEffects.png", "Assets/Art/AbyssDungeon/Effects/Skills/ArcherSkillEffects.png",
                     "Assets/Art/AbyssDungeon/Effects/Skills/RogueSkillEffects.png", "Assets/Art/AbyssDungeon/Skills_Icons(32x32)/WarriorSkillIcons.png",
                     "Assets/Art/AbyssDungeon/Skills_Icons(32x32)/ArcherSkillIcons.png", "Assets/Art/AbyssDungeon/Skills_Icons(32x32)/RogueSkillIcons.png",
                     "Assets/Art/AbyssDungeon/Skills_Icons(32x32)/MageSkillIcons.png" })
        {
            bool effects = path.Contains("/Effects/");
            int cell = effects ? 64 : 32;
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            var sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToArray();
            Check(importer != null && importer.spriteImportMode == SpriteImportMode.Multiple && importer.spritePixelsPerUnit == 32 && importer.filterMode == FilterMode.Point &&
                  !importer.mipmapEnabled && importer.textureCompression == TextureImporterCompression.Uncompressed, "atlas import Point / 32 PPU / no mipmaps / uncompressed: " + path);
            // DoubleArrow는 칸 위쪽 절반(화살 1개)만 쓴다: 64x32, 위에서 두 번째 행 → Unity 아래 기준 y 160. 나머지는 cell x cell
            bool HalfArrow(Sprite s) => s.name.StartsWith("DoubleArrow_");
            Check(sprites.Length == (effects ? 16 : sprites.Length) && sprites.Length > 0 &&
                  sprites.All(s => s.rect.width == cell && s.rect.x % cell == 0 &&
                      (HalfArrow(s) ? s.rect.height == 32 && s.rect.y == 160 : s.rect.height == cell && s.rect.y % cell == 0) &&
                      s.rect.yMax <= s.texture.height && s.rect.xMax <= s.texture.width), "native frames inside their row cells: " + path);
            if (effects && path.Contains("Archer")) Check(sprites.Count(HalfArrow) == 4, "DoubleArrow uses 4 top-half 64x32 frames (one arrow per launch)");
            var texture = new Texture2D(2, 2);
            try
            {
                texture.LoadImage(System.IO.File.ReadAllBytes(path));
                Check(texture.GetPixels32().All(p => p.a == 0 || p.a == 255) && texture.GetPixel(0, 0).a == 0, "transparent background, crisp alpha: " + path);
            }
            finally { UnityEngine.Object.DestroyImmediate(texture); }
        }
        Check(AssetDatabase.FindAssets("Effects-source").Length == 0 && AssetDatabase.FindAssets("Icons-source").Length == 0 &&
              AssetDatabase.FindAssets("Effects-native").Length == 0 && AssetDatabase.FindAssets("Icons-native").Length == 0, "raw / duplicate Codex files stay outside Assets");

        // 12개 무기 스킬 연출은 서로 다른 프레임 묶음이다(색만 바꾼 복제 아님). 궁극기는 앞 두 타격이 Twin Cut, 마지막이 Shadow Execution
        Sprite[] Frames(SkillEffectView view)
        {
            if (view == null) return new Sprite[0];
            var list = new SerializedObject(view).FindProperty("frames");
            return Enumerable.Range(0, list.arraySize).Select(i => list.GetArrayElementAtIndex(i).objectReferenceValue as Sprite).ToArray();
        }
        var skills = weaponSkillPaths.Select(AssetDatabase.LoadAssetAtPath<UISkillData>).ToArray();
        var looks = skills.Select(s => string.Join(",", Frames(s.weaponSkill.swingEffect).Concat(Frames(s.weaponSkill.projectileEffect))
            .Concat(Frames(s.weaponSkill.finisherSwingEffect)).Select(f => f.name + "@" + AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(f))))).ToArray();
        Check(looks.Distinct().Count() == 11 && looks[1] == looks[2], "Push Strike reuses the thrust; other original attacks retain distinct frame sets");
        foreach (var skill in skills)
        {
            var s = skill.weaponSkill;
            var main = s.projectileEffect != null ? s.projectileEffect : s.swingEffect;
            var frames = Frames(main);
            Check(frames.Length == 4 && frames.All(f => f != null && f.texture.name.EndsWith("SkillEffects") && f.rect.width == 64), "4 native atlas frames: " + skill.skillId);
            if (skill.skillId == "archer.doubleshot") Check(frames.All(f => f.rect.height == 32) && s.hits == 2, "Double Shot: 2 launches of a single-arrow sprite");
            Check(main.GetComponent<Collider2D>() == null && main.GetComponentsInChildren<Component>().All(c => !(c is UnityEngine.UI.Graphic)), "effect has no collider / UI raycast: " + skill.skillId);
            if (s.shape == WeaponSkillShape.Around) Check(s.swingOnceAround, "one spin for an around attack: " + skill.skillId);
            if (s.projectileEffect != null)
            {
                // 이동 시간 = 거리 / 속도(예전 화살 13, 단검 11과 같다), 프레임은 날아가는 동안 반복
                var data = new SerializedObject(s.projectileEffect);
                float speed = data.FindProperty("flightSpeed").floatValue;
                Check(data.FindProperty("directedProjectile").boolValue && Mathf.Approximately(speed, skill.skillId == "rogue.blindingdust" ? 9.35f : 13f) &&
                      data.FindProperty("stopDistance").floatValue == 0 && Mathf.Abs(s.projectileEffect.transform.eulerAngles.z) < 0.01f, "projectile speed / no pre-rotation: " + skill.skillId);
                Check(Mathf.Approximately(s.projectileEffect.Duration(Vector3.zero, Vector3.right * 3), 3f / speed), "flight duration still distance / speed: " + skill.skillId);
                float fps = data.FindProperty("framesPerSecond").floatValue;
                Check(s.projectileEffect.FlightFrame(0) == 0 && s.projectileEffect.FlightFrame(1.5f / fps) == 1 && s.projectileEffect.FlightFrame(4.5f / fps) == 0,
                    "flight frames loop by elapsed time: " + skill.skillId);
            }
        }
        Check(oldArrow.FlightFrame(10f) == 0 && Mathf.Approximately(oldArrow.Duration(Vector3.zero, Vector3.right * 2), 2f / 13f), "one-frame arrow unchanged");
        var execution = skills.First(s => s.skillId == "rogue.silence").weaponSkill;
        var twin = skills.First(s => s.skillId == "rogue.twinfang").weaponSkill;
        Check(execution.swingEffect != twin.swingEffect && execution.swingEffect == execution.finisherSwingEffect && execution.finisherSwingEffect != null && !Frames(execution.finisherSwingEffect).Intersect(Frames(twin.swingEffect)).Any() &&
              new SerializedObject(execution.finisherSwingEffect).FindProperty("framesPerSecond").floatValue < new SerializedObject(twin.swingEffect).FindProperty("framesPerSecond").floatValue &&
              !new SerializedObject(execution.finisherSwingEffect).FindProperty("alignToDirection").boolValue, "ultimate: one slower non-rotating execution strike");

        // 네 직업의 스킬별 32px 아이콘과 HUD 참조를 확인한다.
        var all = AssetDatabase.FindAssets("t:UISkillData", new[] { "Assets/Data/Skills" }).Select(g => AssetDatabase.LoadAssetAtPath<UISkillData>(AssetDatabase.GUIDToAssetPath(g))).ToArray();
        Check(all.Length == 56 && all.All(s => s.icon != null) && all.Select(s => s.icon).Distinct().Count() == 56, "56 skill icons present and unique");
        foreach (var skill in all)
        {
            string iconPath = AssetDatabase.GetAssetPath(skill.icon);
            Check(iconPath == "Assets/Art/AbyssDungeon/Skills_Icons(32x32)/" + skill.skillClass + "Tree/" + System.IO.Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(skill)) + ".png" && skill.icon.rect.width == 32 && skill.icon.rect.height == 32,
                "new effect-specific native icon: " + skill.skillId);
        }

        // 편집 화면과 실행 화면 모두 같은 스킬 아이콘을 사용한다.
        var hud = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/AbyssHUD.prefab");
        int newIconNodes = 0;
        foreach (var node in hud.GetComponentsInChildren<SkillNodeView>(true))
        {
            if (node.Skill == null) continue;
            var image = new SerializedObject(node).FindProperty("icon").objectReferenceValue as UnityEngine.UI.Image;
            Check(image != null && image.sprite == node.Skill.icon, "HUD node icon matches skill icon: " + node.Skill.skillId);
            newIconNodes++;
        }
        Check(newIconNodes == 56, "56 updated HUD nodes use their configured icons");
    }

    // 실제 에셋과 프리팹 연결을 읽기만 한다
    private static void CheckProjectAssets()
    {
        var expected = new (string path, string guid, string id, WeaponSkillShape shape, int power, int hits, WeaponRequirement weapon, AttributeType primary, float scaling)[]
        {
            ("Assets/Data/Skills/Warrior/Slash.asset", "8d9a1d691b9040429ff64a6811bc3460", "warrior.slash", WeaponSkillShape.FrontArc, 120, 1, WeaponRequirement.Melee, AttributeType.STR, 1f),
            ("Assets/Data/Skills/Warrior/Strike.asset", "0e813a8298334dc48f88927bba2e7d07", "warrior.strike", WeaponSkillShape.Line, 140, 1, WeaponRequirement.Melee, AttributeType.STR, 1.2f),
            ("Assets/Data/Skills/Warrior/Cleave.asset", "071724c7ce38feb489935718a52e925f", "warrior.cleave", WeaponSkillShape.Single, 100, 1, WeaponRequirement.Melee, AttributeType.STR, 0.8f),
            ("Assets/Data/Skills/Warrior/StunningBlow.asset", "601d8f7ff7144873bbbd07068dc2d53d", "warrior.stunningblow", WeaponSkillShape.Single, 200, 1, WeaponRequirement.Melee, AttributeType.STR, 1.5f),
            ("Assets/Data/Skills/Archer/Shoot.asset", "d88f8f36d269420d9f65e2b2940e0202", "archer.shoot", WeaponSkillShape.Single, 140, 1, WeaponRequirement.Ranged, AttributeType.PER, 1.2f),
            ("Assets/Data/Skills/Archer/DoubleShot.asset", "9c84b935c28e7fd4181f51eea7fa0f27", "archer.doubleshot", WeaponSkillShape.Single, 85, 2, WeaponRequirement.Ranged, AttributeType.PER, 0.9f),
            ("Assets/Data/Skills/Archer/PiercingShot.asset", "552878f1e9a447098841c5e67148969d", "archer.piercingshot", WeaponSkillShape.Line, 110, 1, WeaponRequirement.Ranged, AttributeType.PER, 1f),
            ("Assets/Data/Skills/Archer/ScatterShot.asset", "f7b78dd5dbb2bc94cbea3590bf42425e", "archer.scattershot", WeaponSkillShape.GroundArea, 110, 1, WeaponRequirement.Ranged, AttributeType.PER, 0.9f),
            ("Assets/Data/Skills/Rogue/PoisonBlade.asset", "53cad832281844c986246a77c5b522be", "rogue.poisonblade", WeaponSkillShape.Single, 150, 1, WeaponRequirement.Melee, AttributeType.AGI, 1.3f),
            ("Assets/Data/Skills/Rogue/TwinFang.asset", "1e283aadaceb075418babb54586071de", "rogue.twinfang", WeaponSkillShape.Single, 90, 2, WeaponRequirement.Melee, AttributeType.AGI, 0.9f),
            ("Assets/Data/Skills/Rogue/BlindingDust.asset", "18aa06366c2a44e98f8e407a5e1cc543", "rogue.blindingdust", WeaponSkillShape.Single, 110, 1, WeaponRequirement.Melee, AttributeType.AGI, 1f),
            ("Assets/Data/Skills/Rogue/Silence.asset", "7e2ce0d744a44be09035df2871b679a6", "rogue.silence", WeaponSkillShape.Single, 260, 1, WeaponRequirement.Melee, AttributeType.AGI, 1.5f),
        };
        foreach (var e in expected)
        {
            var skill = AssetDatabase.LoadAssetAtPath<UISkillData>(e.path);
            Check(skill != null && AssetDatabase.AssetPathToGUID(e.path) == e.guid && skill.skillId == e.id, "asset GUID and skillId preserved: " + e.path);
            var s = skill.weaponSkill;
            Check(skill.IsActive && !skill.previewOnly && s.shape == e.shape && skill.power == e.power && s.hits == e.hits && s.requiredWeapon == e.weapon,
                "configured geometry/ratio: " + e.path);
            Check(s.primaryAttribute == e.primary && Mathf.Approximately(s.primaryPercentPerPoint, e.scaling), "primary stat and coefficient: " + e.path);
            Check(skill.skillClass.ToString() == e.path.Split('/')[3], "skill class matches folder (weapon rule): " + e.path);
            Check(s.swingEffect != null || s.projectileEffect != null, "has an effect prefab: " + e.path);
            Check(s.impactEffect != null, "has an impact prefab: " + e.path);
            Check(skill.description.IndexOf("Preview only", StringComparison.OrdinalIgnoreCase) < 0 && skill.description.IndexOf("Planned", StringComparison.OrdinalIgnoreCase) < 0,
                "old preview description removed: " + e.path);
            Check(skill.range > 0 && skill.manaCost > 0, "range and MP set: " + e.path);
            Check(Mathf.Approximately(s.finisherMultiplier, 1f) && !s.HasFinisher, "one full strike (or equal repeated hits): " + e.path);
        }
        var execution = AssetDatabase.LoadAssetAtPath<UISkillData>("Assets/Data/Skills/Rogue/Silence.asset");
        Check(execution.displayName == "Shadow Execution" && execution.description == "Deliver a single killing blow." && execution.range == 1 &&
              execution.manaCost == 16 && execution.cooldownTurns == 5 && execution.requiredLevel == 1 && execution.skillClass == SkillClass.Rogue,
              "Shadow Execution: adjacent, MP 16, cooldown 5, tree prerequisite gate");
        Check(execution.weaponSkill.hits == 1 && execution.weaponSkill.extra == WeaponSkillExtra.Execute &&
              execution.weaponSkill.exposedBonusPercent == 50 && execution.weaponSkill.lowHealthBonusPercent == 50,
              "Shadow Execution: single strike, conditional exposed / low HP bonuses");
        // ---- 발사체 그림과 아이콘 ----
        const string arrowPath = "Assets/Art/AbyssDungeon/Effects/ArrowProjectile.png";
        var arrowSprite = AssetDatabase.LoadAssetAtPath<Sprite>(arrowPath);
        var importer = (TextureImporter)AssetImporter.GetAtPath(arrowPath);
        Check(arrowSprite != null && arrowSprite.texture.width == 32 && arrowSprite.texture.height == 32, "arrow sprite is one native 32x32 sprite");
        Check(importer.spritePixelsPerUnit == 32 && importer.filterMode == FilterMode.Point && !importer.mipmapEnabled &&
              importer.textureCompression == TextureImporterCompression.Uncompressed && importer.spriteImportMode == SpriteImportMode.Single,
              "arrow import: Point, 32 PPU, no mipmaps, uncompressed");
        var arrowPixels = new Texture2D(2, 2);
        try
        {
            arrowPixels.LoadImage(System.IO.File.ReadAllBytes(arrowPath));
            var pixels = arrowPixels.GetPixels32();
            int minX = 32, minY = 32, maxX = -1, maxY = -1, partial = 0;
            for (int i = 0; i < pixels.Length; i++)
            {
                if (pixels[i].a > 0 && pixels[i].a < 255) partial++;
                if (pixels[i].a == 0) continue;
                minX = Mathf.Min(minX, i % 32); maxX = Mathf.Max(maxX, i % 32);
                minY = Mathf.Min(minY, i / 32); maxY = Mathf.Max(maxY, i / 32);
            }
            Check(pixels[0].a == 0 && partial == 0, "arrow background transparent, crisp alpha");
            Check(minX >= 3 && minY >= 3 && maxX <= 28 && maxY <= 28 && Mathf.Max(maxX - minX, maxY - minY) >= 22, "arrow fills about 26x26, centered in 32x32");
            Check(maxX > minX && maxY > minY, "arrow drawn diagonally");
        }
        finally { UnityEngine.Object.DestroyImmediate(arrowPixels); }
        Check(AssetDatabase.FindAssets("ArrowProjectile-source").Length == 0, "no duplicate source bitmap in Assets");

        Sprite WeaponIcon(string name) => AssetDatabase.LoadAllAssetsAtPath("Assets/Art/AbyssDungeon/Items/Weapons/SelectedWeapons.png").OfType<Sprite>().First(s => s.name == name);
        SpriteRenderer ProjectileRenderer(string guid, out GameObject prefab)
        {
            prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
            return new SerializedObject(prefab.GetComponent<SkillEffectView>()).FindProperty("visual").objectReferenceValue as SpriteRenderer;
        }
        var arrowRenderer = ProjectileRenderer("c253e113bd4ef7e4ab2a2b0443a76031", out var arrowPrefab);
        var arrowFrames = new SerializedObject(arrowPrefab.GetComponent<SkillEffectView>()).FindProperty("frames");
        Check(arrowRenderer.sprite == arrowSprite && arrowFrames.arraySize == 1 && arrowFrames.GetArrayElementAtIndex(0).objectReferenceValue == arrowSprite,
            "ArrowProjectile prefab (same GUID) uses the new arrow sprite, spear placeholder gone");
        Check(Mathf.Abs(Mathf.DeltaAngle(arrowRenderer.transform.localEulerAngles.z, -45)) < 0.01f, "arrow visual angle -45");
        var daggerRenderer = ProjectileRenderer("f8689815ebb12d14ba4046b21d0f5842", out _);
        Check(daggerRenderer.sprite == WeaponIcon("Daggers_Bronze"), "DaggerProjectile prefab (same GUID) uses Daggers_Bronze");
        // 예전 화살·단검 프리팹은 기본 공격 등에서 그대로 쓰고, 스킬은 새 연출 프리팹을 쓴다
        Check(arrowPrefab != null && daggerRenderer != null, "old arrow / dagger prefabs kept");
        CheckSkillArt(expected.Select(e => e.path).ToArray(), arrowPrefab.GetComponent<SkillEffectView>());
        CheckWarriorIcons();

        var archerRanges =expected.Where(e => e.path.Contains("/Archer/")).Select(e => AssetDatabase.LoadAssetAtPath<UISkillData>(e.path).range);
        Check(archerRanges.All(range => range == 4), "archer skills range 4");
        Check(AssetDatabase.LoadAssetAtPath<UISkillData>("Assets/Data/Skills/Archer/ScatterShot.asset").areaRadius == 1, "arrow rain radius 1 (3x3)");
        foreach (string passive in new[] { "Warrior/IronSkin", "Warrior/BattleTraining", "Archer/KeenEye", "Archer/CriticalAim", "Rogue/SwiftStep", "Rogue/ExploitWeakness" })
        {
            var skill = AssetDatabase.LoadAssetAtPath<UISkillData>("Assets/Data/Skills/" + passive + ".asset");
            Check(skill != null && !skill.IsActive && !skill.IsWeaponSkill, "passive untouched: " + passive);
        }

        var hud = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/AbyssHUD.prefab");
        var preview = hud.GetComponentInChildren<SkillPreview>(true);
        var controller = preview.GetComponent<WeaponSkillController>();
        var controllerData = new SerializedObject(controller);
        Check(controller != null && new SerializedObject(preview).FindProperty("weaponController").objectReferenceValue == controller, "HUD SkillPreview → WeaponSkillController");
        Check(controllerData.FindProperty("hud").objectReferenceValue != null && controllerData.FindProperty("inputBlocker").objectReferenceValue != null, "controller HUD / input blocker linked");
        Check(new SerializedObject(preview).FindProperty("frostController").objectReferenceValue != null &&
              new SerializedObject(preview).FindProperty("fireballController").objectReferenceValue != null, "fireball / frost links preserved");

        var player = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Player/Player.prefab");
        var bow = AssetDatabase.LoadAssetAtPath<ItemData>("Assets/GameData/Items/Weapons/Bow_Bronze.asset");
        Check(bow != null && bow.equipment != null && bow.equipment.attackType == AttackType.Ranged && bow.icon != null && bow.icon.name == "BowsAndArrows_Bronze", "bow item and icon");
        var returns = new SerializedObject(player.GetComponent<InventoryActions>()).FindProperty("equipmentItems");
        var starter = new SerializedObject(player.GetComponent<InventoryTestItems>()).FindProperty("items");
        int bowReturns = 0, bowStarters = 0;
        for (int i = 0; i < returns.arraySize; i++) if (returns.GetArrayElementAtIndex(i).objectReferenceValue == bow) bowReturns++;
        for (int i = 0; i < starter.arraySize; i++) if (starter.GetArrayElementAtIndex(i).FindPropertyRelative("item").objectReferenceValue == bow) bowStarters++;
        Check(bowReturns == 1 && bowStarters <= 1, "bow return mapping is unique; starter loadout remains designer-controlled");
        Check(returns.arraySize >= 9, "equipment return mappings retained");
        var startingSkills = new SerializedObject(player.GetComponent<PlayerSkills>()).FindProperty("startingSkills");
        // 시작 스킬 없이 선행 순서대로 배운다. 테스트용 Skill Point 100, 레벨 조건은 그대로(시작 레벨 1).
        Check(startingSkills.arraySize == 0, "no starting skills: learn in prerequisite order");
        var progression = new SerializedObject(player.GetComponent<PlayerProgression>());
        Check(progression.FindProperty("skillPoints").intValue >= 0 && progression.FindProperty("level").intValue >= 1,
            "designer-configured progression has valid points and level");
    }
}

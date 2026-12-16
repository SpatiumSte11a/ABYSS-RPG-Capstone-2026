using System;
using System.Linq;
using System.Reflection;
using Abyss.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

public static class WarriorBranchChecks
{
    private static int checks;
    private static readonly BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
    private static void Check(bool value, string message) { checks++; if (!value) throw new Exception("Warrior branch: " + message); }
    private static UISkillData Load(string id) => AssetDatabase.LoadAssetAtPath<UISkillData>("Assets/Data/Skills/Warrior/" + id + ".asset");
    private static void Link(UnityEngine.Object target, string name, UnityEngine.Object value)
    {
        var so = new SerializedObject(target); so.FindProperty(name).objectReferenceValue = value; so.ApplyModifiedPropertiesWithoutUndo();
    }
    private static void Complete(System.Collections.IEnumerator routine)
    {
        while (routine.MoveNext())
            if (routine.Current is System.Collections.IEnumerator nested) Complete(nested);
    }
    [MenuItem("Abyss UI/Validate Warrior Attack Utility Branches")]
    public static void Run()
    {
        if (EditorApplication.isPlaying) throw new Exception("Exit Play Mode first.");
        checks = 0;
        var scene = EditorSceneManager.NewPreviewScene();
        var root = new GameObject("Warrior branch tests"); root.SetActive(false);
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
        var tile = ScriptableObject.CreateInstance<Tile>();
        UISkillData wall = null;
        try
        {
            var grid = root.AddComponent<Grid>();
            var fg = new GameObject("floor"); fg.transform.SetParent(root.transform); var floor = fg.AddComponent<Tilemap>();
            var wg = new GameObject("walls"); wg.transform.SetParent(root.transform); var walls = wg.AddComponent<Tilemap>();
            for (int x = -5; x <= 5; x++) for (int y = -5; y <= 5; y++) floor.SetTile(new Vector3Int(x, y), tile);
            var go = new GameObject("Player"); go.transform.SetParent(root.transform);
            var stats = go.AddComponent<UnitStats>(); typeof(UnitStats).GetMethod("Awake", Hidden).Invoke(stats, null);
            var player = go.AddComponent<PlayerController>(); player.Initialize(grid, null, walls, floor); player.PlaceAtCell(Vector3Int.zero);
            var owner = go.AddComponent<PlayerSkills>(); Link(owner, "player", player); Link(owner, "stats", stats);
            var enemyObject = new GameObject("Push target"); enemyObject.transform.SetParent(root.transform);
            var enemyStats = enemyObject.AddComponent<UnitStats>(); typeof(UnitStats).GetMethod("Awake", Hidden).Invoke(enemyStats, null);
            var enemy = enemyObject.AddComponent<EnemyController>(); enemy.Initialize(grid, walls, floor, player); enemy.PlaceAtCell(Vector3Int.right);
            var push = enemy.PushAway(Vector3Int.zero); while (push.MoveNext()) { }
            Check(enemy.CurrentCell == Vector3Int.right * 2, "successful shield push changes the enemy's actual grid cell by one");
            walls.SetTile(Vector3Int.right * 3, tile);
            push = enemy.PushAway(Vector3Int.zero); while (push.MoveNext()) { }
            Check(enemy.CurrentCell == Vector3Int.right * 2, "a wall blocks knockback without pushing through it");
            walls.ClearAllTiles();
            StunnedStatus.Apply(enemyStats, 3);
            Check(enemy.GetComponent<StunnedStatus>().TurnsLeft == 3, "a blocked push can still stun its target");
            EnemyController.AllEnemies.Add(enemy);
            enemy.PlaceAtCell(Vector3Int.right * 3);
            var charge = Load("HoldingGround");
            Check(charge.range == 3 && charge.weaponSkill.moveSteps == 3, "charge has three-cell reach and movement");
            Check(SkillMovement.TryPlanShieldCharge(player, Vector3Int.up * 3, 3, out var emptyPath) && emptyPath.Count == 3, "empty destination allows all three steps");
            Check(SkillMovement.TryPlanShieldCharge(player, Vector3Int.right * 3, 3, out var attackPath) && attackPath.SequenceEqual(new[] {Vector3Int.right, Vector3Int.right * 2}), "enemy three cells away stops approach before occupied cell");
            Check(WeaponSkillArea.CanSelect(charge, player, Vector3Int.right * 3, null), "charge can select a distant enemy");
            Check(WeaponSkillArea.CanSelect(charge, player, Vector3Int.up * 3, null), "charge can select an empty destination");
            Check(!WeaponSkillArea.CanSelect(charge, player, Vector3Int.right * 4, null), "charge cannot exceed three steps");
            Check(!WeaponSkillArea.InReach(charge, player, new Vector3Int(1, 1), null), "charge preview rejects diagonal paths");
            walls.SetTile(Vector3Int.right * 2, tile);
            Check(!SkillMovement.TryPlanShieldCharge(player, Vector3Int.right * 3, 3, out _) && !WeaponSkillArea.CanSelect(charge, player, Vector3Int.right * 3, null), "wall blocks charge planning and selection");
            walls.ClearAllTiles();
            enemy.PlaceAtCell(Vector3Int.right);
            Check(!SkillMovement.TryPlanShieldCharge(player, Vector3Int.right * 3, 3, out _), "charge cannot pass through an intervening enemy");
            Check(SkillMovement.TryPlanShieldCharge(player, Vector3Int.right, 3, out var adjacentPath) && adjacentPath.Count == 0, "adjacent charge attacks before follow-through");
            enemy.PlaceAtCell(Vector3Int.right * 3);
            SkillMovement.TryPlanShieldCharge(player, Vector3Int.right * 3, 3, out var approach);
            Complete(WarriorSkillVfx.ChargeApproach(charge.weaponSkill, owner, approach));
            Check(player.CurrentCell == Vector3Int.right * 2, "real approach coroutine moves two cells before the enemy");
            Complete(enemy.PushAway(player.CurrentCell));
            Complete(player.SkillCharge(new[] { Vector3Int.right * 3 }));
            Check(player.CurrentCell == Vector3Int.right * 3 && enemy.CurrentCell == Vector3Int.right * 4, "charge and knockback finish at three and four cells respectively");
            Check(player.transform.position == grid.GetCellCenterWorld(player.CurrentCell), "charge logical and rendered player locations agree");
            player.PlaceAtCell(Vector3Int.zero);
            Complete(WarriorSkillVfx.ChargeApproach(charge.weaponSkill, owner, emptyPath));
            Check(player.CurrentCell == Vector3Int.up * 3, "empty-target charge actually moves all three cells");
            player.PlaceAtCell(Vector3Int.zero);
            Check(PlayerController.ChargeDuration(3) < .2f && PlayerController.ChargeDuration(3) > PlayerController.ChargeDuration(1), "three-cell charge is one short burst, not three walk cycles");
            Check(PlayerController.ChargeProgress(.25f) < .25f && PlayerController.ChargeProgress(.75f) < .75f && PlayerController.ChargeProgress(1) == 1, "charge accelerates continuously and reaches its destination");
            player.PlaceAtCell(Vector3Int.zero);
            walls.SetTile(Vector3Int.up * 2, tile);
            Complete(player.SkillCharge(emptyPath));
            Check(player.CurrentCell == Vector3Int.up, "charge rechecks walls and stops before a newly blocked cell");
            walls.ClearAllTiles(); player.PlaceAtCell(Vector3Int.zero);
            enemy.PlaceAtCell(Vector3Int.up * 2);
            Complete(player.SkillCharge(emptyPath));
            Check(player.CurrentCell == Vector3Int.up, "charge rechecks units and cannot pass through an occupied cell");
            player.PlaceAtCell(Vector3Int.zero);
            Complete(player.SkillCharge(new[] {new Vector3Int(1,1)}));
            Check(player.CurrentCell == Vector3Int.zero && !player.IsActing, "invalid diagonal route does not move or leave the player busy");
            EnemyController.AllEnemies.Remove(enemy);
            Complete(player.SkillCharge(new[] {Vector3Int.up,Vector3Int.up*2,Vector3Int.up*3,Vector3Int.up*4}));
            Check(player.CurrentCell == Vector3Int.up * 3 && !player.IsActing, "charge caps movement at three and restores action state");
            player.PlaceAtCell(Vector3Int.zero);
            enemy.PlaceAtCell(Vector3Int.right * 2);
            foreach (string effectPath in new[] {
                "Assets/Prefabs/Effects/Skills/Weapon/WarriorHeavySlashSwingPolishedFX.prefab",
                "Assets/Prefabs/Effects/Skills/Weapon/WarriorSkyCleaveArcClaudeFX.prefab" })
            {
                var effect = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<SkillEffectView>(effectPath));
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(effect.gameObject, scene);
                try
                {
                    Check(effect.KeepsOverheadArc || effect.HasDirectionalSwing, "overhead orientation enabled: " + effectPath);
                    foreach (Vector3 direction in new[] {Vector3.right, Vector3.left, new Vector3(-1,1), new Vector3(-1,-1), new Vector3(1,1), new Vector3(1,-1)})
                    {
                        effect.OrientSwing(direction);
                        var renderer = effect.GetComponentInChildren<SpriteRenderer>();
                        Check(effect.transform.up.y > 0 && !renderer.flipY && renderer.flipX == (!effect.HasDirectionalSwing && direction.x < 0), "overhead arc remains above when facing " + direction);
                    }
                    if (effect.HasDirectionalSwing)
                    {
                        foreach (var pair in new[] { (Vector3.right, "Right"), (Vector3.left, "Left"), (Vector3.up, "Up"), (Vector3.down, "Down") })
                        {
                            effect.OrientSwing(pair.Item1);
                            Check(effect.SwingFrame(8).name == "WarriorHeavy" + pair.Item2 + "_08", "independent frame sheet selected for " + pair.Item2);
                            Check(Quaternion.Angle(effect.transform.rotation, Quaternion.identity) < .01f, "painted projection is not rotated: " + pair.Item2);
                        }
                        Check(Mathf.Abs(effect.Duration(Vector3.zero, Vector3.right) - 12f / 33f) < .001f, "heavy swing timing unchanged");
                    }
                }
                finally { UnityEngine.Object.DestroyImmediate(effect.gameObject); }
            }
            var spin = Load("Strike"); var cleave = Load("ShatteringOpening"); var execute = Load("Earthsplitter");
            var around = WeaponSkillArea.AffectedCells(spin, player, Vector3Int.right, null);
            Check(around.Count == 8 && !around.Contains(Vector3Int.zero), "spin hits eight neighbors, never self");
            var line = WeaponSkillArea.AffectedCells(cleave, player, Vector3Int.right, null);
            Check(line.SequenceEqual(new[] {Vector3Int.right, Vector3Int.right * 2}), "cleave hits exactly two forward cells");
            foreach (var cardinal in new[] {Vector3Int.right, Vector3Int.left, Vector3Int.up, Vector3Int.down})
            {
                var cross = WeaponSkillArea.AffectedCells(execute, player, cardinal, null);
                var expected = new[] {cardinal, cardinal * 2, cardinal + new Vector3Int(-cardinal.y, cardinal.x), cardinal - new Vector3Int(-cardinal.y, cardinal.x)};
                Check(cross.Count == 4 && expected.All(cross.Contains) && !cross.Contains(Vector3Int.zero), "four-cell selected cross excludes caster: " + cardinal);
                Check(WeaponSkillArea.CanSelect(execute, player, cardinal, null) && WeaponSkillArea.InReach(execute, player, cardinal, null), "cardinal adjacent execution selection and preview agree");
            }
            foreach (var invalid in new[] {Vector3Int.zero, Vector3Int.right * 2, new Vector3Int(1,1), new Vector3Int(-1,-1)})
                Check(!WeaponSkillArea.CanSelect(execute, player, invalid, null) && WeaponSkillArea.AffectedCells(execute, player, invalid, null).Count == 0, "execution rejects self, diagonal and distant centers");
            Check(execute.range == 1, "execution selects adjacent cardinal centers only");
            walls.SetTile(new Vector3Int(1,1), tile);
            Check(WeaponSkillArea.AffectedCells(execute, player, Vector3Int.right, null).Count == 3, "wall on an arm is excluded from cross damage");
            walls.ClearAllTiles();
            Check(WeaponSkillArea.AffectedCells(execute, player, Vector3Int.right, cell => cell != new Vector3Int(1,-1)).Count == 3, "hidden arm is excluded from cross damage");
            walls.SetTile(Vector3Int.right, tile);
            Check(WeaponSkillArea.AffectedCells(cleave, player, Vector3Int.right * 2, null).Count == 0, "cleave stops at a wall");
            Check(WeaponSkillArea.AffectedCells(execute, player, Vector3Int.right, null).Count == 0, "execution cannot pass through a wall");
            walls.ClearAllTiles();
            var stun = go.AddComponent<StunnedStatus>();
            StunnedStatus.Apply(stats, 3);
            Check(stun.ConsumeTurn() && stun.ConsumeTurn() && stun.ConsumeTurn() && !stun.ConsumeTurn(), "three turns of stun are exactly three skipped actions");
            StunnedStatus.Apply(stats, 1); StunnedStatus.Apply(stats, 3);
            Check(stun.TurnsLeft == 3, "stun refreshes rather than stacks");
            Check(Load("Cleave").weaponSkill.stunTurns == 1 && Load("HoldingGround").weaponSkill.stunTurns == 3, "bash and charge have distinct stun durations");
            int hp = stats.MaxHealth;
            WarriorBuffStatus.Apply(owner, Load("GuardingSlash"));
            Check(stats.MaxHealth == Mathf.RoundToInt(hp * 1.3f) && stats.CurrentHealth == stats.MaxHealth, "adrenaline increases max and current HP by 30 percent");
            var buff = go.GetComponent<WarriorBuffStatus>();
            foreach (var skill in new[] { Load("Slash"), AssetDatabase.LoadAssetAtPath<UISkillData>("Assets/Data/Skills/Mage/Burn.asset"), AssetDatabase.LoadAssetAtPath<UISkillData>("Assets/Data/Skills/Archer/Shoot.asset") })
                Check(owner.ManaCost(skill) == 0, "adrenaline waives all classes' skill MP");
            var tick = typeof(WarriorBuffStatus).GetMethod("CountDown", Hidden);
            tick.Invoke(buff, null); Check(buff.AdrenalineTurns == 5, "casting turn does not consume duration");
            for (int i = 0; i < 4; i++) tick.Invoke(buff, null);
            Check(buff.AdrenalineTurns == 1 && owner.ManaCost(spin) == 0, "free MP lasts through the fifth action");
            stats.ApplyCalculatedDamage(stats.CurrentHealth - 1);
            tick.Invoke(buff, null);
            Check(stats.MaxHealth == hp && stats.CurrentHealth == 1 && !stats.IsDead && owner.ManaCost(spin) == spin.manaCost, "expiry restores HP cap and costs without killing a low-HP player");
            stats.Heal(hp);
            wall = UnityEngine.Object.Instantiate(Load("SteelWhirlwind")); wall.weaponSkill.warriorShield = null;
            WarriorBuffStatus.Apply(owner, wall); tick.Invoke(buff, null);
            Check(WarriorBuffStatus.HoldsInPlace(player) && player.GetMovementPreview(Vector3Int.right).Count == 0, "iron wall blocks walking preview");
            int before = stats.CurrentHealth; stats.ApplyCalculatedDamage(20);
            Check(stats.CurrentHealth == before - 10, "iron wall reduces actual damage by 50 percent");
            for (int i = 0; i < 3; i++) tick.Invoke(buff, null);
            Check(!WarriorBuffStatus.HoldsInPlace(player) && WarriorBuffStatus.ReduceDamage(stats, 20) == 20, "wall expires after three actions");
            var hud = PrefabUtility.LoadPrefabContents("Assets/Prefabs/AbyssHUD.prefab");
            try
            {
                var window = hud.GetComponentInChildren<SkillTreeWindow>(true); var data = new SerializedObject(window); var nodes = data.FindProperty("nodes");
                var active = Enumerable.Range(0, nodes.arraySize).Select(i => nodes.GetArrayElementAtIndex(i).objectReferenceValue as SkillNodeView).ToArray();
                Check(active.Count(n => n.Skill.skillClass == SkillClass.Warrior) == 14, "fourteen warrior nodes include Bloodthirst and retain basic upgrades and passives");
                foreach (var c in new[] {SkillClass.Mage, SkillClass.Archer, SkillClass.Rogue}) Check(active.Count(n => n.Skill.skillClass == c) == 14, "other class retains fourteen nodes");
                Check(Load("Slash").displayName == "Slash" && Load("Slash").weaponSkill.warriorAction == WarriorSkillAction.None, "original basic skill restored");
                Check(Load("HeavySlash").replaces == Load("Slash") && Load("QuickSlash").replaces == Load("Slash"), "original basic upgrades and exclusion remain");
                Check(!Load("IronSkin").IsActive && !Load("BattleTraining").IsActive, "central skills remain passive");
                Check(active.Count(n => n.Skill.skillClass == SkillClass.Warrior && !n.Skill.IsActive) == 2, "both central passive nodes visible");
                foreach (string[] branch in new[] {WarriorBranchSetup.Left, WarriorBranchSetup.Right})
                    for (int i = 0; i < branch.Length; i++)
                    {
                        var skill = Load(branch[i]);
                        Check(skill.IsActive && skill.replaces == null && (i == 0 ? skill.prerequisites.SequenceEqual(new[] {Load("Slash")}) : skill.prerequisites.Contains(Load(branch[i == 3 ? 1 : i-1]))), "independent V branches: " + branch[i]);
                    }
            }
            finally { PrefabUtility.UnloadPrefabContents(hud); }
            Debug.Log("WARRIOR_BRANCH_CHECKS_PASS: " + checks + " assertions, no source scene saved.");
        }
        finally
        {
            if (wall != null) UnityEngine.Object.DestroyImmediate(wall);
            foreach (var enemy in root.GetComponentsInChildren<EnemyController>(true)) EnemyController.AllEnemies.Remove(enemy);
            UnityEngine.Object.DestroyImmediate(root); UnityEngine.Object.DestroyImmediate(tile); EditorSceneManager.ClosePreviewScene(scene);
        }
    }
}

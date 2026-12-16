using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using Abyss.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;
using UnityEngine.UI;

public static class RogueBranchChecks
{
    private const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic;
    private static UISkillData Load(string name)=>AssetDatabase.LoadAssetAtPath<UISkillData>("Assets/Data/Skills/Rogue/"+name+".asset");
    private static void Finish(IEnumerator action){while(action.MoveNext())if(action.Current is IEnumerator child)Finish(child);}
    private static void Link(UnityEngine.Object obj,string field,UnityEngine.Object value){var data=new SerializedObject(obj);data.FindProperty(field).objectReferenceValue=value;data.ApplyModifiedPropertiesWithoutUndo();}
    public static void Run()
    {
        if (EditorApplication.isPlaying) throw new Exception("Stop Play Mode first.");
        int count = 0; void Check(bool value, string why) { count++; if (!value) throw new Exception("Rogue branch: " + why); }
        var scene = EditorSceneManager.NewPreviewScene(); var root = new GameObject("Rogue branch checks"); root.SetActive(false); UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
        var tile = ScriptableObject.CreateInstance<Tile>(); var dagger = ScriptableObject.CreateInstance<EquipmentItemData>();
        var prior = EnemyController.AllEnemies.ToArray(); var random = UnityEngine.Random.state;
        try
        {
            EnemyController.AllEnemies.Clear(); var grid = root.AddComponent<Grid>();
            Tilemap Map(string name) { var go = new GameObject(name); go.transform.SetParent(root.transform); return go.AddComponent<Tilemap>(); }
            var floor = Map("Floor"); var walls = Map("Walls"); for (int x = -6; x <= 6; x++) for (int y = -6; y <= 6; y++) floor.SetTile(new Vector3Int(x, y), tile);
            var p = new GameObject("Player"); p.transform.SetParent(root.transform); var stats = p.AddComponent<UnitStats>(); typeof(UnitStats).GetMethod("Awake", Hidden).Invoke(stats, null);
            var player = p.AddComponent<PlayerController>(); player.Initialize(grid, null, walls, floor); player.PlaceAtCell(Vector3Int.zero);
            var owner = p.AddComponent<PlayerSkills>(); Link(owner, "player", player); Link(owner, "stats", stats);
            var equipment = p.AddComponent<EquipmentManager>(); dagger.slot = EquipmentSlot.Weapon; dagger.attackType = AttackType.Melee; dagger.weaponFamily = WeaponFamily.Dagger; dagger.baseDamage = 20; dagger.attackRange = 1; equipment.Equip(dagger);
            EnemyController Enemy(string name, Vector3Int cell)
            {
                var go = new GameObject(name); go.transform.SetParent(root.transform); var unit = go.AddComponent<UnitStats>(); typeof(UnitStats).GetMethod("Awake", Hidden).Invoke(unit, null);
                var enemy = go.AddComponent<EnemyController>(); enemy.Initialize(grid, walls, floor, player); enemy.PlaceAtCell(cell); EnemyController.AllEnemies.Add(enemy); return enemy;
            }
            var enemy = Enemy("Target", Vector3Int.right * 3); var target = enemy.GetComponent<UnitStats>();
            var pair = Load("TwinFang"); var vital = Load("Ambush"); var flurry = Load("RetreatingSlash"); var assassinate = Load("Silence");
            var approach = Load("PoisonCoating"); var smoke = Load("BlindingDust"); var evade = Load("DisruptingStrike"); var swap = Load("VenomStrike");
            Check(pair.weaponSkill.hits == 2 && flurry.weaponSkill.hits == 5, "two-hit and five-hit single-target attacks differ");
            Check(vital.weaponSkill.armorIgnorePercent == 0 && vital.weaponSkill.guaranteedCritical && !vital.weaponSkill.guaranteedHit && !pair.weaponSkill.guaranteedCritical, "vital stab guarantees critical only on a landed hit, with normal armor");
            var defense = new SerializedObject(target); Check(defense.FindProperty("defense") != null, "defense fixture field"); defense.FindProperty("defense").intValue = 100; defense.ApplyModifiedPropertiesWithoutUndo();
            int comparisons = 0;
            for (int i = 0; i < 50; i++)
            {
                UnityEngine.Random.InitState(i); var normal = CombatSystem.ResolveAttack(stats, target, 1, 0, 0);
                UnityEngine.Random.InitState(i); var pierce = CombatSystem.ResolveAttack(stats, target, 1, 0, 100);
                Check(normal.hit == pierce.hit && normal.dodged == pierce.dodged && normal.blocked == pierce.blocked, "armor bypass preserves hit, dodge and block rolls");
                if (normal.hit) { comparisons++; Check(pierce.damage >= normal.damage * 1.8f, "armor bypass removes physical defense"); }
            }
            Check(comparisons > 20, "armor test includes successful attacks");
            Check(Mathf.Approximately(SkillHitEffects.TargetScale(assassinate, target), 1.3f), "isolated target receives one bonus");
            var neighbour = Enemy("Neighbour", enemy.CurrentCell + Vector3Int.up);
            Check(Mathf.Approximately(SkillHitEffects.TargetScale(assassinate, target), 1), "healthy target beside another enemy has no bonus");
            typeof(UnitStats).GetProperty("CurrentHealth").SetValue(target, Mathf.Max(1, target.MaxHealth / 5));
            Check(Mathf.Approximately(SkillHitEffects.TargetScale(assassinate, target), 1.3f), "low HP qualifies despite neighbour");
            neighbour.PlaceAtCell(new Vector3Int(6, 6)); Check(Mathf.Approximately(SkillHitEffects.TargetScale(assassinate, target), 1.3f), "low HP plus isolation does not double bonus");
            Check(new[] { smoke, evade, swap }.All(s => !s.weaponSkill.DealsDamage) && approach.weaponSkill.DealsDamage && approach.power == 110 && approach.weaponSkill.hits == 1, "approach deals one 110% hit; other utilities deal no direct damage");
            Check(WeaponSkillArea.CanSelect(approach, player, enemy.CurrentCell, null), "shadow approach accepts reachable enemy");
            Check(SkillMovement.TryRoguePath(approach, player, enemy.CurrentCell, out var path) && path.Count <= 3, "approach has bounded cardinal route");
            Finish(player.SkillDashPath(path)); Check(EnemyController.GridDistance(player.CurrentCell, enemy.CurrentCell) == 1 && !player.IsActing, "approach lands beside target without residual busy state");
            Check(WeaponSkillArea.CanSelect(approach, player, enemy.CurrentCell, null), "already adjacent approach remains usable"); player.PlaceAtCell(Vector3Int.zero);
            Check(!WeaponSkillArea.CanSelect(evade, player, Vector3Int.zero, null) && !WeaponSkillArea.CanSelect(evade, player, enemy.CurrentCell, null), "evasive step rejects self and occupied tile");
            Check(SkillMovement.TryRoguePath(evade, player, new Vector3Int(1, 1), out path) && path.Count == 2, "two-step bent route accepted");
            Finish(player.SkillDashPath(path)); Check(player.CurrentCell == new Vector3Int(1, 1) && player.transform.position == grid.GetCellCenterWorld(player.CurrentCell), "bent dash follows grid and lands precisely"); player.PlaceAtCell(Vector3Int.zero);
            walls.SetTile(Vector3Int.right, tile); Check(!SkillMovement.TryRoguePath(evade, player, Vector3Int.right * 2, out _), "wall detour exceeds two steps"); walls.ClearAllTiles();
            enemy.PlaceAtCell(Vector3Int.right); Check(SkillMovement.CanShadowSwap(player, enemy), "adjacent enemy can swap");
            int hp = target.CurrentHealth; Check(SkillMovement.Swap(player, enemy) && player.CurrentCell == Vector3Int.right && enemy.CurrentCell == Vector3Int.zero, "both positions swap atomically");
            Check(EnemyController.GetEnemyAtCell(Vector3Int.zero) == enemy && EnemyController.GetEnemyAtCell(Vector3Int.right) == null && target.CurrentHealth == hp, "swap updates enemy occupancy without damage");
            Check(player.transform.position == grid.GetCellCenterWorld(player.CurrentCell) && enemy.transform.position == grid.GetCellCenterWorld(enemy.CurrentCell), "both transforms match swapped cells");
            typeof(EnemyController).GetField("knockbackImmune", Hidden).SetValue(enemy, true); Check(!SkillMovement.Swap(player, enemy), "immovable boss rejected"); typeof(EnemyController).GetField("knockbackImmune", Hidden).SetValue(enemy, false);
            enemy.PlaceAtCell(Vector3Int.right * 4); Check(!SkillMovement.Swap(player, enemy), "three-tile swap rejected");
            enemy.PlaceAtCell(Vector3Int.right * 3); Check(swap.range == 2 && WeaponSkillArea.CanSelect(swap, player, enemy.CurrentCell, null), "two-tile swap accepted by target preview");
            walls.SetTile(Vector3Int.right * 2, tile); Check(!SkillMovement.CanShadowSwap(player, enemy), "two-tile swap cannot pass walls"); walls.ClearAllTiles();
            Check(SkillMovement.Swap(player, enemy) && player.CurrentCell == Vector3Int.right * 3 && enemy.CurrentCell == Vector3Int.right, "two-tile swap updates both cells");
            RogueEvasionStatus.Apply(stats, 20, 2, evade.weaponSkill.buffFrames); var buff = p.GetComponent<RogueEvasionStatus>();
            // Preview fixture is inactive; activate only the status component's owner for the bonus check.
            Check(buff.TurnsLeft == 2 && buff.DodgePercent == 20, "evasion duration and percent configured");
            buff.Tick(); Check(buff.TurnsLeft == 2, "casting action does not consume evasion duration"); buff.Tick(); Check(buff.TurnsLeft == 1, "next action decrements once");
            RogueEvasionStatus.Apply(stats, 20, 2); Check(buff.TurnsLeft == 2 && buff.DodgePercent == 20, "refresh does not stack dodge"); buff.Tick(); buff.Tick(); buff.Tick(); Check(buff.TurnsLeft == 0 && buff.DodgePercent == 0, "expiry removes dodge bonus");
            var activeObject = new GameObject("Live evasion fixture"); UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(activeObject, scene);
            try
            {
                var activeStats = activeObject.AddComponent<UnitStats>(); typeof(UnitStats).GetMethod("Awake", Hidden).Invoke(activeStats, null);
                var effects = activeObject.AddComponent<SkillCombatEffects>(); RogueEvasionStatus.Apply(activeStats, 100, 2);
                Check(RogueEvasionStatus.Bonus(activeStats) == 100, "active status exposes actual dodge bonus");
                int directDodges = 0, resolverDodges = 0;
                UnityEngine.Random.InitState(718);
                for (int i = 0; i < 500; i++)
                {
                    if (effects.RollDirectHitDodge()) directDodges++;
                    var result = CombatSystem.ResolveAttack(target, activeStats, 1, 20);
                    if (result.dodged) resolverDodges++;
                }
                Check(directDodges > 300 && directDodges < 400, "direct-hit evasion is capped at 70 percent");
                Check(resolverDodges > 300 && resolverDodges < 400, "combat resolver applies the same evasion cap");
                Check(CombatSystem.ResolveAttack(target, activeStats, 1, guaranteedHit: true).hit, "guaranteed hit still bypasses evasion");
                var liveBuff = activeObject.GetComponent<RogueEvasionStatus>(); liveBuff.Tick(); liveBuff.Tick(); liveBuff.Tick(); Check(RogueEvasionStatus.Bonus(activeStats) == 0, "expired status removes actual bonus");
                RogueEvasionStatus.Apply(activeStats, 20, 2); var displayGo = new GameObject("Evasion display", typeof(RectTransform)); UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(displayGo, scene);
                try
                {
                    var view = displayGo.AddComponent<PlayerBuffDisplay>(); var testRow = new GameObject("row", typeof(RectTransform)); testRow.transform.SetParent(displayGo.transform); var text = testRow.AddComponent<Text>(); Link(view, "evasionRow", testRow); Link(view, "evasionText", text);
                    view.Refresh(activeStats); Check(view.ShownEvasionTurns == 2 && testRow.activeSelf && text.text.Contains("DODGE +20%"), "HUD shows real buff turns and benefit");
                    liveBuff.Tick(); liveBuff.Tick(); view.Refresh(activeStats); Check(view.ShownEvasionTurns == 1 && text.text.Contains("1T"), "HUD updates even when adrenaline unchanged");
                    view.Refresh(null); Check(!testRow.activeSelf && text.text == "", "map unbind hides stale evasion status");
                }
                finally { UnityEngine.Object.DestroyImmediate(displayGo); }
            }
            finally { UnityEngine.Object.DestroyImmediate(activeObject); }
            var smokeCells = SmokeScreen.CreateArea(grid, new Vector3Int(-3, -3), smoke.weaponSkill.smokeTurns, smoke.weaponSkill.smokeFrames, floor, walls, smoke.weaponSkill.smokeAccuracyPenalty);
            Check(smokeCells.Count == 9 && smoke.weaponSkill.smokeAccuracyPenalty == 30, "rogue smoke uses shared 3x3 area"); foreach (var patch in smokeCells) { patch.Tick(); patch.Tick(); }
            Check(Load("DeepCut").replaces == Load("PoisonBlade") && Load("QuickCut").replaces == Load("PoisonBlade"), "base upgrades retained");
            Check(!Load("SwiftStep").IsActive && !Load("ExploitWeakness").IsActive && Load("EmergencyEvasion").effect == SkillEffect.Evasion, "central skills retained");
            var hud = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/AbyssHUD.prefab"); var display = hud.GetComponentInChildren<PlayerBuffDisplay>(true); var fields = new SerializedObject(display);
            var row = fields.FindProperty("evasionRow").objectReferenceValue as GameObject; Check(row != null && !row.activeSelf && row.GetComponentsInChildren<Graphic>(true).All(g => !g.raycastTarget), "evasion HUD starts hidden and never blocks clicks");
            foreach (var skill in new[] { pair, vital, flurry, assassinate, approach, smoke, evade, swap }) Check(skill.icon != null && skill.icon.texture.width == 32 && skill.icon.texture.filterMode == FilterMode.Point, "new pixel icon imported: " + skill.name);
            Debug.Log("ROGUE_BRANCH_CHECKS_PASS: " + count + " assertions.");
        }
        finally
        {
            EnemyController.AllEnemies.Clear(); EnemyController.AllEnemies.AddRange(prior); UnityEngine.Random.state = random;
            UnityEngine.Object.DestroyImmediate(root); UnityEngine.Object.DestroyImmediate(tile); UnityEngine.Object.DestroyImmediate(dagger); EditorSceneManager.ClosePreviewScene(scene);
        }
    }
}



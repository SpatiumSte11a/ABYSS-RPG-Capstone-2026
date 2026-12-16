using System;
using System.Linq;
using System.Reflection;
using Abyss.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Abyss.UI.Editor
{
    public static class FrostChecks
    {
        private static int checks;
        private static readonly BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private static void Check(bool value, string message)
        {
            checks++;
            if (!value) throw new Exception("Frost check failed: " + message);
        }

        [MenuItem("Abyss UI/Validate Frost (Edit Mode)")]
        public static void Run()
        {
            if (EditorApplication.isPlaying) throw new Exception("Exit Play Mode before validating.");
            checks = 0;
            var scene = EditorSceneManager.NewPreviewScene();
            var root = new GameObject("Frost validation");
            root.SetActive(false);
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
            var savedEnemies = EnemyController.AllEnemies.ToArray();
            var randomState = UnityEngine.Random.state;
            var tile = ScriptableObject.CreateInstance<Tile>();
            var settings = ScriptableObject.CreateInstance<FrostSettings>();
            var skill = ScriptableObject.CreateInstance<UISkillData>();
            var ring = ScriptableObject.CreateInstance<EquipmentItemData>();
            try
            {
                EnemyController.AllEnemies.Clear();
                var grid = root.AddComponent<Grid>();
                var floorObject = new GameObject("Floor", typeof(Tilemap));
                floorObject.transform.SetParent(root.transform);
                var wallObject = new GameObject("Walls", typeof(Tilemap));
                wallObject.transform.SetParent(root.transform);
                var floor = floorObject.GetComponent<Tilemap>();
                var walls = wallObject.GetComponent<Tilemap>();
                for (int y = -4; y <= 6; y++)
                    for (int x = -4; x <= 6; x++) floor.SetTile(new Vector3Int(x, y, 0), tile);
                var playerObject = new GameObject("Player");
                playerObject.transform.SetParent(root.transform);
                var player = playerObject.AddComponent<PlayerController>();
                player.Initialize(grid, null, walls, floor);
                player.PlaceAtCell(Vector3Int.zero);
                var owner = playerObject.AddComponent<PlayerSkills>();
                var ownerData = new SerializedObject(owner);
                ownerData.FindProperty("player").objectReferenceValue = player;
                ownerData.ApplyModifiedPropertiesWithoutUndo();
                var attributes = playerObject.AddComponent<CharacterAttributes>();
                var equipment = playerObject.AddComponent<EquipmentManager>();
                var controller = root.AddComponent<FrostController>();
                skill.frost = settings;
                skill.range = 4;
                var anchor = new Vector3Int(2, 1, 0);
                var cells = FrostArea.Cells(anchor).ToArray();
                Check(cells.Length == 4 && cells.Distinct().Count() == 4, "exactly 4 unique cells");
                Check(cells.Contains(anchor) && cells.Contains(anchor + new Vector3Int(1, 1)), "2x2 bounds");
                Check(settings.FreezeChance == 80 && settings.freezeTurns == 2, "default fixed 80% chance, 2 frozen turns");
                settings.freezeChancePercent = 0;
                Check(!settings.RollFreeze(), "0% never freezes");
                settings.freezeChancePercent = 100;
                Check(settings.RollFreeze(), "100% always freezes");
                EnemyController MakeEnemy(Vector3Int cell)
                {
                    var go = new GameObject("Enemy " + cell);
                    go.transform.SetParent(root.transform);
                    var stats = go.AddComponent<UnitStats>();
                    typeof(UnitStats).GetMethod("Awake", Private).Invoke(stats, null);
                    var enemy = go.AddComponent<EnemyController>();
                    enemy.Initialize(grid, walls, floor, player);
                    enemy.PlaceAtCell(cell);
                    EnemyController.AllEnemies.Add(enemy);
                    return enemy;
                }
                var inside = MakeEnemy(anchor);
                var edge = MakeEnemy(anchor + new Vector3Int(1, 1));
                var outside = MakeEnemy(anchor + new Vector3Int(2, 0));
                settings.freezeChancePercent = 0;
                controller.ApplyArea(skill, owner, anchor);
                Check(inside.GetComponent<UnitStats>().CurrentHealth == 92 && edge.GetComponent<UnitStats>().CurrentHealth == 92, "inside and edge each receive 8 damage");
                Check(outside.GetComponent<UnitStats>().CurrentHealth == 100, "outside unaffected");
                Check(inside.GetComponent<FrozenStatus>() == null, "0% cannot freeze");
                settings.freezeChancePercent = 100;
                controller.ApplyArea(skill, owner, anchor);
                var frozen = inside.GetComponent<FrozenStatus>();
                Check(frozen != null && frozen.IsFrozen, "100% freezes");
                frozen.Apply(null);
                Check(frozen.TurnsLeft == 2, "refresh keeps the larger value, does not add");
                Check(frozen.ConsumeTurn() && frozen.TurnsLeft == 1 && frozen.ConsumeTurn() && !frozen.ConsumeTurn(), "two skipped turns, then free");
                // 실제 턴 루프도 실행한다. 별도 편집 장면의 가짜 적만 사용한다.
                var manager = root.AddComponent<TurnManager>();
                typeof(TurnManager).GetField("turnPlayer", Private).SetValue(manager, player);
                foreach (var enemy in EnemyController.AllEnemies)
                {
                    var status = enemy.GetComponent<FrozenStatus>();
                    if (status == null) status = enemy.gameObject.AddComponent<FrozenStatus>();
                    status.Apply(null);
                }
                root.SetActive(true);
                int enemyTurnStarts = 0;
                manager.UnitTurnStarted += (unit, cell) => { if (unit != null && unit.GetComponent<EnemyController>() != null) enemyTurnStarts++; };
                int RunEnemyTurn()
                {
                    var loop = (System.Collections.IEnumerator)typeof(TurnManager).GetMethod("ProcessEnemyTurn", Private).Invoke(manager, null);
                    int steps = 0;
                    while (loop.MoveNext() && ++steps < 20) { }
                    return steps;
                }
                Check(RunEnemyTurn() < 20 && enemyTurnStarts == 3, "all frozen enemies still receive turn-start events");
                Check(EnemyController.AllEnemies.All(e => e.GetComponent<FrozenStatus>().TurnsLeft == 1), "first enemy turn consumes one of two frozen turns");
                Check(inside.CurrentCell == anchor && edge.CurrentCell == anchor + new Vector3Int(1, 1), "frozen enemies do not move (turn 1)");
                Check(RunEnemyTurn() < 20 && enemyTurnStarts == 6, "second frozen turn also starts normally");
                Check(EnemyController.AllEnemies.All(e => !e.GetComponent<FrozenStatus>().IsFrozen), "actual turn loop consumes both frozen turns");
                Check(inside.CurrentCell == anchor && edge.CurrentCell == anchor + new Vector3Int(1, 1), "frozen enemies do not move");
                Check(manager.CanPlayerAct, "turn returns to player after frozen enemies");
                root.SetActive(false);
                EnemyController.AllEnemies.Clear();
                EnemyController.AllEnemies.AddRange(new[] { inside, edge, outside });
                settings.freezeChancePercent = 0;
                ring.slot = EquipmentSlot.Ring;
                ring.bonusAttribute = AttributeType.PER;
                ring.attributeBonus = 100;
                equipment.Equip(ring);
                controller.ApplyArea(skill, owner, anchor);
                Check(!inside.GetComponent<FrozenStatus>().IsFrozen, "PER (incl. equipment) no longer changes the freeze chance");
                var wall = Vector3Int.right;
                walls.SetTile(wall, tile);
                Check(!controller.CanTargetCell(skill, owner, new Vector3Int(2, 0)), "wall blocks target");
                Check(!FrostArea.CanAffect(player, anchor, wall), "wall tile excluded");
                Check(!FrostArea.CanAffect(player, new Vector3Int(0, 1), new Vector3Int(2, 0)), "wall blocks area damage behind it");
                walls.SetTile(wall, null);
                Check(!controller.CanTargetCell(skill, owner, new Vector3Int(5, 0)), "out of range rejected");
                controller.RestoreCooldown(skill, 2);
                typeof(FrostController).GetMethod("TickCooldown", Private).Invoke(controller, null);
                Check(controller.CooldownLeft(skill) == 1, "cooldown decreases by one turn");
                var preview = root.AddComponent<SkillPreview>();
                typeof(SkillPreview).GetField("pending", Private).SetValue(preview, skill);
                Check(preview.AreaMin == 0 && preview.AreaMax == 1, "hover shares 2x2 bounds");
                preview.Begin(skill, null);
                Check(!preview.IsSelecting, "same skill cancels");
                var data = AssetDatabase.LoadAssetAtPath<UISkillData>("Assets/Data/Skills/Mage/Freeze.asset");
                Check(data.frost != null && !data.previewOnly && data.frost.impactPrefab != null && data.frost.frozenPrefab != null, "real skill and visuals connected");
                var hud = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/AbyssHUD.prefab");
                var hudPreview = hud.GetComponentInChildren<SkillPreview>(true);
                Check(hud.GetComponent<FrostController>() != null && new SerializedObject(hudPreview).FindProperty("frostController").objectReferenceValue != null, "HUD controller connected");
                Check(!SkillTooltipText.Build(data, 1, "").Contains("Effect not connected"), "tooltip reports real effect");
                // 시전자 오브젝트에 EnemyController가 잘못 붙어 있어도 직접 피해·동결은 시전자에게 가지 않는다. 같은 범위의 적은 맞는다
                var selfStats = playerObject.AddComponent<UnitStats>();
                typeof(UnitStats).GetMethod("Awake", Private).Invoke(selfStats, null);
                var selfOwnerData = new SerializedObject(owner);
                selfOwnerData.FindProperty("stats").objectReferenceValue = selfStats;
                selfOwnerData.ApplyModifiedPropertiesWithoutUndo();
                var selfEnemy = playerObject.AddComponent<EnemyController>();
                selfEnemy.Initialize(grid, walls, floor, player);
                selfEnemy.PlaceAtCell(player.CurrentCell);
                EnemyController.AllEnemies.Add(selfEnemy);
                var neighbor = edge.GetComponent<UnitStats>();
                edge.PlaceAtCell(player.CurrentCell + new Vector3Int(1, 1));
                int neighborBefore = neighbor.CurrentHealth;
                controller.ApplyArea(skill, owner, player.CurrentCell);
                Check(selfStats.CurrentHealth == selfStats.MaxHealth && playerObject.GetComponent<FrozenStatus>() == null &&
                      neighbor.CurrentHealth == neighborBefore - 8, "direct frost skips its own caster but still hits enemies");
                Debug.Log("FROST_CHECKS_PASS: " + checks + " edit-mode checks; no game scene or Play Mode used.");
            }
            finally
            {
                UnityEngine.Random.state = randomState;
                EnemyController.AllEnemies.Clear();
                EnemyController.AllEnemies.AddRange(savedEnemies.Where(e => e != null));
                UnityEngine.Object.DestroyImmediate(root);
                UnityEngine.Object.DestroyImmediate(tile);
                UnityEngine.Object.DestroyImmediate(settings);
                UnityEngine.Object.DestroyImmediate(skill);
                UnityEngine.Object.DestroyImmediate(ring);
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }
    }
}

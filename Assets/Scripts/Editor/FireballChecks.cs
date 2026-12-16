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
    // 별도의 편집 모드 장면에서만 검사한다. 실제 씬이나 플레이 상태는 변경하지 않는다.
    public static class FireballChecks
    {
        private static int checks;
        private static void Check(bool value, string message)
        {
            checks++;
            if (!value) throw new Exception("Fireball check failed: " + message);
        }

        [MenuItem("Abyss UI/Validate Fireball (Edit Mode)")]
        public static void Run()
        {
            if (EditorApplication.isPlaying) throw new Exception("Exit Play Mode before validating.");
            checks = 0;
            var scene = EditorSceneManager.NewPreviewScene();
            var root = new GameObject("Fireball validation");
            root.hideFlags = HideFlags.HideAndDontSave;
            root.SetActive(false);
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
            var previousEnemies = EnemyController.AllEnemies.ToArray();
            EnemyController.AllEnemies.Clear();
            Tile tile = ScriptableObject.CreateInstance<Tile>();
            FireballSettings config = ScriptableObject.CreateInstance<FireballSettings>();
            try
            {
                var grid = root.AddComponent<Grid>();
                var floorObject = new GameObject("Floor", typeof(Tilemap));
                floorObject.transform.SetParent(root.transform);
                var wallObject = new GameObject("Walls", typeof(Tilemap));
                wallObject.transform.SetParent(root.transform);
                var floor = floorObject.GetComponent<Tilemap>();
                var walls = wallObject.GetComponent<Tilemap>();
                for (int y = -2; y <= 4; y++)
                    for (int x = -2; x <= 4; x++) floor.SetTile(new Vector3Int(x, y, 0), tile);
                var playerObject = new GameObject("Player");
                playerObject.transform.SetParent(root.transform);
                var player = playerObject.AddComponent<PlayerController>();
                player.Initialize(grid, null, walls, floor);
                player.PlaceAtCell(Vector3Int.zero);
                var owner = playerObject.AddComponent<PlayerSkills>();
                var ownerData = new SerializedObject(owner);
                ownerData.FindProperty("player").objectReferenceValue = player;
                ownerData.ApplyModifiedPropertiesWithoutUndo();
                var enemyObject = new GameObject("Enemy");
                enemyObject.transform.SetParent(root.transform);
                var stats = enemyObject.AddComponent<UnitStats>();
                var enemy = enemyObject.AddComponent<EnemyController>();
                var center = new Vector3Int(2, 0, 0);
                typeof(EnemyController).GetField("<CurrentCell>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(enemy, center);
                enemy.Initialize(grid, walls, floor, player);
                EnemyController.AllEnemies.Add(enemy);
                var initialize = typeof(UnitStats).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic);
                initialize.Invoke(stats, null);
                var battlefield = root.AddComponent<BattlefieldFire>();
                battlefield.Bind(player);
                Func<Vector3Int, bool> valid = cell => player.IsFloorTile(cell) && !player.IsWallTile(cell) &&
                    player.HasFireLineOfSight(player.CurrentCell, cell) && player.HasFireLineOfSight(center, cell);

                var plan = new FireballImpactPlan(center, 1, 5, 100, valid, 42);
                Check(plan.Cells.Count == 5 && plan.Cells.All(c => c == center), "100% accuracy centers all five");
                Check(plan.Cells.SequenceEqual(new FireballImpactPlan(center, 1, 5, 100, valid, 42).Cells), "seed replay");
                var scatter = new FireballImpactPlan(center, 1, 5, 0, valid, 42);
                Check(scatter.Cells.All(c => c != center && valid(c)), "0% accuracy scatters to allowed neighbors");
                var wallCell = center + Vector3Int.right;
                walls.SetTile(wallCell, tile);
                var blocked = new FireballImpactPlan(center, 1, 100, 0, valid, 12);
                Check(blocked.Cells.All(c => c != wallCell), "no landing on walls");
                walls.SetTile(wallCell, null);

                foreach (var cell in plan.Cells) battlefield.Impact(cell, config, null);
                Check(stats.CurrentHealth == 40, "five impacts deal exactly 5 x 12");
                Check(battlefield.FireCount == 1 && battlefield.FireRounds(center) == 3, "same tile has one fire");
                battlefield.BeginUnitTurn(stats, center);
                Check(stats.CurrentHealth == 36 && battlefield.BurnTurns(stats) == 3, "ground damage and fresh burn");
                battlefield.EndRound();
                Check(battlefield.FireRounds(center) == 2, "first round");
                battlefield.BeginUnitTurn(stats, center);
                Check(stats.CurrentHealth == 29 && battlefield.BurnTurns(stats) == 3, "one old burn tick + ground; duration refreshes");
                battlefield.EndRound();
                battlefield.BeginUnitTurn(stats, center);
                battlefield.EndRound();
                Check(battlefield.FireCount == 0 && stats.CurrentHealth == 22, "ground expires after three rounds");
                for (int i = 0; i < 3; i++) battlefield.BeginUnitTurn(stats, new Vector3Int(9, 9, 0));
                Check(battlefield.BurnTurns(stats) == 0 && stats.CurrentHealth == 13, "three burn ticks after leaving fire");

                initialize.Invoke(stats, null);
                battlefield.Impact(center, config, null);
                battlefield.BeginUnitTurn(stats, center);
                for (int i = 0; i < 3; i++) battlefield.EndRound();
                battlefield.BeginUnitTurn(stats, new Vector3Int(9, 9, 0));
                Check(battlefield.BurnTurns(stats) == 2, "burn counts only the affected unit turn");
                battlefield.Impact(center, config, null);
                battlefield.BeginUnitTurn(stats, center);
                Check(battlefield.BurnTurns(stats) == 3, "reapplying refreshes to three, never adds duration");

                // 직격만 시전자 자신을 제외한다. 잔불·화상은 시전자에게도 그대로 들어간다.
                var playerStats = playerObject.AddComponent<UnitStats>();
                initialize.Invoke(playerStats, null);
                int full = playerStats.CurrentHealth;
                battlefield.Impact(Vector3Int.zero, config, null, playerStats);
                Check(playerStats.CurrentHealth == full, "own direct impact does not hit the caster");
                battlefield.Impact(Vector3Int.zero, config, null);
                Check(playerStats.CurrentHealth == full, "no caster passed: bound player is treated as caster");
                battlefield.Impact(Vector3Int.zero, config, null, stats);
                Check(playerStats.CurrentHealth == full - 12, "another caster's direct impact still hits the player");
                int enemyBefore = stats.CurrentHealth;
                battlefield.Impact(center, config, null, playerStats);
                Check(stats.CurrentHealth == enemyBefore - 12, "player's direct impact still hits the enemy");
                battlefield.BeginUnitTurn(playerStats, Vector3Int.zero);
                Check(playerStats.CurrentHealth == full - 16 && battlefield.BurnTurns(playerStats) == 3, "own ground fire damages the caster and applies burn");
                battlefield.BeginUnitTurn(playerStats, new Vector3Int(9, 9, 0));
                Check(playerStats.CurrentHealth == full - 19 && battlefield.BurnTurns(playerStats) == 2, "burn ticks on the caster");
                var burnType = typeof(BattlefieldFire).GetNestedType("Burn", BindingFlags.NonPublic);
                Check(burnType != null && burnType.GetField("view") == null && typeof(GroundFireView).GetMethod("Follow") == null,
                    "no body-attached burn flame");

                // 화상 불꽃은 몸이 아니라 유닛 루트 기준 머리 위에 하나만 뜨고, 화상이 끝나면 사라진다.
                var settingsAsset = AssetDatabase.LoadAssetAtPath<FireballSettings>("Assets/GameData/Balance/FireballSettings.asset");
                var statusPrefab = AssetDatabase.LoadAssetAtPath<GroundFireView>("Assets/Prefabs/Effects/Skills/BurnStatus.prefab");
                var statusFrames = new SerializedObject(statusPrefab).FindProperty("frames");
                bool canonicalFrames = statusFrames.arraySize == 18;
                for (int i = 0; i < statusFrames.arraySize; i++)
                {
                    var frame = statusFrames.GetArrayElementAtIndex(i).objectReferenceValue as Sprite;
                    canonicalFrames &= frame != null && frame.name == "Burn_" + i &&
                        AssetDatabase.GetAssetPath(frame) == "Assets/Art/AbyssDungeon/Interactions/Buffs_Debuffs_Animations(32x32)/Burn.png";
                }
                Check(settingsAsset.burnPrefab == statusPrefab && Mathf.Approximately(settingsAsset.burnHeight, 1f) && canonicalFrames,
                    "head burn uses BurnStatus with the 18 canonical Burn frames");
                config.burnPrefab = statusPrefab;
                battlefield.BeginUnitTurn(playerStats, Vector3Int.zero);
                battlefield.BeginUnitTurn(playerStats, Vector3Int.zero);
                var heads = playerObject.GetComponentsInChildren<GroundFireView>(true);
                Check(heads.Length == 1 && heads[0].transform.parent == playerObject.transform &&
                      heads[0].transform.localPosition == new Vector3(0f, config.burnHeight, 0f) && heads[0].transform.localScale == Vector3.one,
                    "one head flame on the unit root at burnHeight; refresh does not stack");
                Check(heads[0].GetComponent<SpriteRenderer>().enabled && heads[0].GetComponent<AttackEffect>() == null && heads[0].GetComponent<Animator>() == null,
                    "player head flame shown, no timed one-shot effect");
                battlefield.BeginUnitTurn(stats, center);
                var enemyHead = enemyObject.GetComponentsInChildren<GroundFireView>(true);
                Check(enemyHead.Length == 1 && !enemyHead[0].GetComponent<SpriteRenderer>().enabled, "inactive or hidden enemy head flame is not shown");
                for (int i = 0; i < 3; i++) battlefield.BeginUnitTurn(playerStats, new Vector3Int(9, 9, 0));
                Check(battlefield.BurnTurns(playerStats) == 0 && playerObject.GetComponentsInChildren<GroundFireView>(true).Length == 0,
                    "head flame removed exactly when the burn expires");
                typeof(UnitStats).GetProperty("CurrentHealth").SetValue(stats, 0);
                battlefield.EndRound();
                Check(battlefield.BurnTurns(stats) == 0 && enemyObject.GetComponentsInChildren<GroundFireView>(true).Length == 0,
                    "head flame removed with a dead unit's burn");
                initialize.Invoke(stats, null);

                var skill = AssetDatabase.LoadAssetAtPath<UISkillData>("Assets/Data/Skills/Mage/Burn.asset");
                var runtime = root.AddComponent<FireballController>();
                Check(runtime.CanTargetCell(skill, owner, center), "empty visible floor selectable");
                walls.SetTile(Vector3Int.right, tile);
                Check(!runtime.CanTargetCell(skill, owner, center), "wall between caster and target blocks cast");
                Check(!runtime.TryCast(skill, owner, center), "invalid cast rejected before MP or animation");
                walls.SetTile(Vector3Int.right, null);
                Check(!runtime.CanTargetCell(skill, owner, new Vector3Int(5, 0, 0)), "out-of-range target rejected");

                var hud = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/AbyssHUD.prefab");
                Check(hud.GetComponent<FireballController>() != null && hud.GetComponent<BattlefieldFire>() != null, "HUD gameplay components");
                Check(skill.fireball != null && !skill.previewOnly && skill.fireball.missilePrefab != null && skill.fireball.groundPrefab != null, "real fireball references");
                var preview = root.AddComponent<SkillPreview>();
                typeof(SkillPreview).GetField("pending", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(preview, skill);
                Check(preview.IsSelecting, "test target selection active");
                preview.Begin(skill, null);
                Check(!preview.IsSelecting, "same skill toggles selection off before use checks");
                var attributes = playerObject.AddComponent<CharacterAttributes>();
                var attributesData = new SerializedObject(attributes);
                attributesData.FindProperty("balance").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AttributeBalance>("Assets/GameData/Balance/DefaultAttributeBalance.asset");
                attributesData.FindProperty("perception").intValue = 10;
                attributesData.ApplyModifiedPropertiesWithoutUndo();
                Check(Mathf.Approximately(CharacterStatCalculator.Calculate(attributes).AccuracyPercent, 40), "30 base + PER10 =40");
                attributesData.FindProperty("perception").intValue = 30;
                attributesData.ApplyModifiedPropertiesWithoutUndo();
                Check(Mathf.Approximately(CharacterStatCalculator.Calculate(attributes).AccuracyPercent, 60), "30 base + PER30 =60");
                var equipment = playerObject.AddComponent<EquipmentManager>();
                var ring = ScriptableObject.CreateInstance<EquipmentItemData>();
                try
                {
                    ring.slot = EquipmentSlot.Ring;
                    ring.bonusAttribute = AttributeType.PER;
                    ring.attributeBonus = 7;
                    ring.accuracyBonus = 5;
                    equipment.Equip(ring);
                    Check(Mathf.Approximately(CharacterStatCalculator.Calculate(attributes).AccuracyPercent, 72), "30 + PER37 + equipment accuracy5 =72");
                }
                finally { UnityEngine.Object.DestroyImmediate(ring); }
                Debug.Log("FIREBALL_CHECKS_PASS: " + checks + " edit-mode checks. No game scene or Play Mode used.");
            }
            finally
            {
                EnemyController.AllEnemies.Clear();
                EnemyController.AllEnemies.AddRange(previousEnemies.Where(e => e != null));
                UnityEngine.Object.DestroyImmediate(root);
                UnityEngine.Object.DestroyImmediate(tile);
                UnityEngine.Object.DestroyImmediate(config);
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }
    }
}

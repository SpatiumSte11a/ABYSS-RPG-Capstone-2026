using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Abyss.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;
using UnityEngine.UI;

namespace Abyss.UI.Editor
{
    // Abyss UI > Validate Combat Feedback (Edit Mode)
    // 1. 공격 결과 글자(MISS/DODGE/BLOCK/CRITICAL)  2. 적 화상·동결 표시  3. 쿨타임 완료 테두리
    // 판정을 다시 굴리지 않고 고정된 CombatResult로 확인한다. 별도 편집 장면만 쓰고 Play Mode는 쓰지 않는다.
    public static class CombatFeedbackChecks
    {
        private static int checks;
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        private static void Check(bool value, string message)
        {
            checks++;
            if (!value) throw new Exception("Combat feedback check failed: " + message);
        }

        private static void Call(object target, string method) =>
            target.GetType().GetMethod(method, Private | BindingFlags.Public).Invoke(target, null);

        private static void Set(UnityEngine.Object target, string field, object value)
        {
            var data = new SerializedObject(target);
            var property = data.FindProperty(field);
            if (value is UnityEngine.Object reference) property.objectReferenceValue = reference;
            else if (value is int number) property.intValue = number;
            else if (value is bool flag) property.boolValue = flag;
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        [MenuItem("Abyss UI/Validate Combat Feedback (Edit Mode)")]
        public static void Run()
        {
            if (EditorApplication.isPlaying) throw new Exception("Exit Play Mode before validating.");
            checks = 0;
            var scene = EditorSceneManager.NewPreviewScene();
            var root = new GameObject("Combat feedback validation");
            root.SetActive(false);
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
            var savedEnemies = EnemyController.AllEnemies.ToArray();
            var tile = ScriptableObject.CreateInstance<Tile>();
            var fireSettings = ScriptableObject.CreateInstance<FireballSettings>();
            var skill = ScriptableObject.CreateInstance<UISkillData>();
            var otherSkill = ScriptableObject.CreateInstance<UISkillData>();
            var popups = new List<string>();
            Application.LogCallback capture = (message, stack, type) =>
            {
                if (message.StartsWith("[DamageText] ")) popups.Add(message.Substring(message.IndexOf(": ") + 2));
            };
            Application.logMessageReceived += capture;
            GameObject bar = null, hud = null;
            float timeScale = Time.timeScale;
            // 쓰러뜨리는 검사가 열린 씬의 TurnManager를 GameOver로 바꾸지 않도록 잠시 비운다
            var turnManagerInstance = typeof(TurnManager).GetProperty("Instance");
            var savedTurnManager = TurnManager.Instance;
            turnManagerInstance.SetValue(null, null);
            try
            {
                // ---- 1. 공격 결과 표시 ----
                // 글자는 logToConsole로 받는다(Popup Prefab을 비워서 열린 씬에 오브젝트를 만들지 않는다)
                UnitStats MakeUnit(string name, int health)
                {
                    var go = new GameObject(name);
                    go.transform.SetParent(root.transform);
                    var stats = go.AddComponent<UnitStats>();
                    Set(stats, "maxHealth", health);
                    Call(stats, "Awake");
                    var text = go.AddComponent<UnitDamageText>();
                    Set(text, "stats", stats);
                    Set(text, "logToConsole", true);
                    Call(text, "OnEnable");
                    return stats;
                }
                var unit = MakeUnit("Target", 100);
                var sprite = new GameObject("Visual").AddComponent<SpriteRenderer>();
                sprite.transform.SetParent(unit.transform);
                var flash = unit.gameObject.AddComponent<UnitHitFlash>();
                Set(flash, "stats", unit);
                Set(flash, "sprite", sprite);
                Call(flash, "OnEnable");
                int taken = 0, died = 0;
                unit.DamageTaken += _ => taken++;
                unit.Died += () => died++;
                float FlashLeft() => (float)typeof(UnitHitFlash).GetField("flashTimeLeft", Private).GetValue(flash);

                Check(unit.ApplyCombatResult(new CombatResult()) == 0 && unit.CurrentHealth == 100 && taken == 0 && FlashLeft() <= 0,
                    "miss: HP, DamageTaken and flash unchanged");
                Check(popups.SequenceEqual(new[] { "MISS" }), "miss shows MISS");
                popups.Clear();
                unit.ApplyCombatResult(new CombatResult { dodged = true });
                Check(popups.SequenceEqual(new[] { "DODGE" }) && unit.CurrentHealth == 100 && taken == 0, "dodge shows DODGE only, HP unchanged");
                popups.Clear();
                Check(unit.ApplyCombatResult(new CombatResult { hit = true, damage = 5 }) == 5 && unit.CurrentHealth == 95, "hit applies 5");
                Check(popups.SequenceEqual(new[] { "-5" }) && taken == 1 && FlashLeft() > 0, "ordinary hit: exactly one '-5', DamageTaken and flash once");
                popups.Clear();
                unit.ApplyCombatResult(new CombatResult { hit = true, critical = true, damage = 12 });
                Check(popups.SequenceEqual(new[] { "CRITICAL\n<size=14>-12</size>" }), "critical: label and larger number");
                popups.Clear();
                unit.ApplyCombatResult(new CombatResult { hit = true, blocked = true, damage = 4 });
                Check(popups.SequenceEqual(new[] { "BLOCK\n-4" }), "block: label and number");
                popups.Clear();
                int before = taken;
                Check(unit.ApplyCombatResult(new CombatResult { hit = true, blocked = true, damage = 0 }) == 0 && taken == before, "full block: no HP change");
                Check(popups.SequenceEqual(new[] { "BLOCK" }), "full block: BLOCK without '-0'");
                popups.Clear();
                unit.ApplyCombatResult(new CombatResult { hit = true, critical = true, blocked = true, damage = 0 });
                Check(popups.SequenceEqual(new[] { "CRITICAL\nBLOCK" }), "critical full block keeps both labels without '-0'");
                popups.Clear();
                unit.ApplyCombatResult(new CombatResult { hit = true, damage = 0 });
                unit.ApplyCalculatedDamage(0);
                Check(popups.Count == 0 && taken == before, "zero damage emits nothing");
                Check(unit.ApplyCalculatedDamage(3) == 3 && popups.SequenceEqual(new[] { "-3" }) && taken == before + 1, "raw damage (fire/ice/burn) stays one plain red number");
                popups.Clear();
                unit.Heal(2);
                Check(popups.SequenceEqual(new[] { "+2" }), "heal stays '+2'");
                popups.Clear();

                var low = MakeUnit("Low HP", 7);
                // UnitStats.Die는 PlayerController가 있으면 Destroy를 부르지 않는다(편집 모드에서 Destroy 오류 방지)
                low.gameObject.AddComponent<PlayerController>();
                var order = new List<string>();
                low.DamageTaken += _ => order.Add("taken");
                low.HitReported += (_, _) => order.Add("report");
                low.HealthChanged += (_, _) => order.Add("health");
                low.Died += () => order.Add("died");
                int applied = low.ApplyCombatResult(new CombatResult { hit = true, critical = true, blocked = true, damage = 30 });
                Check(applied == 7 && low.IsDead, "critical+block 30 on 7 HP returns actual 7");
                Check(popups.SequenceEqual(new[] { "CRITICAL\nBLOCK\n<size=14>-7</size>" }), "critical+block both shown with capped number");
                Check(order.SequenceEqual(new[] { "taken", "report", "health", "died" }), "report comes after DamageTaken and before Died");
                popups.Clear();
                order.Clear();
                // 경험치는 'applied > 0 && IsDead'일 때만 준다. 죽은 대상은 0을 돌려주므로 다시 주지 않는다.
                Check(low.ApplyCombatResult(new CombatResult { hit = true, damage = 5 }) == 0 && low.ApplyCombatResult(new CombatResult()) == 0,
                    "dead target returns 0 (no XP again)");
                Check(order.Count == 0 && popups.Count == 0, "dead target: no events or popups");
                Check(unit.ApplyCombatResult(null) == 0 && popups.Count == 0, "null result is safe");

                var floating = AssetDatabase.LoadAssetAtPath<FloatingText>("Assets/Prefabs/FloatingText.prefab");
                var label = floating.GetComponentInChildren<Text>(true);
                Check(label.horizontalOverflow == HorizontalWrapMode.Overflow && label.verticalOverflow == VerticalWrapMode.Overflow && label.supportRichText,
                    "popup label overflows (long labels not clipped) and supports <size>");

                // ---- 2. 화상·동결 표시 ----
                var grid = root.AddComponent<Grid>();
                var floor = new GameObject("Floor", typeof(Tilemap)).GetComponent<Tilemap>();
                floor.transform.SetParent(root.transform);
                var walls = new GameObject("Walls", typeof(Tilemap)).GetComponent<Tilemap>();
                walls.transform.SetParent(root.transform);
                for (int y = -2; y <= 2; y++)
                    for (int x = -2; x <= 12; x++) floor.SetTile(new Vector3Int(x, y, 0), tile);
                var player = new GameObject("Player").AddComponent<PlayerController>();
                player.transform.SetParent(root.transform);
                player.Initialize(grid, null, walls, floor);
                player.PlaceAtCell(Vector3Int.zero);
                var enemyStats = MakeUnit("Enemy", 100);
                var enemy = enemyStats.gameObject.AddComponent<EnemyController>();
                var cell = new Vector3Int(2, 0, 0);
                typeof(EnemyController).GetField("<CurrentCell>k__BackingField", Private).SetValue(enemy, cell);
                enemy.Initialize(grid, walls, floor, player);
                EnemyController.AllEnemies.Clear();
                EnemyController.AllEnemies.Add(enemy);
                var battlefield = root.AddComponent<BattlefieldFire>();
                battlefield.Bind(player);
                root.SetActive(true);

                bar = PrefabUtility.LoadPrefabContents("Assets/Prefabs/UnitHealthBar.prefab");
                var view = bar.GetComponent<HealthBarView>().Status;
                Check(view != null, "UnitHealthBar.prefab has a bound Status view");
                Check(bar.GetComponentsInChildren<GraphicRaycaster>(true).Length == 0 && bar.GetComponentsInChildren<Graphic>(true).All(g => !g.raycastTarget),
                    "status icons never block input (no raycaster, raycastTarget off)");
                Check(view.GetComponent<Canvas>().renderMode == RenderMode.WorldSpace, "status uses a world-space canvas");
                var images = view.GetComponentsInChildren<Image>(true);
                Check(images.Length == 6 && images.All(i => i.sprite != null) && images.Any(i => i.sprite.name == "Burn_2") && images.Any(i => i.sprite.name == "Freeze_2"), "six statuses; original Burn_2 / Freeze_2 preserved");
                var burnIcon = images.First(i => i.sprite.name == "Burn_2");
                var frozenIcon = images.First(i => i.sprite.name == "Freeze_2");
                string BurnText() => burnIcon.gameObject.activeSelf ? burnIcon.GetComponentInChildren<Text>(true).text : "hidden";
                string FrozenText() => frozenIcon.gameObject.activeSelf ? frozenIcon.GetComponentInChildren<Text>(true).text : "hidden";

                view.Bind(enemyStats);
                // Bind는 열린 게임 씬의 불·안개를 찾을 수 있으므로 이 검사의 것으로 바꾼다(안개 없음 = 6칸 시야 규칙)
                typeof(UnitStatusView).GetField("fire", Private).SetValue(view, battlefield);
                typeof(UnitStatusView).GetField("fog", Private).SetValue(view, null);
                view.Refresh();
                Check(BurnText() == "hidden" && FrozenText() == "hidden", "no status: both hidden");

                battlefield.Impact(cell, fireSettings, null);
                battlefield.BeginUnitTurn(enemyStats, cell);
                view.Refresh();
                Check(BurnText() == "3", "fresh burn shows 3");
                // 적의 데미지 숫자도 안개 속에서는 띄우지 않는다(Awake가 편집 모드에서 돌지 않으므로 적 참조만 넣는다)
                typeof(UnitDamageText).GetField("enemy", Private).SetValue(enemyStats.GetComponent<UnitDamageText>(), enemy);
                popups.Clear();
                enemyStats.ApplyCalculatedDamage(1);
                Check(popups.SequenceEqual(new[] { "-1" }), "visible enemy shows its damage number");
                player.PlaceAtCell(new Vector3Int(12, 0, 0));
                int hiddenHealth = enemyStats.CurrentHealth;
                enemyStats.ApplyCalculatedDamage(1);
                enemyStats.ApplyCombatResult(new CombatResult());
                Check(popups.Count == 1 && enemyStats.CurrentHealth == hiddenHealth - 1, "enemy in fog: damage applied but no number / MISS");
                player.PlaceAtCell(Vector3Int.zero);
                var away = new Vector3Int(9, 9, 0);
                battlefield.BeginUnitTurn(enemyStats, away);
                view.Refresh();
                Check(BurnText() == "2", "burn tick shows 2 (read from BattlefieldFire)");
                battlefield.BeginUnitTurn(enemyStats, cell);
                view.Refresh();
                Check(BurnText() == "3", "standing in fire again refreshes to 3");

                view.Refresh(); // FrozenStatus가 아직 없을 때 찾은 결과(null)를 계속 쓰지 않는지
                var frozen = enemy.gameObject.AddComponent<FrozenStatus>();
                frozen.Apply(null);
                view.Refresh();
                Check(BurnText() == "3" && FrozenText() == "2", "burn and frozen visible together");
                Check(burnIcon.rectTransform.anchoredPosition.x < frozenIcon.rectTransform.anchoredPosition.x, "fixed side-by-side slots");
                // 새 상태도 실제 남은 턴을 읽고, 해제되면 같은 프레임에 숨긴다.
                var badges = (UnitStatusView.Badge[])typeof(UnitStatusView).GetField("badges", Private).GetValue(view);
                Check(badges.Length == 4 && badges.Select(b => b.status).Distinct().Count() == 4 &&
                    badges.All(b => b.icon != null && b.turns != null), "four additional status slots are connected");
                RootedStatus.Apply(enemyStats, 2);
                SkillPoisonStatus.Apply(enemyStats, 3, 3, null, null);
                SkillTargetStatus.Mark(enemyStats, 15, 2);
                SkillTargetStatus.Expose(enemyStats, 3, 2);
                view.Refresh();
                foreach (var badge in badges)
                    Check(badge.icon.activeSelf && badge.turns.text == (badge.status == UnitStatusView.StatusKind.Poison ? "3" : "2"), "status visible with real remaining turns: " + badge.status);
                var badgeRects = images.Where(i => i.gameObject.activeSelf).Select(i => i.rectTransform).OrderBy(r => r.anchoredPosition.x).ToArray();
                Check(badgeRects.Length == 6 && Mathf.Abs(badgeRects.First().anchoredPosition.x + badgeRects.Last().anchoredPosition.x) < 0.01f,
                    "six status icons are centered above the target");
                for (int i = 1; i < badgeRects.Length; i++)
                    Check(badgeRects[i].anchoredPosition.x - badgeRects[i - 1].anchoredPosition.x >= Mathf.Min(16, badgeRects[i].rect.width), "status symbols do not overlap (original burn/freeze contain transparent margins)");
                player.PlaceAtCell(new Vector3Int(12, 0, 0));
                view.Refresh();
                Check(badges.All(b => !b.icon.activeSelf && b.turns.text == ""), "hidden enemy never leaks root, poison, mark or exposed");
                player.PlaceAtCell(Vector3Int.zero);
                view.Refresh();
                Check(badges.All(b => b.icon.activeSelf), "statuses return when target is visible");
                SkillPoisonStatus.Burst(enemyStats, 50);
                SkillTargetStatus.ClearExposed(enemyStats);
                var targetStatus = enemyStats.GetComponent<SkillTargetStatus>();
                Call(targetStatus, "CountDown"); Call(targetStatus, "CountDown"); Call(targetStatus, "CountDown");
                var rootStatus = enemyStats.GetComponent<RootedStatus>();
                for (int i = 0; i < 2; i++)
                {
                    typeof(RootedStatus).GetMethod("OnUnitTurnStarted", Private).Invoke(rootStatus, new object[] { enemyStats, enemy.CurrentCell });
                    Call(rootStatus, "OnRoundCompleted");
                }
                view.Refresh();
                Check(badges.All(b => !b.icon.activeSelf && b.turns.text == ""), "expiration, poison burst and consumed exposure hide their badges");
                var otherStats = MakeUnit("Other enemy", 100);
                var other = otherStats.gameObject.AddComponent<EnemyController>();
                typeof(EnemyController).GetField("<CurrentCell>k__BackingField", Private).SetValue(other, new Vector3Int(3, 0, 0));
                other.Initialize(grid, walls, floor, player);
                view.Bind(otherStats);
                typeof(UnitStatusView).GetField("fire", Private).SetValue(view, battlefield);
                typeof(UnitStatusView).GetField("fog", Private).SetValue(view, null);
                view.Refresh();
                Check(BurnText() == "hidden" && FrozenText() == "hidden", "rebinding drops the previous enemy's statuses");
                view.Bind(enemyStats);
                typeof(UnitStatusView).GetField("fire", Private).SetValue(view, battlefield);
                typeof(UnitStatusView).GetField("fog", Private).SetValue(view, null);
                view.Refresh();
                Check(BurnText() == "3" && FrozenText() == "2", "binding back shows this enemy's statuses");

                player.PlaceAtCell(new Vector3Int(12, 0, 0));
                view.Refresh();
                Check(BurnText() == "hidden" && FrozenText() == "hidden", "out of sight: icons and numbers hidden");
                player.PlaceAtCell(Vector3Int.zero);
                view.Refresh();
                Check(BurnText() == "3" && FrozenText() == "2", "back in sight: shown again");

                // F8 전체 공개: 안개가 칸을 가려도 아이콘·글자를 보여주고, 끄면 다시 숨긴다(표시만, 시야 판정은 그대로)
                var fogOfWar = new GameObject("Fog").AddComponent<FogOfWar>();
                fogOfWar.transform.SetParent(root.transform);
                var enemyText = enemyStats.GetComponent<UnitDamageText>();
                typeof(UnitStatusView).GetField("fog", Private).SetValue(view, fogOfWar);
                typeof(UnitDamageText).GetField("fog", Private).SetValue(enemyText, fogOfWar);
                popups.Clear();
                view.Refresh();
                enemyStats.ApplyCalculatedDamage(1);
                Check(BurnText() == "hidden" && popups.Count == 0 && !enemy.IsVisibleToPlayer(fogOfWar), "fogged cell: icons and number hidden");
                Set(fogOfWar, "debugRevealAll", true);
                view.Refresh();
                enemyStats.ApplyCalculatedDamage(1);
                Check(BurnText() == "3" && FrozenText() == "2" && popups.SequenceEqual(new[] { "-1" }), "F8 reveal all: icons and number shown");
                Check(!enemy.IsVisibleToPlayer(fogOfWar) && !fogOfWar.IsCellVisible(cell), "F8 does not change gameplay visibility");
                Set(fogOfWar, "debugRevealAll", false);
                view.Refresh();
                Check(BurnText() == "hidden", "F8 off: hidden again");
                typeof(UnitStatusView).GetField("fog", Private).SetValue(view, null);
                typeof(UnitDamageText).GetField("fog", Private).SetValue(enemyText, null);
                popups.Clear();
                view.Refresh();

                frozen.Apply(null); // 같은 프레임에 동결 턴을 소비하는 경우도 아이콘 피드백은 보인다.
                frozen.ConsumeTurn();
                view.Refresh();
                Check(frozen.IsFrozen && FrozenText() == "1", "one skipped turn: 1 frozen turn left");
                frozen.ConsumeTurn();
                battlefield.BeginUnitTurn(enemyStats, away);
                view.Refresh();
                Check(!frozen.IsFrozen && frozenIcon.gameObject.activeSelf && FrozenText() == "" && BurnText() == "2", "consumed freeze: brief icon only, no remaining-turn number");
                typeof(FrozenStatus).GetField("iconUntil", Private).SetValue(frozen, float.NegativeInfinity);
                view.Refresh();
                Check(FrozenText() == "hidden", "freeze feedback icon hides after its minimum display time");
                battlefield.BeginUnitTurn(enemyStats, away);
                view.Refresh();
                Check(BurnText() == "1", "burn 1");
                Call(view, "OnDisable");
                Check(BurnText() == "hidden", "disable clears badges");
                view.Refresh();
                Check(BurnText() == "1", "re-enable redraws current state");
                battlefield.BeginUnitTurn(enemyStats, away);
                view.Refresh();
                Check(BurnText() == "hidden", "expired burn hidden");
                frozen.Apply(null);
                battlefield.Impact(cell, fireSettings, null);
                battlefield.BeginUnitTurn(enemyStats, cell);
                enemyStats.gameObject.AddComponent<PlayerController>(); // 위와 같이 편집 모드 Destroy 방지
                enemyStats.ApplyCalculatedDamage(enemyStats.CurrentHealth);
                view.Refresh();
                Check(BurnText() == "hidden" && FrozenText() == "hidden", "dead enemy: badges hidden");

                // ---- 3. 쿨타임 완료 테두리 ----
                hud = PrefabUtility.LoadPrefabContents("Assets/Prefabs/AbyssHUD.prefab");
                var hudView = hud.GetComponentInChildren<AbyssHUD>(true);
                Check(hudView.slots.Length == 9 && hudView.slots.All(s => s.readyGlow != null && !s.readyGlow.enabled && s.readyGlow.gameObject == s.gameObject),
                    "all 9 slots use their own (normally disabled) Outline");
                skill.skillId = "check.skill";
                otherSkill.skillId = "check.other";
                hudView.availableSkills = new[] { skill, otherSkill };
                hudView.AssignSkill(0, skill);
                hudView.AssignSkill(1, skill);
                hudView.AssignSkill(2, otherSkill);
                var slots = hudView.slots;
                var glow = slots[0].readyGlow;
                Color normalColor = glow.effectColor;
                bool Glowing(int i) => slots[i].readyGlow.enabled;
                Color dim = new Color(0.4f, 0.4f, 0.5f, 1f);
                slots[0].icon.color = dim;

                hudView.SetSkillCooldown(skill.skillId, 0, 2);
                Check(!Glowing(0), "initial 0 does not glow");
                hudView.SetSkillCooldown(skill.skillId, 2, 2);
                hudView.SetSkillCooldown(skill.skillId, 1, 2);
                Check(!Glowing(0), "2 -> 1 does not glow");
                hudView.SetSkillCooldown(skill.skillId, 0, 2);
                Check(Glowing(0) && Glowing(1) && !Glowing(2) && !Glowing(3), "1 -> 0 glows every slot with that skill, nothing else");
                Check(slots[0].icon.color == dim && Time.timeScale == timeScale, "icon color and time scale untouched");
                typeof(HotbarSlotView).GetField("glowTime", Private).SetValue(slots[0], slots[0].readyGlowDuration);
                Call(slots[0], "Update");
                Check(!Glowing(0) && glow.effectColor == normalColor, "glow ends and restores exact border");
                hudView.SetSkillCooldown(skill.skillId, 0, 2);
                Check(!Glowing(0), "repeated 0 does not glow again");
                hudView.SetSkillCooldown(skill.skillId, 1, 2);
                hudView.SetSkillCooldown(skill.skillId, 0, 2);
                hudView.SetSkillCooldown(skill.skillId, 2, 2);
                Check(!Glowing(0) && glow.effectColor == normalColor, "casting again during the glow cancels it");
                hudView.SetSkillCooldown(skill.skillId, 1, 2);
                hudView.SetSkillCooldown(skill.skillId, 0, 2);
                Call(slots[1], "OnDisable");
                Check(!Glowing(1) && slots[1].readyGlow.effectColor == normalColor, "disable cancels and restores");

                hudView.SetSkillCooldown(skill.skillId, 1, 2);
                hudView.SetSkillCooldown(skill.skillId, 0, 2);
                hudView.AssignSkill(0, otherSkill);
                Check(!Glowing(0), "reassign cancels");
                hudView.AssignSkill(1, null);
                Check(!Glowing(1), "clearing slot cancels");
                hudView.AssignSkill(0, skill);
                if (hudView.itemHotbar != null)
                {
                    var item = ScriptableObject.CreateInstance<ItemData>();
                    try
                    {
                        hudView.SetSkillCooldown(skill.skillId, 1, 2);
                        ((ItemData[])typeof(ItemHotbar).GetField("assigned", Private).GetValue(hudView.itemHotbar))[0] = item;
                        hudView.SetSkillCooldown(skill.skillId, 0, 2);
                        Check(!Glowing(0), "item slot does not glow");
                    }
                    finally { UnityEngine.Object.DestroyImmediate(item); }
                }
                Debug.Log("COMBAT_FEEDBACK_CHECKS_PASS: " + checks + " edit-mode checks; no game scene or Play Mode used.");
            }
            finally
            {
                Application.logMessageReceived -= capture;
                turnManagerInstance.SetValue(null, savedTurnManager);
                EnemyController.AllEnemies.Clear();
                EnemyController.AllEnemies.AddRange(savedEnemies.Where(e => e != null));
                if (bar != null) PrefabUtility.UnloadPrefabContents(bar);
                if (hud != null) PrefabUtility.UnloadPrefabContents(hud);
                UnityEngine.Object.DestroyImmediate(root);
                UnityEngine.Object.DestroyImmediate(tile);
                UnityEngine.Object.DestroyImmediate(fireSettings);
                UnityEngine.Object.DestroyImmediate(skill);
                UnityEngine.Object.DestroyImmediate(otherSkill);
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }
    }
}

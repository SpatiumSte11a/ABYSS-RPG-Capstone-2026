using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Abyss.UI.Editor
{
    // Abyss UI > Validate Stats Window
    // STATS [C] 창, 데미지 숫자, 무기 사거리 연결을 검사한다.
    //  1. 편집 모드: AbyssHUD.prefab과 열린 씬의 HUD 참조, 씬 오버라이드
    //  2. Play 모드: 실제로 생성된 플레이어로 + / - / APPLY, 레벨업, 최대 레벨, 상한 30, 장비 교체, 데미지 숫자
    // Play 모드에서 레벨·능력치·적 체력을 바꾸므로 검사가 끝나면 Play 모드를 자동으로 끝낸다.
    // 결과는 Console과 Logs/stats-window-checks.txt에 남는다.
    [InitializeOnLoad]
    public static class StatsWindowChecks
    {
        const string Key = "AbyssUI.ValidateStatsWindow";
        const string ResultPath = "Logs/stats-window-checks.txt";
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        static int checks, failures;
        static double waitStart;

        static StatsWindowChecks()
        {
            if (!SessionState.GetBool(Key, false)) return;
            EditorApplication.update -= WhenReady;
            EditorApplication.update += WhenReady;
        }

        [MenuItem("Abyss UI/Validate Stats Window")]
        public static void Run()
        {
            Directory.CreateDirectory("Logs");
            File.WriteAllText(ResultPath, "");
            checks = 0;
            failures = 0;

            if (!Application.isPlaying)
            {
                try
                {
                    PrefabChecks();
                    SceneChecks();
                }
                catch (Exception error)
                {
                    Check(false, "edit mode exception: " + error);
                }
            }

            SessionState.SetBool(Key, true);
            waitStart = 0;
            EditorApplication.update -= WhenReady;
            EditorApplication.update += WhenReady;
            if (!Application.isPlaying) EditorApplication.EnterPlaymode();
        }

        // 배치 모드용: Unity.exe -batchmode -executeMethod Abyss.UI.Editor.StatsWindowChecks.RunBatch
        public static void RunBatch()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/DungeonScene.unity", OpenSceneMode.Single);
            Run();
        }

        static void Log(string line) => File.AppendAllText(ResultPath, line + "\n");

        static void Check(bool ok, string what)
        {
            checks++;
            if (!ok)
            {
                failures++;
                Debug.LogError("[Stats check] FAIL " + what);
            }
            Log((ok ? "PASS " : "FAIL ") + what);
        }

        static T Get<T>(object owner, string field) => (T)owner.GetType().GetField(field, Any).GetValue(owner);

        static object Row(StatsWindow window, int index) => Get<Array>(window, "rows").GetValue(index);

        static T RowField<T>(StatsWindow window, int index, string field)
        {
            object row = Row(window, index);
            return (T)row.GetType().GetField(field).GetValue(row);
        }

        // ---------- 편집 모드 ----------
        static void PrefabChecks()
        {
            Log("== [edit mode] Assets/Prefabs/AbyssHUD.prefab");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/AbyssHUD.prefab");
            Check(prefab != null, "prefab loads");
            Check(prefab.GetComponentsInChildren<Transform>(true).All(t => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject) == 0),
                "no missing scripts in prefab");
            CheckHUD(prefab.GetComponent<AbyssHUD>(), "prefab");
        }

        static void SceneChecks()
        {
            var scene = EditorSceneManager.GetActiveScene();
            Log("== [edit mode] " + scene.path);
            var huds = UnityEngine.Object.FindObjectsByType<AbyssHUD>(FindObjectsInactive.Include);
            Check(huds.Length == 1, "one AbyssHUD in the open scene (open DungeonScene first)");
            if (huds.Length != 1) return;

            var hud = huds[0];
            var root = PrefabUtility.GetOutermostPrefabInstanceRoot(hud.gameObject);
            Check(root != null && AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromSource(root)) == "Assets/Prefabs/AbyssHUD.prefab",
                "scene HUD is an instance of AbyssHUD.prefab");
            Check(hud.GetComponentsInChildren<Transform>(true).All(t => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject) == 0),
                "no missing scripts in scene HUD");
            CheckHUD(hud, "scene");
            if (root == null) return;

            var prefabPanel = PrefabUtility.GetCorrespondingObjectFromSource(hud.panels[2]).transform;
            foreach (var mod in PrefabUtility.GetPropertyModifications(root) ?? new PropertyModification[0])
            {
                Transform target = mod.target is Component component ? component.transform : mod.target is GameObject go ? go.transform : null;
                if (target != null && target.IsChildOf(prefabPanel))
                    Log($"INFO scene override in STATS [C]: {target.name} {mod.propertyPath} = {mod.value}");
            }
            Log($"INFO scene HUD added objects {PrefabUtility.GetAddedGameObjects(root).Count}, added components {PrefabUtility.GetAddedComponents(root).Count}, removed components {PrefabUtility.GetRemovedComponents(root).Count}");
        }

        static void CheckHUD(AbyssHUD hud, string where)
        {
            var window = hud.panels[2].GetComponent<StatsWindow>();
            Check(hud.panels[2].name == "STATS [C]" && window != null, $"{where}: StatsWindow is on panels[2] 'STATS [C]'");
            Check(Get<StatsWindow>(hud.GetComponent<UnitStatsUIBridge>(), "statsWindow") == window, $"{where}: UnitStatsUIBridge > Stats Window -> STATS [C]");
            if (window == null) return;

            string[] expected = { "STR", "AGI", "VIT", "WIS", "PER" };
            Check(Get<Array>(window, "rows").Length == 5, $"{where}: 5 attribute rows");
            for (int i = 0; i < 5; i++)
            {
                var type = RowField<AttributeType>(window, i, "attribute");
                var minus = RowField<Button>(window, i, "minus");
                var plus = RowField<Button>(window, i, "plus");
                Check(type.ToString() == expected[i] && RowField<Text>(window, i, "label") != null && RowField<Text>(window, i, "value") != null &&
                      minus != null && plus != null && minus.name == "Minus " + i && plus.name == "Plus " + i,
                    $"{where}: row {i} {type} -> Stat Label/Value {i}, Minus {i}, Plus {i}");
            }
            foreach (var field in new[] { "pointsValue", "applyButton", "levelText", "xpFill", "xpText", "skillPointsText", "detailsLeft", "detailsRight" })
            {
                var value = window.GetType().GetField(field, Any).GetValue(window) as UnityEngine.Object;
                Check(value != null, $"{where}: {field} -> {(value != null ? value.name : "None")}");
            }
            Check(hud.manaFill != null && hud.manaText != null, $"{where}: hotbar MP bar references kept");
        }

        // ---------- Play 모드 ----------
        static void WhenReady()
        {
            if (!EditorApplication.isPlaying) return;
            if (waitStart == 0) waitStart = EditorApplication.timeSinceStartup;
            double waited = EditorApplication.timeSinceStartup - waitStart;

            var player = UnityEngine.Object.FindAnyObjectByType<PlayerController>();
            var hud = UnityEngine.Object.FindAnyObjectByType<AbyssHUD>();
            var bridge = hud != null ? hud.GetComponent<UnitStatsUIBridge>() : null;
            bool ready = player != null && bridge != null && bridge.Bound != null && TurnManager.Instance != null &&
                         TurnManager.Instance.CanPlayerAct && !player.IsActing && !player.HasQueuedMovement;
            if (!ready || waited < 2)
            {
                if (waited > 90) Finish("play mode never became ready (spawned player on its turn)");
                return;
            }

            EditorApplication.update -= WhenReady;
            try
            {
                PlayChecks(player, hud, bridge);
            }
            catch (Exception error)
            {
                Check(false, "play mode exception: " + error);
            }
            Finish(null);
        }

        static void Finish(string error)
        {
            EditorApplication.update -= WhenReady;
            SessionState.SetBool(Key, false);
            if (error != null) Check(false, error);
            Log($"== {checks - failures}/{checks} passed");
            if (failures == 0) Debug.Log("STATS_WINDOW_CHECKS_PASS: " + checks + " (Logs/stats-window-checks.txt)");
            else Debug.LogError($"STATS_WINDOW_CHECKS_FAIL: {failures}/{checks} (Logs/stats-window-checks.txt)");

            if (Application.isBatchMode) EditorApplication.Exit(failures == 0 ? 0 : 1);
            else EditorApplication.ExitPlaymode();
        }

        static string Lines(Text text) => text != null ? text.text.Replace("\n", " | ") : "None";

        static string[] Popups() => UnityEngine.Object.FindObjectsByType<FloatingText>()
            .Select(popup => popup.GetComponentInChildren<Text>(true)).Where(text => text != null).Select(text => text.text).ToArray();

        static void PlayChecks(PlayerController player, AbyssHUD hud, UnitStatsUIBridge bridge)
        {
            Log("== [play mode] " + EditorSceneManager.GetActiveScene().path);
            var stats = player.GetComponent<UnitStats>();
            var attributes = player.GetComponent<CharacterAttributes>();
            var equipment = player.GetComponent<EquipmentManager>();
            var progression = player.GetComponent<PlayerProgression>();
            var window = Get<StatsWindow>(bridge, "statsWindow");
            Check(bridge.Bound == stats, "bridge is bound to the spawned player " + player.name);
            Check(attributes != null && equipment != null && progression != null, "player has CharacterAttributes, EquipmentManager, PlayerProgression");

            Func<int, Button> plus = i => RowField<Button>(window, i, "plus");
            Func<int, Button> minus = i => RowField<Button>(window, i, "minus");
            Func<int, Text> value = i => RowField<Text>(window, i, "value");
            Func<int, Text> label = i => RowField<Text>(window, i, "label");
            Func<AttributeType, int> attr = type => attributes.GetAttribute(type);
            var points = Get<Text>(window, "pointsValue");
            var apply = Get<Button>(window, "applyButton");
            var level = Get<Text>(window, "levelText");
            var xpText = Get<Text>(window, "xpText");
            var xpFill = Get<Image>(window, "xpFill");
            var skill = Get<Text>(window, "skillPointsText");
            var left = Get<Text>(window, "detailsLeft");
            var right = Get<Text>(window, "detailsRight");
            Action dump = () => Log("INFO " + string.Join(", ", Enumerable.Range(0, 5).Select(i => label(i).text + "=" + value(i).text)) +
                $", POINTS={points.text}, APPLY={(apply.interactable ? "on" : "off")}, {level.text}, {xpText.text} (fill {xpFill.fillAmount:0.##}), {skill.text}" +
                $"\nINFO left:  {Lines(left)}\nINFO right: {Lines(right)}");

            // C 키와 같은 경로로 연다
            hud.CloseWindows();
            hud.TogglePanel(2);
            Check(hud.panels[2].activeSelf, "STATS [C] opens with AbyssHUD.TogglePanel(2)");
            dump();
            Check(label(0).text == "STR" && label(1).text == "AGI" && label(4).text == "PER", "labels are STR..PER at runtime");
            Check(Enumerable.Range(0, 5).All(i => value(i).text == attributes.GetAttribute((AttributeType)i).ToString()), "values = CharacterAttributes");
            Check(level.text == "Level  " + progression.Level && xpText.text == $"XP  {progression.CurrentXP} / {progression.RequiredXP}", "Level / XP = PlayerProgression");
            Check(Lines(left).Contains($"HP  {stats.CurrentHealth} / {stats.MaxHealth}") && Lines(left).Contains($"MP  {stats.CurrentMana} / {stats.MaxMana}"), "details HP / MP = UnitStats");
            Check(Lines(right).Contains("RANGE  " + player.GetAttackRange()), "details RANGE = PlayerController.GetAttackRange()");
            Check(hud.manaText.text == (stats.MaxMana > 0 ? $"MP  {stats.CurrentMana} / {stats.MaxMana}" : "MP  -- / --"), "hotbar MP bar still shows UnitStats mana: " + hud.manaText.text);
            Shot(hud, "1-open");

            if (attributes.AttributePoints == 0)
            {
                int strength = attr(AttributeType.STR);
                plus(0).onClick.Invoke();
                Check(!plus(0).interactable && value(0).text == strength.ToString(), "0 points: '+' disabled and does nothing");
            }

            // 레벨업 -> 포인트 1
            int strength0 = attr(AttributeType.STR);
            int pointsBefore = attributes.AttributePoints;
            progression.AddExperience(progression.RequiredXP);
            Check(attributes.AttributePoints == pointsBefore + 1 && points.text == attributes.AttributePoints.ToString(), "level up: +1 point, POINTS refreshes");
            Check(level.text == "Level  " + progression.Level && skill.text == "Skill Point: " + progression.SkillPoints, "level up: Level / Skill Point refresh");

            // + 는 미리보기만
            int available = attributes.AttributePoints;
            plus(0).onClick.Invoke();
            Check(value(0).text == (strength0 + 1).ToString() && attr(AttributeType.STR) == strength0, $"'+' shows STR {strength0}->{strength0 + 1}, real STR stays {attr(AttributeType.STR)}");
            Check(points.text == (available - 1).ToString() && apply.interactable && value(0).color != value(1).color, "preview: POINTS -1, APPLY on, value highlighted");
            if (available == 1)
            {
                plus(1).onClick.Invoke();
                Check(!plus(1).interactable && value(1).text == attr(AttributeType.AGI).ToString(), "no points left: other '+' ignored");
            }
            dump();
            Shot(hud, "2-pending");
            minus(0).onClick.Invoke();
            Check(value(0).text == strength0.ToString() && points.text == available.ToString() && !apply.interactable && !minus(0).interactable,
                "'-' cancels only the temporary point; confirmed points cannot go lower");

            // APPLY: TrySpendPoint, 최대 HP 재계산 때 숫자/번쩍임 없음
            int vitality0 = attr(AttributeType.VIT);
            int maxHealth0 = stats.MaxHealth;
            int popups0 = Popups().Length;
            plus(2).onClick.Invoke();
            apply.onClick.Invoke();
            Check(attr(AttributeType.VIT) == vitality0 + 1 && attributes.AttributePoints == available - 1, $"APPLY: VIT {vitality0}->{attr(AttributeType.VIT)} via TrySpendPoint");
            Check(Lines(left).Contains("/ " + stats.MaxHealth), $"derived stats refresh after APPLY (max HP {maxHealth0}->{stats.MaxHealth})");
            Check(Popups().Length == popups0, "max HP recalculation shows no damage/heal number");
            apply.onClick.Invoke();
            apply.onClick.Invoke();
            Check(attr(AttributeType.VIT) == vitality0 + 1, "repeated APPLY clicks change nothing");

            // 닫으면 취소
            progression.AddExperience(progression.RequiredXP);
            int agility0 = attr(AttributeType.AGI);
            plus(1).onClick.Invoke();
            hud.TogglePanel(2);
            Check(!hud.panels[2].activeSelf, "window closes");
            hud.TogglePanel(2);
            Check(attr(AttributeType.AGI) == agility0 && value(1).text == agility0.ToString() && points.text == attributes.AttributePoints.ToString(),
                "closing without APPLY cancels the temporary point");

            // 연속 레벨업, 최대 레벨
            int levelEvents = 0;
            Action<int> countLevel = _ => levelEvents++;
            progression.LevelChanged += countLevel;
            int level0 = progression.Level;
            progression.AddExperience(1000000);
            progression.LevelChanged -= countLevel;
            dump();
            Check(progression.Level == PlayerProgression.MaxLevel && levelEvents == PlayerProgression.MaxLevel - level0, $"consecutive level ups {level0}->{progression.Level} ({levelEvents} events)");
            Check(xpText.text == "XP  MAX" && Mathf.Approximately(xpFill.fillAmount, 1f), "max level: XP MAX, full bar");
            Check(points.text == attributes.AttributePoints.ToString() && skill.text == "Skill Point: " + progression.SkillPoints, "points / skill points after many level ups");
            Shot(hud, "3-max-level");

            // 상한 30
            var serialized = new SerializedObject(attributes);
            serialized.FindProperty("strength").intValue = 29;
            serialized.ApplyModifiedProperties();
            window.Refresh();
            plus(0).onClick.Invoke();
            plus(0).onClick.Invoke();
            plus(0).onClick.Invoke();
            Check(value(0).text == "30" && !plus(0).interactable, "cap: preview stops at 30, '+' disabled");
            int beforeCap = attributes.AttributePoints;
            apply.onClick.Invoke();
            Check(attr(AttributeType.STR) == 30 && attributes.AttributePoints == beforeCap - 1, "cap: APPLY spends exactly one point");

            // 포인트 부족
            for (int i = 0; i < 100; i++)
                for (int row = 1; row < 5; row++)
                    plus(row).onClick.Invoke();
            int pending = Enumerable.Range(0, 5).Sum(i => int.Parse(value(i).text) - attributes.GetAttribute((AttributeType)i));
            Check(pending <= attributes.AttributePoints && points.text == (attributes.AttributePoints - pending).ToString(), $"pending {pending} never exceeds available {attributes.AttributePoints}");
            apply.onClick.Invoke();
            Check(Enumerable.Range(0, 5).All(i => attributes.GetAttribute((AttributeType)i) <= 30) && !apply.interactable, "APPLY all: every attribute <= 30");
            dump();

            // 장비 교체 -> 사거리
            var startWeapon = equipment.Weapon;
            var sword = AssetDatabase.LoadAssetAtPath<EquipmentItemData>("Assets/GameData/Equipment/IronSword.asset");
            var spear = AssetDatabase.LoadAssetAtPath<EquipmentItemData>("Assets/GameData/Equipment/TestSpear.asset");
            equipment.Equip(sword);
            Check(player.GetAttackRange() == 1 && Lines(right).Contains("RANGE  1") && Lines(right).Contains("WEAPON  " + sword.itemName), $"equip {sword.itemName}: range 1, window refreshes");
            equipment.Equip(spear);
            int spearRange = player.GetAttackRange();
            Check(spearRange == 2 && Lines(right).Contains("RANGE  2") && Lines(right).Contains("WEAPON  " + spear.itemName), $"equip {spear.itemName}: range 2, window refreshes");
            Vector3Int cell = player.CurrentCell;
            Check(CombatSystem.IsInAttackRange(cell, cell + new Vector3Int(2, 2, 0), spearRange) && CombatSystem.IsInAttackRange(cell, cell + new Vector3Int(-2, 1, 0), spearRange) &&
                  !CombatSystem.IsInAttackRange(cell, cell + new Vector3Int(3, 0, 0), spearRange) && !CombatSystem.IsInAttackRange(cell, cell, spearRange),
                "range 2 = 5x5 square with corners (same check TacticalOverlay uses)");
            if (startWeapon != null) equipment.Equip(startWeapon);

            // 데미지 / 회복 숫자
            // 안개 속 적은 숫자를 띄우지 않으므로 플레이어에게 보이는 적을 먼저 고른다
            var fog = UnityEngine.Object.FindAnyObjectByType<FogOfWar>();
            var enemy = EnemyController.AllEnemies.Where(e => e != null && e.GetComponent<UnitStats>() != null)
                .OrderByDescending(e => e.IsVisibleToPlayer(fog)).FirstOrDefault();
            bool enemyVisible = enemy != null && enemy.IsVisibleToPlayer(fog);
            if (enemy != null && !enemyVisible) Log("INFO no visible enemy; damage popups are hidden in fog, only values are checked");
            if (enemy != null)
            {
                var enemyStats = enemy.GetComponent<UnitStats>();
                var flash = enemy.GetComponent<UnitHitFlash>();
                int health = enemyStats.CurrentHealth;
                int lastTaken = -1, takenCount = 0, diedCount = 0;
                Action<int> onTaken = amount => { lastTaken = amount; takenCount++; };
                Action onDied = () => diedCount++;
                enemyStats.DamageTaken += onTaken;
                enemyStats.Died += onDied;

                int zero = enemyStats.ApplyCalculatedDamage(0) + enemyStats.ApplyCalculatedDamage(-5);
                Check(zero == 0 && takenCount == 0 && enemyStats.CurrentHealth == health, "0 / negative damage: returns 0, HP and events unchanged");

                int expected = Mathf.Min(27, health);
                int applied = enemyStats.ApplyCalculatedDamage(27);
                Check(applied == expected && lastTaken == expected && (!enemyVisible || Popups().Contains("-" + expected)), $"enemy takes 27: returns/shows '-{expected}' (HP {health}->{enemyStats.CurrentHealth})");
                Check(flash == null || Get<float>(flash, "flashTimeLeft") > 0f, "hit flash starts on DamageTaken");
                if (!enemyStats.IsDead)
                {
                    int remaining = enemyStats.CurrentHealth;
                    applied = enemyStats.ApplyCalculatedDamage(remaining + 53);
                    Check(applied == remaining && lastTaken == remaining && (!enemyVisible || Popups().Contains("-" + remaining)), $"overkill shows remaining HP '-{remaining}', not the calculated damage '-{remaining + 53}'");
                }
                Check(enemyStats.CurrentHealth == 0 && enemyStats.IsDead && diedCount == 1, "lethal hit leaves HP 0 and Died fires once");

                takenCount = 0;
                applied = enemyStats.ApplyCalculatedDamage(10);
                Check(applied == 0 && takenCount == 0 && diedCount == 1, "damage on a dead enemy: returns 0, no DamageTaken / Died");
                enemyStats.DamageTaken -= onTaken;
                enemyStats.Died -= onDied;
            }
            else Log("INFO no enemy found for the damage number check");
            stats.ApplyCalculatedDamage(10);
            Check(Popups().Contains("-10"), "player takes 10: shows '-10'");
            stats.Heal(4);
            Check(Popups().Contains("+4"), "player heals 4: shows '+4'");
            Log("INFO popups: " + string.Join(", ", Popups()));
        }

        // 배치 모드에는 Game 뷰가 없으므로 HUD를 잠시 카메라 공간으로 바꿔 메인 카메라를 PNG로 저장한다.
        static void Shot(AbyssHUD hud, string name)
        {
            if (!Application.isBatchMode) return;
            try
            {
                var canvas = hud.GetComponentInParent<Canvas>();
                var camera = Camera.main;
                var mode = canvas.renderMode;
                var texture = new RenderTexture(1600, 900, 24);
                camera.targetTexture = texture;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = Mathf.Max(camera.nearClipPlane + 0.5f, 1f);
                Canvas.ForceUpdateCanvases();
                camera.Render();
                RenderTexture.active = texture;
                var image = new Texture2D(1600, 900, TextureFormat.RGB24, false);
                image.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
                image.Apply();
                File.WriteAllBytes("Logs/stats-window-" + name + ".png", image.EncodeToPNG());
                RenderTexture.active = null;
                camera.targetTexture = null;
                canvas.renderMode = mode;
                UnityEngine.Object.Destroy(texture);
                Log("INFO screenshot Logs/stats-window-" + name + ".png");
            }
            catch (Exception error)
            {
                Log("INFO screenshot failed: " + error.Message);
            }
        }
    }
}

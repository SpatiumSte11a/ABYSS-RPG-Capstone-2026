using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Abyss.UI.Editor
{
    // Abyss UI > Validate UI Usability (Edit Mode)
    // 1. 연속 피격 글자 쌓기  2. 장비 비교 툴팁  3. 핫바 칸끼리 끌어서 옮기기
    // 임시 오브젝트는 미리보기 장면에만 만들고 Play Mode는 쓰지 않는다. 실제 마우스 입력 대신 이벤트 함수를 직접 부른다.
    public static class UIUsabilityChecks
    {
        private static int checks;
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        private static void Check(bool value, string message)
        {
            checks++;
            if (!value) throw new Exception("UI usability check failed: " + message);
        }

        private static object Get(object target, string field) => target.GetType().GetField(field, Private).GetValue(target);
        private static void SetField(object target, string field, object value) => target.GetType().GetField(field, Private).SetValue(target, value);
        private static void Call(object target, string method, params object[] args) =>
            target.GetType().GetMethod(method, Private | BindingFlags.Public).Invoke(target, args);

        private static void Set(UnityEngine.Object target, string field, object value)
        {
            var data = new SerializedObject(target);
            var property = data.FindProperty(field);
            if (value is UnityEngine.Object reference) property.objectReferenceValue = reference;
            else if (value is int number) property.intValue = number;
            else if (value is bool flag) property.boolValue = flag;
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        [MenuItem("Abyss UI/Validate UI Usability (Edit Mode)")]
        public static void Run()
        {
            if (EditorApplication.isPlaying) throw new Exception("Exit Play Mode before validating.");
            checks = 0;
            var scene = EditorSceneManager.NewPreviewScene();
            var created = new List<UnityEngine.Object>();
            GameObject hud = null;
            var turnManagerInstance = typeof(TurnManager).GetProperty("Instance");
            var savedTurnManager = TurnManager.Instance;
            try
            {
                CheckPopups(scene);
                CheckTooltip(scene, created);
                hud = PrefabUtility.LoadPrefabContents("Assets/Prefabs/AbyssHUD.prefab");
                CheckHotbar(scene, hud, created, turnManagerInstance);
            }
            finally
            {
                turnManagerInstance.SetValue(null, savedTurnManager);
                if (hud != null) PrefabUtility.UnloadPrefabContents(hud);
                foreach (var obj in created) if (obj != null) UnityEngine.Object.DestroyImmediate(obj);
                EditorSceneManager.ClosePreviewScene(scene);
            }
            Debug.Log("UI_USABILITY_CHECKS_PASS: " + checks + " edit-mode checks; preview scene only, no Play Mode.");
            // 피격 글자 내용·안개·쿨타임 테두리는 기존 검사로 다시 확인한다
            CombatFeedbackChecks.Run();
        }

        // ---- 1. 연속 피격 글자 ----
        private static void CheckPopups(UnityEngine.SceneManagement.Scene scene)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<FloatingText>("Assets/Prefabs/FloatingText.prefab");
            var owner = new GameObject("Popup owner");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(owner, scene);
            var stats = owner.AddComponent<UnitStats>();
            Call(stats, "Awake");
            var text = owner.AddComponent<UnitDamageText>();
            Set(text, "stats", stats);
            float gap = (float)Get(text, "stackGap");
            Check(gap > 0f && gap <= 0.25f, "stack gap is on by default and small: " + gap);
            var active = (List<FloatingText>)Get(text, "activePopups");

            FloatingText Spawn(string label, int extraLines)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab.gameObject, scene);
                go.transform.position = new Vector3(2f, 1.2f + extraLines * 0.45f * 0.5f, 0f);
                var popup = go.GetComponent<FloatingText>();
                popup.Show(label, Color.red);
                Call(text, "StackAbove", popup);
                return popup;
            }
            const float eps = 0.0001f;

            var first = Spawn("-5", 0);
            Check(active.Count == 1 && first.WorldHeight > 0f, "first popup measured " + first.WorldHeight);
            Vector3 firstStart = first.transform.position;
            // 이미 0.3초 떠올라 있던 글자처럼 만든다
            SetField(first, "elapsed", 0.3f);
            first.transform.position += Vector3.up * 0.1f;
            float firstRise = first.transform.position.y - firstStart.y;

            var crit = Spawn("CRITICAL\nBLOCK\n<size=14>-7</size>", 2);
            Check(crit.WorldHeight > first.WorldHeight * 2f, "multi-line popup is measured taller");
            Check(Mathf.Abs(crit.transform.position.y - (1.2f + 0.45f)) < eps, "newest popup stays at its normal position");
            Check(first.StartBottom >= crit.StartTop + gap - eps, "older popup moved above the multi-line one with the gap");
            Check((float)Get(first, "elapsed") == 0.3f, "shifting keeps elapsed time (fade/rise not reset)");
            Check(Mathf.Abs(first.transform.position.y - ((Vector3)Get(first, "startPosition")).y - firstRise) < eps,
                "start and current position moved together (Update keeps the layout)");
            float shift = ((Vector3)Get(first, "startPosition")).y - firstStart.y;
            Check(Mathf.Abs(shift * 32f - Mathf.Round(shift * 32f)) < 0.01f, "shift is snapped to whole pixels: " + shift);

            var third = Spawn("-3", 0);
            Check(crit.StartBottom >= third.StartTop + gap - eps && first.StartBottom >= crit.StartTop + gap - eps,
                "three popups stacked without overlap");
            Check(active.Count == 3 && active[0] == third && active[2] == first, "one popup per hit, newest first");

            // 끝난 글자와 사라진 글자는 다음 글자 때 목록에서 빠지고 움직이지 않는다
            SetField(first, "elapsed", 10f);
            float firstY = first.transform.position.y;
            UnityEngine.Object.DestroyImmediate(crit.gameObject);
            var fourth = Spawn("+4", 0);
            Check(active.Count == 2 && active[0] == fourth && active[1] == third, "expired/destroyed refs dropped on spawn");
            Check(first.transform.position.y == firstY, "expired popup not moved");
            Check(third.StartBottom >= fourth.StartTop + gap - eps, "remaining popup restacked over the new one");

            // 유닛이 죽어 꺼져도 이미 띄운 글자는 남는다(유닛의 자식도 아니다)
            Call(text, "OnDisable"); // 편집 모드에서는 OnDisable이 자동으로 불리지 않는다
            Check(active.Count == 0 && third != null && fourth != null && third.transform.parent == null, "owner disable clears refs only");
        }

        // ---- 2. 장비 비교 툴팁 ----
        private static void CheckTooltip(UnityEngine.SceneManagement.Scene scene, List<UnityEngine.Object> created)
        {
            EquipmentItemData Gear(string name, EquipmentSlot slot, Action<EquipmentItemData> setup = null)
            {
                var gear = ScriptableObject.CreateInstance<EquipmentItemData>();
                gear.itemName = name;
                gear.slot = slot;
                setup?.Invoke(gear);
                created.Add(gear);
                return gear;
            }
            var bronze = Gear("Bronze Sword", EquipmentSlot.Weapon, g => { g.baseDamage = 5; g.bonusAttribute = AttributeType.STR; g.attributeBonus = 2; g.accuracyBonus = 5; });
            var iron = Gear("Iron Sword", EquipmentSlot.Weapon, g => { g.baseDamage = 8; g.bonusAttribute = AttributeType.STR; g.attributeBonus = 4; g.critChanceBonus = 3; });
            var staff = Gear("Oak Staff", EquipmentSlot.Weapon, g => { g.baseDamage = 5; g.attackRange = 3; g.bonusAttribute = AttributeType.WIS; g.attributeBonus = 3; g.accuracyBonus = 5; });
            var twin = Gear("Bronze Sword", EquipmentSlot.Weapon, g => { g.baseDamage = 5; g.bonusAttribute = AttributeType.STR; g.attributeBonus = 2; g.accuracyBonus = 5.001f; });
            var mail = Gear("Chain Mail", EquipmentSlot.Body, g => { g.armor = 4; g.dodgeBonus = 2; });
            var plate = Gear("Plate", EquipmentSlot.Body, g => { g.armor = 6; });
            var helm = Gear("Cap", EquipmentSlot.Helmet, g => { g.armor = 1; });
            var ruby = Gear("Ruby Ring", EquipmentSlot.Ring, g => { g.bonusAttribute = AttributeType.AGI; g.attributeBonus = 1; });
            var opal = Gear("Opal Ring", EquipmentSlot.Ring2, g => { g.bonusAttribute = AttributeType.PER; g.attributeBonus = 2; g.critChanceBonus = 1; });

            var go = new GameObject("Equipment");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, scene);
            var worn = go.AddComponent<EquipmentManager>();
            worn.Equip(bronze, EquipmentSlot.Weapon);
            worn.Equip(mail, EquipmentSlot.Body);
            worn.Equip(ruby, EquipmentSlot.Ring);
            var before = Enum.GetValues(typeof(EquipmentSlot)).Cast<EquipmentSlot>().Select(worn.GetItem).ToArray();
            int changed = 0;
            worn.EquipmentChanged += () => changed++;
            const string Gain = "<color=#7FE08A>", Loss = "<color=#FF7A7A>";
            var zero = new Regex(@"[+-]0(%|<)");

            string text = ItemTooltipText.Build(null, iron, worn);
            Check(text.StartsWith(ItemTooltipText.Build(null, iron)), "own details stay first");
            Check(text.Contains("vs Bronze Sword"), "heading names the equipped item");
            Check(text.Contains(Gain + "Damage  +3<") && text.Contains(Gain + "STR  +2<") && text.Contains(Gain + "Critical chance  +3%<"),
                "same-attribute and stat gains are green +");
            Check(text.Contains(Loss + "Accuracy  -5%<"), "stat missing on the new item is a red loss");
            Check(!text.Contains("Range  +") && !text.Contains("Range  -") && !zero.IsMatch(text), "no +0 rows");

            text = ItemTooltipText.Build(null, staff, worn);
            Check(text.Contains(Loss + "STR  -2<") && text.Contains(Gain + "WIS  +3<") && text.Contains(Gain + "Range  +2<"),
                "different attributes: old one lost, new one gained");

            text = ItemTooltipText.Build(null, plate, worn);
            Check(text.Contains("vs Chain Mail") && text.Contains(Gain + "Armor  +2<") && text.Contains(Loss + "Dodge  -2%<"), "armor: removed dodge shown");
            Check(!text.Contains("Damage"), "no weapon rows for armor");

            text = ItemTooltipText.Build(null, twin, worn);
            Check(Regex.Matches(text, "No stat change").Count == 1 && !text.Contains(Gain) && !text.Contains(Loss), "unchanged gear: one 'No stat change'");

            text = ItemTooltipText.Build(null, helm, worn);
            Check(!text.Contains("vs ") && !text.Contains(Gain), "empty slot: no comparison");

            // 반지: 두 칸을 각각. 같은 반지를 두 칸에 낀 경우도 따로
            text = ItemTooltipText.Build(null, opal, worn);
            Check(text.Contains("Ring1 vs Ruby Ring") && !text.Contains("Ring2 vs "), "ring compares only the occupied slot");
            Check(text.Contains(Loss + "AGI  -1<") && text.Contains(Gain + "PER  +2<"), "ring1 delta");
            Check(changed == 0 && Enum.GetValues(typeof(EquipmentSlot)).Cast<EquipmentSlot>().Select(worn.GetItem).SequenceEqual(before),
                "building tooltips never equips, unequips or fires EquipmentChanged");
            worn.Equip(ruby, EquipmentSlot.Ring2);
            before = Enum.GetValues(typeof(EquipmentSlot)).Cast<EquipmentSlot>().Select(worn.GetItem).ToArray();
            changed = 0;
            text = ItemTooltipText.Build(null, opal, worn);
            Check(Regex.Matches(text, "vs Ruby Ring").Count == 2 && Regex.Matches(text, Regex.Escape(Gain + "PER  +2<")).Count == 2,
                "same ring in both slots: two independent sections");
            Check(ItemTooltipText.Build(null, ruby, worn).Contains("Ring1 vs Ruby Ring"), "Ring-type candidate also shows both slots");

            // 장착한 장비 툴팁, 소모품, 장비 관리자 없음
            Check(!ItemTooltipText.Build(null, bronze).Contains("vs "), "equipped item tooltip has no self comparison");
            var potion = ScriptableObject.CreateInstance<ItemData>();
            created.Add(potion);
            potion.displayName = "Potion";
            potion.healAmount = 20;
            potion.description = "Heals.";
            Check(ItemTooltipText.Build(potion, null, worn) == ItemTooltipText.Build(potion, null), "consumable text unchanged");
            Check(!ItemTooltipText.Build(potion, null).Contains("x1"), "no quantity in tooltip");
            Check(ItemTooltipText.Build(null, iron, null) == ItemTooltipText.Build(null, iron), "missing manager shows normal details");

            Check(changed == 0 && Enum.GetValues(typeof(EquipmentSlot)).Cast<EquipmentSlot>().Select(worn.GetItem).SequenceEqual(before),
                "ring tooltips (same ring in both slots) do not change equipment");
        }

        // ---- 3. 핫바 칸끼리 옮기기 ----
        private static void CheckHotbar(UnityEngine.SceneManagement.Scene scene, GameObject hudRoot, List<UnityEngine.Object> created, PropertyInfo turnManagerInstance)
        {
            var hud = hudRoot.GetComponentInChildren<AbyssHUD>(true);
            var hotbar = hud.itemHotbar;
            Check(hotbar != null && hud.slots.Length == 9, "HUD prefab has 9 slots and an ItemHotbar");
            var slots = hud.slots;
            for (int i = 0; i < slots.Length; i++) slots[i].Bind(hud, i);
            // 프리팹에 저장된 창 상태와 상관없이 모두 닫힌 상태에서 시작한다(불러온 프리팹 내용만 바꾸고 저장하지 않는다)
            foreach (var panel in hud.panels) panel.SetActive(false);
            hud.picker.SetActive(false);
            if (hud.gameMenu != null) hud.gameMenu.SetActive(false);

            // 내 턴, 살아 있음, 멈춤 상태의 플레이어
            var player = new GameObject("Player");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(player, scene);
            var stats = player.AddComponent<UnitStats>();
            Set(stats, "maxMana", 10);
            Call(stats, "Awake");
            var controller = player.AddComponent<PlayerController>();
            var actions = player.AddComponent<InventoryActions>();
            Set(actions, "player", controller);
            Set(actions, "stats", stats);
            var bridge = (InventoryUIBridge)Get(hotbar, "inventory");
            SetField(bridge, "actions", actions);
            var turns = player.AddComponent<TurnManager>();
            turnManagerInstance.SetValue(null, turns);
            Check(hud.CanEditHotbar(false), "fixture: player can act");

            UISkillData Skill(string id)
            {
                var skill = ScriptableObject.CreateInstance<UISkillData>();
                skill.skillId = id;
                skill.displayName = id;
                created.Add(skill);
                return skill;
            }
            ItemData Potion(string name)
            {
                var item = ScriptableObject.CreateInstance<ItemData>();
                item.displayName = name;
                item.healAmount = 5;
                created.Add(item);
                return item;
            }
            UISkillData a = Skill("check.a"), b = Skill("check.b");
            ItemData red = Potion("Red"), blue = Potion("Blue");
            hud.availableSkills = new[] { a, b };
            hud.AssignSkill(0, a);
            hud.AssignSkill(1, b);
            var items = (ItemData[])Get(hotbar, "assigned");
            items[2] = red; // 수량 0인 등록 물약(ItemHotbar.Assign은 수량 0을 거부하므로 직접 넣는다)
            items[4] = blue;
            hotbar.Refresh();
            hud.SetSkillCooldown(a.skillId, 2, 3);
            hud.SetSkillCooldown(b.skillId, 0, 3);
            int requested = 0;
            hud.skillRequested.AddListener(_ => requested++);
            int hp = stats.CurrentHealth, mp = stats.CurrentMana;

            UnityEngine.Object Content(int i) => hotbar.HasItem(i) ? hotbar.ItemAt(i) : hud.GetAssignedSkill(i);
            UnityEngine.Object[] Snapshot() => Enumerable.Range(0, 9).Select(Content).ToArray();
            bool Exclusive() => Enumerable.Range(0, 9).All(i => !(hotbar.HasItem(i) && hud.GetAssignedSkill(i) != null));
            bool Dragging() => Get(hud, "draggingSlot") != null;
            Image Ghost(int i) => (Image)Get(slots[i], "dragIcon");
            // 편집 모드에서는 Destroy를 쓸 수 없으므로 끝내기 전에 아이콘 복사본을 직접 지운다
            void KillGhost(int i) { if (Ghost(i) != null) UnityEngine.Object.DestroyImmediate(Ghost(i).gameObject); }

            PointerEventData Begin(int from)
            {
                var data = new PointerEventData(null) { button = PointerEventData.InputButton.Left, pointerDrag = slots[from].gameObject };
                slots[from].OnBeginDrag(data);
                data.dragging = true;
                return data;
            }
            void Release(int from, int to, PointerEventData data)
            {
                if (to >= 0) slots[to].OnDrop(data);
                // 손을 뗀 칸이 끌기 시작한 칸이면 클릭도 함께 온다
                slots[to >= 0 ? to : from].OnPointerClick(data);
                KillGhost(from);
                slots[from].OnEndDrag(data);
            }
            void Drag(int from, int to) { var data = Begin(from); Release(from, to, data); }

            // 시작
            var start = Begin(0);
            var ghost = Ghost(0);
            Check(ghost != null && !ghost.raycastTarget && ghost.sprite == slots[0].icon.sprite && ghost.transform.parent == slots[0].GetComponentInParent<Canvas>().rootCanvas.transform,
                "ghost is a temporary non-raycast copy on the root canvas");
            Check(Dragging() && !start.eligibleForClick && (bool)typeof(AbyssHUD).GetProperty("HasMovementBlockingWindow", Private).GetValue(hud),
                "drag blocks movement and suppresses click");
            hud.RequestSkill(1);
            Check(requested == 0, "hotbar use is blocked while dragging");
            Release(0, -1, start);
            Check(!Dragging() && requested == 0, "outside release: cancelled, no click");

            // 스킬 <-> 스킬, 쿨타임은 skillId를 따라간다
            slots[0].PlayReadyGlow();
            slots[1].PlayReadyGlow();
            Check(slots[0].readyGlow.enabled && slots[1].readyGlow.enabled, "fixture: both slots glowing before the swap");
            Drag(0, 1);
            Check(Content(0) == b && Content(1) == a, "skill <-> skill");
            Check(hud.CooldownLeft(a) == 2 && slots[1].cooldownText.text == "2" && slots[0].cooldownText.text == "", "cooldown follows the skill");
            Check(!slots[0].readyGlow.enabled && !slots[1].readyGlow.enabled, "ready glow cancelled on both slots, no new flash");
            Check(requested == 0 && !Dragging(), "drop does not cast");

            // 스킬 <-> 아이템(수량 0)
            Drag(1, 2);
            Check(Content(1) == red && Content(2) == a && Exclusive(), "skill <-> item, mutually exclusive");
            Check(slots[1].itemCount.text == "x0" && Mathf.Approximately(slots[1].icon.color.a, 0.35f) && slots[1].cooldownText.text == "",
                "depleted potion keeps x0 and dim icon");
            Check(slots[2].cooldownText.text == "2" && slots[2].itemCount.text == "", "skill shows its cooldown in the new slot");

            // 아이템 <-> 아이템, 빈 칸으로 이동
            Drag(1, 4);
            Check(Content(1) == blue && Content(4) == red, "item <-> item");
            Drag(2, 3);
            Check(Content(2) == null && Content(3) == a && slots[2].skillName.text == "+ Assign", "move into empty slot");
            Drag(4, 7);
            Check(Content(4) == null && Content(7) == red && slots[7].itemCount.text == "x0", "move potion into empty slot");

            // 바뀌지 않아야 하는 경우
            var snapshot = Snapshot();
            Drag(3, 3);
            Check(Snapshot().SequenceEqual(snapshot) && requested == 0, "self drop is a no-op without click");
            var empty = Begin(2);
            Check(Ghost(2) == null && !Dragging(), "empty slot cannot be dragged");
            Release(2, 3, empty);
            Check(Snapshot().SequenceEqual(snapshot), "empty drag changes nothing");
            Check(!hud.SwapSlots(0, 9) && !hud.SwapSlots(-1, 0) && !hud.SwapSlots(3, 3) && Snapshot().SequenceEqual(snapshot), "bad indexes rejected");

            var other = new GameObject("Other HUD");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(other, scene);
            var data = Begin(0);
            slots[0].DropOnHotbar(other.AddComponent<AbyssHUD>(), 1);
            slots[0].DropOnHotbar(hud, 12);
            Release(0, -1, data);
            Check(Snapshot().SequenceEqual(snapshot), "other HUD / out-of-range drop ignored");

            data = Begin(0);
            KillGhost(0);
            slots[0].CancelDrag(); // Esc와 같은 경로
            slots[1].OnDrop(data);
            Check(!Dragging() && Snapshot().SequenceEqual(snapshot), "cancelled drag cannot drop");
            slots[0].OnEndDrag(data);

            data = Begin(0);
            KillGhost(0);
            Call(hud, "OnDisable");
            slots[1].OnDrop(data);
            Check(!Dragging() && Snapshot().SequenceEqual(snapshot), "HUD disable cancels");
            slots[0].OnEndDrag(data);

            data = Begin(3);
            KillGhost(3);
            Call(slots[3], "OnDisable");
            slots[1].OnDrop(data);
            Check(!Dragging() && Snapshot().SequenceEqual(snapshot), "source disable cancels");
            slots[3].OnEndDrag(data);

            data = Begin(0);
            KillGhost(0);
            slots[0].Bind(hud, 0);
            slots[1].OnDrop(data);
            Check(!Dragging() && Snapshot().SequenceEqual(snapshot), "rebinding the source slot cancels");
            slots[0].OnEndDrag(data);

            // 플레이어가 바뀌면(InventoryUIBridge.Unbind) 이전 플레이어로 시작한 끌기를 취소한다
            data = Begin(0);
            KillGhost(0);
            Call(bridge, "Unbind");
            SetField(bridge, "actions", actions);
            slots[1].OnDrop(data);
            Check(!Dragging() && Snapshot().SequenceEqual(snapshot), "player rebind cancels the drag");
            slots[0].OnEndDrag(data);

            // 시작한 뒤 등록이 바뀌면(스킬 재연결 등) 덮어쓰지 않는다
            data = Begin(0);
            hud.AssignSkill(0, a);
            Release(0, 1, data);
            Check(Content(0) == a && Content(1) == blue, "source changed mid-drag: no swap");
            hud.AssignSkill(0, b);
            snapshot = Snapshot();

            // 내 턴이 끝나면 시작도, 놓기도 안 된다
            data = Begin(0);
            typeof(TurnManager).GetProperty("CurrentState").SetValue(turns, TurnState.EnemyTurn);
            Release(0, 1, data);
            Check(Snapshot().SequenceEqual(snapshot), "turn lost mid-drag: no swap");
            data = Begin(0);
            Check(Ghost(0) == null && !Dragging() && !data.eligibleForClick, "enemy turn: drag rejected and no click after");
            Release(0, 1, data);
            typeof(TurnManager).GetProperty("CurrentState").SetValue(turns, TurnState.PlayerTurn);

            // 인벤토리 창이 열려 있어도 되지만, 스킬 고르기 중에는 안 된다
            hud.panels[0].SetActive(true);
            Check(hud.IsWindowOpen && hud.CanEditHotbar(false), "open inventory window does not block reordering");
            Drag(0, 3);
            Check(Content(0) == a && Content(3) == b, "swap while inventory is open");
            hud.panels[0].SetActive(false);
            SetField(hud, "editingSlot", 5);
            Check(!hud.CanEditHotbar(false), "skill picker open blocks reordering");
            SetField(hud, "editingSlot", -1);

            // 자원·턴·수량 변화 없음, 다음 진짜 클릭은 동작
            Check(stats.CurrentHealth == hp && stats.CurrentMana == mp && turns.CanPlayerAct && bridge.CountOf(red) == 0 && requested == 0,
                "no HP/MP/turn/count change and no cast from any drag");
            hud.SetSkillCooldown(b.skillId, 1, 3);
            Check(hud.CooldownLeft(b) == 1 && slots[3].cooldownText.text == "1", "cooldown timer kept after swaps");
            hud.SetSkillCooldown(b.skillId, 0, 3);
            slots[3].StopReadyGlow();
            slots[3].OnPointerClick(new PointerEventData(null) { button = PointerEventData.InputButton.Left });
            Check(requested == 1, "next genuine click uses the skill");

            // 기존 등록 경로는 그대로: 스킬 직접 등록은 아이템을 지운다
            hud.AssignSkill(7, a);
            Check(!hotbar.HasItem(7) && Content(7) == a && Exclusive(), "AssignSkill still clears the item in that slot");

            // 프리셋 3개: 칸 등록은 따로이고, 바꿔도 턴·MP·수량·재사용 대기는 그대로다
            UnityEngine.Object[] first = Snapshot();
            hud.SetSkillCooldown(a.skillId, 2, 3);
            Check(hud.SelectHotbarPreset(1) && hud.ActivePreset == 1 && Snapshot().All(content => content == null) && hud.presetButtons[1].GetComponent<ButtonPressOffset>().IsLatched && !hud.presetButtons[0].GetComponent<ButtonPressOffset>().IsLatched && !hud.presetOutlines[1].enabled && !hud.presetOutlines[0].enabled, "preset 2 starts empty and stays pressed, old outlines stay off");
            hud.AssignSkill(0, a);
            Check(slots[0].cooldownText.text == "2" && hud.CooldownLeft(a) == 2, "cooldown is shared across presets");
            Check(hud.SelectHotbarPreset(0) && Snapshot().SequenceEqual(first) && hud.SelectHotbarPreset(1) && Content(0) == a, "presets keep their own assignments");
            typeof(TurnManager).GetProperty("CurrentState").SetValue(turns, TurnState.EnemyTurn);
            Check(!hud.SelectHotbarPreset(2) && hud.ActivePreset == 1, "enemy turn rejects the switch");
            typeof(TurnManager).GetProperty("CurrentState").SetValue(turns, TurnState.PlayerTurn);
            SetField(hud, "editingSlot", 5);
            Check(!hud.SelectHotbarPreset(2) && hud.ActivePreset == 1, "skill picker rejects the switch");
            SetField(hud, "editingSlot", -1);
            Check(hud.SelectHotbarPreset(0) && stats.CurrentHealth == hp && stats.CurrentMana == mp && turns.CanPlayerAct, "switching costs no turn, HP or MP");
        }
    }
}

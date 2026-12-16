using System;
using System.Linq;
using System.Reflection;
using Abyss.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 핫바 짧은 툴팁과 클래스별 무기 규칙 편집 모드 검사. 임시 오브젝트는 미리보기 장면에만 만들고, 에셋·씬은 읽기만 한다.
public static class HotbarWeaponChecks
{
    private static readonly BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static int checks;

    private static void Check(bool value, string message)
    {
        checks++;
        if (!value) throw new Exception("Hotbar / weapon check failed: " + message);
    }

    private static void Link(UnityEngine.Object obj, string name, UnityEngine.Object value)
    {
        var data = new SerializedObject(obj);
        data.FindProperty(name).objectReferenceValue = value;
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void Call(object target, string method) => target.GetType().GetMethod(method, Private).Invoke(target, null);

    [MenuItem("Abyss UI/Validate Hotbar Tooltip + Weapon Rules (Edit Mode)")]
    public static void Run()
    {
        if (EditorApplication.isPlaying) throw new Exception("Exit Play Mode before validating.");
        checks = 0;
        CheckMatrix();
        CheckWeaponAssets();
        CheckReserveWeapon();
        CheckHotbarTooltip();
        Debug.Log("HOTBAR_WEAPON_CHECKS_PASS: " + checks + " edit-mode checks; preview scene only, no Play Mode.");
    }

    // 맵 이동 직후: 핫바 복원은 끝났지만 HUD의 플레이어 탐색은 아직 끝나지 않은 순서를 재현한다.
    [MenuItem("Abyss UI/Validate Hotbar Transfer (Edit Mode)")]
    public static void CheckTransfer()
    {
        if (EditorApplication.isPlaying) throw new Exception("Exit Play Mode before validating.");
        checks = 0;
        var root = PrefabUtility.LoadPrefabContents("Assets/Prefabs/AbyssHUD.prefab");
        var player = new GameObject("Hotbar transfer validation");
        player.SetActive(false);
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(player, root.scene);
        var skill = ScriptableObject.CreateInstance<UISkillData>();
        var potion = ScriptableObject.CreateInstance<ItemData>();
        try
        {
            skill.skillId = "hotbar.transfer.test";
            skill.displayName = "Transfer skill";
            skill.effect = SkillEffect.SelfHeal;
            potion.healAmount = 1;
            var owner = player.AddComponent<PlayerSkills>();
            var stats = player.AddComponent<UnitStats>();
            Link(owner, "stats", stats);
            owner.Restore(new[] { skill }, Array.Empty<SkillCooldown>());

            var hud = root.GetComponent<AbyssHUD>();
            var bridge = root.GetComponent<SkillUIBridge>();
            var statsBridge = root.GetComponent<UnitStatsUIBridge>();
            Check(statsBridge.Bound == null, "player discovery has not finished");
            // RefreshRestoredSkills가 연결한 상태와 같은 값. 검사 중에는 창 목록을 새로 만들 필요가 없다.
            Link(bridge, "hud", hud);
            typeof(SkillUIBridge).GetField("skills", Private).SetValue(bridge, owner);
            var saved = new[] { new HotbarPreset(), new HotbarPreset(), new HotbarPreset() };
            for (int p = 0; p < saved.Length; p++)
            {
                saved[p].Skills[p] = skill;
                saved[p].Items[p + 3] = potion; // 소지 수량이 0이어도 등록은 남아야 한다.
            }
            hud.RestoreHotbar(saved, 2);
            for (int frame = 0; frame < 3; frame++) Call(bridge, "Update");

            void Matches(string stage)
            {
                var restored = new[] { new HotbarPreset(), new HotbarPreset(), new HotbarPreset() };
                Check(hud.CaptureHotbar(restored) == 2, stage + ": active preset 3 kept");
                for (int p = 0; p < saved.Length; p++)
                    for (int i = 0; i < PlayerSnapshot.HotbarSize; i++)
                        Check(restored[p].Skills[i] == saved[p].Skills[i] && restored[p].Items[i] == saved[p].Items[i],
                            stage + ": preset " + (p + 1) + ", slot " + (i + 1));
            }
            Matches("waiting for player");
            typeof(UnitStatsUIBridge).GetField("bound", Private).SetValue(statsBridge, stats);
            Call(bridge, "Update");
            Matches("player found");
            Check(bridge.Skills == owner, "restored skill owner kept");
            Debug.Log("HOTBAR_TRANSFER_CHECKS_PASS: " + checks + " edit-mode checks; no Play Mode, nothing saved.");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(player);
            PrefabUtility.UnloadPrefabContents(root);
            UnityEngine.Object.DestroyImmediate(skill);
            UnityEngine.Object.DestroyImmediate(potion);
        }
    }

    // 클래스 x 무기 종류 x 공격 방식 전체 표
    private static void CheckMatrix()
    {
        Check((int)WeaponFamily.Unspecified == 0 && (int)WeaponFamily.Sword == 1 && (int)WeaponFamily.Dagger == 2 &&
              (int)WeaponFamily.Bow == 3 && (int)WeaponFamily.Staff == 4 && (int)WeaponFamily.Spear == 5, "stable WeaponFamily values");
        Check(new[] { AttackType.Melee, AttackType.Ranged, AttackType.Magic }.Select(t => (int)t).SequenceEqual(new[] { 0, 1, 2 }), "AttackType unchanged");
        foreach (SkillClass skillClass in Enum.GetValues(typeof(SkillClass)))
            foreach (WeaponFamily family in Enum.GetValues(typeof(WeaponFamily)))
                foreach (AttackType type in Enum.GetValues(typeof(AttackType)))
                {
                    bool expected =
                        (skillClass == SkillClass.Warrior && type == AttackType.Melee && (family == WeaponFamily.Sword || family == WeaponFamily.Spear)) ||
                        (skillClass == SkillClass.Rogue && type == AttackType.Melee && family == WeaponFamily.Dagger) ||
                        (skillClass == SkillClass.Archer && type == AttackType.Ranged && family == WeaponFamily.Bow) ||
                        (skillClass == SkillClass.Mage && type == AttackType.Magic && family == WeaponFamily.Staff);
                    Check(SkillWeaponRules.Allows(skillClass, type, family) == expected, skillClass + " / " + family + " / " + type);
                }

        var item = ScriptableObject.CreateInstance<EquipmentItemData>();
        try
        {
            foreach (SkillClass skillClass in Enum.GetValues(typeof(SkillClass)))
                Check(!SkillWeaponRules.Allows(skillClass, null), "bare hands rejected: " + skillClass);
            item.slot = EquipmentSlot.Weapon;
            item.attackType = AttackType.Melee;
            Check(item.weaponFamily == WeaponFamily.Unspecified && !SkillWeaponRules.Allows(SkillClass.Warrior, item) && !SkillWeaponRules.Allows(SkillClass.Rogue, item),
                "new / unclassified melee weapon is not treated as a sword or dagger");
            item.weaponFamily = WeaponFamily.Sword;
            Check(SkillWeaponRules.Allows(SkillClass.Warrior, item), "main-hand sword allowed");
            item.slot = EquipmentSlot.OffHand;
            item.isShield = true;
            Check(!SkillWeaponRules.Allows(SkillClass.Warrior, item), "same data in the off-hand slot does not count");
        }
        finally { UnityEngine.Object.DestroyImmediate(item); }
    }

    // 실제 주무기 에셋은 모두 분류되어 있어야 한다. 도적용 Bronze Dagger도 확인한다.
    private static void CheckWeaponAssets()
    {
        EquipmentItemData Load(string path) => AssetDatabase.LoadAssetAtPath<EquipmentItemData>("Assets/GameData/Equipment/" + path);
        var spear = Load("TestSpear.asset");
        var bow = Load("Weapons/Bow_Bronze.asset");
        var staff = Load("Weapons/Staff_Bronze.asset");
        var shield = Load("WoodenShield.asset");
        Check(spear.weaponFamily == WeaponFamily.Spear && spear.attackType == AttackType.Melee && spear.slot == EquipmentSlot.Weapon && spear.baseDamage == 25 && spear.attackRange == 2,
            "TestSpear = Spear, other fields kept");
        Check(bow.weaponFamily == WeaponFamily.Bow && bow.attackType == AttackType.Ranged && bow.baseDamage == 12 && bow.attackRange == 4, "Bow_Bronze = Bow, other fields kept");
        Check(staff.weaponFamily == WeaponFamily.Staff && staff.attackType == AttackType.Magic && staff.baseDamage == 10 && staff.attackRange == 3, "Staff_Bronze = Staff, other fields kept");
        Check(shield.slot == EquipmentSlot.OffHand && shield.weaponFamily == WeaponFamily.Unspecified, "shield stays unclassified off-hand");
        Check(SkillWeaponRules.Allows(SkillClass.Warrior, spear) && SkillWeaponRules.Allows(SkillClass.Archer, bow) && SkillWeaponRules.Allows(SkillClass.Mage, staff) &&
              !SkillWeaponRules.Allows(SkillClass.Rogue, spear), "real weapons match their class only");

        int daggers = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:EquipmentItemData"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var item = AssetDatabase.LoadAssetAtPath<EquipmentItemData>(path);
            if (item == null || item.slot != EquipmentSlot.Weapon) continue;
            Check(item.weaponFamily != WeaponFamily.Unspecified, "main-hand weapon has a family (classify it in the Inspector): " + path);
            if (item.weaponFamily == WeaponFamily.Dagger) daggers++;
        }
        Check(daggers == 1, "exactly one Dagger main-hand asset (Bronze Dagger)");
        CheckDagger(Load("Weapons/Dagger_Bronze.asset"), spear, bow, staff);
    }

    // Bronze Dagger: 기존 Daggers_Bronze 그림, 도적 스킬만 허용, Player 프리팹의 반환 목록·테스트 지급에 한 번씩
    private static void CheckDagger(EquipmentItemData dagger, params EquipmentItemData[] otherWeapons)
    {
        Check(dagger != null && dagger.itemName == "Bronze Dagger" && dagger.slot == EquipmentSlot.Weapon && dagger.attackType == AttackType.Melee &&
              dagger.weaponFamily == WeaponFamily.Dagger && dagger.baseDamage == 12 && dagger.attackRange == 1 &&
              dagger.bonusAttribute == AttributeType.AGI && dagger.attributeBonus == 1 && dagger.armor == 0 && !dagger.canBlock && !dagger.isShield,
            "Dagger_Bronze = main-hand melee Dagger, 12 damage, range 1, AGI +1");
        Check(SkillWeaponRules.Allows(SkillClass.Rogue, dagger) && !SkillWeaponRules.Allows(SkillClass.Warrior, dagger) &&
              !SkillWeaponRules.Allows(SkillClass.Archer, dagger) && !SkillWeaponRules.Allows(SkillClass.Mage, dagger), "dagger matches Rogue only");
        Check(otherWeapons.All(w => !SkillWeaponRules.Allows(SkillClass.Rogue, w)), "spear / bow / staff still reject Rogue skills");

        var item = AssetDatabase.LoadAssetAtPath<ItemData>("Assets/GameData/Items/Weapons/Dagger_Bronze.asset");
        var icon = AssetDatabase.LoadAllAssetsAtPath("Assets/Art/AbyssDungeon/Items/Weapons/SelectedWeapons.png").OfType<Sprite>()
            .FirstOrDefault(s => s.name == "Daggers_Bronze");
        Check(item != null && item.equipment == dagger && item.category == ItemCategory.Equipment && item.StackLimit == 1 &&
              item.DisplayName == "Bronze Dagger" && icon != null && item.icon == icon && !string.IsNullOrEmpty(item.description),
            "Dagger item uses the existing Daggers_Bronze sprite");

        var player = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Player/Player.prefab");
        var actions = player.GetComponentInChildren<InventoryActions>(true);
        var returns = new SerializedObject(actions).FindProperty("equipmentItems");
        var starter = new SerializedObject(player.GetComponentInChildren<InventoryTestItems>(true)).FindProperty("items");
        int returnCount = Enumerable.Range(0, returns.arraySize).Count(i => returns.GetArrayElementAtIndex(i).objectReferenceValue == item);
        var starterEntries = Enumerable.Range(0, starter.arraySize).Select(starter.GetArrayElementAtIndex)
            .Where(e => e.FindPropertyRelative("item").objectReferenceValue == item).ToArray();
        Check(actions.FindEquipmentItem(dagger) == item && returnCount == 1, "dagger is in the equipment return list once");
        Check(starterEntries.Length == 1 && starterEntries[0].FindPropertyRelative("count").intValue == 1, "dagger is in the test inventory once");
        Check(player.GetComponentInChildren<EquipmentManager>(true).Weapon != dagger, "dagger is not equipped automatically");

        // 장착 / 해제: 주무기 칸에만 들어가고, 장착 중에는 도적 스킬 무기로 인정된다
        var owner = new GameObject("Dagger equip validation") { hideFlags = HideFlags.HideAndDontSave };
        try
        {
            var equipment = owner.AddComponent<EquipmentManager>();
            Check(equipment.PreferredSlot(dagger) == EquipmentSlot.Weapon && EquipmentManager.Fits(dagger, EquipmentSlot.OffHand), "double-click uses the main hand; off-hand only as a reserve by drag");
            Check(equipment.Equip(dagger) && equipment.Weapon == dagger && SkillWeaponRules.MainHand(owner.transform) == dagger, "equip dagger");
            equipment.Unequip(EquipmentSlot.Weapon);
            Check(equipment.Weapon == null && SkillWeaponRules.MainHand(owner.transform) == null, "unequip dagger");
        }
        finally { UnityEngine.Object.DestroyImmediate(owner); }
    }

    // 보조 칸의 예비 무기: 꺼내기 전에는 보너스·막기를 주지 않고, 교체는 한 번에 일어나며, 방패 규칙은 그대로다
    private static void CheckReserveWeapon()
    {
        var sword = ScriptableObject.CreateInstance<EquipmentItemData>();
        sword.slot = EquipmentSlot.Weapon; sword.bonusAttribute = AttributeType.STR; sword.attributeBonus = 2; sword.armor = 1; sword.accuracyBonus = 3;
        var bow = ScriptableObject.CreateInstance<EquipmentItemData>();
        bow.slot = EquipmentSlot.Weapon; bow.bonusAttribute = AttributeType.AGI; bow.attributeBonus = 5; bow.armor = 4; bow.accuracyBonus = 7; bow.canBlock = true; bow.blockChanceBonus = 9; bow.isShield = true;
        var shield = ScriptableObject.CreateInstance<EquipmentItemData>();
        shield.slot = EquipmentSlot.OffHand; shield.isShield = true; shield.canBlock = true; shield.armor = 6; shield.blockChanceBonus = 10;
        var owner = new GameObject("Reserve weapon validation") { hideFlags = HideFlags.HideAndDontSave };
        try
        {
            var equipment = owner.AddComponent<EquipmentManager>();
            int changed = 0;
            equipment.EquipmentChanged += () => changed++;
            Check(EquipmentManager.Fits(bow, EquipmentSlot.OffHand) && EquipmentManager.Fits(shield, EquipmentSlot.OffHand) && !EquipmentManager.Fits(shield, EquipmentSlot.Weapon), "weapons and shields fit the off-hand; shields never fit the main hand");
            Check(equipment.Equip(sword) && equipment.Equip(bow, EquipmentSlot.OffHand) && equipment.HasReserveWeapon, "weapon dragged to the off-hand becomes the reserve");
            Check(equipment.GetAttributeBonus(AttributeType.AGI) == 0 && equipment.GetAttributeBonus(AttributeType.STR) == 2 && Mathf.Approximately(equipment.GetTotalArmor(), 1) &&
                  Mathf.Approximately(equipment.GetAccuracyBonus(), 3) && Mathf.Approximately(equipment.GetBlockChanceBonus(), 0) && !equipment.CanBlock() && !equipment.HasShield(), "reserve weapon gives no bonuses and no block");

            changed = 0;
            Check(equipment.SwapWeapons() && equipment.Weapon == bow && equipment.OffHand == sword && changed == 1, "swap exchanges both references with one event");
            Check(equipment.GetAttributeBonus(AttributeType.AGI) == 5 && equipment.GetAttributeBonus(AttributeType.STR) == 0 && Mathf.Approximately(equipment.GetTotalArmor(), 4) && equipment.CanBlock(), "bonuses follow the active weapon");
            equipment.Unequip(EquipmentSlot.Weapon);
            Check(equipment.SwapWeapons() && equipment.Weapon == sword && equipment.OffHand == null, "empty main hand is allowed");

            changed = 0;
            Check(!equipment.SwapWeapons() && equipment.Weapon == sword && changed == 0, "empty off-hand: swap fails without an event");
            Check(equipment.Equip(shield, EquipmentSlot.OffHand) && !equipment.HasReserveWeapon && equipment.CanBlock() && equipment.HasShield() && Mathf.Approximately(equipment.GetTotalArmor(), 7), "shield keeps its bonuses and block");
            changed = 0;
            Check(!equipment.SwapWeapons() && equipment.Weapon == sword && equipment.OffHand == shield && changed == 0, "shield never moves into the main hand");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(owner);
            UnityEngine.Object.DestroyImmediate(sword);
            UnityEngine.Object.DestroyImmediate(bow);
            UnityEngine.Object.DestroyImmediate(shield);
        }
    }

    // 핫바 툴팁: 실제 HUD 프리팹 연결을 읽고, 같은 컴포넌트로 만든 작은 임시 HUD에서 표시·갱신·닫기를 확인한다.
    private static void CheckHotbarTooltip()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/AbyssHUD.prefab");
        var prefabHud = prefab.GetComponentInChildren<AbyssHUD>(true);
        var prefabBridge = new SerializedObject(prefab.GetComponentInChildren<SkillUIBridge>(true));
        var prefabTooltipOwner = prefabBridge.FindProperty("tooltipOwner").objectReferenceValue as InventoryUIBridge;
        Check(prefabHud.slots.Length == 9 && prefabHud.slots.All(s => s != null) && prefabBridge.FindProperty("hud").objectReferenceValue == prefabHud &&
              prefabTooltipOwner != null, "HUD prefab: 9 hotbar slots, skill bridge uses the shared item tooltip");
        Check(prefabHud.presetButtons.Length == 3 && prefabHud.presetOutlines.Length == 3 && prefabHud.presetButtons.All(b => b != null) &&
              Enumerable.Range(0, 3).All(i => prefabHud.presetOutlines[i] != null && prefabHud.presetOutlines[i].gameObject == prefabHud.presetButtons[i].gameObject) &&
              new SerializedObject(prefabHud).FindProperty("inventoryBridge").objectReferenceValue == prefabTooltipOwner,
            "HUD prefab: 3 preset buttons with their outlines, R uses the inventory bridge");
        Check(prefabHud.presetButtons.All(b => !b.image.fillCenter && b.GetComponent<ButtonPressOffset>() != null) && prefabHud.presetOutlines.All(o => !o.enabled),
            "HUD prefab: preset frames have a see-through center, old outlines off, press offset present");
        Check(prefabHud.presetButtons[0].transform.parent.GetSiblingIndex() < prefabHud.panels[0].transform.GetSiblingIndex() &&
              prefabHud.presetButtons[0].transform.parent.GetSiblingIndex() < prefabHud.shortcuts[0].transform.GetSiblingIndex(),
            "HUD prefab: presets draw below windows and shortcut tooltips");
        var prefabText = new SerializedObject(prefabTooltipOwner).FindProperty("tooltipText").objectReferenceValue as Text;
        Check(prefabText != null && prefabText.supportRichText, "shared tooltip text supports the title style");

        var scene = EditorSceneManager.NewPreviewScene();
        var root = new GameObject("Hotbar tooltip validation", typeof(RectTransform));
        root.SetActive(false);
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
        var alpha = ScriptableObject.CreateInstance<UISkillData>();
        var beta = ScriptableObject.CreateInstance<UISkillData>();
        var potion = ScriptableObject.CreateInstance<ItemData>();
        try
        {
            alpha.skillId = "test.alpha"; alpha.displayName = "Alpha"; alpha.manaCost = 6; alpha.cooldownTurns = 2; alpha.description = "Long detail.";
            beta.skillId = "test.beta"; beta.displayName = "Beta"; beta.manaCost = 3; beta.cooldownTurns = 0;

            Text MakeText(Transform parent)
            {
                var go = new GameObject("Text", typeof(RectTransform));
                go.transform.SetParent(parent, false);
                var text = go.AddComponent<Text>();
                text.font = prefabText.font;
                text.supportRichText = true;
                return text;
            }
            var hud = root.AddComponent<AbyssHUD>();
            hud.panels = Array.Empty<GameObject>();
            hud.slots = new HotbarSlotView[9]; // HUD는 9칸 기준으로 대기 표시를 갱신한다
            for (int i = 0; i < hud.slots.Length; i++)
            {
                var slotObject = new GameObject("Slot " + i, typeof(RectTransform));
                slotObject.transform.SetParent(root.transform, false);
                var view = slotObject.AddComponent<HotbarSlotView>();
                view.icon = new GameObject("Icon", typeof(RectTransform)).AddComponent<Image>();
                view.icon.transform.SetParent(slotObject.transform, false);
                view.cooldown = new GameObject("Cooldown", typeof(RectTransform)).AddComponent<Image>();
                view.cooldown.transform.SetParent(slotObject.transform, false);
                view.skillName = MakeText(slotObject.transform);
                view.cooldownText = MakeText(slotObject.transform);
                view.Bind(hud, i);
                hud.slots[i] = view;
            }
            hud.availableSkills = new[] { alpha, beta };
            var itemHotbar = root.AddComponent<ItemHotbar>();
            hud.itemHotbar = itemHotbar;

            var area = new GameObject("Tooltip area", typeof(RectTransform));
            area.transform.SetParent(root.transform, false);
            ((RectTransform)area.transform).sizeDelta = new Vector2(2000, 2000);
            var tooltip = new GameObject("Tooltip", typeof(RectTransform));
            tooltip.transform.SetParent(area.transform, false);
            ((RectTransform)tooltip.transform).sizeDelta = new Vector2(240, 100);
            var tooltipText = MakeText(tooltip.transform);
            tooltip.SetActive(false);
            var inventory = root.AddComponent<InventoryUIBridge>();
            Link(inventory, "hud", hud);
            Link(inventory, "tooltip", tooltip.transform);
            Link(inventory, "tooltipText", tooltipText);
            var bridge = root.AddComponent<SkillUIBridge>();
            Link(bridge, "hud", hud);
            Link(bridge, "tooltipOwner", inventory);
            Call(bridge, "OnEnable"); // 편집 모드라 직접 구독시킨다(같은 HUD 이벤트)

            bool Showing() => tooltip.activeSelf;
            string Shown() => tooltipText.text;
            var hover = new PointerEventData(null);
            var drag = new PointerEventData(null) { dragging = true };

            Check(hud.AssignSkill(0, alpha) && hud.AssignSkill(1, beta), "test skills assigned");
            hud.slots[2].OnPointerEnter(hover);
            Check(hud.HoveredSlot == 2 && !Showing(), "empty slot shows no tooltip");
            hud.slots[2].OnPointerExit(hover);
            hud.slots[0].OnPointerEnter(drag);
            Check(hud.HoveredSlot == -1 && !Showing(), "no tooltip while dragging onto the hotbar");

            hud.slots[0].OnPointerEnter(hover);
            Check(Showing() && Shown() == SkillTooltipText.BuildHotbar(alpha, 0) && Shown().Split('\n').Length == 3 &&
                  Shown().EndsWith("MP  6\nCooldown  2 turns", StringComparison.Ordinal) && !Shown().Contains("detail"), "hover shows name / MP / cooldown only");
            Check(!hud.IsWindowOpen && !AbyssHUD.BlocksMovement && Mathf.Approximately(Time.timeScale, 1f), "hover opens no window, blocks no movement, keeps time");
            tooltipText.text = "UNCHANGED";
            bridge.RefreshHotbarTooltip();
            Check(Shown() == "UNCHANGED", "same slot / skill / cooldown: tooltip not rebuilt");
            hud.SetSkillCooldown(alpha.skillId, 2, 2);
            bridge.RefreshHotbarTooltip();
            Check(Shown().EndsWith("Cooldown  2 turns (2 left)", StringComparison.Ordinal), "remaining cooldown added, total kept");
            hud.SetSkillCooldown(alpha.skillId, 1, 2);
            bridge.RefreshHotbarTooltip();
            Check(Shown().EndsWith("Cooldown  2 turns (1 left)", StringComparison.Ordinal), "cooldown change refreshes");
            hud.SetSkillCooldown(alpha.skillId, 0, 2);
            bridge.RefreshHotbarTooltip();
            Check(Shown().EndsWith("Cooldown  2 turns", StringComparison.Ordinal), "finished cooldown drops the remaining part");

            hud.slots[0].OnPointerExit(hover);
            Check(!Showing() && hud.HoveredSlot == -1, "pointer exit hides immediately");
            hud.slots[1].OnPointerEnter(hover);
            Check(Showing() && Shown().EndsWith("MP  3\nCooldown  None", StringComparison.Ordinal), "next slot shows its own skill");
            hud.AssignSkill(1, null);
            bridge.RefreshHotbarTooltip();
            Check(!Showing(), "clearing the hovered slot hides the tooltip");
            hud.AssignSkill(1, alpha);
            bridge.RefreshHotbarTooltip();
            Check(Showing() && Shown().StartsWith("<size=20><color=#DFD6FF>Alpha", StringComparison.Ordinal), "assigning while hovered shows the new skill");
            var items = (ItemData[])typeof(ItemHotbar).GetField("assigned", Private).GetValue(itemHotbar);
            items[1] = potion;
            bridge.RefreshHotbarTooltip();
            Check(!Showing(), "consumable item slot: no stale skill tooltip");
            items[1] = null;

            // 다른 칸의 툴팁(인벤토리 아이템)은 핫바 쪽에서 지우지 않는다
            hud.slots[1].OnPointerExit(hover);
            inventory.ShowTooltipText("ITEM", (RectTransform)hud.slots[2].transform);
            bridge.RefreshHotbarTooltip();
            Check(Showing() && Shown() == "ITEM", "item tooltip left untouched by the hotbar bridge");
            inventory.HideTooltip();

            hud.slots[0].OnPointerEnter(hover);
            hud.slots[0].OnPointerClick(new PointerEventData(null) { button = PointerEventData.InputButton.Middle });
            Check(!Showing() && hud.HoveredSlot == -1, "click closes the tooltip");
            hud.slots[0].OnPointerEnter(hover);
            Call(hud.slots[0], "OnDisable");
            Check(!Showing() && hud.HoveredSlot == -1, "disabled slot hides the tooltip");
            hud.slots[0].OnPointerEnter(hover);
            Call(hud, "OnDisable");
            Check(!Showing() && hud.HoveredSlot == -1, "disabled HUD hides the tooltip");
            hud.slots[0].OnPointerEnter(hover);
            Check(Showing(), "tooltip shown before the bridge is disabled");
            Call(bridge, "OnDisable");
            Check(!Showing(), "disabled / destroyed bridge hides the tooltip");
            hud.slots[0].OnPointerExit(hover);
            hud.slots[1].OnPointerEnter(hover);
            Check(!Showing(), "unsubscribed bridge shows nothing");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
            UnityEngine.Object.DestroyImmediate(alpha);
            UnityEngine.Object.DestroyImmediate(beta);
            UnityEngine.Object.DestroyImmediate(potion);
            EditorSceneManager.ClosePreviewScene(scene);
        }
    }
}

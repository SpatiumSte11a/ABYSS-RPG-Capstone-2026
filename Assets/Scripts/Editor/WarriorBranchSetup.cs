using System;
using System.Linq;
using Abyss.UI;
using UnityEditor;
using UnityEngine;

// Deliberate one-time migration, invoked from the menu or MCP, never at import time.
public static class WarriorBranchSetup
{
    private const string Hud = "Assets/Prefabs/AbyssHUD.prefab";
    public static readonly string[] Left = { "Strike", "StunningBlow", "ShatteringOpening", "Earthsplitter" };
    public static readonly string[] Right = { "Cleave", "GuardingSlash", "HoldingGround", "SteelWhirlwind" };
    private static UISkillData Load(string id) => AssetDatabase.LoadAssetAtPath<UISkillData>("Assets/Data/Skills/Warrior/" + id + ".asset");
    [MenuItem("Abyss UI/Apply Warrior Attack Utility Branches")]
    public static void Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new Exception("Stop Play Mode first.");
        var swordFrames = AssetDatabase.LoadAllAssetsAtPath("Assets/Art/AbyssDungeon/Interactions/Interaction_Animations/Sword(64x64).png").OfType<Sprite>().OrderBy(s => s.rect.x).ToArray();
        Sprite sword = swordFrames.FirstOrDefault();
        var weaponSprites = AssetDatabase.LoadAllAssetsAtPath("Assets/Art/AbyssDungeon/Items/Weapons/SelectedWeapons.png").OfType<Sprite>().ToArray();
        Sprite shield = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/AbyssDungeon/Effects/Skills/WarriorRework/WarriorHeaterShield.png") ?? weaponSprites.FirstOrDefault(s => s.name == "Shields_Silver");
        if (sword == null || shield == null) throw new Exception("Original sword/shield sprites are missing.");
        var all = Left.Concat(Right).Select(Load).ToArray();
        if (all.Any(s => s == null)) throw new Exception("Warrior source skills missing.");
        string[] names = { "Whirling Strike", "Armor Break", "Sky Cleave", "Execution Strike", "Shield Bash", "Adrenaline", "Shield Charge", "Iron Wall" };
        string[] descriptions = {
            "Spin your sword to strike surrounding enemies.", "Strike an enemy and weaken its armor.",
            "Swing a greatsword overhead and slam the two tiles ahead.", "Strike 4 tiles in a cross around the selected adjacent tile, excluding yourself.",
            "Lunge with a shield, push an enemy 1 tile and stun for 1 turn.",
            "Raise maximum HP by 30% and remove skill MP costs for 5 turns.",
            "Charge up to 3 tiles, push an enemy 1 tile and stun for 3 turns.",
            "Stand firm for 3 turns, unable to move and taking 50% less damage."
        };
        int[] powers = { 130, 150, 210, 280, 65, 0, 100, 0 };
        int[] mana = { 6, 7, 12, 20, 5, 12, 10, 10 };
        int[] cooldowns = { 2, 3, 4, 7, 3, 9, 6, 7 };
        WarriorSkillAction[] actions = { WarriorSkillAction.Whirlwind, WarriorSkillAction.None, WarriorSkillAction.FallingSword, WarriorSkillAction.Execution, WarriorSkillAction.ShieldBash, WarriorSkillAction.None, WarriorSkillAction.ShieldCharge, WarriorSkillAction.None };
        var oldIcons = all.Select(s => s.icon).ToArray();
        for (int i = 0; i < all.Length; i++)
        {
            var skill = all[i];
            skill.displayName = names[i]; skill.description = descriptions[i]; skill.kind = SkillKind.Active;
            skill.requiredLevel = 1; skill.skillPointCost = new[] {2, 3, 3, 4}[i % 4];
            skill.treePointsRequired = new[] {1, 6, 8, 12}[i % 4];
            // 마지막(4번째) 스킬은 2번째 스킬을 선행으로 둔다: 2번째에서 3·4번째로 V자로 갈라진다(삼각형·일자 사슬 없음)
            skill.prerequisites = i % 4 == 0 ? new[] { Load("Slash") } : i % 4 == 3 ? new[] { all[i - 2] } : new[] { all[i - 1] };
            skill.anyPrerequisites = Array.Empty<UISkillData>(); skill.replaces = null;
            skill.effect = i == 5 ? SkillEffect.Adrenaline : i == 7 ? SkillEffect.IronWall : SkillEffect.WeaponAttack;
            skill.anyWeapon = false; skill.power = powers[i]; skill.manaCost = mana[i]; skill.cooldownTurns = cooldowns[i];
            skill.previewOnly = false; skill.fireball = null; skill.frost = null; skill.passive = SkillPassive.None;
            skill.guardPercent = 0; skill.armorBreakPercent = i == 1 ? 25 : 0; skill.armorBreakTurns = i == 1 ? 3 : 0;
            SkillEffectView impact = skill.weaponSkill.impactEffect;
            SkillEffectView swing = i == 1 ? AssetDatabase.LoadAssetAtPath<SkillEffectView>("Assets/Prefabs/Effects/Skills/Weapon/WarriorArmorBreakSwingPolishedFX.prefab") : skill.weaponSkill.swingEffect;
            skill.weaponSkill = new WeaponSkillSettings {
                warriorAction = actions[i], warriorSword = sword, warriorShield = shield,
                buffFrames = i == 5 ? AssetDatabase.LoadAllAssetsAtPath("Assets/Art/AbyssDungeon/Interactions/Buffs_Debuffs_Animations(32x32)/Hp_Up.png").OfType<Sprite>().OrderBy(s=>s.rect.x).ToArray() : Array.Empty<Sprite>(),
                warriorSequenceEffect = i == 2 || i == 3 ? AssetDatabase.LoadAssetAtPath<SkillEffectView>("Assets/Prefabs/Effects/Skills/Weapon/" + (i == 2 ? "WarriorSkyCleaveArcClaudeFX" : "WarriorExecutionJudgmentClaudeFX") + ".prefab") : null,
                warriorSequenceImpactTime = i == 2 ? 7f / 18f : i == 3 ? 8f / 16f : 0f,
                primaryAttribute = AttributeType.STR, primaryPercentPerPoint = i == 3 ? 2f : 1.2f,
                requiredWeapon = WeaponRequirement.Melee, hits = 1,
                shape = i == 5 || i == 7 ? WeaponSkillShape.None : i == 0 ? WeaponSkillShape.Around : i == 2 ? WeaponSkillShape.Line : i == 3 ? WeaponSkillShape.Cross : WeaponSkillShape.Single,
                moveSteps = i == 6 ? 3 : 1, pushOnHit = i == 4 || i == 6, stunTurns = i == 4 ? 1 : i == 6 ? 3 : 0,
                impactEffect = impact, swingEffect = i == 0 ? AssetDatabase.LoadAssetAtPath<SkillEffectView>("Assets/Prefabs/Effects/Skills/Weapon/WarriorSpinFX.prefab") : actions[i] == WarriorSkillAction.None && i == 1 ? swing : null,
                swingOffset = .6f, swingOnceAround = true,
                impactDelay = actions[i] == WarriorSkillAction.None ? .25f : .02f, recoveryDelay = .3f,
                buffTurns = i == 5 ? 5 : 3, healthBonusPercent = 30, damageReductionPercent = 50,
                tint = Color.white,
                flourish = new WeaponSkillSettings.FlourishStyle { groundCrack = i == 3 }   // 처형: 내려친 칸 바닥 금
            };
            skill.range = i == 2 ? 2 : i == 6 ? 3 : 1;
            if (i < 4) skill.icon = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/AbyssDungeon/Skills_Icons(32x32)/WarriorTree/" + new[] {"SteelWhirlwind", "ShatteringOpening", "StunningBlow", "Earthsplitter"}[i] + ".png");
            if (i == 4 || i == 6 || i == 7) skill.icon = weaponSprites.FirstOrDefault(s => s.name == (i == 4 ? "Shields_Bronze" : i == 6 ? "Shields_Silver" : "Shields_Gold")) ?? shield;
            if (i == 4 || i == 6 || i == 7)
                skill.icon = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/AbyssDungeon/Skills_Icons(32x32)/WarriorRework/" + (i == 4 ? "WarriorShieldBashIcon" : i == 6 ? "WarriorShieldChargeIcon" : "WarriorIronWallIcon") + ".png") ?? skill.icon;
            if (i == 5) { skill.icon = AssetDatabase.LoadAssetAtPath<UISkillData>("Assets/Data/Skills/Warrior/BattleTraining.asset").icon; skill.previewEffect = null; }
            if (i == 7) skill.previewEffect = null;
            EditorUtility.SetDirty(skill); AssetDatabase.SaveAssetIfDirty(skill);
        }
        GameObject root = PrefabUtility.LoadPrefabContents(Hud);
        try
        {
            var window = root.GetComponentInChildren<SkillTreeWindow>(true);
            var data = new SerializedObject(window); var tabs = data.FindProperty("tabs");
            GameObject content = null; SkillTreeLines lines = null;
            for (int i = 0; i < tabs.arraySize; i++)
            {
                var t = tabs.GetArrayElementAtIndex(i);
                if (t.FindPropertyRelative("skillClass").enumValueIndex != (int)SkillClass.Warrior) continue;
                content = t.FindPropertyRelative("content").objectReferenceValue as GameObject;
                lines = t.FindPropertyRelative("lines").objectReferenceValue as SkillTreeLines;
            }
            if (content == null || lines == null) throw new Exception("Warrior tab missing.");
            var nodes = content.GetComponentsInChildren<SkillNodeView>(true);
            var protectedSkills = new[] {"Slash", "HeavySlash", "QuickSlash", "IronSkin", "BattleTraining"}.Select(Load).ToArray();
            var visibleSkills = protectedSkills.Concat(all).ToArray();
            var selected = visibleSkills.Select(s => nodes.First(n => n.Skill == s)).ToArray();
            string[] layoutNames = {"Slash", "HeavySlash", "QuickSlash", "Strike", "IronSkin", "Cleave", "StunningBlow", "BattleTraining", "GuardingSlash", "ShatteringOpening", "HoldingGround", "Earthsplitter", "DefensiveStance", "SteelWhirlwind"};
            Vector2[] anchors = ArcherRogueSkillSetup.Anchors;
            foreach (var node in nodes)
            {
                int index = Array.IndexOf(visibleSkills, node.Skill);
                node.gameObject.SetActive(index >= 0);
                if (index < 0) continue; // original Defensive Stance is retired, not the central passives
                var rect = (RectTransform)node.transform;
                int role = Array.IndexOf(layoutNames, System.IO.Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(node.Skill)));
                rect.anchorMin = rect.anchorMax = anchors[role];
                rect.anchoredPosition = Vector2.zero;
                node.gameObject.name = "Node " + node.Skill.displayName;
                var so = new SerializedObject(node);
                if (so.FindProperty("icon").objectReferenceValue is UnityEngine.UI.Image icon)
                {
                    icon.sprite = node.Skill.icon;
                    icon.rectTransform.sizeDelta = node.Skill.icon != null && node.Skill.icon.name.StartsWith("WarriorShield") ? new Vector2(32,32) : new Vector2(32,32);
                    icon.preserveAspect = true;
                }
                if (so.FindProperty("label").objectReferenceValue is UnityEngine.UI.Text label)
                    label.text = node.Skill.displayName + (node.Skill.IsActive ? "" : "\n<size=9>PASSIVE</size>");
            }
            SetList(new SerializedObject(lines), "nodes", selected.Cast<UnityEngine.Object>().ToArray());
            var other = root.GetComponentsInChildren<SkillNodeView>(true).Where(n => n.Skill != null && n.Skill.skillClass != SkillClass.Warrior);
            SetList(data, "nodes", other.Concat(selected).Cast<UnityEngine.Object>().ToArray());
            PrefabUtility.SaveAsPrefabAsset(root, Hud);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        AddStunBadges();
        WarriorLifestealSetup.Apply();
        Debug.Log("WARRIOR_BRANCH_SETUP_OK: 14 nodes: original basic skill, two upgrades and two central passives preserved; eight branch skills changed.");
    }
    private static void SetList(SerializedObject data, string field, UnityEngine.Object[] nodes)
    {
        var list = data.FindProperty(field); list.arraySize = nodes.Length;
        for (int i = 0; i < nodes.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = nodes[i];
        data.ApplyModifiedPropertiesWithoutUndo();
    }
    private static void AddStunBadges()
    {
        Sprite icon = AssetDatabase.LoadAssetAtPath<UISkillData>("Assets/Data/UISkills/Stun.asset")?.icon;
        foreach (string path in new[] { "Assets/Prefabs/UnitHealthBar.prefab" })
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset.GetComponentsInChildren<UnitStatusView>(true).Length == 0) continue;
            var root = PrefabUtility.LoadPrefabContents(path); bool changed = false;
            try
            {
                foreach (var view in root.GetComponentsInChildren<UnitStatusView>(true))
                {
                    var so = new SerializedObject(view); var badges = so.FindProperty("badges");
                    if (Enumerable.Range(0, badges.arraySize).Any(i => badges.GetArrayElementAtIndex(i).FindPropertyRelative("status").enumValueIndex == (int)UnitStatusView.StatusKind.Stun)) continue;
                    var source = so.FindProperty("frozenIcon").objectReferenceValue as GameObject;
                    if (source == null) continue;
                    var badge = UnityEngine.Object.Instantiate(source, source.transform.parent); badge.name = "Stun Icon"; badge.SetActive(false);
                    var image = badge.GetComponentInChildren<UnityEngine.UI.Image>(true); if (image != null && icon != null) image.sprite = icon;
                    badges.arraySize++; var entry = badges.GetArrayElementAtIndex(badges.arraySize - 1);
                    entry.FindPropertyRelative("status").enumValueIndex = (int)UnitStatusView.StatusKind.Stun;
                    entry.FindPropertyRelative("icon").objectReferenceValue = badge;
                    entry.FindPropertyRelative("turns").objectReferenceValue = badge.GetComponentInChildren<UnityEngine.UI.Text>(true);
                    so.ApplyModifiedPropertiesWithoutUndo(); changed = true;
                }
                if (changed) PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }
}


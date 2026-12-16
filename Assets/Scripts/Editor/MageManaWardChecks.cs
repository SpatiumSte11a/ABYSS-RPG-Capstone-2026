using System;
using System.Collections.Generic;
using System.Reflection;
using Abyss.UI;
using UnityEditor;
using UnityEngine;

public static class MageManaWardChecks
{
    private static int checks;
    private static void Check(bool v, string message) { checks++; if (!v) throw new Exception(message); }
    private static void Field(object obj, string name, object value) => obj.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(obj, value);
    private static UISkillData Load(string name) => AssetDatabase.LoadAssetAtPath<UISkillData>("Assets/Data/Skills/Mage/" + name + ".asset");
    public static void Run()
    {
        checks = 0;
        var preview = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
        var root = new GameObject("Mana Ward checks (temporary)"); root.SetActive(false);
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, preview);
        var balance = ScriptableObject.CreateInstance<AttributeBalance>();
        var staff = ScriptableObject.CreateInstance<EquipmentItemData>();
        var sword = ScriptableObject.CreateInstance<EquipmentItemData>();
        try
        {
            balance.baseHP = 1000; balance.baseMP = 100;
            var attributes = root.AddComponent<CharacterAttributes>(); Field(attributes, "balance", balance);
            attributes.SetStartingAttributes(10, 10, 10, 10, 10);
            var equipment = root.AddComponent<EquipmentManager>();
            var stats = root.AddComponent<UnitStats>();
            typeof(UnitStats).GetMethod("Awake", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(stats, null);
            var skills = root.AddComponent<PlayerSkills>(); Field(skills, "stats", stats);
            var effects = root.AddComponent<SkillCombatEffects>(); Field(effects, "skills", skills);
            var learned = (List<UISkillData>)typeof(PlayerSkills).GetField("learned", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(skills);
            learned.Add(Load("ArcaneMind"));
            staff.slot = EquipmentSlot.Weapon; staff.weaponFamily = WeaponFamily.Staff; staff.attackType = AttackType.Magic;
            sword.slot = EquipmentSlot.Weapon; sword.weaponFamily = WeaponFamily.Sword; sword.attackType = AttackType.Melee;
            Check(equipment.Equip(staff), "Staff equip");
            stats.RestoreResources(500, 50);
            Check(stats.ApplyCalculatedDamage(100) == 90 && stats.CurrentHealth == 410 && stats.CurrentMana == 40, "Full MP absorption");
            stats.RestoreResources(500, 4);
            Check(stats.ApplyCalculatedDamage(100) == 96 && stats.CurrentHealth == 404 && stats.CurrentMana == 0, "Partial MP absorption");
            stats.RestoreResources(500, 0);
            Check(stats.ApplyCalculatedDamage(100) == 100 && stats.CurrentHealth == 400 && stats.CurrentMana == 0, "No MP: full HP damage");
            stats.RestoreResources(500, 50);
            Check(stats.ApplyCalculatedDamage(9) == 9 && stats.CurrentMana == 50, "Fraction rounds down per hit");
            Check(stats.ApplyCalculatedDamage(0) == 0 && stats.CurrentMana == 50, "Zero damage costs no mana");
            Check(equipment.Equip(sword), "Sword equip");
            stats.RestoreResources(500, 50);
            Check(stats.ApplyCalculatedDamage(100) == 100 && stats.CurrentMana == 50, "Ward requires main-hand staff");
            equipment.Equip(staff); learned.Clear(); stats.RestoreResources(500, 50);
            Check(stats.ApplyCalculatedDamage(100) == 100 && stats.CurrentMana == 50, "Unlearned ward inactive");
            learned.Add(Load("SpellMastery")); learned.Add(Load("ArcaneMind")); stats.RestoreResources(500, 50);
            Check(stats.ApplyCalculatedDamage(100) == 90 && stats.CurrentMana == 40, "Skill discount does not discount absorbed MP");
            Check(Load("SpellMastery").passive == SkillPassive.ManaReduction && Load("SpellMastery").power == 25, "Second passive universal MP25");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root); UnityEngine.Object.DestroyImmediate(balance);
            UnityEngine.Object.DestroyImmediate(staff); UnityEngine.Object.DestroyImmediate(sword);
            UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(preview);
        }
        Debug.Log("MAGE_MANA_WARD_CHECKS_PASS: " + checks);
    }
}

using System;
using System.Collections.Generic;
using System.Reflection;
using Abyss.UI;
using UnityEditor;
using UnityEngine;

public static class UniversalBuffChecks
{
    private static int checks;
    private static void Check(bool value, string message) { checks++; if (!value) throw new Exception(message); }
    private static void Field(object o, string field, object value) => o.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(o, value);
    private static UISkillData Load(string path) => AssetDatabase.LoadAssetAtPath<UISkillData>("Assets/Data/Skills/" + path + ".asset");
    public static void Run()
    {
        checks = 0;
        var preview = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
        var go = new GameObject("Buff checks (temporary)"); go.SetActive(false);
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, preview);
        var created = new List<UnityEngine.Object>();
        try
        {
            var stats = go.AddComponent<UnitStats>(); Field(stats, "maxHealth", 200); Field(stats, "maxMana", 100);
            stats.RestoreResources(100, 100);
            go.SetActive(true);
            foreach (string path in new[]{"Warrior/Bloodthirst", "Mage/Heal", "Archer/Focus", "Rogue/EmergencyEvasion"})
            {
                var skill = Load(path);
                Check(SkillWeaponRules.UnavailableReason(skill, stats) == null, "Unarmed buff blocked: " + path);
                Check(PlayerSkills.IsConnected(skill), "Disconnected: " + path);
                Check(skill.weaponSkill.buffTurns == (path.StartsWith("Warrior") ? 5 : 3), "Wrong duration: " + path);
            }
            Check(SkillWeaponRules.UnavailableReason(Load("Mage/ArcaneBolt"), stats) != null, "Attack weapon restriction lost");
            PlayerTimedBuffStatus.HealOverTime(stats, 35, 3);
            var timed = go.GetComponent<PlayerTimedBuffStatus>();
            Check(stats.CurrentHealth == 100, "Heal must not be instant");
            timed.Tick(); Check(stats.CurrentHealth == 100 && timed.HealingTurns == 3, "Casting turn consumed healing");
            timed.Tick(); Check(stats.CurrentHealth == 112 && timed.PendingHealing == 23, "Heal tick 1");
            timed.Tick(); Check(stats.CurrentHealth == 124 && timed.PendingHealing == 11, "Heal tick 2");
            timed.Tick(); Check(stats.CurrentHealth == 135 && timed.PendingHealing == 0 && timed.HealingTurns == 0, "Heal tick 3");
            timed.Tick(); Check(stats.CurrentHealth == 135, "Extra healing tick");
            PlayerTimedBuffStatus.Focus(stats, 20, 3); timed.Tick();
            Check(timed.FocusTurns == 3 && timed.AccuracyPercent == 20, "Focus cast tick");
            Check(PlayerTimedBuffStatus.AccuracyBonus(stats) == 20, "Live Focus bonus");
            var balance = ScriptableObject.CreateInstance<AttributeBalance>(); created.Add(balance);
            balance.baseAccuracy = 30; balance.accuracy = 0; balance.maxAccuracy = 95;
            var attributes = go.AddComponent<CharacterAttributes>(); Field(attributes, "balance", balance);
            attributes.SetStartingAttributes(10, 10, 10, 10, 10);
            var equipment = go.AddComponent<EquipmentManager>();
            foreach (var family in new[]{WeaponFamily.Sword, WeaponFamily.Bow, WeaponFamily.Staff, WeaponFamily.Dagger})
            {
                var item = ScriptableObject.CreateInstance<EquipmentItemData>(); created.Add(item);
                item.slot = EquipmentSlot.Weapon; item.weaponFamily = family;
                item.attackType = family == WeaponFamily.Bow ? AttackType.Ranged : family == WeaponFamily.Staff ? AttackType.Magic : AttackType.Melee;
                Check(equipment.Equip(item), "Buff weapon equip " + family);
                Check(Mathf.Approximately(CharacterStatCalculator.Calculate(attributes).AccuracyPercent, 50), "Focus accuracy with " + family);
            }
            equipment.Unequip(EquipmentSlot.Weapon);
            Check(Mathf.Approximately(CharacterStatCalculator.Calculate(attributes).AccuracyPercent, 50), "Unarmed Focus accuracy");
            for (int left = 2; left >= 0; left--) { timed.Tick(); Check(timed.FocusTurns == left, "Focus duration"); }
            Check(timed.AccuracyPercent == 0, "Focus bonus expired");
            RogueEvasionStatus.Apply(stats, 20, 3); var evade = go.GetComponent<RogueEvasionStatus>(); evade.Tick();
            Check(evade.TurnsLeft == 3, "Evasion casting tick");
            Check(RogueEvasionStatus.Bonus(stats) == 20, "Live evasion bonus");
            for (int left = 2; left >= 0; left--) { evade.Tick(); Check(evade.TurnsLeft == left, "Evasion duration"); }
            Check(evade.DodgePercent == 0, "Evasion expired");
            var skills = go.AddComponent<PlayerSkills>(); Field(skills, "stats", stats);
            WarriorLifestealStatus.Apply(skills, Load("Warrior/Bloodthirst"));
            var leech = go.GetComponent<WarriorLifestealStatus>();
            Check(leech.TurnsLeft == 5, "Bloodthirst duration");
            var learned = (List<UISkillData>)typeof(PlayerSkills).GetField("learned", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(skills);
            learned.Add(Load("Mage/SpellMastery"));
            foreach (string path in new[]{"Warrior/Bloodthirst", "Mage/Heal", "Archer/Focus", "Rogue/EmergencyEvasion"})
            {
                var skill = Load(path); Check(skills.ManaCost(skill) == Mathf.Max(1, skill.manaCost - Mathf.FloorToInt(skill.manaCost * .25f)), "Universal mana discount: " + path);
            }
        }
        finally { UnityEngine.Object.DestroyImmediate(go); foreach (var item in created) UnityEngine.Object.DestroyImmediate(item); UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(preview); }
        Debug.Log("UNIVERSAL_BUFF_CHECKS_PASS: " + checks);
    }
}

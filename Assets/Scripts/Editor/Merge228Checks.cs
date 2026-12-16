using System;
using System.Collections.Generic;
using System.Reflection;
using Abyss.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class Merge228Checks
{
    private static readonly BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static void Field(object obj, string name, object value) => obj.GetType().GetField(name, Private).SetValue(obj, value);
    public static void Run()
    {
        if (EditorApplication.isPlaying) throw new Exception("Stop Play Mode first.");
        int count = 0;
        void Check(bool ok, string why) { count++; if (!ok) throw new Exception("Merge228: " + why); }
        var preview = EditorSceneManager.NewPreviewScene();
        var root = new GameObject("Merge228 isolated checks"); root.SetActive(false);
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, preview);
        var created = new List<UnityEngine.Object>(); var rng = UnityEngine.Random.state;
        T Make<T>() where T : ScriptableObject { var obj = ScriptableObject.CreateInstance<T>(); created.Add(obj); return obj; }
        try
        {
            var balance = Make<AttributeBalance>();
            var attributes = root.AddComponent<CharacterAttributes>(); Field(attributes, "balance", balance);
            attributes.SetStartingAttributes(30,30,30,30,30);
            var equipment = root.AddComponent<EquipmentManager>();
            var stats = root.AddComponent<UnitStats>();
            typeof(UnitStats).GetMethod("Awake", Private).Invoke(stats, null);
            var skills = root.AddComponent<PlayerSkills>(); Field(skills, "stats", stats);
            var effects = root.AddComponent<SkillCombatEffects>(); Field(effects, "skills", skills);
            var learned = (List<UISkillData>)typeof(PlayerSkills).GetField("learned", Private).GetValue(skills);
            var s = CharacterStatCalculator.Calculate(attributes);
            Check(s.MaxHealth == 160 && s.MaxMana == 160, "Level30 attributes: HP/MP160");
            Check(Mathf.Approximately(s.PhysicalDamageBonusPercent,40) && Mathf.Approximately(s.MagicPowerBonusPercent,40), "STR/WIS damage40%");
            Check(Mathf.Approximately(s.DodgeChancePercent,22) && Mathf.Approximately(s.CritChancePercent,11) && Mathf.Approximately(s.CritMultiplier,1.75f), "AGI milestones");
            Check(Mathf.Approximately(s.MagicResistancePercent,20) && Mathf.Approximately(s.AccuracyPercent,110) && Mathf.Approximately(s.ArmorPenetrationPercent,20), "VIT/PER milestones and overflow retained");
            Check(PlayerProgression.MaxLevel == 30, "Max level30");
            var passive = Make<UISkillData>(); passive.kind = SkillKind.Passive; passive.passive = SkillPassive.ManaReduction; passive.power = 25; learned.Add(passive);
            var action = Make<UISkillData>(); action.kind = SkillKind.Active; action.skillClass = SkillClass.Warrior; action.manaCost = 100;
            Check(skills.ManaCost(action) == 68, "Universal Arcane Mind25 + WIS10 multiplicative, including warrior");
            action.cooldownTurns = 8; Check(skills.CooldownTurns(action) == 7, "WIS cooldown reduction preserved");
            action.effect = SkillEffect.Adrenaline; action.weaponSkill = new WeaponSkillSettings { buffTurns = 5, healthBonusPercent = 30 };
            WarriorBuffStatus.Apply(skills, action); root.SetActive(true);
            Check(skills.ManaCost(action) == 0, "Adrenaline keeps free MP");
            attributes.SetStartingAttributes(10,10,10,10,10);
            var bonus = Make<EquipmentItemData>(); bonus.slot = EquipmentSlot.Body; bonus.bonusAttribute = AttributeType.STR; bonus.attributeBonus = 20;
            Check(equipment.Equip(bonus), "Equip bonus item");
            var restricted = Make<EquipmentItemData>(); restricted.slot = EquipmentSlot.Weapon; restricted.requiredAttribute = AttributeType.STR; restricted.requiredBaseAttribute = 25;
            Check(restricted.requiredBaseAttribute == 25 && !equipment.MeetsRequirements(restricted), "Single requirement backing value; gear cannot qualify");
            s = CharacterStatCalculator.Calculate(attributes);
            Check(Mathf.Approximately(s.PhysicalDamageBonusPercent,30), "Equipment adds per-point STR, no milestone unlocking");
            attributes.SetStartingAttributes(25,10,10,10,10); Check(equipment.MeetsRequirements(restricted) && equipment.Equip(restricted), "Base STR qualifies");
            var target = new GameObject("Target"); target.transform.SetParent(root.transform);
            var targetAttributes = target.AddComponent<CharacterAttributes>(); var targetBalance = Make<AttributeBalance>();
            targetBalance.baseDodge = 100; targetBalance.dodge = 0; targetBalance.agiMilestoneDodge = 0;
            Field(targetAttributes,"balance",targetBalance); targetAttributes.SetStartingAttributes(10,10,10,10,10);
            var targetStats = target.AddComponent<UnitStats>(); typeof(UnitStats).GetMethod("Awake",Private).Invoke(targetStats,null);
            balance.baseAccuracy = 100; balance.accuracy = 0;
            Check(CombatSystem.ResolveAttack(stats,targetStats,null).dodged, "Accuracy100 leaves dodge100");
            Check(CombatSystem.ResolveAttack(stats,targetStats,null,100).hit, "Accuracy200 suppresses dodge100");
            balance.baseAccuracy = 0;
            Check(CombatSystem.ResolveAttack(stats,targetStats,null,0,0,1,true).hit, "Guaranteed hit survives accuracy0 and dodge100");
            attributes.SetStartingAttributes(30,30,30,30,30);
            var eye = Make<UISkillData>(); eye.kind = SkillKind.Passive; eye.passive = SkillPassive.VisionRange; eye.power = 1; learned.Add(eye);
            var player = root.AddComponent<PlayerController>(); var fogObject = new GameObject("Fog"); fogObject.transform.SetParent(root.transform);
            var fog = fogObject.AddComponent<FogOfWar>(); fog.BindPlayer(player);
            Check(fog.EffectiveVisionRange() == 9, "Base vision6 + PER2 + KeenEye1, once each");
            Check(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Player/Player.prefab").GetComponent<CharacterAttributes>().Balance != null, "Player balance reference preserved");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root); foreach(var obj in created) UnityEngine.Object.DestroyImmediate(obj);
            EditorSceneManager.ClosePreviewScene(preview); UnityEngine.Random.state = rng;
        }
        Debug.Log("MERGE228_CHECKS_PASS: " + count);
    }
}

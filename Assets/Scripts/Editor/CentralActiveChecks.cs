using System;
using System.Linq;
using System.Reflection;
using Abyss.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// 중앙 패시브 복구·후반 액티브 전환과 실제 명중 시 MP 회복을 편집 모드에서 검사한다.
public static class CentralActiveChecks
{
    static int checks;
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    static void Check(bool value, string message)
    {
        checks++;
        if (!value) throw new Exception("Skill slot check failed: " + message);
    }
    static UISkillData Load(string path) => AssetDatabase.LoadAssetAtPath<UISkillData>("Assets/Data/Skills/" + path + ".asset");
    static void Set(UnityEngine.Object target, string name, int value)
    {
        var data = new SerializedObject(target); data.FindProperty(name).intValue = value; data.ApplyModifiedPropertiesWithoutUndo();
    }
    static void Link(UnityEngine.Object target, string name, UnityEngine.Object value)
    {
        var data = new SerializedObject(target); data.FindProperty(name).objectReferenceValue = value; data.ApplyModifiedPropertiesWithoutUndo();
    }
    [MenuItem("Abyss UI/Validate Skill Tree Active Slots")]
    public static void Run()
    {
        if (EditorApplication.isPlaying) throw new Exception("Exit Play Mode first.");
        checks = 0;
        var armor = Load("Warrior/StunningBlow"); var rush = Load("Warrior/HoldingGround");
        var drain = Load("Mage/KindledEmbers"); var pulse = Load("Mage/FrostMastery"); var lightning = Load("Mage/FlameBurst");
        foreach (var skill in new[] { armor, rush, drain, pulse, lightning })
            Check(skill != null && skill.IsActive && skill.IsAttack && skill.passive == SkillPassive.None && skill.IsWeaponSkill && skill.fireball == null && skill.frost == null && !skill.anyWeapon && !skill.previewOnly,
                "active gameplay: " + (skill != null ? skill.skillId : "missing"));
        Check(armor.armorBreakPercent == 25 && armor.armorBreakTurns == 3, "Armor Break debuff: -25% armor for 3 turns");
        Check(rush.weaponSkill.warriorAction == WarriorSkillAction.ShieldCharge && rush.weaponSkill.moveSteps == 3 && rush.weaponSkill.stunTurns == 3, "Shield Charge uses existing checked movement");
        Check(drain.manaCost == 0 && drain.cooldownTurns == 4 && drain.weaponSkill.manaRestoreOnHit == 12 && drain.weaponSkill.extra == WeaponSkillExtra.None && !drain.weaponSkill.pushOnHit && !drain.weaponSkill.interruptWindUp,
            "Mana Drain has no CC and restores 12 MP");
        Check(pulse.weaponSkill.shape == WeaponSkillShape.Around && pulse.weaponSkill.pushOnHit && pulse.weaponSkill.swingEffect != null && pulse.weaponSkill.swingOnceAround, "Arcane Pulse visual and knockback");
        Check(lightning.element != SkillElement.Fire && lightning.weaponSkill.shape == WeaponSkillShape.Single && lightning.weaponSkill.interruptWindUp && lightning.weaponSkill.swingAtTarget && lightning.weaponSkill.swingEffect != null,
            "Lightning Strike single-target interrupt, no fire wall");
        foreach (string cls in new[] { "Warrior", "Mage" })
        {
            var skills = AssetDatabase.FindAssets("t:UISkillData", new[] { "Assets/Data/Skills/" + cls }).Select(g => AssetDatabase.LoadAssetAtPath<UISkillData>(AssetDatabase.GUIDToAssetPath(g))).Where(s => s != null && !(cls == "Warrior" && s.name == "DefensiveStance")).ToArray();
            Check(skills.Length == 14 && skills.Count(s => !s.IsActive) == 2, cls + " retains its two central passives");
        }
        var centralPaths = new[] { "Warrior/IronSkin", "Warrior/BattleTraining", "Mage/ArcaneMind", "Mage/SpellMastery" };
        // 전사: Sword Mastery(검 피해 +10%) → Iron Skin(직접 공격 피해 -10%, 무기 상관없음). 마법사 두 패시브는 그대로
        var passiveTypes = new[] { SkillPassive.SwordDamage, SkillPassive.DirectHitReduction, SkillPassive.ManaShield, SkillPassive.ManaReduction };
        int[] passivePowers = { 10, 10, 10, 25 };
        for (int i = 0; i < centralPaths.Length; i++)
        {
            var passive = Load(centralPaths[i]);
            Check(passive != null && !passive.IsActive && !passive.IsWeaponSkill && passive.passive == passiveTypes[i] && passive.power == passivePowers[i], "central passive restored: " + centralPaths[i]);
        }
        var scene = EditorSceneManager.NewPreviewScene();
        var root = new GameObject("Skill slot validation"); root.SetActive(false);
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
        var random = UnityEngine.Random.state;
        try
        {
            UnitStats Unit(string name, int mp)
            {
                var go = new GameObject(name); go.transform.SetParent(root.transform);
                var unit = go.AddComponent<UnitStats>(); Set(unit, "maxHealth", 100000); Set(unit, "maxMana", mp); Set(unit, "attack", 100);
                typeof(UnitStats).GetMethod("Awake", Private).Invoke(unit, null);
                return unit;
            }
            var attacker = Unit("Caster", 50); var target = Unit("Target", 0);
            var owner = attacker.gameObject.AddComponent<PlayerSkills>(); Link(owner, "stats", attacker);
            var enemy = target.gameObject.AddComponent<EnemyController>();
            UnityEngine.Random.InitState(17391);
            bool hit = false, miss = false;
            for (int i = 0; i < 60 && (!hit || !miss); i++)
            {
                attacker.TrySpendMana(attacker.CurrentMana);
                int hp = target.CurrentHealth;
                var result = WeaponSkillController.ApplyHit(drain, owner, enemy);
                bool damaged = target.CurrentHealth < hp;
                Check(attacker.CurrentMana == (damaged ? 12 : 0), "MP follows actual damaging hit, including miss/dodge");
                hit |= result.hit && damaged; miss |= !result.hit;
            }
            Check(hit && miss, "tested both hit and miss outcomes");
            attacker.TrySpendMana(attacker.CurrentMana); attacker.RestoreMana(45);
            for (int i = 0; i < 30 && attacker.CurrentMana < 50; i++) WeaponSkillController.ApplyHit(drain, owner, enemy);
            Check(attacker.CurrentMana == 50, "MP restoration caps at MaxMana");
            var normal = Load("Mage/ArcaneBolt"); int before = attacker.CurrentMana;
            WeaponSkillController.ApplyHit(normal, owner, enemy);
            Check(attacker.CurrentMana == before && normal.weaponSkill.manaRestoreOnHit == 0, "other skills do not gain MP restoration");
            var self = attacker.gameObject.AddComponent<EnemyController>();
            Check(WeaponSkillController.ApplyHit(drain, owner, self) == null && attacker.CurrentMana == before, "self is never hit or drained");
        }
        finally
        {
            UnityEngine.Random.state = random;
            UnityEngine.Object.DestroyImmediate(root); EditorSceneManager.ClosePreviewScene(scene);
        }
        Debug.Log("ACTIVE_SLOT_CHECKS_PASS: " + checks + " checks, no Play Mode.");
    }
}

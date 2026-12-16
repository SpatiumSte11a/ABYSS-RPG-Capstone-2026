using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Abyss.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class ClassSkillWeaponChecks
{
    public static void Run()
    {
        if(EditorApplication.isPlaying)throw new Exception("Exit Play Mode first.");
        int checks=0;void Check(bool ok,string why){checks++;if(!ok)throw new Exception("Class weapon: "+why);}
        var scene=EditorSceneManager.NewPreviewScene();var root=new GameObject("Class skill weapon checks");root.SetActive(false);UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root,scene);
        var created=new List<UnityEngine.Object>();
        try
        {
            var stats=root.AddComponent<UnitStats>();typeof(UnitStats).GetMethod("Awake",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(stats,null);
            var player=root.AddComponent<PlayerController>();var equipment=root.AddComponent<EquipmentManager>();var owner=root.AddComponent<PlayerSkills>();
            var fields=new SerializedObject(owner);fields.FindProperty("player").objectReferenceValue=player;fields.FindProperty("stats").objectReferenceValue=stats;fields.ApplyModifiedPropertiesWithoutUndo();
            var controller=root.AddComponent<WeaponSkillController>();
            var skills=AssetDatabase.FindAssets("t:UISkillData",new[]{"Assets/Data/Skills"}).Select(g=>AssetDatabase.LoadAssetAtPath<UISkillData>(AssetDatabase.GUIDToAssetPath(g))).Where(s=>s!=null&&s.IsActive).ToArray();
            owner.Restore(skills,Array.Empty<SkillCooldown>());
            var options=new[]{(SkillClass.Warrior,WeaponFamily.Sword,AttackType.Melee),(SkillClass.Warrior,WeaponFamily.Spear,AttackType.Melee),(SkillClass.Mage,WeaponFamily.Staff,AttackType.Magic),(SkillClass.Archer,WeaponFamily.Bow,AttackType.Ranged),(SkillClass.Rogue,WeaponFamily.Dagger,AttackType.Melee)};
            foreach(var option in options)
            {
                var item=ScriptableObject.CreateInstance<EquipmentItemData>();created.Add(item);item.slot=EquipmentSlot.Weapon;item.weaponFamily=option.Item2;item.attackType=option.Item3;item.baseDamage=1;item.attackRange=1;
                equipment.Equip(item);
                foreach(var skill in skills)
                {
                    bool allowed=skill.skillClass==option.Item1 || SkillWeaponRules.IsUniversalBuff(skill);
                    Check((SkillWeaponRules.UnavailableReason(skill,owner)==null)==allowed,skill.name+" with "+option.Item2);
                    Check(!skill.anyWeapon || SkillWeaponRules.IsUniversalBuff(skill),skill.name+" only designated buffs bypass weapon rules");
                    if(!allowed)
                    {
                        int mana=stats.CurrentMana;
                        if(skill.IsWeaponSkill)Check(!controller.CanUse(skill,owner,out _),"targeted skill rejects wrong weapon");
                        else Check(!owner.TryUse(skill),"instant skill rejects wrong weapon");
                        Check(stats.CurrentMana==mana&&owner.CooldownLeft(skill)==0&&controller.CooldownLeft(skill)==0,"rejected use consumes no MP or cooldown");
                    }
                }
            }
            equipment.Unequip(EquipmentSlot.Weapon);
            foreach(var skill in skills)Check((SkillWeaponRules.UnavailableReason(skill,owner)==null)==SkillWeaponRules.IsUniversalBuff(skill),"unarmed rule "+skill.name);
            var legacy=ScriptableObject.CreateInstance<UISkillData>();created.Add(legacy);legacy.kind=SkillKind.Active;legacy.skillClass=SkillClass.Warrior;legacy.anyWeapon=true;
            Check(SkillWeaponRules.UnavailableReason(legacy,owner)!=null,"old anyWeapon flag cannot bypass current rules");
            var offHand=ScriptableObject.CreateInstance<EquipmentItemData>();created.Add(offHand);offHand.slot=EquipmentSlot.OffHand;offHand.weaponFamily=WeaponFamily.Staff;offHand.attackType=AttackType.Magic;equipment.Equip(offHand);
            Check(SkillWeaponRules.MainHand(owner)==null&&skills.Where(s=>!SkillWeaponRules.IsUniversalBuff(s)).All(s=>SkillWeaponRules.UnavailableReason(s,owner)!=null),"off-hand equipment cannot unlock a class skill");
            Check(!SkillWeaponRules.Allows(SkillClass.Archer,AttackType.Melee,WeaponFamily.Bow)&&!SkillWeaponRules.Allows(SkillClass.Mage,AttackType.Melee,WeaponFamily.Staff),"misconfigured attack types rejected");
            Debug.Log("CLASS_SKILL_WEAPON_CHECKS_PASS: "+checks+" assertions across "+skills.Length+" active skills.");
        }
        finally{UnityEngine.Object.DestroyImmediate(root);foreach(var item in created)UnityEngine.Object.DestroyImmediate(item);EditorSceneManager.ClosePreviewScene(scene);}
    }
}

using Abyss.UI;
using UnityEngine;

// 클래스 스킬을 쓸 수 있는 주무기 규칙. 핫바 표시, SkillPreview, 각 스킬 컨트롤러, PlayerSkills가 같은 규칙을 쓴다.
//  전사: 검·창(근접)  도적: 단검(근접)  궁수: 활(원거리)  마법사: 지팡이(마법)
// 무기 칸의 장비만 본다. 맨손, 보조손(방패·책), 분류하지 않은 무기는 어느 클래스에도 맞지 않는다.
public static class SkillWeaponRules
{
    public static bool Allows(SkillClass skillClass, EquipmentItemData weapon) =>
        weapon != null && weapon.slot == EquipmentSlot.Weapon && Allows(skillClass, weapon.attackType, weapon.weaponFamily);

    // 무기 종류와 공격 방식이 둘 다 맞아야 한다(예: 근접으로 잘못 설정한 활은 궁수 스킬에 맞지 않는다)
    public static bool Allows(SkillClass skillClass, AttackType type, WeaponFamily family)
    {
        switch (skillClass)
        {
            case SkillClass.Warrior: return type == AttackType.Melee && (family == WeaponFamily.Sword || family == WeaponFamily.Spear || family == WeaponFamily.Axe || family == WeaponFamily.Club);
            case SkillClass.Rogue: return type == AttackType.Melee && family == WeaponFamily.Dagger;
            case SkillClass.Archer: return type == AttackType.Ranged && family == WeaponFamily.Bow;
            case SkillClass.Mage: return type == AttackType.Magic && family == WeaponFamily.Staff;
            default: return false;
        }
    }

    public static string RequiredWeaponText(SkillClass skillClass)
    {
        switch (skillClass)
        {
            case SkillClass.Warrior: return "a sword, spear, axe or club";
            case SkillClass.Rogue: return "a dagger";
            case SkillClass.Archer: return "a bow";
            case SkillClass.Mage: return "a staff or wand";
            default: return "a class weapon";
        }
    }

    // 플레이어(PlayerSkills 등 같은 오브젝트의 컴포넌트)가 무기 칸에 장착한 장비. 없으면 null
    public static EquipmentItemData MainHand(Component owner) =>
        owner != null && owner.TryGetComponent(out EquipmentManager equipment) ? equipment.Weapon : null;

    // 사용형 스킬에 맞지 않는 무기면 알림 문구, 맞으면 null. 패시브는 별도 처리하며, 지정된 공용 버프만 무기 검사를 생략한다.
    public static bool IsUniversalBuff(UISkillData skill) => skill != null && skill.anyWeapon &&
        (skill.effect == SkillEffect.Lifesteal || skill.effect == SkillEffect.SelfHeal ||
         skill.effect == SkillEffect.Focus || skill.effect == SkillEffect.Evasion);

    public static string UnavailableReason(UISkillData skill, Component owner)
    {
        // Athletics is a universal skill tree: it does not require a class weapon.
        if (skill != null && skill.skillClass == SkillClass.Athletics) return null;
        if (skill == null || !skill.IsActive || IsUniversalBuff(skill) || Allows(skill.skillClass, MainHand(owner))) return null;
        return skill.displayName + " requires " + RequiredWeaponText(skill.skillClass) + ".";
    }
}

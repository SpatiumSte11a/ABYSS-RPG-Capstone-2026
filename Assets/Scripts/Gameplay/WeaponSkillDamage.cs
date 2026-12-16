using Abyss.UI;
using UnityEngine;

// 무기 스킬 피해 배율 계산. 실제 명중·치명타·방어·막기는 CombatSystem.ResolveAttack이 그대로 처리한다.
// 배율 = power% x (마지막 타격이면 finisherMultiplier) x (1 + 주 능력치 x 포인트당 %). 주 능력치는 장비 보너스를 포함한 전체 값이다.
public static class WeaponSkillDamage
{
    public static int EffectiveAttribute(GameObject owner, AttributeType type)
    {
        if (owner == null) return 10;
        var attributes = owner.GetComponent<CharacterAttributes>();
        var equipment = owner.GetComponent<EquipmentManager>();
        int value = attributes != null ? attributes.GetAttribute(type) : 10;
        if (equipment != null) value += equipment.GetAttributeBonus(type);
        else if (attributes != null) value += attributes.GetBookBonus(type);
        return value;
    }

    public static float ScalingPercent(UISkillData skill, GameObject owner)
    {
        WeaponSkillSettings settings = skill.weaponSkill;
        int primary = Mathf.Max(0, EffectiveAttribute(owner, settings.primaryAttribute));
        return (skill.skillClass == SkillClass.Athletics ? primary : primary - 10) * settings.primaryPercentPerPoint;
    }

    // Only the random affix contribution is added to weapon skills
    // Do not apply STR/WIS scaling or fixed magic-power equipment bonuses twice
    public static float DirectWeaponAffixScale(GameObject owner)
    {
        var equipment = owner != null ? owner.GetComponent<EquipmentManager>() : null;
        if (equipment == null || equipment.Weapon == null) return 1f;
        return EquipmentAffixCombatV2.DamageScale(equipment.Weapon.attackType == AttackType.Magic
            ? equipment.GetMagicPowerBonusPercent() : equipment.GetPhysicalDamageAffixPercent());
    }

    // hitIndex: 0-based; preserve existing skill and finisher scaling
    public static float Multiplier(UISkillData skill, GameObject owner, int hitIndex = 0) =>
        skill.power / 100f * skill.weaponSkill.HitScale(hitIndex) * (1f + ScalingPercent(skill, owner) / 100f)
        * DirectWeaponAffixScale(owner);

    // 실제 판정에는 배운 전사·마법사 패시브 보너스(SkillCombatEffects)를 곱한다. 패시브가 없거나 해당하지 않으면 1이라 예전과 같다.
    // Shadow Execution의 대상 조건 보너스(SkillHitEffects.TargetScale)도 곱한다. 다른 스킬은 1이다.
    public static CombatResult Resolve(UISkillData skill, UnitStats attacker, UnitStats defender, int hitIndex = 0) =>
        CombatSystem.ResolveAttack(attacker, defender,
            Multiplier(skill, attacker != null ? attacker.gameObject : null, hitIndex) * SkillCombatEffects.DamageScale(attacker, skill, defender) *
            SkillHitEffects.TargetScale(skill, defender), skill.weaponSkill.accuracyBonus, skill.weaponSkill.armorIgnorePercent,
            guaranteedHit: skill.weaponSkill.guaranteedHit, guaranteedCritical: skill.weaponSkill.guaranteedCritical);

    // Poison Coating의 턴당 독 피해 = poisonDamage x (1 + 주 능력치 x %). 최소 1
    public static int PoisonDamage(UISkillData coating, GameObject owner)
    {
        if (coating == null || coating.weaponSkill.poisonDamage <= 0) return 0;
        return AbyssCombatMath.FinalDamage(Mathf.Max(1f, coating.weaponSkill.poisonDamage * (1f + ScalingPercent(coating, owner) / 100f)));
    }

    // 불·얼음 직접 피해(명중·치명타 판정 없음, 기존과 같음). 기본 피해 x (1 + WIS x %) x 패시브 보너스. WIS는 장비 보너스 포함.
    // wisPercentPerPoint가 0이고 패시브가 없으면 baseDamage 그대로다.
    public static int SpellDamage(int baseDamage, float wisPercentPerPoint, UISkillData skill, PlayerSkills owner, UnitStats target)
    {
        return AbyssCombatMath.FinalDamage(SpellDamagePrecise(baseDamage, wisPercentPerPoint, skill, owner, target));
    }

    // Keep the authored spell-specific WIS coefficient; do not apply basic-attack WIS a second time.
    public static float SpellDamagePrecise(int baseDamage, float wisPercentPerPoint, UISkillData skill, PlayerSkills owner, UnitStats target)
    {
        if (baseDamage <= 0) return 0f;
        float bonus = owner != null ? SkillCombatEffects.DamageScale(owner.Stats, skill, target) : 1f;
        return Mathf.Max(0f, SpellBase(baseDamage, wisPercentPerPoint, owner != null ? owner.gameObject : null) * bonus * ClassBalanceTalents.DamageScale(owner, target));
    }

    public static CombatResult ResolveSpell(int baseDamage, float wisPercentPerPoint, UISkillData skill, PlayerSkills owner, UnitStats target)
    {
        float raw = SpellDamagePrecise(baseDamage, wisPercentPerPoint, skill, owner, target);
        return CombatSystem.ResolvePlayerDirectSkill(owner != null ? owner.Stats : null, target, raw, magic: true);
    }

    // 패시브를 빼고 WIS만 반영한 값(툴팁용)
    public static float SpellBase(int baseDamage, float wisPercentPerPoint, GameObject owner)
    {
        float wisScale = 1f;
        if (wisPercentPerPoint > 0f)
        {
            int wisdom = Mathf.Max(0, EffectiveAttribute(owner, AttributeType.WIS));
            wisScale += (wisdom - 10) * wisPercentPerPoint / 100f;
        }
        // Spell formula uses WIS scaling separately; apply Magic Power exactly once.
        EquipmentManager equipment = owner != null ? owner.GetComponent<EquipmentManager>() : null;
        float magicScale = equipment != null
            ? Mathf.Max(0f, 1f + equipment.GetMagicPowerBonusPercent() / 100f) : 1f;
        return baseDamage * wisScale * magicScale * PlayerTimedBuffStatus.PotionScale(owner != null ? owner.transform : null, PotionBuff.Damage);
    }
}

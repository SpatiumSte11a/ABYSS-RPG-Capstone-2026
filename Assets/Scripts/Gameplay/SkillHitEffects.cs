using Abyss.UI;
using UnityEngine;

// 궁수·도적 스킬이 명중한 뒤의 추가 효과(WeaponSkillSettings.extra). WeaponSkillController.ApplyHit이 명중했을 때 한 번 부른다.
// 피해 계산식은 바꾸지 않는다. Shadow Execution 배율만 WeaponSkillDamage.Resolve가 TargetScale로 곱한다.
public static class SkillHitEffects
{
    // 명중한 살아 있는 대상에게 효과를 건다. Venom Strike의 독 폭발로 실제로 깎인 HP를 돌려준다(경험치 판정용)
    public static int Apply(UISkillData skill, UnitStats target)
    {
        if (skill == null || target == null || target.IsDead) return 0;
        WeaponSkillSettings settings = skill.weaponSkill;
        switch (settings.extra)
        {
            case WeaponSkillExtra.Root:
                if (StatusImmunity.BlocksControl(target)) break;
                RootedStatus.Apply(target, settings.statusTurns);
                Spawn(settings.statusEffect, target);
                break;
            case WeaponSkillExtra.Expose:
                SkillTargetStatus.Expose(target, settings.armorReductionPercent, settings.statusTurns);
                Spawn(settings.statusEffect, target);
                break;
            case WeaponSkillExtra.Execute:
                // 노출은 명중했을 때만 쓰인다(빗나가면 이 함수가 불리지 않는다)
                SkillTargetStatus.ClearExposed(target);
                break;
            case WeaponSkillExtra.VenomBurst:
                int burst = SkillPoisonStatus.Burst(target, settings.venomBurstPercent);
                if (burst <= 0) break;
                Spawn(settings.statusEffect, target);
                return target.ApplyCalculatedDamage(burst);
        }
        return 0;
    }

    // Mark Target: 피해 없이 표식만 건다
    public static void Mark(UISkillData skill, EnemyController enemy)
    {
        if (skill == null || enemy == null || !enemy.TryGetComponent(out UnitStats target) || target.IsDead) return;
        SkillTargetStatus.Mark(target, skill.weaponSkill.accuracyBonus, skill.weaponSkill.statusTurns);
        Spawn(skill.weaponSkill.statusEffect, target);
    }

    // Shadow Execution: 노출된 적 +exposedBonusPercent, HP가 lowHealthThreshold% 이하면 +lowHealthBonusPercent (더한 값, 그 외 1)
    public static float TargetScale(UISkillData skill, UnitStats target)
    {
        if (skill == null || target == null) return 1f;
        if (skill.weaponSkill.extra == WeaponSkillExtra.Assassinate)
        {
            bool low = target.MaxHealth > 0 && (long)target.CurrentHealth * 100 <= (long)target.MaxHealth * skill.weaponSkill.lowHealthThreshold;
            return low || (!ClassBalanceTalents.IsBoss(target) && IsIsolated(target)) ? 1f + skill.weaponSkill.lowHealthBonusPercent / 100f : 1f;
        }
        if (skill.weaponSkill.extra != WeaponSkillExtra.Execute) return 1f;
        WeaponSkillSettings settings = skill.weaponSkill;
        int bonus = 0;
        if (SkillTargetStatus.IsExposedUnit(target)) bonus += settings.exposedBonusPercent;
        if (target.MaxHealth > 0 && target.CurrentHealth * 100 <= target.MaxHealth * settings.lowHealthThreshold)
            bonus += settings.lowHealthBonusPercent;
        return 1f + bonus / 100f;
    }

    public static bool IsIsolated(UnitStats target)
    {
        if (target == null || !target.TryGetComponent(out EnemyController subject)) return false;
        foreach (var other in EnemyController.AllEnemies)
            if (other != null && other != subject && other.Walls == subject.Walls && other.TryGetComponent(out UnitStats stats) && !stats.IsDead &&
                EnemyController.GridDistance(subject.CurrentCell, other.CurrentCell) <= 1) return false;
        return true;
    }

    private static void Spawn(GameObject prefab, UnitStats target)
    {
        if (prefab != null && Application.isPlaying)
            Object.Instantiate(prefab, target.transform.position, Quaternion.identity);
    }
}

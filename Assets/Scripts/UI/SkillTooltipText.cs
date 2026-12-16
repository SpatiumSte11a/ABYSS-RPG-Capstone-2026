using System.Globalization;
using System.Text;
using UnityEngine;

namespace Abyss.UI
{
    // 스킬 툴팁 문구만 만든다(인벤토리의 ItemTooltipText와 같은 모양).
    // 순서: 이름 → 한 줄 설명 → 피해(또는 회복·가드) → 재사용 대기 → MP → 추가 효과(Guard·Armor·Freeze·Ground) → 사거리(원거리만).
    // 패시브는 이름, 설명, 효과 한 줄(Bonus 또는 Defense, SkillPassive와 power에서 만든다).
    // 피해 줄은 실제 계산식(WeaponSkillDamage, FireballSettings, FrostSettings)과 같은 값을 보여준다.
    // 방어·치명타로 바뀌는 최종 피해는 적지 않는다.
    public static class SkillTooltipText
    {
        private const string Indent = "      ";

        // weaponRange: 장착 무기 사거리(스킬 사거리가 0일 때 사용). 플레이어가 없으면 0
        // status: 예전 호출과 호환용. 툴팁에는 표시하지 않는다(사용 불가 이유는 실제 사용 시 알림으로 보여준다)
        // owner: 플레이어. 있으면 장착 무기 기본 피해를 숫자로 보여준다
        public static string Build(UISkillData skill, int weaponRange, string status, GameObject owner = null)
        {
            var text = new StringBuilder("<size=20><color=#DFD6FF>");
            text.Append(skill.displayName).Append("</color></size>\n");
            if (!string.IsNullOrWhiteSpace(skill.description))
                text.Append("<size=13><color=#B9B1CA>").Append(skill.description).Append("</color></size>\n");
            if (!skill.IsActive)
            {
                string passive = PassiveLine(skill);
                if (passive != null) text.Append('\n').Append(passive).Append('\n');
                return text.ToString();
            }

            text.Append('\n');
            AppendPower(text, skill, owner);
            text.Append("Cooldown  ").Append(Turns(owner != null && owner.TryGetComponent(out PlayerSkills cooldownOwner) ? cooldownOwner.CooldownTurns(skill) : skill.cooldownTurns)).Append('\n');
            text.Append("MP  ").Append(ManaCost(skill, owner)).Append('\n');
            AppendEffects(text, skill, owner);
            if (IsRanged(skill))
            {
                // 무기 스킬은 실제 대상 선택과 같은 사거리(Long Draw 포함)를 보여준다
                int range = skill.range > 0 ? skill.range : weaponRange;
                if (skill.IsWeaponSkill && owner != null && owner.TryGetComponent(out PlayerController player))
                    range = WeaponSkillArea.Range(skill, player);
                text.Append("Range  ").Append(range > 0 ? range + " tiles" : "Weapon").Append('\n');
            }
            return text.ToString();
        }

        // 실제로 쓰는 MP(PlayerSkills.ManaCost와 같은 값). 플레이어가 없으면 스킬 데이터 그대로
        private static int ManaCost(UISkillData skill, GameObject owner) =>
            owner != null && owner.TryGetComponent(out PlayerSkills skills) ? skills.ManaCost(skill) : skill.manaCost;

        // 피해 밖의 실제 효과. 스킬 데이터 값을 그대로 보여준다
        private static void AppendEffects(StringBuilder text, UISkillData skill, GameObject owner)
        {
            AppendClassEffect(text, skill, owner);
            if (skill.effect == SkillEffect.Adrenaline)
                text.Append("Max HP +").Append(skill.weaponSkill.healthBonusPercent).Append("%, MP cost 0 / ").Append(skill.weaponSkill.buffTurns).Append(" turns\n");
            if (skill.effect == SkillEffect.Adrenaline)
                text.Append("After ending: cannot recover HP or MP for 3 turns.\n");
            if (skill.effect == SkillEffect.IronWall)
                text.Append("Cannot move, damage -").Append(skill.weaponSkill.damageReductionPercent).Append("% / ").Append(skill.weaponSkill.buffTurns).Append(" turns\n");
            if (skill.IsWeaponSkill && skill.weaponSkill.stunTurns > 0)
                text.Append("Stun  ").Append(skill.weaponSkill.stunTurns).Append(" turns on hit\n");
            if (skill.guardPercent > 0 && skill.effect != SkillEffect.Guard)
                text.Append("Guard  next enemy hit -").Append(skill.guardPercent).Append("% (until the enemy turn ends)\n");
            if (skill.armorBreakPercent > 0 && skill.armorBreakTurns > 0)
                text.Append("Armor  -").Append(skill.armorBreakPercent).Append("% on hit, for your next ").Append(skill.armorBreakTurns)
                    .Append(skill.armorBreakTurns == 1 ? " turn\n" : " turns\n");
            if (skill.IsWeaponSkill && skill.weaponSkill.manaRestoreOnHit > 0)
            {
                text.Append("Restore  +").Append(ClassBalanceTalents.ManaDrainRecovery(skill, owner)).Append(" MP per damaging hit\n");
                AppendRecoveryNote(text, skill.weaponSkill.manaRestoreOnHit, "");
                if (skill.skillClass == SkillClass.Mage) text.Append("Maximum mana recovery: 23 MP\n");
            }
            if (skill.IsWeaponSkill && skill.weaponSkill.pushOnHit)
                text.Append("Push  1 tile on hit (blocked by walls, units and bosses)\n");
            if (skill.IsWeaponSkill && skill.weaponSkill.interruptWindUp)
                text.Append("Interrupt  cancels an enemy's prepared attack on hit\n");
            if (skill.IsWeaponSkill && skill.weaponSkill.shape == WeaponSkillShape.Chain)
                text.Append("Ricochet  up to ").Append(skill.weaponSkill.chainTargets).Append(" enemies, next within ")
                    .Append(skill.weaponSkill.chainJumpRange).Append(" tiles, each hit once (walls block)\n");
            // FrozenStatus.TryFreeze와 같은 값: 고정 확률, 걸리면 freezeTurns 동안 모든 행동 불가
            if (skill.frost != null && skill.frost.FreezeChance > 0)
                text.Append("Freeze  ").Append(skill.frost.FreezeChance.ToString("0.##", CultureInfo.InvariantCulture))
                    .Append("% chance: no actions for ").Append(Turns(skill.frost.freezeTurns)).Append('\n');
            if (skill.frost != null && skill.frost.groundRounds > 0)
                text.Append("Ground  icy ").Append(skill.frost.groundRounds)
                    .Append(" rounds: anyone who steps on it rolls the same freeze once\n");
        }

        // 궁수·도적 추가 효과 한 줄(WeaponSkillSettings.extra, Focus, Poison Coating). 실제 처리와 같은 데이터 값을 쓴다
        private static void AppendClassEffect(StringBuilder text, UISkillData skill, GameObject owner)
        {
            WeaponSkillSettings s = skill.weaponSkill;
            if (s == null) return;
            if (skill.effect == SkillEffect.PoisonCoating)
            {
                text.Append("Poison  next ").Append(s.charges).Append(" dagger hits: ").Append(PoisonFormula(skill, owner))
                    .Append("/turn for ").Append(s.statusTurns).Append(" enemy turns (refreshes, no stack)\n");
                return;
            }
            if (skill.IsWeaponSkill && s.accuracyBonus > 0 && s.extra != WeaponSkillExtra.Mark)
                text.Append("Accuracy  +").Append(s.accuracyBonus).Append("%\n");
            if (skill.IsWeaponSkill && s.guaranteedCritical) text.Append("Critical  guaranteed on hit\n");
            if (skill.IsWeaponSkill && s.armorIgnorePercent > 0) text.Append("Armor ignored  ").Append(s.armorIgnorePercent).Append("%\n");
            switch (s.extra)
            {
                case WeaponSkillExtra.ShadowApproach:
                    text.Append("Approach  up to ").Append(s.moveSteps).Append(" tiles\n");break;
                case WeaponSkillExtra.Smoke:
                    text.Append("Smoke  3x3, ").Append(s.smokeTurns).Append(" turns\n");
                    if (s.poisonDamage > 0 && s.statusTurns > 0)
                        text.Append("Poison  ").Append(s.poisonDamage).Append("/turn for ").Append(s.statusTurns).Append(" turns after leaving smoke\n");
                    break;
                case WeaponSkillExtra.EvasiveStep:
                    if (s.moveSteps > 0) text.Append("Move  ").Append(s.moveSteps * 2 + 1).Append("x").Append(s.moveSteps * 2 + 1).Append(" around you\n");
                    text.Append("Dodge  +").Append(s.dodgeBonusPercent).Append("% for ").Append(s.statusTurns).Append(" turns\n");break;
                case WeaponSkillExtra.ShadowSwap:
                    text.Append("Decoy  stunned ").Append(s.statusTurns > 0 ? s.statusTurns : 2).Append(" turns; nearby enemies attack it (not bosses)\n");break;
                case WeaponSkillExtra.Assassinate:
                    text.Append("Bonus  +").Append(s.lowHealthBonusPercent).Append("% if HP <= ").Append(s.lowHealthThreshold).Append("% or isolated (not bosses)\n");break;
                case WeaponSkillExtra.Sniper:
                    text.Append("Prepare  fire next turn; moving cancels\n"); break;
                case WeaponSkillExtra.SmokeLeap:
                    text.Append("Leap  up to ").Append(s.moveSteps).Append(" tiles; 3x3 smoke ").Append(s.smokeTurns).Append(" turns; accuracy -").Append(s.smokeAccuracyPenalty).Append("% inside\n"); break;
                case WeaponSkillExtra.Mark:
                    text.Append("Mark  your bow attacks on it +").Append(s.accuracyBonus).Append(" accuracy, next ").Append(Actions(s.statusTurns)).Append('\n');
                    break;
                case WeaponSkillExtra.Root:
                    text.Append("Root  on hit, cannot move for ").Append(s.statusTurns).Append(s.statusTurns == 1 ? " turn" : " turns").Append(" (can still attack)\n");
                    break;
                case WeaponSkillExtra.Expose:
                    text.Append("Exposed  on hit, next ").Append(Actions(s.statusTurns)).Append(": dagger attacks ignore ").Append(s.armorReductionPercent).Append("% armor\n");
                    break;
                case WeaponSkillExtra.Execute:
                    text.Append("Bonus  +").Append(s.exposedBonusPercent).Append("% vs Exposed (used on hit), +").Append(s.lowHealthBonusPercent)
                        .Append("% if target HP ").Append(s.lowHealthThreshold).Append("% or less\n");
                    break;
                case WeaponSkillExtra.Retreat:
                    text.Append("Move  then step 1 tile away (needs a free tile)\n");
                    break;
                case WeaponSkillExtra.Ambush:
                    text.Append("Move  up to ").Append(s.moveSteps).Append(" steps to the target, then strike\n");
                    break;
                case WeaponSkillExtra.VenomBurst:
                    text.Append("Venom  vs poisoned: +").Append(s.venomBurstPercent).Append("% of remaining poison now, ends poison\n");
                    break;
            }
        }

        private static string Actions(int count) => count + (count == 1 ? " action" : " actions");

        // WeaponSkillDamage.PoisonDamage와 같은 식
        private static string PoisonFormula(UISkillData skill, GameObject owner)
        {
            WeaponSkillSettings s = skill.weaponSkill;
            string formula = s.poisonDamage + " x (1 + " + s.primaryAttribute + " x " +
                s.primaryPercentPerPoint.ToString("0.##", CultureInfo.InvariantCulture) + "%)";
            return owner != null ? formula + " = " + WeaponSkillDamage.PoisonDamage(skill, owner) : formula;
        }

        // 패시브 효과 한 줄(라벨 포함). 효과가 연결되지 않은 패시브면 null(설명만 보여준다)
        public static string PassiveLine(UISkillData skill)
        {
            string percent = skill.power + "%";
            string weapon = "while your main hand is " + SkillWeaponRules.RequiredWeaponText(skill.skillClass);
            switch (skill.passive)
            {
                case SkillPassive.WeaponAccuracy:
                    return "Bonus  Accuracy +" + skill.power + " " + weapon + " (basic attacks and skills)";
                case SkillPassive.WeaponRange:
                    return "Bonus  Range +" + skill.power + (skill.power == 1 ? " tile " : " tiles ") + weapon + " (basic attacks and targeted skills)";
                case SkillPassive.WeaponDodge:
                    return "Defense  Dodge +" + skill.power + " vs enemy attacks " + weapon;
                case SkillPassive.WeaponCrit:
                    return "Bonus  Critical chance +" + skill.power + " " + weapon + " (basic attacks and skills)";
                case SkillPassive.DirectHitReduction:
                    return "Defense  enemy direct hits -" + percent + " (any weapon, even unarmed)";
                case SkillPassive.SwordDamage:
                    return "Bonus  basic attacks and attack skills +" + percent + " damage with a Warrior main-hand weapon";
                case SkillPassive.VisionRange:
                    return "Bonus  Vision +" + skill.power + (skill.power == 1 ? " tile" : " tiles") + " (any weapon; attack and skill range unchanged)";
                case SkillPassive.SameTargetStreak:
                    return "Bonus  +" + percent + " damage per consecutive attack on the same enemy, up to +" +
                        skill.power * SkillCombatEffects.PursuitMaxSteps + "% (any weapon)";
                case SkillPassive.ChainBonus:
                    return "Bonus  +" + percent + " if your next action is a different " + skill.skillClass + " attack skill on the same enemy";
                case SkillPassive.ArmorBreakBonus:
                    return "Bonus  Warrior attack skills +" + percent + " vs armor-broken enemies";
                case SkillPassive.GuardFollowUp:
                    return "Bonus  after a guard reduces a hit, your next Warrior attack skill +" + percent;
                case SkillPassive.ManaShield:
                    return "Defense  " + percent + " damage to MP with a staff (remaining damage to HP)";
                case SkillPassive.ManaReduction:
                    return "Bonus  all skills cost " + percent + " less MP (min 1, any weapon)";
                case SkillPassive.BurningBonus:
                    return "Bonus  " + skill.element + " attack skills +" + percent + " direct damage vs burning enemies";
                case SkillPassive.ElementBonus:
                    return "Bonus  " + skill.element + " attack skills +" + percent + " direct damage";
            }
            return null;
        }

        // 핫바 칸용 짧은 툴팁. 이름 → MP → 재사용 대기 3줄만 쓴다. 대기 중이면 남은 턴을 같은 줄에 붙인다.
        // manaCost: 실제로 쓰는 MP(PlayerSkills.ManaCost). 음수면 스킬 데이터 값
        public static string BuildHotbar(UISkillData skill, int cooldownLeft, int manaCost = -1, int actualCooldown = -1)
        {
            var text = new StringBuilder("<size=20><color=#DFD6FF>");
            text.Append(skill.displayName).Append("</color></size>\n");
            text.Append("MP  ").Append(manaCost >= 0 ? manaCost : skill.manaCost).Append('\n');
            text.Append("Cooldown  ").Append(Turns(actualCooldown >= 0 ? actualCooldown : skill.cooldownTurns));
            if (cooldownLeft > 0) text.Append(" (").Append(cooldownLeft).Append(" left)");
            return text.ToString();
        }

        private static string Turns(int turns) => turns > 0 ? turns + (turns == 1 ? " turn" : " turns") : "None";

        // 원거리 공격만 사거리를 보여준다. 무기 스킬은 발사체가 있는지, 그 외에는 마법 공격인지로 정한다.
        public static bool IsRanged(UISkillData skill)
        {
            if (skill == null || !skill.IsActive) return false;
            if (skill.IsWeaponSkill)
                return skill.weaponSkill.projectileEffect != null || skill.weaponSkill.extra == WeaponSkillExtra.Mark ||
                    skill.weaponSkill.extra == WeaponSkillExtra.Ambush || skill.weaponSkill.extra == WeaponSkillExtra.ShadowApproach || skill.weaponSkill.extra == WeaponSkillExtra.Smoke || skill.weaponSkill.extra == WeaponSkillExtra.EvasiveStep;
            return skill.effect == SkillEffect.MagicAttack;
        }

        // 선행 스킬, 필요 레벨, 필요 포인트를 한 줄씩 적는다. (스킬창의 배우기 영역에서 사용, 툴팁에는 넣지 않는다)
        public static string Requirements(UISkillData skill)
        {
            var text = new StringBuilder();
            text.Append("Level ").Append(skill.requiredLevel).Append("  /  ").Append(skill.skillPointCost).Append(" SP");
            if (skill.treePointsRequired > 0)
                text.Append("  /  ").Append(skill.skillClass).Append(" tree ").Append(skill.treePointsRequired).Append("+ SP");
            foreach (UISkillData required in skill.prerequisites)
            {
                if (required != null)
                    text.Append("\nAfter ").Append(required.displayName);
            }
            var options = new StringBuilder();
            foreach (UISkillData option in skill.anyPrerequisites)
            {
                if (option == null) continue;
                options.Append(options.Length > 0 ? " or " : "").Append(option.displayName);
            }
            if (options.Length > 0) text.Append("\nAfter any: ").Append(options);
            if (skill.replaces != null) text.Append("\nReplaces ").Append(skill.replaces.displayName).Append(" (choose one)");
            return text.ToString();
        }

        // 피해(또는 회복) 줄. 두 줄까지 쓸 수 있다.
        private static void AppendPower(StringBuilder text, UISkillData skill, GameObject owner)
        {
            if (skill.IsWeaponSkill && !skill.weaponSkill.DealsDamage)
            {
                text.Append("Damage  None\n");
                return;
            }
            if (skill.IsWeaponSkill)
            {
                // WeaponSkillDamage.Multiplier와 같은 식: 무기 피해 x power% x (1 + 주 능력치 x %)
                // 마지막 타격 배율이 있으면: 무기 피해 x (power% x 앞 타격 수 + 마지막 타격% final) x (1 + ...)
                var settings = skill.weaponSkill;
                int weapon = WeaponBaseDamage(owner);
                if (skill.skillClass == SkillClass.Warrior)
                {
                    AldricInnateTalents.AppendWarriorDamage(text, skill, owner, weapon);
                    return;
                }
                text.Append("Damage  ").Append(weapon >= 0 ? "Weapon " + weapon : "Weapon").Append(" x ");
                if (settings.HasFinisher)
                {
                    float finisher = skill.power * settings.finisherMultiplier;
                    text.Append('(').Append(skill.power).Append("% x ").Append(settings.hits - 1).Append(" + ")
                        .Append(finisher.ToString("0.#", CultureInfo.InvariantCulture)).Append("% final)");
                }
                else
                {
                    text.Append(skill.power).Append('%');
                    if (settings.hits > 1) text.Append(" x ").Append(settings.hits).Append(" hits");
                }
                text.Append('\n').Append(Indent).Append("x (1 + (").Append(settings.primaryAttribute)
                    .Append(" - 10) x ").Append(settings.primaryPercentPerPoint.ToString(CultureInfo.InvariantCulture)).Append("%)\n");
                ClassBalanceTalents.AppendWeaponEstimate(text, skill, owner, weapon);
                return;
            }
            if (skill.fireball != null)
            {
                // FireballController/WeaponSkillDamage.SpellDamage와 같은 식(직격만 WIS를 곱한다)
                var fire = skill.fireball;
                if (fire.mode != FireSpellMode.Wall)
                {
                    text.Append("Damage  ").Append(SpellFormula(fire.impactDamage, fire.wisPercentPerPoint));
                    text.Append(fire.mode == FireSpellMode.Meteor ? " / target\n" : " x " + fire.missileCount + " missiles\n");
                    ClassBalanceTalents.AppendSpellEstimate(text, fire.impactDamage, fire.wisPercentPerPoint, skill, owner);
                }
                if (fire.mode == FireSpellMode.Meteor)
                    text.Append("Impact  next turn, no lingering fire\n");
                else
                    text.Append("Fire  ").Append(fire.groundDamage).Append("/turn (").Append(fire.groundRounds).Append(" rounds), burn ")
                        .Append(fire.burnDamage).Append("/turn (").Append(fire.burnTurns).Append(" turns)\n");

                return;
            }
            if (skill.frost != null)
            {
                text.Append("Damage  ").Append(SpellFormula(skill.frost.damage, skill.frost.wisPercentPerPoint)).Append('\n');
                ClassBalanceTalents.AppendSpellEstimate(text, skill.frost.damage, skill.frost.wisPercentPerPoint, skill, owner);
                return;
            }
            string planned = skill.previewOnly ? " (planned)" : "";
            switch (skill.effect)
            {
                case SkillEffect.Lifesteal:
                    // WarriorLifestealStatus.Apply와 같은 값(WIS 배율, 최대 100%)
                    int lifesteal = Mathf.Clamp(Recovery(skill.weaponSkill.lifestealPercent, owner), 0, 35);
                    text.Append("Life steal  ").Append(lifesteal).Append("% of direct damage / ").Append(skill.weaponSkill.buffTurns).Append(" turns\n");
                    AppendRecoveryNote(text, skill.weaponSkill.lifestealPercent, "%");
                    text.Append("Maximum life steal: 35%\n");
                    break;
                case SkillEffect.SelfHeal:
                    // PlayerSkills.TryUse와 같은 총 회복량(WIS 배율). 턴마다가 아니라 buffTurns 동안의 합계다
                    text.Append("Heal  ").Append(Recovery(skill.power, owner)).Append(" HP / ").Append(skill.weaponSkill.buffTurns).Append(" turns").Append(planned).Append('\n');
                    AppendRecoveryNote(text, skill.power, "");
                    break;
                case SkillEffect.Evasion:
                    text.Append("Dodge +").Append(skill.weaponSkill.dodgeBonusPercent).Append("% / ").Append(skill.weaponSkill.buffTurns).Append(" turns\n");
                    break;
                case SkillEffect.Guard:
                    text.Append("Guard  next enemy hit -").Append(skill.guardPercent).Append("% (until the enemy turn ends)\n");
                    break;
                case SkillEffect.Focus:
                    text.Append("Accuracy +").Append(skill.weaponSkill.accuracyBonus).Append("% / ").Append(skill.weaponSkill.buffTurns).Append(" turns\n");
                    break;
                case SkillEffect.WeaponAttack:
                    text.Append("Damage  Weapon x ").Append(skill.power).Append('%').Append(planned).Append('\n');
                    break;
                case SkillEffect.MagicAttack:
                    text.Append("Damage  ").Append(skill.power).Append(planned).Append('\n');
                    break;
            }
        }

        // 스킬 회복량(SkillRecovery와 같은 값). 플레이어가 없으면 기본값
        private static int Recovery(int amount, GameObject owner) => owner != null ? SkillRecovery.Scale(amount, owner) : amount;

        // 회복 줄 아래에 기본값과 WIS 배율을 적는다
        private static void AppendRecoveryNote(StringBuilder text, int baseAmount, string unit) =>
            text.Append(Indent).Append("base ").Append(baseAmount).Append(unit).Append(", +").Append(SkillRecovery.PercentPerWisdom)
                .Append("% per WIS above ").Append(SkillRecovery.BaselineWisdom).Append('\n');

        // 불·얼음 직접 피해 식. WIS 배율이 없으면 기존처럼 숫자만
        private static string SpellFormula(int baseDamage, float wisPercentPerPoint) =>
            wisPercentPerPoint > 0
                ? baseDamage + " x (1 + (WIS - 10) x " + wisPercentPerPoint.ToString("0.##", CultureInfo.InvariantCulture) + "%)"
                : baseDamage.ToString();

        // CombatSystem과 같은 기본값: 장착 무기 피해, 무기가 없으면 UnitStats.Attack. 플레이어가 없으면 -1
        private static int WeaponBaseDamage(GameObject owner)
        {
            if (owner == null) return -1;
            var equipment = owner.GetComponent<EquipmentManager>();
            if (equipment != null && equipment.Weapon != null) return equipment.Weapon.baseDamage;
            var stats = owner.GetComponent<UnitStats>();
            return stats != null ? stats.Attack : -1;
        }
    }
}

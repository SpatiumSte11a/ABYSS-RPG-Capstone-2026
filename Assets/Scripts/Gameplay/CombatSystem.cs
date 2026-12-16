using UnityEngine;

public class CombatResult
{
    public bool hit;
    public bool dodged;
    public bool critical;
    public bool blocked;
    public int damage;
    public UnitStats source;
    // Null for legacy callers that construct a result with an already rounded value.
    public float? unroundedDamage;
}

public class CombatSystem : MonoBehaviour
{
    [Header("Combat Test")]
    [SerializeField] private UnitStats testAttacker;
    [SerializeField] private UnitStats testDefender;

    public static CombatResult ResolveAttack(UnitStats attacker, UnitStats defender)
    {
        return ResolveAttack(attacker, defender, null);
    }

    // skillMultiplier already contains the skill's primary scaling; do not apply it twice.
    public static CombatResult ResolveAttack(UnitStats attacker, UnitStats defender,
        float? skillMultiplier, float skillAccuracyBonus = 0f, float armorIgnorePercent = 0f,
        float basicDamageMultiplier = 1f, bool guaranteedHit = false, bool guaranteedCritical = false)
    {
        if (attacker == null || defender == null) return new CombatResult { source = attacker };
        var a = Stats(attacker);
        var equipment = attacker.GetComponent<EquipmentManager>();
        var weapon = equipment != null ? equipment.Weapon : null;
        bool magic = weapon != null && weapon.attackType == AttackType.Magic;
        float accuracy = a != null ? a.RawAccuracyPercent : 80f + PlayerTimedBuffStatus.AccuracyBonus(attacker)
            + PlayerTimedBuffStatus.PotionBonus(attacker, PotionBuff.Accuracy);
        accuracy += SkillCombatEffects.SituationalAccuracy(attacker, defender) + skillAccuracyBonus;
        accuracy -= AthleticsOffBalance.ConsumePenalty(attacker);
        accuracy -= SmokeScreen.PlayerAttackPenalty(attacker, defender);
        float raw = weapon != null ? weapon.baseDamage : attacker.Attack;
        if (skillMultiplier.HasValue) raw *= Mathf.Max(0f, skillMultiplier.Value);
        else if (a != null) raw *= 1f + (magic ? a.MagicPowerBonusPercent : a.PhysicalDamageBonusPercent) / 100f;
        raw *= Mathf.Max(0f, basicDamageMultiplier);
        raw *= ClassBalanceTalents.DamageScale(attacker, defender);
        raw *= PlayerTimedBuffStatus.PotionScale(attacker, PotionBuff.Damage);
        return ResolveCore(attacker, defender, raw, magic, accuracy, false, true, guaranteedHit,
            false, guaranteedCritical, armorIgnorePercent, a, Random.value, Random.value, Random.value, Random.value);
    }

    // Enemy ATK is the existing authored attack value, not the equipped player's weapon formula.
    // Ranged accuracy may already have been rolled for projectile presentation. Only the dodge roll remains.
    public static CombatResult ResolveEnemyAttack(UnitStats attacker, UnitStats defender, float rawDamage,
        bool magic = false, float accuracy = 100f, bool accuracyAlreadyPassed = false,
        bool canCrit = true, bool ignoreDodge = false, bool guaranteedHit = false)
    {
        return ResolveCore(attacker, defender, rawDamage, magic, accuracy, accuracyAlreadyPassed,
            canCrit, guaranteedHit, ignoreDodge, false, 0f, null,
            Random.value, Random.value, Random.value, Random.value);
    }

    public static CombatResult ResolveEnemyAttackWithRolls(UnitStats attacker, UnitStats defender,
        float rawDamage, bool magic, float accuracy, bool accuracyAlreadyPassed, bool canCrit,
        bool ignoreDodge, bool guaranteedHit, float accuracyRoll, float dodgeRoll, float critRoll, float blockRoll)
    {
        return ResolveCore(attacker, defender, rawDamage, magic, accuracy, accuracyAlreadyPassed,
            canCrit, guaranteedHit, ignoreDodge, false, 0f, null, accuracyRoll, dodgeRoll, critRoll, blockRoll);
    }

    // Authored direct skill damage already contains its own scaling and passive bonuses.
    // Spells keep their existing automatic-hit behavior (smoke is checked by the caller).
    public static CombatResult ResolvePlayerDirectSkill(UnitStats attacker, UnitStats defender, float rawDamage,
        bool magic, float accuracy = 100f, bool guaranteedHit = true, bool canCrit = false)
    {
        return ResolvePlayerDirectSkillWithRolls(attacker, defender, rawDamage, magic, accuracy, guaranteedHit,
            canCrit, Random.value, Random.value, Random.value, Random.value);
    }

    public static CombatResult ResolvePlayerDirectSkillWithRolls(UnitStats attacker, UnitStats defender, float rawDamage,
        bool magic, float accuracy, bool guaranteedHit, bool canCrit, float accuracyRoll, float dodgeRoll, float critRoll, float blockRoll)
    {
        return ResolveCore(attacker, defender, rawDamage, magic, accuracy, false, canCrit, guaranteedHit,
            false, false, 0f, Stats(attacker), accuracyRoll, dodgeRoll, critRoll, blockRoll);
    }

    private static CalculatedStats Stats(UnitStats unit)
    {
        var attributes = unit != null ? unit.GetComponent<CharacterAttributes>() : null;
        return attributes != null && attributes.Balance != null ? CharacterStatCalculator.Calculate(attributes) : null;
    }

    private static CombatResult ResolveCore(UnitStats attacker, UnitStats defender, float rawDamage, bool magic,
        float accuracy, bool accuracyAlreadyPassed, bool canCrit, bool guaranteedHit, bool ignoreDodge,
        bool guaranteedCritical, float fixedPen, CalculatedStats a, float accuracyRoll, float dodgeRoll, float critRoll, float blockRoll)
    {
        var r = new CombatResult { source = attacker };
        if (attacker == null || defender == null || defender.IsDead || attacker.IsDead) return r;
        var d = Stats(defender);
        var ap = attacker.GetComponent<AbyssEnemyCombatStats>();
        var dp = defender.GetComponent<AbyssEnemyCombatStats>();
        var enemy = defender.GetComponent<EnemyController>();
        var equipment = defender.GetComponent<EquipmentManager>();
        bool specialEvasion = enemy != null && enemy.IsBoss && dp != null && dp.SpecialBossEvasion;
        float dodge = d != null ? d.RawDodgeChancePercent : (dp != null ? dp.dodge : 5f)
            + PlayerTimedBuffStatus.PotionBonus(defender, PotionBuff.Evasion);
        dodge += RogueEvasionStatus.Bonus(defender) + AthleticsEvasionStatus.Bonus(defender)
            + AthleticsRuntime.ReactionDodgeBonus(defender);
        dodge = Mathf.Max(0f, Mathf.Clamp(dodge, 0f, AbyssCombatMath.MaxDodge) - SlimePuddles.DodgePenalty(defender));
        accuracy = Mathf.Clamp(accuracy, 0f, AbyssCombatMath.MaxAccuracy);
        // A passed projectile roll must not turn 55% accuracy into 100% accuracy for dodge suppression.
        AbyssCombatMath.HitOutcome outcome = specialEvasion ? AbyssCombatMath.HitOutcome.Dodge :
            guaranteedHit ? AbyssCombatMath.HitOutcome.Hit : accuracyAlreadyPassed
                ? (!ignoreDodge && AbyssCombatMath.PassRoll(AbyssCombatMath.EffectiveDodge(accuracy, dodge), dodgeRoll)
                    ? AbyssCombatMath.HitOutcome.Dodge : AbyssCombatMath.HitOutcome.Hit)
                : AbyssCombatMath.ResolveHit(accuracy, dodge, accuracyRoll, dodgeRoll, false, false, ignoreDodge);
        if (outcome != AbyssCombatMath.HitOutcome.Hit)
        {
            r.dodged = outcome == AbyssCombatMath.HitOutcome.Dodge;
            return r;
        }
        r.hit = true;
        bool enemySource = attacker.GetComponent<EnemyController>() != null;
        float chance = a != null ? a.RawCritChancePercent : (ap != null && ap.critChance >= 0f ? ap.critChance :
            enemySource ? AbyssEnemyCombatStats.FloorCrit(attacker.gameObject.scene.name) : 5f)
            + PlayerTimedBuffStatus.PotionBonus(attacker, PotionBuff.Critical);
        float multiplier = a != null ? a.CritMultiplier : ap != null ? ap.critMultiplier : 1.5f;
        r.critical = AbyssCombatMath.RollCritical(chance, critRoll, guaranteedCritical, canCrit);
        float damage = AbyssCombatMath.CriticalDamage(rawDamage, multiplier, r.critical);
        if (magic)
        {
            float mr = d != null ? d.MagicResistancePercent : dp != null ? dp.magicResistance : 0f;
            float pen = a != null ? a.MagicPenetrationPercent : ap != null ? ap.magicPenetration : 0f;
            damage = AbyssCombatMath.AfterMagic(damage, mr, pen);
        }
        else
        {
            // CharacterStatCalculator already includes the defense potion. Do not multiply it twice.
            float armor = d != null && equipment != null ? d.Armor : (equipment != null ? equipment.GetTotalArmor() : defender.Defense)
                * PlayerTimedBuffStatus.PotionScale(defender, PotionBuff.Defense);
            armor = ReducedArmor(armor, attacker, defender);
            float pen = a != null ? a.ArmorPenetrationPercent : ap != null ? ap.armorPenetration : 0f;
            damage = AbyssCombatMath.AfterArmor(damage, armor, pen, fixedPen);
            bool guard = enemy != null && enemy.Memory.IsGuarding && equipment != null && equipment.HasShield();
            bool eligible = d != null ? d.CanBlock : equipment != null && equipment.Weapon != null;
            float blockChance = d != null ? d.BlockChancePercent : equipment != null ? equipment.GetBlockChanceBonus() : 0f;
            float reduction = d != null ? d.BlockReductionPercent : equipment != null && equipment.HasShield() ? 35f : 10f;
            // Existing monster guard is an explicit ability; retain its authored shield chance and legacy strength.
            if (guard) { eligible = true; blockChance = equipment.GetBlockChanceBonus(); reduction = 50f; }
            r.blocked = damage > 0f && AbyssCombatMath.RollBlock(eligible, blockChance, blockRoll, guard);
            damage = AbyssCombatMath.AfterBlock(damage, r.blocked, reduction, guard);
        }
        r.unroundedDamage = damage;
        // Preview only; HP commit uses unroundedDamage after all defenses.
        r.damage = AbyssCombatMath.FinalDamage(damage);
        return r;
    }

    // Preserve armor break and dagger exposure as multiplicative armor reductions.
    public static float ReducedArmor(float armor, UnitStats attacker, UnitStats defender)
    {
        float reduced = Mathf.Max(0f, armor) * ArmorBreakStatus.ArmorMultiplier(defender);
        float exposed = Mathf.Clamp(SkillCombatEffects.ExposedArmorPercent(attacker, defender), 0f, 100f);
        return reduced * (1f - exposed / 100f);
    }

    public static bool IsInAttackRange(Vector3Int attackerCell, Vector3Int targetCell, int range)
    {
        int dx = Mathf.Abs(attackerCell.x - targetCell.x);
        int dy = Mathf.Abs(attackerCell.y - targetCell.y);
        int distance = Mathf.Max(dx, dy);
        return distance > 0 && distance <= range;
    }

    [ContextMenu("Test Combat")]
    private void TestCombat()
    {
        if (testAttacker == null || testDefender == null) { Debug.LogWarning("Assign Test Attacker and Test Defender!"); return; }
        CombatResult r = ResolveAttack(testAttacker, testDefender);
        Debug.Log($"COMBAT TEST\nHit: {r.hit}\nDodged: {r.dodged}\nCritical: {r.critical}\nBlocked: {r.blocked}\nFinal Damage: {r.damage}");
    }
}

using System;
using UnityEngine;

public class UnitStats : MonoBehaviour
{
    [Header("Base Stats")]
    [SerializeField] private int maxHealth = 100;
    [SerializeField] private int maxMana = 0;
    [SerializeField] private int attack = 10;
    [SerializeField] private int defense = 2;

    private int temporaryHealthPercent;
    private bool athleticsDirectDamageContext;
    private CharacterAttributes attributes;
    private EquipmentManager equipment;

    public int MaxHealth { get; private set; }
    public int CurrentHealth { get; private set; }

    public int MaxMana { get; private set; }
    public int CurrentMana { get; private set; }

    public int Attack => attack;
    public int Defense => defense;

    public bool IsDead => CurrentHealth <= 0;

    public event Action<int, int> HealthChanged;
    public event Action<int> DamageTaken;
    // 공격 결과 표시용. (CombatSystem 결과, 실제로 깎인 HP). 불·얼음 같은 일반 피해는 결과가 null이다.
    // 빗나감/회피는 HP가 그대로라 DamageTaken 없이 이 이벤트만 0으로 알린다.
    public event Action<CombatResult, int> HitReported;
    // Presentation only: final damage before the remaining-HP clamp.
    public event Action<CombatResult, int> HitDisplayReported;
    public event Action<int> HealthRestored;
    public event Action<int, int> ManaChanged;
    public event Action Died;

    private void Awake()
    {
        attributes = GetComponent<CharacterAttributes>();
        equipment = GetComponent<EquipmentManager>();

        MaxHealth = GetMaxHealth();
        MaxMana = GetMaxMana();

        CurrentHealth = MaxHealth;
        CurrentMana = MaxMana;
    }

    private void OnEnable()
    {
        if (attributes != null)
            attributes.AttributesChanged += RecalculateResources;
        if (equipment != null)
            equipment.EquipmentChanged += RecalculateEquipmentResources;
    }

    private void OnDisable()
    {
        if (attributes != null)
            attributes.AttributesChanged -= RecalculateResources;
        if (equipment != null)
            equipment.EquipmentChanged -= RecalculateEquipmentResources;
    }

    private int GetMaxHealth()
    {
        if (attributes != null)
            return Mathf.Max(1, Mathf.RoundToInt(attributes.PreviewMaxHP * (1f + temporaryHealthPercent / 100f)));

        return Mathf.Max(1, Mathf.RoundToInt(maxHealth * (1f + temporaryHealthPercent / 100f)));
    }

    private int GetMaxMana()
    {
        if (attributes != null)
            return Mathf.Max(0, attributes.PreviewMaxMP);

        return Mathf.Max(0, maxMana);
    }

    private void RecalculateResources()
    {
        if (IsDead)
            return;

        int newMaxHealth = GetMaxHealth();
        int newMaxMana = GetMaxMana();

        int healthDifference = newMaxHealth - MaxHealth;
        int manaDifference = newMaxMana - MaxMana;

        MaxHealth = newMaxHealth;
        MaxMana = newMaxMana;

        CurrentHealth = Mathf.Clamp(
            CurrentHealth + healthDifference,
            1,
            MaxHealth
        );

        CurrentMana = Mathf.Clamp(
            CurrentMana + manaDifference,
            0,
            MaxMana
        );

        HealthChanged?.Invoke(CurrentHealth, MaxHealth);
        ManaChanged?.Invoke(CurrentMana, MaxMana);
    }

    // Changing or reforging equipment never grants current HP or MP
    // Lowering the maximum clamps the resources without killing a living unit
    private void RecalculateEquipmentResources()
    {
        if (IsDead) return;
        MaxHealth = GetMaxHealth();
        MaxMana = GetMaxMana();
        CurrentHealth = EquipmentAffixCombatV2.ClampLivingHP(CurrentHealth, MaxHealth);
        CurrentMana = EquipmentAffixCombatV2.ClampMP(CurrentMana, MaxMana);
        HealthChanged?.Invoke(CurrentHealth, MaxHealth);
        ManaChanged?.Invoke(CurrentMana, MaxMana);
    }

    // 저장·씬 이동 데이터의 현재 HP/MP를 넣는다. 최대값은 지금 능력치·장비로 다시 계산하고 그 안으로 맞춘다 (HP는 최소 1).
    // 능력치·장비를 먼저 복원한 뒤에 부른다.
    public void RestoreResources(int health, int mana)
    {
        MaxHealth = GetMaxHealth();
        MaxMana = GetMaxMana();
        CurrentHealth = Mathf.Clamp(health, 1, MaxHealth);
        CurrentMana = Mathf.Clamp(mana, 0, MaxMana);
        HealthChanged?.Invoke(CurrentHealth, MaxHealth);
        ManaChanged?.Invoke(CurrentMana, MaxMana);
    }

    public int TakeDamage(int attackPower)
    {
        if (IsDead)
            return 0;

        // Legacy damage calculation
        int damage = Mathf.Max(1, Mathf.RoundToInt(attackPower - defense * PlayerTimedBuffStatus.PotionScale(this, PotionBuff.Defense)));

        // 적의 직접 공격만 이 함수를 쓴다(근접·화살·돌진·생명력 흡수). 플레이어의 가드·Iron Skin이 여기서 줄인다.
        // 바닥 불·화상·함정·독 같은 지형 피해는 ApplyCalculatedDamage를 써야 한다(가드에 걸리지 않게).
        if (TryGetComponent(out SkillCombatEffects skillEffects))
        {
            // 플레이어는 계산된 회피율로 적의 직접 공격을 피할 수 있다. 피하면 DODGE만 띄우고 가드는 남긴다
            if (skillEffects.RollDirectHitDodge())
            {
                ApplyCombatResult(new CombatResult { dodged = true });
                return 0;
            }
            // Direct mitigation is applied once in ApplyDamage below.
        }

        athleticsDirectDamageContext = true;
        try { return ApplyCalculatedDamage(damage); }
        finally { athleticsDirectDamageContext = false; }
    }

    // CombatSystem.ResolveAttack 결과를 그대로 적용한다. 판정을 다시 굴리지 않는다.
    // 빗나감/회피도 알리고(HP 변화 없음), 실제로 깎인 HP를 돌려준다.
    public int ApplyCombatResult(CombatResult result)
    {
        if (result == null || IsDead)
            return 0;

        if (!result.hit)
        {
            ReportHit(result, 0, 0);
            GameSfx.UnitHit(this, result, 0);
            return 0;
        }

        return ApplyDamage(result.damage, result, true, result.source);
    }

    public int ApplyCalculatedDamage(int damage)
    {
        return ApplyDamage(damage, null);
    }

    public int ApplySourcedDamage(int damage, Component source, bool scaleFamily = false)
    {
        if (scaleFamily && damage > 0) damage = Mathf.Max(1, Mathf.RoundToInt(damage * ClassBalanceTalents.DamageScale(source, this)));
        return ApplyDamage(damage, null, false, source);
    }

    private int ApplyDamage(int damage, CombatResult result, bool directAttack = false, Component source = null)
    {
        if (IsDead)
            return 0;

        if (damage <= 0)
        {
            // 막기로 피해가 0이 된 경우만 BLOCK을 알린다
            if (result != null && result.blocked)
            {
                ReportHit(result, 0, 0);
                GameSfx.UnitHit(this, result, 0);
            }
            return 0;
        }

        bool precise = result != null && result.unroundedDamage.HasValue;
        float remaining = precise ? result.unroundedDamage.Value : damage;
        if (precise)
        {
            if ((athleticsDirectDamageContext || directAttack) && TryGetComponent(out SkillCombatEffects directEffects))
                remaining = directEffects.ReduceResolvedDirectHit(remaining);
            if (WarriorBuffStatus.HoldsInPlace(this))
                remaining = AbyssCombatMath.Reduce(remaining, GetComponent<WarriorBuffStatus>().DamageReductionPercent);
            remaining = StoneSkinStatus.ReduceResolved(this, remaining);
            if (TryGetComponent(out EnemyController enemy) && BossChannelGuard.IsChanneling(enemy.Memory)) remaining = 0f;
        }
        else
        {
            if (athleticsDirectDamageContext || directAttack)
            {
                if (TryGetComponent(out SkillCombatEffects directEffects))
                    damage = directEffects.ReduceDirectHit(damage);
            }
            damage = WarriorBuffStatus.ReduceDamage(this, damage);
            damage = StoneSkinStatus.Reduce(this, damage); // 돌 피부(4층 리자드 우두머리) 동안 줄이거나 무적
            damage = BossChannelGuard.Reduce(this, damage); // 4층 드래곤 보스가 화염 폭격·지옥불 파동 중이면 무적
            remaining = damage;
        }
        if (remaining <= 0f)
        {
            // 돌 피부·화염 폭격·지옥불 파동 무적: 체력은 그대로, 머리 위에 BLOCK만 띄운다
            var immune = new CombatResult { hit = true, blocked = true };
            ReportHit(immune, 0, 0);
            GameSfx.UnitHit(this, immune, 0);
            return 0;
        }
        if (precise)
        {
            if (TryGetComponent(out SkillCombatEffects preciseEffects))
                remaining = preciseEffects.AbsorbResolvedDamageWithMana(this, remaining);
            damage = AbyssCombatMath.FinalDamage(remaining);
        }
        else if (TryGetComponent(out SkillCombatEffects effects))
            damage = effects.AbsorbDamageWithMana(this, damage);
        // 남은 HP보다 큰 공격은 실제로 깎인 HP만큼만 데미지로 친다.
        int displayDamage = Mathf.Max(0, damage);
        damage = Mathf.Min(damage, CurrentHealth);
        CurrentHealth = Mathf.Max(0, CurrentHealth - damage);
        AthleticsRuntime.AfterDamage(this, damage, athleticsDirectDamageContext || directAttack);

        if (DamageTaken != null)
        {
            DamageTaken.Invoke(damage);
        }

        // Die보다 먼저 알려야 쓰러뜨린 공격의 숫자도 뜬다
        ReportHit(result, damage, displayDamage);
        GameSfx.UnitHit(this, result, damage);

        Debug.Log(
            $"{name} took {damage} damage. " +
            $"HP: {CurrentHealth}/{MaxHealth}"
        );

        HealthChanged?.Invoke(CurrentHealth, MaxHealth);

        if (CurrentHealth == 0)
        {
            ClassBalanceTalents.RecordKill(source, this);
            Die();
        }

        return damage;
    }

    private void ReportHit(CombatResult result, int actualDamage, int displayDamage)
    {
        HitReported?.Invoke(result, actualDamage);
        HitDisplayReported?.Invoke(result, displayDamage);
    }

    public void Heal(int amount)
    {
        if (IsDead || amount <= 0 || WarriorBuffStatus.BlocksRecovery(this))
            return;

        int healthBefore = CurrentHealth;

        CurrentHealth = Mathf.Min(
            MaxHealth,
            CurrentHealth + amount
        );

        Debug.Log(
            $"{name} healed {amount}. " +
            $"HP: {CurrentHealth}/{MaxHealth}"
        );

        HealthChanged?.Invoke(CurrentHealth, MaxHealth);

        int restored = CurrentHealth - healthBefore;

        if (restored > 0 && HealthRestored != null)
        {
            HealthRestored.Invoke(restored);
        }
    }

    public bool TrySpendMana(int amount) => TrySpendMana(amount, true);

    public bool TrySpendMana(int amount, bool triggerSkillRecovery)
    {
        if (IsDead || amount < 0 || CurrentMana < amount)
            return false;

        CurrentMana -= amount;
        if (triggerSkillRecovery) AthleticsRuntime.AfterManaSpent(this, amount);
        ManaChanged?.Invoke(CurrentMana, MaxMana);

        return true;
    }

    // One temporary maximum-HP bonus; equipment recalculation retains it. Expiry cannot kill.
    public void SetTemporaryHealthBonusPercent(int percent)
    {
        if (IsDead) { temporaryHealthPercent = 0; return; }
        int before = MaxHealth;
        temporaryHealthPercent = Mathf.Max(0, percent);
        MaxHealth = GetMaxHealth();
        CurrentHealth = Mathf.Clamp(CurrentHealth + MaxHealth - before, 1, MaxHealth);
        HealthChanged?.Invoke(CurrentHealth, MaxHealth);
    }

    public void RestoreMana(int amount)
    {
        if (IsDead || amount <= 0 || WarriorBuffStatus.BlocksRecovery(this))
            return;

        CurrentMana = Mathf.Min(
            MaxMana,
            CurrentMana + amount
        );

        ManaChanged?.Invoke(CurrentMana, MaxMana);
    }

    // Called before Died, from the same damage transaction.
    public void AthleticsRescueTo(int newHealth, int newMana)
    {
        CurrentHealth = Mathf.Clamp(newHealth, 1, MaxHealth);
        CurrentMana = Mathf.Clamp(Mathf.Max(CurrentMana, newMana), 0, MaxMana);
        HealthChanged?.Invoke(CurrentHealth, MaxHealth);
        ManaChanged?.Invoke(CurrentMana, MaxMana);
    }

    private void Die()
    {
        Debug.Log($"{name} died.");

        Died?.Invoke();
        GameSfx.UnitDied(this);

        PlayerController player = GetComponent<PlayerController>();

        if (player != null)
        {
            player.enabled = false;

            if (TurnManager.Instance != null)
                TurnManager.Instance.GameOver();

            return;
        }

        Destroy(gameObject);
    }
}

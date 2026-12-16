// ABYSS Class Balance V2.2 FINAL
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using UnityEngine;
using Abyss.UI;
using Random = UnityEngine.Random;

[DisallowMultipleComponent]
public sealed class ClassBalanceTalents : MonoBehaviour
{
    private int[] kills = new int[6];
    private int manaCycle;
    private static readonly string[] FamilyNames = { "Slimes", "Goblins", "Skeletons", "Golems", "Lizards", "Dragons" };

    public static bool IsHero(Component owner, SkillClass hero) => owner != null &&
        owner.TryGetComponent(out PlayerClassSetup setup) && setup.Definition != null && setup.Definition.classId == hero;
    public static Component ActivePlayer() => UnityEngine.Object.FindFirstObjectByType<PlayerClassSetup>();
    private static ClassBalanceTalents State(Component owner, bool create)
    {
        if (owner == null) return null;
        if (owner.TryGetComponent(out ClassBalanceTalents state)) return state;
        return create ? owner.gameObject.AddComponent<ClassBalanceTalents>() : null;
    }
    public static int[] NormalizeKills(int[] source)
    {
        int[] result = new int[6];
        if (source != null) for (int i = 0; i < Math.Min(6, source.Length); i++) result[i] = Mathf.Clamp(source[i], 0, 25);
        return result;
    }
    public static void Capture(Component owner, PlayerSnapshot snapshot)
    {
        var state = State(owner, false);
        snapshot.FamilyKills = NormalizeKills(state != null ? state.kills : null);
        snapshot.ManaEconomyCount = state != null ? Mathf.Clamp(state.manaCycle, 0, 2) : 0;
    }
    public static void Restore(Component owner, PlayerSnapshot snapshot)
    {
        var state = State(owner, true);
        if (state == null) return;
        state.kills = NormalizeKills(snapshot.FamilyKills);
        state.manaCycle = Mathf.Clamp(snapshot.ManaEconomyCount, 0, 2);
    }
    public static int Family(Component enemy) => enemy != null && enemy.TryGetComponent(out ClassBalanceEnemyFamily family) ? family.family : -1;
    public static bool IsBoss(UnitStats target) => target != null && target.TryGetComponent(out EnemyController enemy) && enemy.IsBoss;
    public static int KillCount(Component owner, int family)
    {
        var state = State(owner, false);
        return state != null && family >= 0 && family < 6 ? state.kills[family] : 0;
    }
    public static float FamilyBonus(int kills) => Mathf.Clamp(kills, 0, 25) * .6f;
    public static float DamageScale(Component owner, UnitStats target)
    {
        if (!IsHero(owner, SkillClass.Archer) || target == null || !target.TryGetComponent(out EnemyController enemy) || enemy.IsBoss || enemy.IsPassiveTrainingTarget) return 1f;
        int family = Family(enemy);
        return 1f + FamilyBonus(KillCount(owner, family)) / 100f;
    }
    public static void RecordKill(Component owner, UnitStats target)
    {
        if (!IsHero(owner, SkillClass.Archer) || target == null || !target.TryGetComponent(out EnemyController enemy) || enemy.IsBoss || enemy.IsPassiveTrainingTarget || EnemyExperienceReward.IsSummonedEnemy(enemy)) return;
        int family = Family(enemy);
        if (family < 0 || family >= 6) return;
        var state = State(owner, true);
        state.kills[family] = Mathf.Min(25, state.kills[family] + 1);
    }
    public static int DiscountMana(Component owner, UISkillData skill, int cost)
    {
        if (cost <= 0 || skill == null || !skill.IsActive || skill.skillClass != SkillClass.Mage || !IsHero(owner, SkillClass.Mage)) return cost;
        var state = State(owner, false);
        return state != null && state.manaCycle == 2 ? Mathf.Max(1, cost / 2 + cost % 2) : cost;
    }
    public static bool SpendSkillMana(PlayerSkills owner, UISkillData skill)
    {
        if (owner == null || owner.Stats == null || skill == null) return false;
        int cost = owner.ManaCost(skill);
        if (!owner.Stats.TrySpendMana(cost)) return false;
        if (cost > 0 && skill.IsActive && skill.skillClass == SkillClass.Mage && IsHero(owner, SkillClass.Mage))
        {
            var state = State(owner, true);
            state.manaCycle = (state.manaCycle + 1) % 3;
        }
        return true;
    }
    public static int ManaDrainRecovery(UISkillData skill, GameObject owner)
    {
        if (skill == null) return 0;
        int amount = SkillRecovery.Scale(skill.weaponSkill.manaRestoreOnHit, owner);
        return skill.skillClass == SkillClass.Mage ? Mathf.Min(23, amount) : amount;
    }
    private static bool IsPotion(ItemData item) => item != null && item.category == ItemCategory.Consumable && !item.IsBook && !item.RecoversOverTurns && (item.IsBuffPotion || item.healAmount > 0 || item.manaAmount > 0);
    public static int PotionRecovery(Component owner, ItemData item, int amount) => IsHero(owner, SkillClass.Mage) && IsPotion(item) ? Mathf.Max(0, Mathf.RoundToInt(amount * 1.25f)) : amount;
    public static int BuyPrice(Component owner, ItemData item, int price) => IsHero(owner, SkillClass.Mage) && IsPotion(item) ? Mathf.Max(price > 0 ? 1 : 0, Mathf.RoundToInt(price * .8f)) : price;
    public static int SalePrice(Component owner, int price) => IsHero(owner, SkillClass.Rogue) ? (int)Math.Min(int.MaxValue, ((long)price * 115 + 50) / 100) : price;
    public static ItemData PickHunterFood(ItemData[] pool)
    {
        if (pool == null || pool.Length == 0) return null;
        var sorted = pool.Where(item => item != null && item.RecoversOverTurns).OrderBy(item => item.recoveryTotalHp + item.recoveryTotalMp).ThenBy(item => item.name, StringComparer.Ordinal).ToArray();
        if (sorted.Length == 0) return null;
        if (sorted.Length < 3) return sorted[Random.Range(0, sorted.Length)];
        int first = Mathf.Max(1, sorted.Length / 3), second = Mathf.Max(first + 1, sorted.Length * 2 / 3);
        int roll = Random.Range(0, 100);
        return sorted[roll < 60 ? Random.Range(0, first) : roll < 90 ? Random.Range(first, second) : Random.Range(second, sorted.Length)];
    }
    private static string F(float value) => value.ToString("0.##", CultureInfo.InvariantCulture);
    public static void CollectDynamic(UnitStats owner, List<UnitStatusEntry> into)
    {
        if (owner == null || owner.IsDead) return;
        if (IsHero(owner, SkillClass.Archer))
        {
            switch (owner.gameObject.scene.name)
            {
                case "SlimeForest": AddHunter(owner, into, 0); break;
                case "DungeonFloor01_Goblins": AddHunter(owner, into, 1); break;
                case "DungeonTest": AddHunter(owner, into, 2); break;
                case "DungeonFloor03_Golems": AddHunter(owner, into, 3); break;
                case "DungeonFloor04_Desert": AddHunter(owner, into, 4); AddHunter(owner, into, 5); break;
            }
        }
        if (IsHero(owner, SkillClass.Mage))
        {
            var state = State(owner, false);
            int next = (state != null ? state.manaCycle : 0) + 1;
            into.Add(new UnitStatusEntry { Id = (UnitStatusId)59, Name = "Mana Economy", CounterText = next + "/3",
                Detail = "Next paid Mage skill: " + next + "/3\n" + (next == 3 ? "Next skill costs 50% less MP." : "Every third paid Mage skill costs 50% less MP.") });
        }
    }
    public static void CollectPermanent(UnitStats owner, List<UnitStatusEntry> into)
    {
        into.Clear();
        if (owner == null || owner.IsDead || !owner.TryGetComponent(out PlayerClassSetup setup)) return;
        var hero = CharacterPresentationCatalog.Get(setup.Definition);
        if (hero == null) return;
        void Add(int id,int index) => into.Add(new UnitStatusEntry { Id=(UnitStatusId)id, Name=hero.traitNames[index], Detail=hero.traitDescriptions[index] });
        switch (setup.Definition.classId)
        {
            case SkillClass.Warrior: Add(60,0); break;
            case SkillClass.Archer: Add(61,0); break;
            case SkillClass.Mage: Add(62,1); break;
            case SkillClass.Rogue: Add(63,0); Add(64,1); break;
        }
    }
    private static void AddHunter(Component owner, List<UnitStatusEntry> into, int family)
    {
        int n = KillCount(owner, family);
        into.Add(new UnitStatusEntry { Id = (UnitStatusId)(53 + family), Name = "Know Your Enemy", CounterText = F(FamilyBonus(n)) + "%",
            Detail = FamilyNames[family] + "\nKills: " + n + "/25\nKills remaining: " + (25-n) + "\nDamage bonus: +" + F(FamilyBonus(n)) + "%\nDoes not affect bosses." });
    }
    public static void AppendWeaponEstimate(StringBuilder text, UISkillData skill, GameObject owner, int weapon)
    {
        if (owner == null || weapon < 0 || skill == null) return;
        float total = 0f;
        for (int i = 0; i < Mathf.Max(1, skill.weaponSkill.hits); i++) total += WeaponSkillDamage.Multiplier(skill, owner, i);
        var stats = owner.GetComponent<UnitStats>();
        total *= weapon * SkillCombatEffects.DamageScale(stats, skill, null) * PlayerTimedBuffStatus.PotionScale(stats, PotionBuff.Damage);
        text.Append("Estimated damage before defense and critical: ").Append(F(total)).Append('\n');
    }
    public static void AppendSpellEstimate(StringBuilder text, int baseDamage, float wis, UISkillData skill, GameObject owner)
    {
        if (owner == null || skill == null) return;
        float total = WeaponSkillDamage.SpellBase(baseDamage, wis, owner) * SkillCombatEffects.DamageScale(owner.GetComponent<UnitStats>(), skill, null);
        text.Append("Estimated damage before defense and critical: ").Append(F(total)).Append('\n');
    }
}

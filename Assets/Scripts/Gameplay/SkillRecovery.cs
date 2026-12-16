using UnityEngine;

// 스킬 회복량의 WIS 배율. WIS는 장비 보너스를 포함한 값이고, 10을 넘는 1포인트마다 +3%다(10 이하면 그대로).
// Heal(액티브), Mana Drain의 MP 회복, Bloodthirst 흡혈 비율에만 쓴다. 물약·음식·마을 회복·Athletics 회복은 고정값 그대로다.
// 한 번만 곱한다: Heal과 Bloodthirst는 건 순간의 값으로 정하고, Mana Drain은 타격마다 정한다.
public static class SkillRecovery
{
    public const int BaselineWisdom = 10;
    public const int PercentPerWisdom = 3;

    // 100 = 그대로, 160 = WIS 30
    public static int Percent(GameObject owner)
    {
        int wisdom = WeaponSkillDamage.EffectiveAttribute(owner, AttributeType.WIS);
        return 100 + Mathf.Max(0, wisdom - BaselineWisdom) * PercentPerWisdom;
    }

    // 정수로 계산하고 0.5는 올린다(35 → WIS 30에서 56, 12 → 19, 20% → 32%)
    public static int Scale(int amount, GameObject owner)
    {
        if (amount <= 0) return 0;
        return (amount * Percent(owner) + 50) / 100;
    }
}

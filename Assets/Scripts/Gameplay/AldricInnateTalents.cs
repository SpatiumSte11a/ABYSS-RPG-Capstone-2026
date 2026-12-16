// ABYSS Warrior V1 innate talents
using Abyss.UI;
using UnityEngine;
using System.Text;
using System.Globalization;

public static class AldricInnateTalents
{
    public static bool IsAldric(Component owner)
    {
        if (owner == null || !owner.TryGetComponent(out PlayerClassSetup setup)) return false;
        return setup.Definition != null && setup.Definition.classId == SkillClass.Warrior;
    }
    private static FogOfWar cachedFog;
    private static UnityEngine.SceneManagement.Scene fogScene;
    private static float nextFogLookup;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetFog()
    {
        cachedFog = null;
        fogScene = default;
        nextFogLookup = 0f;
    }

    private static FogOfWar FindFog(PlayerController player)
    {
        var scene = player.gameObject.scene;
        if (!fogScene.Equals(scene))
        {
            fogScene = scene;
            cachedFog = null;
            nextFogLookup = 0f;
        }
        if (cachedFog == null && Time.unscaledTime >= nextFogLookup)
        {
            nextFogLookup = Time.unscaledTime + .5f;
            cachedFog = Object.FindAnyObjectByType<FogOfWar>();
        }
        return cachedFog;
    }

    // Both damage and HUD query this same live count. No saved stack or duration.
    public static int CountVisibleHostiles(Component owner)
    {
        if (!IsAldric(owner) || !owner.TryGetComponent(out PlayerController player) || player.MovementWalls == null) return 0;
        if (owner.TryGetComponent(out UnitStats stats) && stats.IsDead) return 0;
        int count = 0;
        FogOfWar fog = FindFog(player);
        foreach (var enemy in EnemyController.AllEnemies)
        {
            if (enemy == null || !enemy.isActiveAndEnabled || enemy.IsDead || !enemy.IsHostile || enemy.IsPassiveTrainingTarget || enemy.Walls != player.MovementWalls) continue;
            if (EnemyController.GridDistance(player.CurrentCell, enemy.CurrentCell) > 4) continue;
            if (!player.HasFireLineOfSight(player.CurrentCell, enemy.CurrentCell) || !enemy.IsVisibleToPlayer(fog)) continue;
            count++;
        }
        return count;
    }

    public static int ReductionPercent(int count) => Mathf.Clamp(count - 1, 0, 4) * 5;
    public static float DirectDamageScale(Component owner) => 1f - ReductionPercent(CountVisibleHostiles(owner)) / 100f;
    private static string F(float n) => n.ToString("0.##", CultureInfo.InvariantCulture);
    // Same multiplier as the actual attack. Target-dependent effects, criticals and defense are excluded.
    public static void AppendWarriorDamage(StringBuilder text, UISkillData skill, GameObject owner, int weapon)
    {
        text.Append("Warrior damage: weapon ").Append(weapon < 0 ? "?" : weapon.ToString()).Append(" x ").Append(skill.power).Append("%\n");
        if (owner == null) { text.Append("STR scaling: 1% per point above/below 10\n"); return; }
        var stats = owner.GetComponent<UnitStats>();
        float passive = SkillCombatEffects.DamageScale(stats, skill, null);
        float potion = PlayerTimedBuffStatus.PotionScale(stats, PotionBuff.Damage);
        float affix = WeaponSkillDamage.DirectWeaponAffixScale(owner);
        text.Append("STR scaling: ").Append(F(WeaponSkillDamage.ScalingPercent(skill, owner))).Append("%\n");
        text.Append("Equipment damage: ").Append(F((affix - 1f) * 100f)).Append("%\n");
        text.Append("Passive damage: ").Append(F((passive - 1f) * 100f)).Append("%\n");
        text.Append("Potion damage: ").Append(F((potion - 1f) * 100f)).Append("%\n");
        if (weapon >= 0) text.Append("Estimated damage before defense and critical: ").Append(F(weapon * WeaponSkillDamage.Multiplier(skill, owner) * passive * potion)).Append('\n');
    }
}

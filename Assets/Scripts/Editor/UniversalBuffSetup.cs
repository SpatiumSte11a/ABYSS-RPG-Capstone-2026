using System;
using Abyss.UI;
using UnityEditor;

public static class UniversalBuffSetup
{
    public static void ApplyDataOnly()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play Mode first.");
        Set("Warrior/Bloodthirst", SkillEffect.Lifesteal, 5, "Steal health with your attacks.");
        Set("Mage/Heal", SkillEffect.SelfHeal, 3, "Recover health over time.");
        Set("Archer/Focus", SkillEffect.Focus, 3, "Focus to improve accuracy.");
        Set("Rogue/EmergencyEvasion", SkillEffect.Evasion, 3, "Heighten your evasion.");
        AssetDatabase.SaveAssets();
        UnityEngine.Debug.Log("UNIVERSAL_BUFF_DATA_APPLIED");
    }
    private static void Set(string path, SkillEffect effect, int duration, string description)
    {
        var skill = AssetDatabase.LoadAssetAtPath<UISkillData>("Assets/Data/Skills/" + path + ".asset");
        if (skill == null) throw new InvalidOperationException(path);
        skill.anyWeapon = true; skill.effect = effect; skill.description = description;
        skill.weaponSkill.buffTurns = duration;
        if (effect == SkillEffect.Evasion)
        {
            skill.guardPercent = 0;
            skill.weaponSkill.dodgeBonusPercent = 20;
            var step = AssetDatabase.LoadAssetAtPath<UISkillData>("Assets/Data/Skills/Rogue/DisruptingStrike.asset");
            if (step != null) skill.weaponSkill.buffFrames = step.weaponSkill.buffFrames;
        }
        EditorUtility.SetDirty(skill);
    }
}

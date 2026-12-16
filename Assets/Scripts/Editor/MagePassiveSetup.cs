using System;
using Abyss.UI;
using UnityEditor;

public static class MagePassiveSetup
{
    public static void ApplyDataOnly()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play Mode first.");
        Apply("ArcaneMind", "Mana Ward", "Let mana bear part of each wound.", SkillPassive.ManaShield, 10);
        Apply("SpellMastery", "Arcane Mind", "Use skills more efficiently.", SkillPassive.ManaReduction, 25);
        AssetDatabase.SaveAssets();
        UnityEngine.Debug.Log("MAGE_PASSIVES_APPLIED");
    }

    private static void Apply(string file, string title, string description, SkillPassive type, int power)
    {
        var skill = AssetDatabase.LoadAssetAtPath<UISkillData>("Assets/Data/Skills/Mage/" + file + ".asset");
        if (skill == null || skill.IsActive) throw new InvalidOperationException("Missing passive " + file);
        skill.displayName = title;
        skill.description = description;
        skill.passive = type;
        skill.power = power;
        EditorUtility.SetDirty(skill);
    }
}

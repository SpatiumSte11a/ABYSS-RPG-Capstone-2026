using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Abyss.UI;
using UnityEditor;
using UnityEngine;

// 전사·궁수·도적 패시브 재설계의 데이터만 바꾼다(2026-11-18). 아래 5개 에셋의 이름·설명·패시브 종류·수치만 고친다.
// 에셋 경로·GUID·skillId·아이콘·비용·트리 포인트·선행 스킬·노드 위치는 건드리지 않는다.
// 마법사 패시브·스킬과 Light Foot(SwiftStep)은 열지도 저장하지도 않는다. 프리팹·씬·저장 카탈로그도 건드리지 않는다.
// 첫 패시브는 클래스 무기 전용, 두 번째 패시브는 무기와 상관없다(SkillCombatEffects).
//   Warrior/IronSkin         → Sword Mastery      SwordDamage 10        (검을 주무기로 들 때 기본 공격·공격 스킬 +10%)
//   Warrior/BattleTraining   → Iron Skin          DirectHitReduction 10 (적의 직접 공격 피해 -10%, 예전 연계 +15%는 없앤다)
//   Archer/KeenEye           → Precise Aim        WeaponAccuracy 8      (이름만 바꾼다, 활 명중 +8 그대로)
//   Archer/CriticalAim       → Keen Eye           VisionRange 1         (시야 +1칸, 예전 사거리 +1은 없앤다)
//   Rogue/ExploitWeakness    → Relentless Pursuit SameTargetStreak 5    (같은 적 연속 공격 행동마다 +5%, 최대 +20%)
// 두 번 실행해도 결과가 같다. Preview는 바뀔 내용만 기록하고 저장하지 않는다.
public static class PassiveReworkDataSetup
{
    public const string SwordMasteryDescription = "Master the sword to strike harder.";
    public const string IronSkinDescription = "Steel yourself against enemy blows.";
    public const string KeenEyeDescription = "See farther into the dark.";
    public const string PursuitDescription = "Keep pressing the same foe.";

    public struct Plan
    {
        public string path, guid, displayName, description;
        public SkillClass skillClass;
        public SkillPassive passive;
        public int power;
    }

    // Precise Aim은 설명을 그대로 둔다(null이면 바꾸지 않는다)
    public static readonly Plan[] Plans =
    {
        new Plan { path = "Assets/Data/Skills/Warrior/IronSkin.asset", guid = "cdbb6c537013465fafd0bf4bcf75bab6", skillClass = SkillClass.Warrior,
            displayName = "Sword Mastery", description = SwordMasteryDescription, passive = SkillPassive.SwordDamage, power = 10 },
        new Plan { path = "Assets/Data/Skills/Warrior/BattleTraining.asset", guid = "c99acba1bcdcf234f877e13b0bc52acd", skillClass = SkillClass.Warrior,
            displayName = "Iron Skin", description = IronSkinDescription, passive = SkillPassive.DirectHitReduction, power = 10 },
        new Plan { path = "Assets/Data/Skills/Archer/KeenEye.asset", guid = "2f0ab828155c4dcc998a675e2268d4f3", skillClass = SkillClass.Archer,
            displayName = "Precise Aim", description = null, passive = SkillPassive.WeaponAccuracy, power = 8 },
        new Plan { path = "Assets/Data/Skills/Archer/CriticalAim.asset", guid = "e059071c05d229441a3b98efb728c558", skillClass = SkillClass.Archer,
            displayName = "Keen Eye", description = KeenEyeDescription, passive = SkillPassive.VisionRange, power = 1 },
        new Plan { path = "Assets/Data/Skills/Rogue/ExploitWeakness.asset", guid = "639ff1bc077739641906fdfd1beb211b", skillClass = SkillClass.Rogue,
            displayName = "Relentless Pursuit", description = PursuitDescription, passive = SkillPassive.SameTargetStreak, power = 5 },
    };

    [MenuItem("Abyss UI/Passive Rework/Preview Data Changes")]
    public static void Preview() => Run(false);

    [MenuItem("Abyss UI/Passive Rework/Apply Data Only")]
    public static void ApplyDataOnly() => Run(true);

    private static void Run(bool save)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play Mode first.");

        // 모든 에셋을 먼저 확인하고, 하나라도 다르면 아무것도 바꾸지 않는다
        var skills = new List<UISkillData>();
        foreach (Plan plan in Plans)
        {
            var skill = AssetDatabase.LoadAssetAtPath<UISkillData>(plan.path);
            if (skill == null) throw new InvalidOperationException("Missing passive asset " + plan.path);
            if (AssetDatabase.AssetPathToGUID(plan.path) != plan.guid) throw new InvalidOperationException("GUID changed for " + plan.path);
            if (skill.IsActive || skill.skillClass != plan.skillClass) throw new InvalidOperationException("Not the expected passive node: " + plan.path);
            skills.Add(skill);
        }

        var report = new List<string>();
        for (int i = 0; i < Plans.Length; i++)
        {
            Plan plan = Plans[i];
            UISkillData skill = skills[i];
            string description = plan.description ?? skill.description;
            string before = Describe(skill.displayName, skill.description, skill.passive, skill.power);
            string after = Describe(plan.displayName, description, plan.passive, plan.power);
            if (before == after) { report.Add("unchanged " + plan.path + ": " + after); continue; }
            report.Add((save ? "changed " : "would change ") + plan.path + ": " + before + "  ->  " + after);
            if (!save) continue;

            Undo.RecordObject(skill, "Passive rework data");
            skill.displayName = plan.displayName;
            skill.description = description;
            skill.passive = plan.passive;
            skill.power = plan.power;
            EditorUtility.SetDirty(skill);
            AssetDatabase.SaveAssetIfDirty(skill);
        }

        string text = (save ? "PASSIVE_REWORK_DATA_APPLIED:\n" : "PASSIVE_REWORK_DATA_PREVIEW (nothing saved):\n") + string.Join("\n", report);
        Directory.CreateDirectory("Logs");
        File.WriteAllText(save ? "Logs/passive-rework-data.txt" : "Logs/passive-rework-data-preview.txt", text);
        Debug.Log(text);
    }

    private static string Describe(string name, string description, SkillPassive passive, int power) =>
        "'" + name + "' / '" + description + "' / " + passive + " " + power;
}

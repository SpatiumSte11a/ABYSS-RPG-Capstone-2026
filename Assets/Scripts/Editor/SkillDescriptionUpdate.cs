using System.Collections.Generic;
using Abyss.UI;
using UnityEditor;
using UnityEngine;

// 스킬 툴팁용 짧은 설명(한 문장). WeaponSkillSetup과 ArcherRogueSkillSetup이 새로 설정할 때도 이 표를 쓴다.
// 메뉴 실행은 일회성: 설명이 예전 기본 문구(처음 문구 또는 이전 짧은 문구)일 때만 바꾼다.
// 디자이너가 고친 설명은 보존하고, 바뀐 에셋만 저장한다. GUID·ID·수치·효과·선행 스킬은 건드리지 않는다.
public static class SkillDescriptionUpdate
{
    // 키: Assets/Data/Skills/ 아래 경로(확장자 제외)
    // original: 처음 기본 문구, earlierShort: 이전 단계의 짧은 문구, next: 현재 짧은 설명
    public static readonly Dictionary<string, (string original, string earlierShort, string next)> Table = new()
    {
        ["Warrior/Slash"] = ("Sweep the chosen adjacent direction and the two tiles beside it. Each enemy in those 3 tiles is hit once.",
            "Sweep your blade across the enemies in front of you.", "Slash enemies in front of you."),
        ["Warrior/Strike"] = ("Thrust in a straight or diagonal line, hitting the first 2 tiles. Walls stop the thrust.",
            "Thrust your sword straight through the enemy.", "Thrust your sword at the enemy."),
        ["Warrior/Cleave"] = ("Spin and strike all 8 tiles around you. Each enemy is hit once.",
            "Spin and cut every enemy around you.", "Spin and slash nearby enemies."),
        ["Warrior/StunningBlow"] = ("A heavy overhead strike on one adjacent enemy.",
            "Bring your weapon down in a crushing overhead blow.", "Bring your sword down on the enemy."),
        ["Warrior/IronSkin"] = ("Planned passive: Armor +8. Not applied in preview.",
            "Planned: armor +8.", "Harden your body."),
        ["Warrior/BattleTraining"] = ("Planned passive: Physical damage +10%. Not applied in preview.",
            "Planned: physical damage +10%.", "Train your sword arm."),

        // 궁수·도적 14칸 트리(ArcherRogueSkillSetup)의 현재 문구가 next다. 예전 next(치명 조준·방어 관통·세 번 베기)는
        // 예전 문구 목록에 넣지 않는다: 설치 전 예전 패시브를 새 문구로 바꾸지 않고, 설치 후 새 문구를 덮어쓰지 않는다.
        ["Archer/Shoot"] = ("A precise shot at one visible enemy. Walls block the shot.",
            "Loose a carefully aimed arrow.", "Fire an aimed arrow at the enemy."),
        ["Archer/DoubleShot"] = ("Fire two arrows at one visible enemy. Each arrow rolls hit, crit and block separately.",
            "Fire two arrows in quick succession.", "Fire two arrows at the enemy."),
        ["Archer/PiercingShot"] = ("An arrow flies up to 4 tiles in a straight or diagonal line and hits every enemy on it. Walls stop the arrow.",
            "Fire an arrow that pierces a line of enemies.", "Fire an arrow through enemies."),
        ["Archer/ScatterShot"] = ("Arrows rain on a 3 x 3 area around a visible floor tile. Each enemy in the area is hit once. Walls block tiles behind them.",
            "Rain arrows down on an area.", "Rain arrows over an area."),
        ["Archer/KeenEye"] = ("Planned passive: Accuracy +8 percentage points. Not applied in preview.",
            "Planned: accuracy +8%.", "Sharpen your aim."),
        ["Archer/CriticalAim"] = ("Planned passive: Critical chance +5 percentage points. Not applied in preview.",
            "Planned: critical chance +5%.", "Draw your bow further."),

        ["Rogue/PoisonBlade"] = ("A quick slash at an adjacent enemy's weak point.",
            "Slash at an enemy's weak spot.", "Slash the enemy's weak spot."),
        ["Rogue/TwinFang"] = ("Two fast slashes at one adjacent enemy. Each slash rolls hit, crit and block separately.",
            "Strike twice with quick blades.", "Strike the enemy twice."),
        ["Rogue/BlindingDust"] = ("Throw a knife at one visible enemy up to 3 tiles away. Walls block the throw.",
            "Throw a knife at a distant enemy.", "Throw a dagger at the enemy."),
        // Blade Fan 문구는 earlierShort로 남겨 일회성 갱신이 Shadow Execution 설명으로 바꾸게 한다
        ["Rogue/Silence"] = ("Sweep daggers across the chosen adjacent direction and the two tiles beside it. Each enemy is hit once.",
            "Slash enemies with a fan of blades.", "Deliver a single killing blow."),
        ["Rogue/SwiftStep"] = ("Planned passive: Dodge +5 percentage points. Not applied in preview.",
            "Planned: dodge +5%.", "Move with light steps."),
        ["Rogue/ExploitWeakness"] = ("Planned passive: Armor penetration +10 percentage points. Not applied in preview.",
            "Planned: armor penetration +10%.", "Find the enemy's vital spots."),

        ["Mage/ArcaneBolt"] = ("A small pale-blue meteor flies toward one enemy. Planned magic power: 24. Preview only; no damage.",
            "Launch a small arcane meteor at an enemy.", "Fire a magic missile at the enemy."),
        ["Mage/Burn"] = ("Five curved missiles share one landing plan. Accuracy favors the center. Each hit deals 12 damage; repeated hits stack. Ground fire lasts 3 rounds and deals 4 damage at a unit's turn start. Burn deals 3 damage for 3 unit turns; reapplication refreshes duration. Walls block casting. Fire can harm any unit on the tile.",
            "Throw a volley of fireballs that sets the ground ablaze.", "Throw five fireballs that burn enemies."),
        ["Mage/Freeze"] = ("Ice spikes erupt from the ground in a 2 x 2 area, dealing light damage to enemies. Each surviving enemy has PER x 1% chance to freeze and skip its next action. Equipment PER counts. Freeze does not stack; walls block the effect.",
            "Ice spikes burst from the ground and may freeze enemies.", "Raise ice spikes that freeze enemies."),
        ["Mage/Heal"] = ("Planned restoration: 35 HP. Preview only; HP remains unchanged.",
            "Restore your health with a soft light.", "Restore your health."),
        ["Mage/ArcaneMind"] = ("Planned passive: Maximum MP +20. Not applied in preview.",
            "Planned: maximum MP +20.", "Deepen your mana reserves."),
        ["Mage/SpellMastery"] = ("Planned passive: Magic power +10%. Not applied in preview.",
            "Planned: magic power +10%.", "Strengthen your magic."),
    };

    public static string AssetPath(string key) => "Assets/Data/Skills/" + key + ".asset";

    // 새 설정에 쓸 짧은 설명. 표에 없으면 null
    public static string Short(string assetPath)
    {
        foreach (var entry in Table)
            if (AssetPath(entry.Key) == assetPath) return entry.Value.next;
        return null;
    }

    [MenuItem("Abyss UI/Shorten Skill Descriptions (one-time)")]
    public static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new System.InvalidOperationException("Stop Play Mode first.");
        int changed = 0, kept = 0;
        foreach (var entry in Table)
        {
            var skill = AssetDatabase.LoadAssetAtPath<UISkillData>(AssetPath(entry.Key));
            if (skill == null) throw new System.InvalidOperationException("Missing skill asset " + AssetPath(entry.Key));
            if (skill.description == entry.Value.next) continue;
            // 알려진 예전 기본 문구가 아니면 디자이너가 고친 설명이므로 보존
            if (skill.description != entry.Value.original && skill.description != entry.Value.earlierShort) { kept++; continue; }
            Undo.RecordObject(skill, "Shorten skill description");
            skill.description = entry.Value.next;
            EditorUtility.SetDirty(skill);
            AssetDatabase.SaveAssetIfDirty(skill);
            changed++;
        }
        string report = "SKILL_DESCRIPTIONS_UPDATED: " + changed + " changed, " + kept + " custom descriptions kept.";
        System.IO.Directory.CreateDirectory("Logs");
        System.IO.File.WriteAllText("Logs/skill-description-update.txt", report);
        Debug.Log(report);
    }
}

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Abyss.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// 스킬 툴팁 편집 모드 검사. 실제 스킬 에셋 24개를 읽기만 하고, 임시 플레이어는 미리보기 장면에만 만든다.
// 허용 항목과 순서: 이름 → 설명 → Damage/Heal → Cooldown → MP → Range(원거리만). 패시브는 이름과 설명만.
public static class SkillTooltipChecks
{
    private static int checks;

    private static void Check(bool value, string message)
    {
        checks++;
        if (!value) throw new Exception("Skill tooltip check failed: " + message);
    }

    private static void Set(UnityEngine.Object obj, string name, int value)
    {
        var data = new SerializedObject(obj);
        data.FindProperty(name).intValue = value;
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    // 리치 텍스트 태그를 지우고 빈 줄을 뺀 줄 목록(앞 공백은 이어지는 줄 표시라서 남긴다)
    private static List<string> Lines(string tip) =>
        Regex.Replace(tip, "<[^>]+>", "").Split('\n').Select(line => line.TrimEnd()).Where(line => line.Length > 0).ToList();

    private static readonly string[] Ranged =
        { "Archer/Shoot", "Archer/DoubleShot", "Archer/PiercingShot", "Archer/ScatterShot", "Rogue/BlindingDust", "Mage/ArcaneBolt", "Mage/Burn", "Mage/Freeze" };

    private static readonly string[] ExtraLabels = { "Guard", "Armor", "Freeze", "Ground" };

    private static readonly string[] Forbidden =
        { "TEST DATA", "PREVIEW ONLY", "not connected", "Planned passive", "Requires", "Level ", " SP", "After ", "Current bonus", "Scaling",
          "Area", "dodge, crit", "armor and block", "STATUS-MARKER", "Warrior  /", "Active", "Passive", "Effect" };

    [MenuItem("Abyss UI/Validate Skill Tooltips (Edit Mode)")]
    public static void Run()
    {
        if (EditorApplication.isPlaying) throw new Exception("Exit Play Mode before validating.");
        checks = 0;
        var scene = EditorSceneManager.NewPreviewScene();
        var owner = new GameObject("Tooltip owner");
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(owner, scene);
        var balance = ScriptableObject.CreateInstance<AttributeBalance>();
        var weapon = ScriptableObject.CreateInstance<EquipmentItemData>();
        var ring = ScriptableObject.CreateInstance<EquipmentItemData>();
        try
        {
            var attributes = owner.AddComponent<CharacterAttributes>();
            var link = new SerializedObject(attributes);
            link.FindProperty("balance").objectReferenceValue = balance;
            link.ApplyModifiedPropertiesWithoutUndo();
            Set(attributes, "strength", 24); Set(attributes, "agility", 17); Set(attributes, "vitality", 12);
            Set(attributes, "wisdom", 10); Set(attributes, "perception", 21);
            var equipment = owner.AddComponent<EquipmentManager>();
            weapon.slot = EquipmentSlot.Weapon; weapon.baseDamage = 25; weapon.attackType = AttackType.Melee;
            ring.slot = EquipmentSlot.Ring; ring.bonusAttribute = AttributeType.AGI; ring.attributeBonus = 3;
            equipment.Equip(weapon);
            equipment.Equip(ring);
            int Effective(AttributeType type) => attributes.GetAttribute(type) + (ring.bonusAttribute == type ? ring.attributeBonus : 0);

            var damagePattern = new Regex(@"^Damage  Weapon (\d+) x (\d+)%(?: x (\d+) hits)?$");
            // 마지막 타격 배율이 있는 스킬: Weapon N x (90% x 2 + 270% final)
            var finisherPattern = new Regex(@"^Damage  Weapon (\d+) x \((\d+)% x (\d+) \+ ([\d.]+)% final\)$");
            var scalingPattern = new Regex(@"^\s+x \(1 \+ (\w+) x ([\d.]+)%\)$");
            int weaponSkills = 0;
            foreach (string key in SkillDescriptionUpdate.Table.Keys)
            {
                var skill = AssetDatabase.LoadAssetAtPath<UISkillData>(SkillDescriptionUpdate.AssetPath(key));
                Check(skill != null, "asset exists: " + key);
                string tip = SkillTooltipText.Build(skill, 2, "STATUS-MARKER", owner);
                var lines = Lines(tip);

                // 이름과 한 문장 설명
                Check(lines[0] == skill.displayName, "first line is the name: " + key);
                string description = skill.description;
                Check(description.Length <= 45 && description.EndsWith(".") && description.IndexOf(". ", StringComparison.Ordinal) < 0,
                    "one short sentence: " + key + " (" + description.Length + " chars)");
                // 설명은 행동만 말한다. 수치·사거리·비용·계획/디버그 문구는 Damage/Cooldown/MP/Range 줄에만 있다
                Check(!Regex.IsMatch(description, @"\d|%|planned|preview|test|debug|damage|range|tile|turn|\bMP\b|cost", RegexOptions.IgnoreCase),
                    "no numbers, costs or planned/debug prose in description: " + key);
                Check(lines[1] == description, "second line is the description: " + key);
                foreach (string word in Forbidden)
                    Check(tip.IndexOf(word, StringComparison.Ordinal) < 0 || description.Contains(word) || skill.displayName.Contains(word),
                        "no removed section '" + word + "': " + key);

                if (!skill.IsActive)
                {
                    string effect = SkillTooltipText.PassiveLine(skill);
                    Check(effect == null ? lines.Count == 2 : lines.Count == 3 && lines[2] == effect,
                        "passive shows name, description and its effect line: " + key);
                    continue;
                }

                // 항목 순서: Damage/Heal(+이어지는 줄) → Cooldown → MP → Range(원거리만)
                // 추가 효과 줄(가드·방어 파괴·동결·얼어붙은 바닥)은 MP와 사거리 사이에 따로 붙는다
                var labels = lines.Skip(2).Where(line => !char.IsWhiteSpace(line[0])).Select(line => line.Substring(0, line.IndexOf("  ", StringComparison.Ordinal)))
                    .Where(label => !ExtraLabels.Contains(label)).ToList();
                bool ranged = Ranged.Contains(key);
                var expected = new List<string> { skill.effect == SkillEffect.SelfHeal ? "Heal" : "Damage", "Cooldown", "MP" };
                if (ranged) expected.Add("Range");
                Check(labels.SequenceEqual(expected), "fields and order: " + key + " → " + string.Join(", ", labels));
                Check(SkillTooltipText.IsRanged(skill) == ranged, "range shown only for ranged attacks: " + key);
                var continuation = lines.Skip(2).Where(line => char.IsWhiteSpace(line[0])).ToList();
                Check(continuation.Count == 0 || (lines.IndexOf(continuation[0]) == 3 && continuation.Count == 1), "only Damage may wrap to a second line: " + key);
                Check(lines.Contains("Cooldown  " + (skill.cooldownTurns == 1 ? "1 turn" : skill.cooldownTurns + " turns")) && lines.Contains("MP  " + skill.manaCost),
                    "cooldown and MP values: " + key);
                if (ranged) Check(lines.Last() == "Range  " + skill.range + " tiles", "range value: " + key);

                // 핫바 툴팁: 이름 → MP → 재사용 대기 3줄만. 대기 중이면 같은 줄에 남은 턴을 붙이고 전체 대기도 그대로 보인다
                string turns = skill.cooldownTurns == 0 ? "None" : skill.cooldownTurns == 1 ? "1 turn" : skill.cooldownTurns + " turns";
                string hotbar = SkillTooltipText.BuildHotbar(skill, 0);
                Check(hotbar.Split('\n').Length == 3 && Lines(hotbar).SequenceEqual(new[] { skill.displayName, "MP  " + skill.manaCost, "Cooldown  " + turns }),
                    "hotbar tooltip is exactly name / MP / cooldown: " + key);
                Check(Lines(SkillTooltipText.BuildHotbar(skill, 1)).SequenceEqual(new[] { skill.displayName, "MP  " + skill.manaCost, "Cooldown  " + turns + " (1 left)" }),
                    "hotbar remaining cooldown stays on the cooldown line: " + key);
                Check(hotbar.StartsWith("<size=20><color=#DFD6FF>" + skill.displayName + "</color></size>\n", StringComparison.Ordinal), "hotbar title uses the tooltip title style: " + key);

                if (skill.IsWeaponSkill)
                {
                    weaponSkills++;
                    // 툴팁 숫자로 다시 계산한 값이 실제 피해 배율 계산과 같아야 한다
                    var scaling = scalingPattern.Match(lines[3]);
                    var primary = (AttributeType)Enum.Parse(typeof(AttributeType), scaling.Groups[1].Value);
                    float primaryPercent = float.Parse(scaling.Groups[2].Value, CultureInfo.InvariantCulture);
                    if (skill.weaponSkill.HasFinisher)
                    {
                        // 툴팁의 타격별 % 합계로 다시 계산한 값 = 실제 타격별 배율의 합
                        var finish = finisherPattern.Match(lines[2]);
                        Check(finish.Success && scaling.Success, "finisher formula format: " + key + " → " + lines[2] + " / " + lines[3]);
                        int finishBase = int.Parse(finish.Groups[1].Value), each = int.Parse(finish.Groups[2].Value), before = int.Parse(finish.Groups[3].Value);
                        float last = float.Parse(finish.Groups[4].Value, CultureInfo.InvariantCulture);
                        float totalFromTip = finishBase * (each * before + last) / 100f * (1 + primaryPercent * Effective(primary) / 100f);
                        float totalActual = Enumerable.Range(0, skill.weaponSkill.hits).Sum(i => weapon.baseDamage * WeaponSkillDamage.Multiplier(skill, owner, i));
                        Check(finishBase == weapon.baseDamage && each == skill.power && before == skill.weaponSkill.hits - 1 &&
                              Mathf.Approximately(last, skill.power * skill.weaponSkill.finisherMultiplier) && primary == skill.weaponSkill.primaryAttribute,
                              "finisher terms come from the skill data: " + key);
                        Check(Mathf.Abs(totalFromTip - totalActual) < 0.01f, "finisher tooltip total equals actual hits: " + key + " " + totalFromTip + " vs " + totalActual);
                        Check(Lines(SkillTooltipText.Build(skill, 0, "", null))[2] == "Damage  Weapon x (" + skill.power + "% x " + before + " + " + last + "% final)",
                            "symbolic finisher formula without owner: " + key);
                        continue;
                    }
                    var damage = damagePattern.Match(lines[2]);
                    Check(damage.Success && scaling.Success, "weapon formula format: " + key + " → " + lines[2] + " / " + lines[3]);
                    int baseDamage = int.Parse(damage.Groups[1].Value);
                    int power = int.Parse(damage.Groups[2].Value);
                    int hits = damage.Groups[3].Success ? int.Parse(damage.Groups[3].Value) : 1;
                    float fromTooltip = baseDamage * power / 100f * (1 + primaryPercent * Effective(primary) / 100f);
                    float actual = weapon.baseDamage * WeaponSkillDamage.Multiplier(skill, owner);
                    Check(baseDamage == weapon.baseDamage && power == skill.power && hits == skill.weaponSkill.hits &&
                          primary == skill.weaponSkill.primaryAttribute && Mathf.Approximately(primaryPercent, skill.weaponSkill.primaryPercentPerPoint),
                          "formula terms come from the skill data: " + key);
                    Check(Mathf.Abs(fromTooltip - actual) < 0.01f, "tooltip formula equals actual multiplier incl. equipment: " + key + " " + fromTooltip + " vs " + actual);

                    // 플레이어가 없으면 무기 피해를 기호로 쓴다
                    var symbolic = Lines(SkillTooltipText.Build(skill, 0, "", null));
                    Check(symbolic[2] == "Damage  Weapon x " + skill.power + "%" + (hits > 1 ? " x " + hits + " hits" : "") && scalingPattern.IsMatch(symbolic[3]),
                        "symbolic formula without owner: " + key);
                }
            }
            Check(weaponSkills == 13, "13 weapon-pipeline formulas checked (12 weapon skills + Arcane Bolt)");

            // 마법사: 실제 설정 값, 능력치 비례라고 주장하지 않음
            var fireball = AssetDatabase.LoadAssetAtPath<UISkillData>("Assets/Data/Skills/Mage/Burn.asset");
            var fireLines = Lines(SkillTooltipText.Build(fireball, 0, "", owner));
            var fire = fireball.fireball;
            Check(fireLines[2] == "Damage  " + fire.impactDamage + " x (1 + WIS x " + fire.wisPercentPerPoint.ToString("0.##", CultureInfo.InvariantCulture) + "%) x " + fire.missileCount + " missiles" &&
                  fireLines[3].Trim() == "+ fire " + fire.groundDamage + "/turn (" + fire.groundRounds + " rounds), burn " + fire.burnDamage + "/turn (" + fire.burnTurns + " turns)",
                  "fireball damage from FireballSettings");
            var frost = AssetDatabase.LoadAssetAtPath<UISkillData>("Assets/Data/Skills/Mage/Freeze.asset");
            string frostTip = SkillTooltipText.Build(frost, 0, "", owner);
            Check(Lines(frostTip)[2] == "Damage  " + frost.frost.damage + " x (1 + WIS x " + frost.frost.wisPercentPerPoint.ToString("0.##", CultureInfo.InvariantCulture) + "%)" &&
                  frostTip.Contains("Freeze  " + frost.frost.FreezeChance.ToString("0.##", CultureInfo.InvariantCulture) + "% chance: no actions for " + frost.frost.freezeTurns + " turns") &&
                  !frostTip.Contains("PER"), "frost damage scales with WIS, fixed freeze chance shown");
            var heal = AssetDatabase.LoadAssetAtPath<UISkillData>("Assets/Data/Skills/Mage/Heal.asset");
            string healTip = SkillTooltipText.Build(heal, 0, "", owner);
            Check(!heal.previewOnly && Lines(healTip)[2] == "Heal  " + SkillRecovery.Scale(heal.power, owner) + " HP / " + heal.weaponSkill.buffTurns + " turns" &&
                  !healTip.Contains("planned") && !healTip.Contains("Damage") && !healTip.Contains("Range"),
                "heal shows real Heal, no planned, no range");
            var bolt = AssetDatabase.LoadAssetAtPath<UISkillData>("Assets/Data/Skills/Mage/ArcaneBolt.asset");
            var boltLines = Lines(SkillTooltipText.Build(bolt, 0, "", owner));
            Check(!bolt.previewOnly && boltLines[2] == "Damage  Weapon 25 x 200%" && boltLines[3].Trim() == "x (1 + WIS x 2%)" && boltLines.Last() == "Range  4 tiles",
                "Arcane Bolt shows the real staff formula, no planned");
            var execution = AssetDatabase.LoadAssetAtPath<UISkillData>("Assets/Data/Skills/Rogue/Silence.asset");
            var executionLines = Lines(SkillTooltipText.Build(execution, 0, "", owner));
            Check(executionLines[2] == "Damage  Weapon 25 x (90% x 2 + 270% final)" && executionLines[3].Trim() == "x (1 + AGI x 1.5%)" &&
                  executionLines.Count == 6 && !executionLines.Contains("Range  1 tiles"), "Shadow Execution tooltip: nonuniform hits, melee (no Range)");
            var thrust = AssetDatabase.LoadAssetAtPath<UISkillData>("Assets/Data/Skills/Warrior/Strike.asset");
            Check(thrust.range == 2 && !SkillTooltipText.Build(thrust, 0, "", owner).Contains("Range"), "warrior thrust range 2 is melee: no Range line");

            // 무기가 없으면 CombatSystem과 같이 UnitStats.Attack을 기본 피해로 쓴다
            equipment.Unequip(EquipmentSlot.Weapon);
            var stats = owner.AddComponent<UnitStats>();
            var slash = AssetDatabase.LoadAssetAtPath<UISkillData>("Assets/Data/Skills/Warrior/Slash.asset");
            Check(Lines(SkillTooltipText.Build(slash, 0, "", owner))[2] == "Damage  Weapon " + stats.Attack + " x " + slash.power + "%", "unarmed base uses UnitStats.Attack");

            // 배우기 영역용 요구 조건은 그대로 남아 있다(툴팁에는 없음)
            Check(SkillTooltipText.Requirements(thrust).Contains("Level " + thrust.requiredLevel) && SkillTooltipText.Requirements(thrust).Contains("After "),
                "learning panel requirements still available");

            Debug.Log("SKILL_TOOLTIP_CHECKS_PASS: " + checks + " edit-mode checks; preview scene only, no Play Mode.");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(owner);
            UnityEngine.Object.DestroyImmediate(balance);
            UnityEngine.Object.DestroyImmediate(weapon);
            UnityEngine.Object.DestroyImmediate(ring);
            EditorSceneManager.ClosePreviewScene(scene);
        }
    }

    // 설명 일회성 갱신 후 툴팁 검사(배치 모드 또는 열린 에디터 메뉴)
    [MenuItem("Abyss UI/Shorten Skill Descriptions + Validate Tooltips")]
    public static void ApplyDescriptionsAndRun()
    {
        SkillDescriptionUpdate.Apply();
        Run();
    }
}

using System;
using UnityEngine;

[RequireComponent(typeof(CharacterAttributes))]
public class PlayerProgression : MonoBehaviour
{
    public const int MaxLevel = 30;

    [SerializeField] private int level = 1;
    [SerializeField] private int currentXP = 0;
    [SerializeField] private int skillPoints = 0;

    private CharacterAttributes attributes;
    private UnitStats stats;

    public int Level => level;
    public int CurrentXP => currentXP;
    public int SkillPoints => skillPoints;

    public int AttributePoints =>
        attributes != null ? attributes.AttributePoints : 0;

    public int RequiredXP => RequiredXPFor(level);

    // Demo progression: early levels are fast, late levels require several encounters.
    // Total XP from level 1 to level 30: 23,200.
    public static int RequiredXPFor(int level)
    {
        if (level >= MaxLevel)
            return 0;

        return 100 + 50 * (Mathf.Max(1, level) - 1);
    }

    public event Action ProgressChanged;
    public event Action<int> LevelChanged;

    private void Awake()
    {
        attributes = GetComponent<CharacterAttributes>();
        stats = GetComponent<UnitStats>();

        level = Mathf.Clamp(level, 1, MaxLevel);
        currentXP = Mathf.Max(0, currentXP);
        skillPoints = Mathf.Max(0, skillPoints);
    }

    // Called only when a new class-selected character is created.
    // Existing saved progression and the DungeonTest prefab defaults are untouched.
    // Start with 2 unspent skill points. Level-up rewards remain +1 skill point per level.
    // This is not a level-up; do not fire LevelChanged (it would show a Level Up notification).
    public void ResetForNewGame()
    {
        level = 1;
        currentXP = 0;
        skillPoints = 2;
        ProgressChanged?.Invoke();
    }

    public void AddExperience(int amount)
    {
        if (amount <= 0 || level >= MaxLevel)
            return;

        currentXP += amount;

        while (level < MaxLevel && currentXP >= RequiredXP)
        {
            currentXP -= RequiredXP;
            level++;

            attributes.GrantAttributePoints(1);
            skillPoints++;

            // 레벨 업 보상: HP와 MP를 최대치까지 채운다 (값은 최대치 안으로 맞춰진다)
            if (stats != null && !stats.IsDead)
                stats.RestoreResources(int.MaxValue, int.MaxValue);

            Debug.Log("LEVEL UP! Level: " + level);

            if (LevelChanged != null)
                LevelChanged.Invoke(level);
        }

        if (level >= MaxLevel)
            currentXP = 0;

        Debug.Log(
            "Level: " + level +
            " | XP: " + currentXP + "/" + RequiredXP +
            " | Attribute Points: " + AttributePoints +
            " | Skill Points: " + skillPoints
        );

        ProgressChanged?.Invoke();
    }

    // Restore level, experience and skill points from a save/scene transfer.
    // Do not fire LevelChanged because this is not an actual level-up.
    public void Restore(int savedLevel, int savedXP, int savedSkillPoints)
    {
        level = Mathf.Clamp(savedLevel, 1, MaxLevel);
        currentXP = level >= MaxLevel ? 0 : Mathf.Clamp(savedXP, 0, Mathf.Max(0, RequiredXP - 1));
        skillPoints = Mathf.Max(0, savedSkillPoints);
        ProgressChanged?.Invoke();
    }

    // Used by development-only cheat keys. Does not learn skills automatically.
    public void GrantSkillPoints(int amount)
    {
        if (amount <= 0)
            return;

        skillPoints += amount;
        ProgressChanged?.Invoke();
    }

    public bool TrySpendSkillPoint()
    {
        if (skillPoints <= 0)
            return false;

        skillPoints--;
        ProgressChanged?.Invoke();
        return true;
    }

    [ContextMenu("Test Add 100 XP")]
    private void TestAdd100XP()
    {
        if (Application.isPlaying)
            AddExperience(100);
    }
}

using UnityEngine;
using UnityEngine.Serialization;

namespace Abyss.UI
{
    // Preserve the numeric IDs of the four existing classes for serialized assets.
    public enum SkillClass { Warrior, Mage, Archer, Rogue, Athletics = 4 }

    public enum SkillKind { Active, Passive }

    // 스킬을 썼을 때 실제로 일어나는 일. PlayerSkills가 이 값으로 효과를 고른다.
    public enum SkillEffect
    {
        None,         // 효과 미연결: 사용해도 성공으로 처리하지 않는다
        WeaponAttack, // WeaponSkillController가 대상·명중·피해를 처리한다
        MagicAttack,  // 연결된 무기/불/얼음 설정으로 각 컨트롤러가 피해를 처리한다
        SelfHeal,     // 자기 HP 회복(UnitStats.Heal). 연결됨
        Guard,        // 공격 없이 다음 적 직접 공격 피해를 guardPercent만큼 줄인다(SkillCombatEffects). 연결됨
        Focus,        // buffTurns 동안 모든 공격의 명중 +weaponSkill.accuracyBonus. 연결됨
        Adrenaline = 7,   // temporary maximum HP and free skill MP
        IronWall = 8, // movement lock and sustained damage reduction
        Evasion = 10, // timed evasion, independent of weapon
        Lifesteal = 9, // temporary life steal on direct damage
        PoisonCoating = 6 // 다음 weaponSkill.charges번의 성공한 단검 타격이 독을 묻힌다(SkillPoisonStatus). 연결됨
    }

    // 스킬 속성. 속성 패시브(Kindled Embers, Frost Mastery)가 이 값으로 대상을 고른다.
    public enum SkillElement { None, Arcane, Fire, Frost }

    // 패시브가 실제로 하는 일. SkillCombatEffects가 배운 패시브의 이 값과 power(%)를 읽는다.
    public enum SkillPassive
    {
        None,
        DirectHitReduction, // 적의 직접 공격 피해 -power%. 무기와 상관없다(맨손 포함)
        ChainBonus,         // 같은 클래스의 다른 공격 스킬을 바로 이어서 같은 적에게 쓰면 +power%
        ArmorBreakBonus,    // 전사 공격 스킬: 방어 파괴(ArmorBreakStatus) 상태인 적에게 +power%
        GuardFollowUp,      // 가드가 적의 직접 공격을 실제로 줄이면 다음 전사 공격 스킬 +power%
        ManaReduction,      // 마법사 공격 스킬 MP -power%(내림, 최소 1)
        BurningBonus,       // element 속성 공격 스킬: 이미 화상인 적에게 +power%
        ElementBonus,       // element 속성 공격 스킬의 직접 피해 +power%
        // 아래 넷은 이 패시브 클래스의 무기(SkillWeaponRules)를 주무기로 들고 있을 때만. 기본 공격과 모든 스킬에 적용된다
        WeaponAccuracy,     // 명중 +power(%p)
        WeaponRange,        // 기본 공격·대상 지정 스킬 사거리 +power칸
        WeaponDodge,        // 회피 +power(%p). 적의 직접 공격에만 굴린다
        WeaponCrit,         // 치명타 확률 +power(%p)
        // 아래는 저장된 번호를 지키려고 뒤에 붙인다(앞 항목 번호를 바꾸지 않는다)
        SwordDamage = 12,   // 주무기가 검일 때만 기본 공격·공격 스킬 직접 피해 +power%
        VisionRange = 13,   // 시야 +power칸(FogOfWar). 무기와 상관없고, 공격·스킬 사거리는 늘리지 않는다
        ManaShield = 15, // 지팡이 주무기: 피해 일부를 MP로 대신 받는다(1 MP당 피해 1)
        SameTargetStreak = 14 // 같은 적을 이어서 공격한 행동마다 직접 피해 +power%, 최대 SkillCombatEffects.PursuitMaxSteps번. 무기와 상관없다
    }

    // 스킬 한 개의 정의. 스킬창·툴팁·핫바(UI)와 PlayerSkills(게임 로직)가 같은 에셋을 읽는다.
    // Project 창에서 Create > Abyss > UI > Skill Display로 만든다.
    [CreateAssetMenu(menuName = "Abyss/UI/Skill Display")]
    public sealed class UISkillData : ScriptableObject
    {
        [Header("Display")]
        public string skillId;
        public string displayName;
        public Sprite icon;
        [TextArea] public string description;

        [Header("Skill tree")]
        public SkillClass skillClass;
        public SkillKind kind = SkillKind.Active;
        [Min(1)] public int requiredLevel = 1;
        [Min(1)] public int skillPointCost = 1;
        [Tooltip("먼저 배워야 하는 스킬. 스킬창에서 선으로 이어진다")]
        public UISkillData[] prerequisites = System.Array.Empty<UISkillData>();
        [Tooltip("이 중 하나만 배워도 된다(선은 그리지 않고 배우기 영역에 글로 보여준다)")]
        public UISkillData[] anyPrerequisites = System.Array.Empty<UISkillData>();
        [Tooltip("같은 클래스 트리에 이미 쓴 Skill Point 합계가 이 값 이상이어야 배울 수 있다")]
        [Min(0)] public int treePointsRequired;
        [Tooltip("이 스킬을 배우면 이 스킬을 대신한다(사용·핫바). 같은 스킬을 대신하는 변형끼리는 하나만 배울 수 있다")]
        public UISkillData replaces;
        [Tooltip("피흡·치유·집중·회피 버프를 주무기 제한 없이 사용한다. 공격 스킬에는 적용하지 않는다")]
        public bool anyWeapon;

        [Header("Use (active skills)")]
        public SkillEffect effect = SkillEffect.None;
        [Tooltip("WeaponAttack: 무기 피해에 곱하는 %. MagicAttack: 표시용 위력. SelfHeal: 회복량. 패시브: 효과 %")]
        [Min(0)] public int power;
        [Tooltip("사거리(칸). 0이면 장착 무기 사거리를 쓴다")]
        [Min(0)] public int range;
        [Min(0)] public int manaCost;
        [Tooltip("사용한 뒤 다시 쓸 수 없는 내 턴 수")]
        [Min(0)] public int cooldownTurns;

        [Header("Preview only — no gameplay effects")]
        public bool previewOnly;
        public SkillEffectView previewEffect;
        public Color previewColor = Color.white;
        [Min(0)] public int areaRadius;
        [Range(1, 3)] public int previewHits = 1;

        [Header("Fireball gameplay (optional)")]
        public FireballSettings fireball;

        [Header("Frost gameplay (optional)")]
        public FrostSettings frost;

        [Header("Weapon skill gameplay (optional, Warrior / Archer / Rogue)")]
        public WeaponSkillSettings weaponSkill = new WeaponSkillSettings();
        public bool IsWeaponSkill => weaponSkill != null && weaponSkill.IsConfigured;
        public bool HasTargetedGameplay => fireball != null || frost != null || IsWeaponSkill;
        // 적에게 피해를 주는 사용형 스킬(연계·속성 패시브와 마나 감소 대상)
        public bool IsAttack => IsActive && HasTargetedGameplay;

        [Header("Skill tree combat effects (optional)")]
        public SkillElement element;
        [Tooltip("패시브 스킬의 효과. 수치는 power(%)를 쓴다")]
        public SkillPassive passive;
        [Tooltip("사용한 뒤 적 턴이 끝날 때까지 다음 적 직접 공격 피해를 줄이는 %. 0이면 가드 없음")]
        [Range(0, 90)] public int guardPercent;
        [Tooltip("명중한 적의 방어력을 잠시 낮추는 비율(%). 물리 공격에만 적용되고 노출과 곱해진다. 0이면 없음")]
        [FormerlySerializedAs("armorBreakAmount")]
        [Range(0, 100)] public int armorBreakPercent;
        [Tooltip("방어 파괴가 이어지는 내 다음 행동 수(건 턴은 세지 않는다)")]
        [Min(0)] public int armorBreakTurns;

        [Header("Data status")]
        [Tooltip("수치나 효과가 확정되지 않은 테스트 데이터면 켠다. 툴팁에 TEST DATA로 표시된다")]
        public bool isTestData = true;

        public bool IsActive => kind == SkillKind.Active;
    }
}

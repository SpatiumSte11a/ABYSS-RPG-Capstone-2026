using System;
using UnityEngine;
using UnityEngine.Serialization;

// 무기 스킬의 범위 모양. 선택·범위 표시·피해가 모두 WeaponSkillArea의 같은 계산을 쓴다.
public enum WeaponSkillShape
{
    None,       // 무기 스킬이 아님
    Single,     // 사거리 안의 적 한 명
    FrontArc,   // 고른 인접 방향과 양옆 대각선, 3칸
    Line,       // 고른 방향으로 range칸 직선. 벽에서 멈춘다
    Around,     // 내 주변 8칸
    GroundArea, // 사거리 안 바닥을 중심으로 areaRadius 범위
    Fan,        // 고른 방향과 양옆 45도, 세 줄기로 range칸. 벽에서 멈추고 fanPierces가 꺼져 있으면 첫 적에서 멈춘다
    Chain = 7,  // 사거리 안의 적 한 명에서 시작해 chainJumpRange칸 안의 가장 가까운 적으로 튕긴다. 최대 chainTargets명, 벽이 구간마다 막는다
    Cross = 8   // cross centered two tiles in front, clipped by walls
}

public enum WeaponRequirement { Any, Melee, Ranged }

// 궁수·도적 스킬의 추가 효과. 명중 처리(WeaponSkillController)와 이동 계획(SkillMovement)이 이 값으로 고른다.
public enum WeaponSkillExtra
{
    None,
    Mark,       // 피해 없음. 대상에게 표식: 내 활 공격 명중 +accuracyBonus, 다음 statusTurns번의 내 행동 동안
    Root,       // 명중하면 대상의 다음 statusTurns 턴 동안 이동(돌진 포함)만 막는다
    Expose,     // 명중하면 노출: 다음 statusTurns번의 내 행동 동안 단검 공격에 방어력 -armorReductionPercent%
    Execute,    // 노출된 적 +exposedBonusPercent(명중하면 노출 소모), HP lowHealthThreshold% 이하 +lowHealthBonusPercent
    Retreat,    // 공격한 뒤 빈 인접 칸으로 한 칸 물러난다
    Ambush,     // 최대 moveSteps칸(상하좌우 경로)을 걸어 대상 옆에 도착한 뒤에만 공격한다
    VenomBurst = 7, // poison detonation
    SmokeLeap = 8,
    Sniper = 9,
    ShadowApproach = 10,
    Smoke = 11,
    EvasiveStep = 12,
    ShadowSwap = 13,
    Assassinate = 14
}

// 전사·궁수·도적 스킬 한 개의 수치와 연출. UISkillData 안에 저장되어 스킬마다 Inspector에서 조절한다.
// 피해 배율(%)은 UISkillData.power, 사거리는 UISkillData.range를 그대로 쓴다.
[Serializable]
public sealed class WeaponSkillSettings
{
    [Header("Warrior actions")]
    public WarriorSkillAction warriorAction;
    [Min(0)] public int stunTurns;
    [Min(1)] public int buffTurns = 3;
    [Range(0, 100)] public int healthBonusPercent = 30;
    [Range(0, 90)] public int damageReductionPercent = 50;
    public Sprite warriorSword;
    public Sprite warriorShield;
    public Sprite[] buffFrames;
    public Sprite[] smokeFrames;
    [Min(1)] public int smokeTurns = 2;
    [Range(0,100)] public float smokeAccuracyPenalty = 30f;
    public SkillEffectView warriorSequenceEffect;
    [Min(0)] public float warriorSequenceImpactTime;

    public WeaponSkillShape shape = WeaponSkillShape.None;
    [Tooltip("같은 대상에게 연속으로 들어가는 타격 수. 타격마다 power% 배율로 따로 판정한다")]
    [Min(1)] public int hits = 1;
    public WeaponRequirement requiredWeapon = WeaponRequirement.Any;

    [Header("On hit")]
    public bool pushOnHit;
    public bool interruptWindUp;
    [Tooltip("명중하여 실제 피해를 준 타격마다 회복할 MP. 0이면 회복하지 않는다") ]
    [Min(0)] public int manaRestoreOnHit;

    [Header("Attribute scaling (주 능력치 1포인트마다)")]
    public AttributeType primaryAttribute = AttributeType.STR;
    [Min(0)] public float primaryPercentPerPoint = 1f;

    [Header("Effects (기존 픽셀 애니메이션 프리팹)")]
    [Tooltip("휘두르기 연출. 비우면 생략")]
    public SkillEffectView swingEffect;
    public SkillEffectView movementEffect;
    [Tooltip("켜면 휘두르기를 대상 칸에서, 끄면 내 앞에서 재생한다")]
    public bool swingAtTarget;
    [Tooltip("내 앞에서 재생할 때 플레이어 중심에서 떨어진 거리(칸)")]
    public float swingOffset = 0.6f;
    [Tooltip("화살·단검 발사체. 비우면 근접 타격")]
    public SkillEffectView projectileEffect;
    [Tooltip("켜면 발사체가 각 칸 위에서 떨어진다(화살비)")]
    public bool projectileFromSky;
    [Tooltip("적이 맞은 칸에 재생할 효과. 명중했을 때만 재생한다")]
    public SkillEffectView impactEffect;
    [Tooltip("타격 순서에 따라 번갈아 재생할 명중 효과. 마지막 타격 효과가 있으면 그것을 우선한다")]
    public SkillEffectView[] alternatingImpactEffects = Array.Empty<SkillEffectView>();
    public bool orientImpactToAttack;
    public bool impactAtTargetNeck;
    [Tooltip("Skips accuracy and dodge only; crit, armor and block still apply.")]
    public bool guaranteedHit;
    [Tooltip("명중한 공격은 반드시 치명타. 빗나감·회피·방어력·막기는 정상 적용한다")]
    public bool guaranteedCritical;
    [Tooltip("기존 타격 대기 중 대상 위에 재생할 잔상. 피해나 대기 시간은 바꾸지 않는다")]
    public SkillEffectView targetWindupEffect;
    [Range(0, .1f)] public float impactHoldExtra;
    [Range(0, .08f)] public float impactShakeDistance;
    [Range(0, .2f)] public float impactShakeDuration;
    [Tooltip("주변 8칸 공격: 켜면 휘두르기 연출을 내 위치에서 한 번만 재생한다(회전 그림용). 끄면 네 방향으로 재생")]
    public bool swingOnceAround;
    public Color tint = Color.white;

    [Header("Timing (seconds)")]
    [Min(0)] public float impactDelay = 0.18f;
    [Min(0)] public float hitInterval = 0.2f;
    [Min(0)] public float recoveryDelay = 0.35f;

    [Header("Finisher (optional, last of several hits)")]
    [Tooltip("마지막 타격에만 곱하는 배율. 1이면 모든 타격이 power%로 같다")]
    [Min(0)] public float finisherMultiplier = 1f;
    [Tooltip("마지막 타격 휘두르기 연출. 비우면 swingEffect")]
    public SkillEffectView finisherSwingEffect;
    [Tooltip("마지막 타격 명중 효과. 비우면 impactEffect")]
    public SkillEffectView finisherImpactEffect;
    [Tooltip("마지막 타격까지 대기. 0이면 impactDelay")]
    [Min(0)] public float finisherImpactDelay;

    [Header("Combo style (optional, 연속 공격 연출)")]
    [Tooltip("켜면 연속 타격에 리듬(간격 표)·베기 궤적·잔상·마무리 X자·흔들림·합계 숫자를 더한다 (FlurryComboVfx). 피해·판정은 그대로")]
    public ComboStyle combo = new ComboStyle();

    [Header("Flourish (optional, 덧붙이는 연출 · SkillFlourishVfx)")]
    public FlourishStyle flourish = new FlourishStyle();

    [Serializable]
    public sealed class FlourishStyle
    {
        [Tooltip("첫 타격 직전 칼끝이 반짝인다(아주 짧게 기다림). 급소 찌르기")]
        public bool preStrikeGlint;
        [Tooltip("내려친 칸 바닥에 금이 갔다 사라진다. 강타·처형")]
        public bool groundCrack;
        [Tooltip("이동하는 동안 잔상을 남긴다. 회피 스텝")]
        public bool afterimageTrail;
        [Tooltip("자리를 바꾼 두 지점 사이에 연기 줄. 그림자 교대")]
        public bool swapTrail;
        public Color color = new Color(1f, 0.86f, 0.45f, 1f);
    }

    [Serializable]
    public sealed class ComboStyle
    {
        public bool enabled;
        [Tooltip("타격 사이 간격(초). 1→2타, 2→3타 ... 순서. 마지막 값을 마무리 직전 '멈춤'으로 길게 두면 리듬이 산다. 모자라면 Hit Interval")]
        public float[] intervals = { 0.06f, 0.05f, 0.04f, 0.1f };
        [Tooltip("베기 궤적 테두리 색 (심은 흰색)")]
        public Color slashColor = new Color(0.72f, 0.55f, 1f, 1f);
        [Tooltip("첫 타 베기 길이 (칸)")]
        [Min(0.2f)] public float slashLength = 0.95f;
        [Tooltip("마지막 일반 타격까지 길이가 몇 배로 커지는지")]
        [Min(1f)] public float growToward = 1.35f;
        [Tooltip("공격 방향에 비해 기우는 각도(도). 타격마다 반대쪽으로 번갈아 기운다")]
        [Range(0f, 80f)] public float slashTilt = 40f;
        [Range(0f, 30f)] public float angleJitter = 12f;
        [Tooltip("적 발밑에서 궤적 중심까지 높이 (칸)")]
        public float slashHeight = 0.3f;
        [Min(0.05f)] public float slashLife = 0.12f;
        [Tooltip("마무리 X자 한 줄 길이 (칸)")]
        [Min(0.2f)] public float finisherLength = 1.7f;
        [Min(0.05f)] public float finisherLife = 0.24f;
        [Tooltip("일반 타격 멈칫(실제 초). 0이면 없음")]
        [Min(0f)] public float hitStop = 0f;
        [Tooltip("마무리 멈칫(실제 초)")]
        [Min(0f)] public float finisherHitStop = 0.05f;
        [Tooltip("마무리 화면 흔들림 거리(월드)와 시간(초). 0이면 없음")]
        [Min(0f)] public float finisherShake = 0.12f;
        [Min(0f)] public float finisherShakeTime = 0.2f;
        [Tooltip("이 타격(0부터)부터 마무리 전까지 잔상을 남긴다. 3이면 3·4타")]
        [Min(0)] public int afterimageFromHit = 2;
        [Min(0.05f)] public float afterimageLife = 0.15f;
        [Tooltip("마무리 뒤 '5 HIT  합계' 숫자를 띄운다")]
        public bool showTotal = true;
        [Tooltip("켜면 칼날 궤적 대신 명중 지점 반짝임(원거리 화살·마법탄용). 마무리는 큰 반짝임 두 개")]
        public bool sparks;

        // hitIndex번째 타격 뒤 다음 타격까지 기다릴 시간
        public float Interval(int hitIndex, float fallback) =>
            intervals != null && hitIndex >= 0 && hitIndex < intervals.Length ? Mathf.Max(0f, intervals[hitIndex]) : fallback;
    }

    [Header("Archer / Rogue effects (optional)")]
    public WeaponSkillExtra extra;
    [Tooltip("Fan: 켜면 각 줄기가 적을 뚫고 지나간다. 끄면 줄기마다 첫 적에서 멈춘다")]
    public bool fanPierces;
    [Tooltip("Chain: 첫 대상을 포함해 맞히는 최대 적 수. 같은 적은 두 번 맞히지 않는다")]
    [Min(1)] public int chainTargets = 4;
    [Tooltip("Chain: 직전 대상에서 다음 대상까지 튕기는 최대 거리(칸). Long Draw는 더하지 않는다")]
    [Min(1)] public int chainJumpRange = 2;
    [Tooltip("Mark·Expose: 내 행동 수. Root: 대상 턴 수. Poison Coating: 독이 이어지는 대상 턴 수")]
    [Min(0)] public int statusTurns;
    [Tooltip("Mark: 표식 대상에게 활 공격 명중 +. Focus: 다음 활 공격 행동 명중 +")]
    [Min(0)] public int accuracyBonus;
    [Tooltip("Expose: 노출된 적을 단검으로 공격할 때 낮추는 방어력 비율(%). 방어 파괴와 곱해진다")]
    [FormerlySerializedAs("armorReduction")]
    [Range(0, 100)] public int armorReductionPercent;
    [Min(0)] public int exposedBonusPercent;
    [Min(0)] public int lowHealthBonusPercent;
    [Range(0, 100)] public int lowHealthThreshold;
    [Range(0, 100)] public int venomBurstPercent;
    [Tooltip("Ambush: 걸을 수 있는 최대 칸 수(상하좌우)")]
    [Min(0)] public int moveSteps;
    [Tooltip("Poison Coating: 독을 묻히는 성공 타격 수")]
    [Min(0)] public int charges;
    [Tooltip("Poison Coating: 턴당 독 기본 피해. 주 능력치 배율(primaryPercentPerPoint)을 곱한다")]
    [Min(0)] public int poisonDamage;
    [Tooltip("상태가 걸릴 때 대상 위치에서 한 번 재생 (Effects/Debuffs 등 기존 프리팹)")]
    public GameObject statusEffect;

    [Range(0,100)] public int armorIgnorePercent;
    [Range(0,100)] public int dodgeBonusPercent = 20;
    [Range(0,100)] public int lifestealPercent = 20;

    public bool IsConfigured => shape != WeaponSkillShape.None;
    // 표식처럼 피해가 없는 스킬은 공격 행동(Focus 소모, 독 묻히기)으로 치지 않는다
    public bool IsRogueUtility => extra == WeaponSkillExtra.ShadowApproach || extra == WeaponSkillExtra.Smoke || extra == WeaponSkillExtra.EvasiveStep || extra == WeaponSkillExtra.ShadowSwap;
    public bool DealsDamage => extra != WeaponSkillExtra.Mark && extra != WeaponSkillExtra.SmokeLeap && (!IsRogueUtility || extra == WeaponSkillExtra.ShadowApproach);
    public bool MovesCaster => extra == WeaponSkillExtra.ShadowApproach || extra == WeaponSkillExtra.EvasiveStep || extra == WeaponSkillExtra.ShadowSwap || extra == WeaponSkillExtra.Retreat || extra == WeaponSkillExtra.Ambush || extra == WeaponSkillExtra.SmokeLeap;
    public bool IsFinisher(int hitIndex) => hits > 1 && hitIndex == hits - 1;
    public bool HasFinisher => hits > 1 && !Mathf.Approximately(finisherMultiplier, 1f);
    // hitIndex번째 타격의 power 배율(마지막 타격만 finisherMultiplier)
    public float HitScale(int hitIndex) => IsFinisher(hitIndex) ? finisherMultiplier : 1f;
    public float ImpactDelay(int hitIndex) => IsFinisher(hitIndex) && finisherImpactDelay > 0 ? finisherImpactDelay : impactDelay;
    public SkillEffectView SwingEffect(int hitIndex) => IsFinisher(hitIndex) && finisherSwingEffect != null ? finisherSwingEffect : swingEffect;
    public SkillEffectView ImpactEffect(int hitIndex) => IsFinisher(hitIndex) && finisherImpactEffect != null ? finisherImpactEffect :
        alternatingImpactEffects != null && alternatingImpactEffects.Length > 0 ? alternatingImpactEffects[Mathf.Max(0, hitIndex) % alternatingImpactEffects.Length] : impactEffect;
}

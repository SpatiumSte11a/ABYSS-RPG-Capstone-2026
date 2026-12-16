using UnityEngine;

// 체술 스킬 이펙트 묶음. Assets/Resources/AthleticsEffects.asset 하나만 둔다.
// AthleticsRuntime은 게임 중에 플레이어에게 자동으로 붙는 컴포넌트라 Inspector 칸이 없어서, 이 에셋에서 이펙트와 색을 고른다.
// 이펙트는 그림만 보여 준다(피해, 턴, 이동, MP는 바꾸지 않는다). 칸을 비우면 그 이펙트만 나오지 않는다.
// 위치는 모두 유닛의 발밑(칸 가운데) 기준이고, 몸 가운데·머리 위 높이는 아래 Height 값으로 올린다.
[CreateAssetMenu(menuName = "AbyssRPG/Athletics Effects", fileName = "AthleticsEffects")]
public sealed class AthleticsEffects : ScriptableObject
{
    public const string ResourcePath = "AthleticsEffects";

    [Header("Leap / Dash / Last Push")]
    [Tooltip("Leap 출발 칸의 먼지")]
    [SerializeField] private SkillEffectView takeoff;
    [Tooltip("Leap·Dash·Last Push가 멈춘 칸의 착지 충격")]
    [SerializeField] private SkillEffectView landing;
    [Tooltip("Dash·Last Push가 지나간 칸마다 남는 잔상 (오른쪽을 향해 그린 그림, 이동 방향으로 돌아간다)")]
    [SerializeField] private SkillEffectView dashStep;
    [Tooltip("Last Push가 발동하는 순간의 충격파 (흰 그림에 Last Push Tint를 입힌다)")]
    [SerializeField] private SkillEffectView lastPushBurst;
    [SerializeField] private Color lastPushTint = new Color(1f, 0.42f, 0.36f);

    [Header("Kick")]
    [Tooltip("발차기 궤적 (오른쪽을 향해 그린 그림, 적 방향으로 돌아간다)")]
    [SerializeField] private SkillEffectView kickSwing;
    [Tooltip("맞았을 때 적 몸의 타격")]
    [SerializeField] private SkillEffectView kickImpact;
    [Tooltip("기절이 걸렸을 때 적 머리 위의 별")]
    [SerializeField] private SkillEffectView kickStun;
    [Tooltip("균형 무너짐이 걸렸을 때 적 머리 위의 흔들림")]
    [SerializeField] private SkillEffectView kickOffBalance;
    [Tooltip("밀려난 적이 멈춘 칸의 먼지")]
    [SerializeField] private SkillEffectView kickPushDust;

    [Header("Self buffs (Sprint / Evasion / Fighting Through Pain)")]
    [Tooltip("발밑에서 몸을 타고 올라가는 고리 (흰 그림에 스킬별 색을 입힌다)")]
    [SerializeField] private SkillEffectView buffActivate;
    [SerializeField] private Color sprintTint = new Color(0.55f, 1f, 0.55f);
    [SerializeField] private Color evasionTint = new Color(0.55f, 0.8f, 1f);
    [SerializeField] private Color fightingThroughPainTint = new Color(1f, 0.45f, 0.35f);

    [Header("Recovery and passives")]
    [Tooltip("MP를 회복할 때 몸 주변에서 올라가는 반짝임 (흰 그림에 색을 입힌다)")]
    [SerializeField] private SkillEffectView manaSparkle;
    [SerializeField] private Color agileRecoveryTint = new Color(0.5f, 0.72f, 1f);
    [SerializeField] private Color deepBreathingTint = new Color(0.6f, 0.92f, 1f);
    [Tooltip("Fighting Through Pain으로 받은 피해가 MP로 바뀔 때")]
    [SerializeField] private Color painManaTint = new Color(1f, 0.62f, 0.4f);
    [Tooltip("Escape Artist: 속박·기절을 풀 때 사슬이 끊어진다")]
    [SerializeField] private SkillEffectView breakFree;
    [Tooltip("Second Wind: 쓰러지기 직전에 되살아날 때 금빛 기둥")]
    [SerializeField] private SkillEffectView secondWind;

    [Header("Height above the feet (world units, 1 pixel = 0.03125)")]
    [Tooltip("몸 가운데. 잔상·타격·충격파·사슬이 이 높이에 뜬다")]
    [SerializeField] private float bodyHeight = 0.45f;
    [Tooltip("머리 위. 기절 별·흔들림이 이 높이에 뜬다")]
    [SerializeField] private float headHeight = 0.95f;

    private static AthleticsEffects current;
    private static bool loaded;

    // Domain Reload를 꺼도 Play마다 에셋을 다시 찾는다
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetForPlay()
    {
        current = null;
        loaded = false;
    }

    private static AthleticsEffects Current
    {
        get
        {
            if (!loaded)
            {
                loaded = true;
                current = Resources.Load<AthleticsEffects>(ResourcePath);
                if (current == null)
                    Debug.LogWarning("AthleticsEffects asset is missing from Assets/Resources. Athletics skills will play without effects.");
            }
            return current;
        }
    }

    private Vector3 Body(Vector3 feet) => feet + Vector3.up * bodyHeight;
    private Vector3 Head(Vector3 feet) => feet + Vector3.up * headHeight;

    // from → to 방향으로 돌아가는 이펙트는 from을 쓰고, 나머지는 to 자리에서 재생한다
    private static void Spawn(SkillEffectView prefab, Vector3 from, Vector3 to, Color tint)
    {
        if (prefab == null)
            return;
        Instantiate(prefab, to, Quaternion.identity).Play(from, to, tint);
    }

    private static void Spawn(SkillEffectView prefab, Vector3 at, Color tint) => Spawn(prefab, at, at, tint);

    // ── 이동 (Leap, Dash, Last Push) ─────────────────────────

    public static void Takeoff(Vector3 feet)
    {
        AthleticsEffects fx = Current;
        if (fx != null) Spawn(fx.takeoff, feet, Color.white);
    }

    public static void Landing(Vector3 feet)
    {
        AthleticsEffects fx = Current;
        if (fx != null) Spawn(fx.landing, feet, Color.white);
    }

    public static void DashStep(Vector3 fromFeet, Vector3 toFeet)
    {
        AthleticsEffects fx = Current;
        if (fx != null) Spawn(fx.dashStep, fx.Body(fromFeet), fx.Body(toFeet), Color.white);
    }

    public static void LastPush(Vector3 feet)
    {
        AthleticsEffects fx = Current;
        if (fx != null) Spawn(fx.lastPushBurst, fx.Body(feet), fx.lastPushTint);
    }

    // ── 발차기 ───────────────────────────────────────────────

    // 궤적은 플레이어와 적 사이에서 적 쪽으로, 맞았으면 적 몸에 타격
    public static void Kick(Vector3 playerFeet, Vector3 enemyFeet, bool hit)
    {
        AthleticsEffects fx = Current;
        if (fx == null) return;
        Vector3 from = fx.Body(playerFeet);
        Vector3 to = fx.Body(enemyFeet);
        Spawn(fx.kickSwing, from, Vector3.Lerp(from, to, 0.5f), Color.white);
        if (hit) Spawn(fx.kickImpact, to, Color.white);
    }

    public static void KickStun(Vector3 enemyFeet)
    {
        AthleticsEffects fx = Current;
        if (fx != null) Spawn(fx.kickStun, fx.Head(enemyFeet), Color.white);
    }

    public static void KickOffBalance(Vector3 enemyFeet)
    {
        AthleticsEffects fx = Current;
        if (fx != null) Spawn(fx.kickOffBalance, fx.Head(enemyFeet), Color.white);
    }

    public static void KickPush(Vector3 enemyFeet)
    {
        AthleticsEffects fx = Current;
        if (fx != null) Spawn(fx.kickPushDust, enemyFeet, Color.white);
    }

    // ── 자기 강화 (Sprint, Evasion, Fighting Through Pain) ──────

    public static void Activate(string skillId, Vector3 feet)
    {
        AthleticsEffects fx = Current;
        if (fx == null) return;
        Color tint = skillId == AthleticsRuntime.Prefix + "sprint" ? fx.sprintTint
            : skillId == AthleticsRuntime.Prefix + "evasion" ? fx.evasionTint
            : skillId == AthleticsRuntime.Prefix + "fightingthroughpain" ? fx.fightingThroughPainTint
            : Color.white;
        Spawn(fx.buffActivate, feet, tint);
    }

    // ── 회복과 패시브 ────────────────────────────────────────

    public static void AgileRecovery(Vector3 feet)
    {
        AthleticsEffects fx = Current;
        if (fx != null) Spawn(fx.manaSparkle, feet, fx.agileRecoveryTint);
    }

    public static void DeepBreathing(Vector3 feet)
    {
        AthleticsEffects fx = Current;
        if (fx != null) Spawn(fx.manaSparkle, feet, fx.deepBreathingTint);
    }

    public static void PainMana(Vector3 feet)
    {
        AthleticsEffects fx = Current;
        if (fx != null) Spawn(fx.manaSparkle, feet, fx.painManaTint);
    }

    public static void BreakFree(Vector3 feet)
    {
        AthleticsEffects fx = Current;
        if (fx != null) Spawn(fx.breakFree, fx.Body(feet), Color.white);
    }

    public static void SecondWind(Vector3 feet)
    {
        AthleticsEffects fx = Current;
        if (fx != null) Spawn(fx.secondWind, feet, Color.white);
    }
}

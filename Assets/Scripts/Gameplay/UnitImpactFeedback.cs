using UnityEngine;

// 실제로 맞은 순간의 짧은 연출: 명중 효과 + 맞은 반대쪽으로 바로 밀림(Kick) → 밀린 자세로 잠깐 멈춤(Hold) → 제자리로 돌아옴.
//  - 공격 코드가 판정과 피해 적용을 끝낸 직후 Report를 한 번 부른다. 피해, 판정, 턴, 이동은 기다리게 하지 않는다.
//  - 빗나감/회피/판정 없는 0 피해는 반응하지 않는다. 막아서 0이 되면 멈춤과 파란 명중 효과만 있고 밀리지 않는다.
//  - 색 번쩍임은 UnitHitFlash가 그대로 맡는다(여기서는 DamageTaken을 구독하지 않는다).
//  - Hold는 이 유닛 Visual의 Animator 속도만 잠깐 0으로 한다. 게임 시간, 다른 유닛, 스킬 이펙트, 발사체는 멈추지 않는다.
//  - Visual의 localPosition만 바꾼다(공격 자세가 있을 때만 localRotation도). 유닛 본체(그리드 위치), 크기(UnitSquash), 색, 그림, 머티리얼은 건드리지 않는다.
//  - 공격할 때 몸 움직임과 기울임(UnitAttackMotion)도 여기서 함께 더해서 쓴다. Visual 위치와 회전을 쓰는 곳이 한 곳이어야 서로 지우지 않는다.
public class UnitImpactFeedback : MonoBehaviour
{
    [Tooltip("밀려날 그림 오브젝트. 보통 자식 'Visual'. 유닛 본체(루트)는 연결하지 않는다")]
    [SerializeField] private Transform visual;

    [Tooltip("명중 효과가 뜰 그림(그림 중심에 뜬다). 이 그림이 꺼져 있으면(안개) 아무 연출도 하지 않는다")]
    [SerializeField] private SpriteRenderer sprite;

    [Tooltip("Hold 동안 멈출 Animator. 보통 'Visual'의 Animator. 비우면 밀림만 한다")]
    [SerializeField] private Animator animator;

    [Tooltip("같은 Visual을 깡총 띄우는 UnitHop. 이동 중에 맞아도 지금 깡총 높이 위에 밀림을 더한다")]
    [SerializeField] private UnitHop hop;

    [Tooltip("자기 명중 효과가 없는 공격(근접·활 기본 공격, 적 공격)에 띄울 효과 (Effects/Skills/Weapon/SmallImpact). " +
             "스킬과 마법 기본 공격은 원래 효과만 쓴다")]
    [SerializeField] private SkillEffectView impactEffect;

    [Tooltip("밀린 자세로 멈춰 있는 시간(초). 이 동안 Animator도 멈춘다")]
    [SerializeField, Min(0f)] private float holdTime = 0.045f;

    [Tooltip("멈춘 뒤 제자리로 돌아오는 시간(초)")]
    [SerializeField, Min(0.01f)] private float recoilTime = 0.12f;

    [Tooltip("맞은 반대쪽으로 밀리는 거리 (월드 단위, 1픽셀 = 0.03125)")]
    [SerializeField, Min(0f)] private float recoilDistance = 0.0625f;

    [Tooltip("치명타일 때 더 밀리는 거리 (월드 단위). 최대 1픽셀")]
    [SerializeField, Range(0f, 0.03125f)] private float criticalExtraDistance = 0.03125f;

    [Tooltip("켜면 공격한 쪽도 맞힌 순간 자기 Animator를 Hold Time 동안 멈춘다. 위치는 움직이지 않는다")]
    [SerializeField] private bool holdWhenAttacking = true;

    [Header("Impact Tint (UnitDamageText 색과 같음)")]
    [SerializeField] private Color normalTint = Color.white;
    [SerializeField] private Color criticalTint = new Color(1f, 0.8f, 0.3f);
    [SerializeField] private Color blockTint = new Color(0.5f, 0.62f, 0.95f);

    private const float PixelsPerUnit = 32f;

    private Vector3 restPosition;   // UnitHop이 없을 때 Visual의 제자리
    private Quaternion restRotation; // Visual의 원래 회전. 공격 자세가 끝나면 정확히 이 값으로 되돌린다
    private EnemyController enemy;  // 적이면 안개 판정에 쓴다. 플레이어는 null
    private FogOfWar fog;

    private bool playing;
    private float elapsed;
    private Vector3 recoilOffset;   // 가장 멀리 밀렸을 때의 위치 차이. 0이면 멈춤만
    private bool moved;             // Visual 위치를 바꿔 둔 상태인지
    private Vector3 attackOffset;   // 공격할 때 몸 움직임의 위치 차이(Visual 부모 기준). 명중 연출과 따로 유지한다
    private float attackAngle;      // 공격할 때 기울이는 각도(도, Visual 부모 기준). 명중 연출과 따로 유지한다
    private bool rotated;           // Visual 회전을 바꿔 둔 상태인지
    private bool holdingAnimator;
    private float savedAnimatorSpeed; // 멈추기 전 속도. 0이나 1이 아닌 값도 그대로 되돌린다

    public bool IsPlaying => playing;

    // 공격 코드가 판정과 피해 적용을 끝낸 직후 한 번 부른다.
    //  result: CombatSystem 결과. null이면 판정 없는 공격(적 기본 공격)
    //  applied: 실제로 깎인 HP
    //  useGenericImpact: 공격에 자기 명중 효과가 없을 때만 true
    public static void Report(Component attacker, Component defender, CombatResult result, int applied, bool useGenericImpact)
    {
        if (defender == null)
            return;

        if (result != null && (result.dodged || !result.hit))
            return;

        bool blocked = result != null && result.blocked;
        bool fullBlock = applied <= 0 && blocked;
        if (applied <= 0 && !fullBlock)
            return;

        // 이번 공격으로 쓰러졌다면 쓰러지는 연출(UnitDeathMotion)에 방향을 알려 준다. Died는 피해를 적용할 때 이미 일어났다
        if (applied > 0)
            UnitDeathMotion.ReportKillingBlow(attacker, defender);

        bool critical = result != null && result.critical;
        Vector3 away = attacker != null ? defender.transform.position - attacker.transform.position : Vector3.zero;

        if (defender.TryGetComponent(out UnitImpactFeedback target))
            target.PlayHit(away, critical, blocked, fullBlock, useGenericImpact);

        if (attacker != null && attacker.TryGetComponent(out UnitImpactFeedback source))
            source.PlayAttackHold();

        // 플레이어의 공격만: 치명타는 노란 반짝임 + 살짝 흔들림, 쓰러뜨린 타격은 조금 더 흔들림 (게임 시간은 건드리지 않는다)
        if (Application.isPlaying && applied > 0 && attacker != null && attacker.GetComponent<PlayerController>() != null)
        {
            bool killed = defender.TryGetComponent(out UnitStats defenderStats) && defenderStats.IsDead;
            if (critical) SkillFlourishVfx.Glint(defender.transform.position + Vector3.up * 0.45f, new Color(1f, 0.85f, 0.3f), 1.8f, 0.24f);
            if (critical || killed)
            {
                CameraFollow follow = FindAnyObjectByType<CameraFollow>();
                if (follow != null) follow.Shake(killed ? 0.07f : 0.045f, killed ? 0.16f : 0.1f);
            }
        }
    }

    private void Awake()
    {
        // 유닛 본체를 연결하면 그리드 위치가 바뀌므로 쓰지 않는다
        if (visual == transform)
        {
            Debug.LogWarning($"{name}: UnitImpactFeedback의 Visual에는 자식 'Visual'을 연결해 주세요.", this);
            visual = null;
        }

        if (visual != null)
        {
            restPosition = visual.localPosition;
            restRotation = visual.localRotation;
        }

        enemy = GetComponent<EnemyController>();
    }

    private void Start()
    {
        if (enemy != null)
            fog = FindAnyObjectByType<FogOfWar>();
    }

    private void OnDisable()
    {
        attackOffset = Vector3.zero;
        attackAngle = 0f;
        Finish();
    }

    private void LateUpdate()
    {
        Step(Time.deltaTime);
    }

    private void PlayHit(Vector3 away, bool critical, bool blocked, bool fullBlock, bool useGenericImpact)
    {
        if (!IsShown())
            return;

        float distance = fullBlock ? 0f : recoilDistance + (critical ? criticalExtraDistance : 0f);
        away.z = 0f;
        Begin(away.normalized * distance);

        if (useGenericImpact)
            SpawnImpact(critical ? criticalTint : blocked ? blockTint : normalTint);
    }

    // 이번에 이미 시작한 시각적 멈춤만 늘린다. 시간 배율·턴·피해 판정은 바꾸지 않는다.
    public bool ExtendHitHold(float extra)
    {
        if (!playing || extra <= 0 || !IsShown()) return false;
        elapsed = Mathf.Min(elapsed, -Mathf.Clamp(extra, 0, .1f));
        return true;
    }

    private void PlayAttackHold()
    {
        // 맞아서 밀리는 중이면 그 연출을 그대로 둔다
        if (holdWhenAttacking && !playing && IsShown())
            Begin(Vector3.zero);
    }

    // UnitAttackMotion이 부른다. 월드 기준 차이와 각도를 Visual 부모 기준으로 바꿔 두고, 실제 적용은 LateUpdate에서 명중 연출과 합쳐서 한다
    // 꺼져 있거나 숨겨져 있으면 지우고 false를 돌려준다. 받은 쪽은 움직임을 끝내서 다시 보일 때 이어지지 않게 한다
    public bool SetAttackPose(Vector3 worldOffset, float worldAngle)
    {
        if (!IsShown())
        {
            attackOffset = Vector3.zero;
            attackAngle = 0f;
            return false;
        }

        Vector3 snapped = Snap(worldOffset);
        Transform parent = visual.parent;
        attackOffset = parent != null ? parent.InverseTransformVector(snapped) : snapped;
        // 부모가 한 축만 뒤집혀 있으면 화면에서 도는 방향이 반대가 된다
        bool mirrored = parent != null && parent.lossyScale.x * parent.lossyScale.y < 0f;
        attackAngle = mirrored ? -worldAngle : worldAngle;
        return true;
    }

    // 꺼져 있거나 안개 속이면 연출하지 않는다(위치가 드러나지 않게)
    private bool IsShown()
    {
        if (!enabled || !gameObject.activeInHierarchy || visual == null)
            return false;

        if (sprite != null && !sprite.enabled)
            return false;

        if (enemy == null)
            return true;

        // F8 디버그 전체 공개 중에는 UnitDamageText처럼 보여준다
        bool revealAll = fog != null && fog.isActiveAndEnabled && fog.DebugRevealAll;
        return revealAll || enemy.IsVisibleToPlayer(fog);
    }

    // 다시 맞으면 이전 연출을 버리고 처음부터 한다(언제나 하나만 진행)
    private void Begin(Vector3 offset)
    {
        recoilOffset = offset;
        elapsed = 0f;
        playing = true;
        HoldAnimator();
        ApplyOffset(Snap(offset));
    }

    private void Step(float deltaTime)
    {
        // 명중 연출이 없어도 공격 움직임은 적용한다. 둘 다 없으면 ApplyOffset이 아무것도 쓰지 않는다
        if (!playing)
        {
            ApplyOffset(Vector3.zero);
            return;
        }

        // 도중에 안개 속으로 숨거나 Visual이 사라지면 바로 원래대로 (숨은 채로 멈춰 있지 않게)
        if (!IsShown())
        {
            Finish();
            return;
        }

        elapsed += deltaTime;

        // Hold: 밀린 자세 그대로. 깡총 높이가 바뀌어도 그 위에 다시 더한다
        if (elapsed < holdTime)
        {
            ApplyOffset(Snap(recoilOffset));
            return;
        }

        ReleaseAnimator();

        float t = (elapsed - holdTime) / recoilTime;
        if (t >= 1f || recoilOffset == Vector3.zero)
        {
            Finish();
            return;
        }

        // 처음엔 빠르게, 끝에선 천천히 제자리로
        ApplyOffset(Snap(recoilOffset * (1f - t) * (1f - t)));
    }

    private void Finish()
    {
        ReleaseAnimator();
        ApplyOffset(Vector3.zero);
        playing = false;
        elapsed = 0f;
        recoilOffset = Vector3.zero;
    }

    // UnitHop이 지금 둔 위치(깡총 높이 포함) 위에 명중 밀림과 공격 움직임을 더한다. 이전 차이를 빼고 더하지 않으므로 쌓이지 않는다
    private void ApplyOffset(Vector3 offset)
    {
        ApplyAttackAngle();
        offset += attackOffset;

        if (visual == null || (offset == Vector3.zero && !moved))
            return;

        Vector3 basePosition = hop != null ? hop.VisualPosition : restPosition;
        visual.localPosition = basePosition + offset;
        moved = offset != Vector3.zero;
    }

    // 공격 자세가 없으면 회전을 쓰지 않는다. 원래 회전에서 다시 계산하므로 쌓이지 않고, 끝나면 정확히 원래 값으로 돌아간다
    private void ApplyAttackAngle()
    {
        if (visual == null || (attackAngle == 0f && !rotated))
            return;

        visual.localRotation = attackAngle != 0f ? restRotation * Quaternion.Euler(0f, 0f, attackAngle) : restRotation;
        rotated = attackAngle != 0f;
    }

    private void HoldAnimator()
    {
        // 이미 멈춰 있으면 처음 저장한 속도를 그대로 둔다(멈춘 0을 원래 속도로 저장하지 않게)
        if (animator == null || holdTime <= 0f || holdingAnimator)
            return;

        savedAnimatorSpeed = animator.speed;
        animator.speed = 0f;
        holdingAnimator = true;
    }

    private void ReleaseAnimator()
    {
        if (!holdingAnimator)
            return;

        holdingAnimator = false;

        if (animator != null)
            animator.speed = savedAnimatorSpeed;
    }

    private void SpawnImpact(Color tint)
    {
        // 편집 모드 검사에서 열린 씬에 효과 오브젝트가 생기지 않게 한다
        if (impactEffect == null || !Application.isPlaying)
            return;

        Vector3 center = sprite != null ? sprite.bounds.center : visual.position;
        center.z = transform.position.z;

        // 유닛이 쓰러져 사라져도 효과는 끝까지 보이도록 자식으로 붙이지 않는다
        Instantiate(impactEffect, center, Quaternion.identity).Play(center, center, tint);
    }

    // 픽셀 단위로 맞춰서 흐릿하게 보이지 않게 한다
    private static Vector3 Snap(Vector3 offset)
    {
        return new Vector3(
            Mathf.Round(offset.x * PixelsPerUnit) / PixelsPerUnit,
            Mathf.Round(offset.y * PixelsPerUnit) / PixelsPerUnit,
            0f
        );
    }

    // Inspector에서 컴포넌트를 붙이는 순간 한 번 실행된다
    private void Reset()
    {
        hop = GetComponent<UnitHop>();
        sprite = GetComponentInChildren<SpriteRenderer>();
        animator = GetComponentInChildren<Animator>();

        if (sprite != null && sprite.transform != transform)
            visual = sprite.transform;
    }
}

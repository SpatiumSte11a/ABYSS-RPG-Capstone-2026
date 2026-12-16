using UnityEngine;

// 공격할 때 몸 그림만 짧게 움직이는 연출. 스킨이 아니라 실제 장착 무기 종류로 정한다. 맨손(종류 없음)은 움직이지 않는다.
//  - 활·지팡이(원거리 적): 먼저 공격 쪽으로 기울고(Prepare), 쏘는 순간 뒤로 젖히며 밀렸다가 돌아온다(PlayRanged).
//  - 검·단검·창(근접 적): 기다리지 않고 공격 쪽으로 바로 숙이며 찔렀다가 돌아온다(PlayMelee).
//  - 캐릭터는 한 장짜리 그림이라 머리만 움직일 수 없다. Visual을 발밑 기준점으로 살짝 돌려서 머리와 상체가 기우는 것처럼 보이게 한다.
//  - 새로 생긴 기다림은 원거리 첫 발의 준비 시간뿐이다. 연속 발사의 준비는 QueuePrepare로 기존 간격 안에서 끝낸다.
//  - 여기서는 위치 차이와 각도만 계산한다. Visual에 쓰는 곳은 UnitImpactFeedback 한 곳이다. 유닛 본체(그리드 위치)와 Animator는 건드리지 않는다.
public class UnitAttackMotion : MonoBehaviour
{
    [Tooltip("계산한 위치 차이와 각도를 Visual에 적용하는 컴포넌트. 같은 오브젝트의 UnitImpactFeedback")]
    [SerializeField] private UnitImpactFeedback impactFeedback;

    [Tooltip("원거리: 쏠 때 공격 반대쪽으로 밀리는 거리 (월드 단위, 1픽셀 = 0.03125)")]
    [SerializeField, Min(0f)] private float backwardDistance = 0.1225f;

    [Tooltip("근접: 공격 쪽으로 찌르는 거리 (월드 단위, 1픽셀 = 0.03125)")]
    [SerializeField, Min(0f)] private float forwardDistance = 0.15375f;

    [Tooltip("쏘거나 휘두른 뒤 제자리로 돌아올 때까지의 시간(초). 0이면 움직이지 않는다")]
    [SerializeField, Min(0f)] private float duration = 0.3f;

    [Header("Lean (머리·상체 기울이기. 발밑 기준으로 돈다)")]
    [Tooltip("원거리: 첫 발을 쏘기 전에 앞으로 기우는 시간(초). 이만큼 첫 발이 늦어진다. 0이면 기다리지 않는다")]
    [SerializeField, Min(0f)] private float rangedPrepareTime = 0.1f;

    [Tooltip("원거리 준비와 근접 공격에서 공격 쪽으로 기우는 각도(도)")]
    [SerializeField, Range(0f, 20f)] private float forwardAngle = 8f;

    [Tooltip("원거리: 쏘는 순간 뒤로 젖히는 각도(도)")]
    [SerializeField, Range(0f, 20f)] private float backwardAngle = 8f;

    private const float PrepareHoldLimit = 0.1f; // 준비 뒤 발사가 취소되면 이 시간 안에 돌아오기 시작한다

    private bool playing;
    private bool preparing;       // true면 앞으로 기우는 중, false면 제자리로 돌아오는 중
    private float elapsed;
    private float prepareLength;
    private Vector3 peakOffset;   // 가장 멀리 갔을 때의 월드 위치 차이
    private float peakAngle;      // 가장 많이 기울었을 때의 월드 각도(도). 양수면 반시계 방향
    private Vector3 startOffset;  // 기울기 시작할 때의 자세. 앞선 반동에서 끊기지 않고 이어진다
    private float startAngle;
    private Vector3 currentOffset;
    private float currentAngle;
    private float queuedLength;   // 0보다 크면 다음 발의 준비 동작이 예약되어 있다
    private float queuedDelay;
    private float queuedAngle;
    private UnitStats stats;      // 공격자가 죽으면 움직임을 끝낸다. 맞는 쪽 연출(UnitImpactFeedback)은 죽어도 그대로 보여야 하므로 여기서만 본다
    private UnitFacing facing;    // 위아래로 공격할 때 기울 방향을 정한다

    private bool CanPlay => isActiveAndEnabled && impactFeedback != null && (stats == null || !stats.IsDead);

    private void Awake()
    {
        stats = GetComponent<UnitStats>();
        facing = GetComponent<UnitFacing>();
    }

    // 무기 스킬과 마법의 첫 발 전에 부른다. 돌려준 시간만큼 기다렸다가 PlayFor를 부른다. 근접 무기와 보여줄 수 없는 경우는 0이다
    public static float PrepareFor(PlayerController player, Vector3 attackDirection)
    {
        if (player != null && player.TryGetComponent(out UnitAttackMotion motion))
            return motion.Prepare(player.BasicAttackWeaponFamily, attackDirection);

        return 0f;
    }

    // 연속 발사에서 다음 발까지의 간격(gap) 직전에 부른다. 준비 동작을 그 간격 안에 예약할 뿐이고 기다리는 시간은 늘지 않는다
    public static void QueuePrepareFor(PlayerController player, Vector3 attackDirection, float gap)
    {
        if (player != null && player.TryGetComponent(out UnitAttackMotion motion) && IsRanged(player.BasicAttackWeaponFamily))
            motion.QueuePrepare(attackDirection, gap);
    }

    // 무기 스킬과 마법이 실제로 쏘거나 휘두르는 순간마다 부른다. 기본 공격은 UnitAttackEffects가 Play를 부른다
    public static void PlayFor(PlayerController player, Vector3 attackDirection)
    {
        if (player != null && player.TryGetComponent(out UnitAttackMotion motion))
            motion.Play(player.BasicAttackWeaponFamily, attackDirection);
    }

    // Snipe only: stronger visual recoil; never moves the grid root.
    public static void PlaySniperFor(PlayerController player, Vector3 attackDirection)
    {
        if (player == null || !player.TryGetComponent(out UnitAttackMotion motion)) return;
        GameSfx.WeaponAttack(motion, WeaponFamily.Bow);
        motion.BeginReturn(Offset(attackDirection, -Mathf.Max(.55f, motion.backwardDistance * 4.5f)),
            motion.LeanAngle(attackDirection, -Mathf.Max(12f, motion.backwardAngle * 1.5f)));
    }

    // 준비 대기가 끝난 뒤 첫 발을 쏴도 되는지. enabled를 꺼도 도는 코루틴은 멈추지 않으므로(UnitStats.Die) 직접 확인한다
    public static bool CanRelease(PlayerController player)
    {
        if (player == null || !player.isActiveAndEnabled)
            return false;

        return !player.TryGetComponent(out UnitStats unit) || !unit.IsDead;
    }

    // 준비 중에 공격이 취소되면 부른다. 이번 LateUpdate에서 원래 자세로 돌아간다
    public static void CancelFor(PlayerController player)
    {
        if (player != null && player.TryGetComponent(out UnitAttackMotion motion))
            motion.Cancel();
    }

    public void Cancel()
    {
        Stop();
    }

    public float Prepare(WeaponFamily family, Vector3 attackDirection)
    {
        return IsRanged(family) ? PrepareRanged(attackDirection) : 0f;
    }

    // 앞으로 기울기 시작하고, 쏘기 전에 기다릴 시간(초)을 돌려준다. 꺼져 있거나 숨겨져 있으면 움직이지 않고 0을 돌려준다
    public float PrepareRanged(Vector3 attackDirection)
    {
        return BeginPrepare(LeanAngle(attackDirection, forwardAngle), rangedPrepareTime) ? rangedPrepareTime : 0f;
    }

    // 간격이 끝나기 직전에 기울기 시작하도록 예약한다. 짧은 간격에서는 준비를 간격의 절반으로 줄여서 앞선 반동이 보일 시간을 남긴다
    public void QueuePrepare(Vector3 attackDirection, float gap)
    {
        float length = Mathf.Min(rangedPrepareTime, gap * 0.5f);
        float angle = LeanAngle(attackDirection, forwardAngle);
        if (!CanPlay || length <= 0f || angle == 0f)
            return;

        queuedLength = length;
        queuedDelay = gap - length;
        queuedAngle = angle;
        playing = true;
    }

    // 다시 불리면 이전 움직임을 버리고 처음부터 한다(쌓이지 않는다). 방향이 없으면(자기 칸) 바라보는 쪽으로 기울기만 한다
    // 플레이어는 들고 있는 무기 종류에 맞는 소리를 낸다 (장검·단검·창·활·지팡이)
    public void Play(WeaponFamily family, Vector3 attackDirection)
    {
        if (IsRanged(family))
        {
            GameSfx.WeaponAttack(this, family);
            LeanBack(attackDirection);
        }
        else if (family is WeaponFamily.Sword or WeaponFamily.Dagger or WeaponFamily.Spear ||
            (family == WeaponFamily.Unspecified && TryGetComponent(out EquipmentManager equipment) &&
             equipment.Weapon != null && equipment.Weapon.attackType == AttackType.Melee))
        {
            GameSfx.WeaponAttack(this, family);
            LeanForward(attackDirection);
        }
        else
            Stop();
    }

    // 몬스터 공격. 소리는 몬스터의 CreatureSounds(UnitSounds)를 따른다
    public void PlayRanged(Vector3 attackDirection)
    {
        GameSfx.CreatureAttack(this, true);
        LeanBack(attackDirection);
    }

    public void PlayMelee(Vector3 attackDirection)
    {
        GameSfx.CreatureAttack(this, false);
        LeanForward(attackDirection);
    }

    private void LeanBack(Vector3 attackDirection)
    {
        BeginReturn(Offset(attackDirection, -backwardDistance), LeanAngle(attackDirection, -backwardAngle));
    }

    private void LeanForward(Vector3 attackDirection)
    {
        BeginReturn(Offset(attackDirection, forwardDistance), LeanAngle(attackDirection, forwardAngle));
    }

    private static bool IsRanged(WeaponFamily family) => family is WeaponFamily.Bow or WeaponFamily.Staff;

    private static Vector3 Offset(Vector3 attackDirection, float distance)
    {
        attackDirection.z = 0f;
        return attackDirection.normalized * distance;
    }

    // 오른쪽으로 숙이면 시계 방향(-Z), 왼쪽으로 숙이면 반시계 방향(+Z). 위아래 공격은 그림이 바라보는 쪽을 쓴다.
    // towardAttack이 음수면 반대로 젖힌다. flipX는 보지 않는다(그림을 뒤집어도 월드 회전 방향은 같다)
    private float LeanAngle(Vector3 attackDirection, float towardAttack)
    {
        if (attackDirection.x > 0f)
            return -towardAttack;

        if (attackDirection.x < 0f)
            return towardAttack;

        if (facing == null)
            return 0f;

        return facing.IsFacingRight ? -towardAttack : towardAttack;
    }

    private bool BeginPrepare(float angle, float length)
    {
        queuedLength = 0f;

        // 꺼진 컴포넌트는 Update가 돌지 않아 자세가 그대로 남으므로 시작하지 않는다
        if (!CanPlay || length <= 0f || angle == 0f || !SetPose(currentOffset, currentAngle))
        {
            Stop();
            return false;
        }

        startOffset = currentOffset;
        startAngle = currentAngle;
        peakAngle = angle;
        prepareLength = length;
        elapsed = 0f;
        preparing = true;
        playing = true;
        return true;
    }

    // 시작 프레임에 바로 최대 자세까지 간 뒤 부드럽게 돌아온다
    private void BeginReturn(Vector3 offset, float angle)
    {
        queuedLength = 0f;

        if (!CanPlay || duration <= 0f || (offset == Vector3.zero && angle == 0f) || !SetPose(offset, angle))
        {
            Stop();
            return;
        }

        peakOffset = offset;
        peakAngle = angle;
        elapsed = 0f;
        preparing = false;
        playing = true;
    }

    private void OnDisable()
    {
        Stop();
    }

    private void Update()
    {
        if (playing)
            Step(Time.deltaTime);
    }

    private void Step(float deltaTime)
    {
        elapsed += deltaTime;
        queuedDelay -= deltaTime;

        if (queuedLength > 0f && queuedDelay <= 0f && !BeginPrepare(queuedAngle, queuedLength))
            return;

        if (preparing && elapsed >= prepareLength + PrepareHoldLimit)
        {
            BeginReturn(currentOffset, currentAngle);
            return;
        }

        Vector3 offset;
        float angle;

        if (preparing)
        {
            float t = Mathf.Clamp01(elapsed / prepareLength);
            float eased = 1f - (1f - t) * (1f - t);
            offset = startOffset * (1f - eased);
            angle = Mathf.Lerp(startAngle, peakAngle, eased);
        }
        else if (elapsed < duration)
        {
            float amount = Mathf.SmoothStep(1f, 0f, elapsed / duration);
            offset = peakOffset * amount;
            angle = peakAngle * amount;
        }
        else if (queuedLength > 0f)
        {
            // 반동이 끝났고 다음 준비 동작을 기다리는 중
            offset = Vector3.zero;
            angle = 0f;
        }
        else
        {
            Stop();
            return;
        }

        if (!CanPlay || !SetPose(offset, angle))
            Stop();
    }

    private bool SetPose(Vector3 offset, float angle)
    {
        currentOffset = offset;
        currentAngle = angle;
        return impactFeedback.SetAttackPose(offset, angle);
    }

    private void Stop()
    {
        playing = false;
        preparing = false;
        queuedLength = 0f;
        currentOffset = Vector3.zero;
        currentAngle = 0f;

        if (impactFeedback != null)
            impactFeedback.SetAttackPose(Vector3.zero, 0f);
    }

    // Inspector에서 컴포넌트를 붙이는 순간 한 번 실행된다
    private void Reset()
    {
        impactFeedback = GetComponent<UnitImpactFeedback>();
    }
}

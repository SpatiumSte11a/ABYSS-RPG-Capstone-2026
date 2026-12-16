using System.Collections.Generic;
using UnityEngine;

// 보스 기술 모션 (Golem2 돌진·강펀치). Visual의 SpriteRenderer에 프레임을 직접 그리고, 그동안 Animator를 끈다.
// 돌진: 예고 0→1 (실행까지 1 유지) / 질주 2→3→4 반복 + 발밑 TrailFX / 급정지 5→6 + BrakeFX
//       정면 벽 충돌 7→8 + WallFX·화면 흔들림, 허덕이는 동안 8 유지 / 끝 9 → Animator(대기) 복귀
//       그림은 화면 왼쪽으로 달리는 기준이라 오른쪽이면 Flip X, 위·아래면 FX만 진행 방향으로 돌린다.
// 강펀치: 예고 턴 본체·주먹 FX 0→1, 기 모으는 턴 2→3 (각각 다음 턴까지 유지), 실행 4→7 (5에서 충격파 0~5 시작)
//       착탄점 ◎ 표시는 예고부터 충격파까지. 본체는 화면 왼쪽 주먹 기준이라 ◎가 보스보다 오른쪽이면 Flip X.
//       원본 충격파·주먹 FX는 "보스가 아래를 보고 (보스 기준) 오른주먹" 구도다. 다른 방향은 그림을 통째로 90° 단위로 돌리고
//       (기둥 위쪽 끝이 주먹 쪽), 반대 주먹이면 충격파를 좌우 반전한다. 충격파 피벗은 ◎ 칸 중심. 주먹 FX는 프레임별 주먹 앵커를 축으로 돈다.
// 낙석: 예고 턴 발구르기 0 유지, 실행 1→2(내려찍기: 화면 흔들기, 약 70ms 뒤 공중 낙석 무리 2~3개)→3→4,
//       굵은 바위는 RockfallRule이 넘긴 착지 위치·시각에 맞춰 2~4칸 위에서 가속 낙하하고 착지 순간 사라진다(바닥 이펙트는 RockfallRule).
// FX는 월드에 따로 만들어 보스 Visual 배율을 물려받지 않는다(32 PPU 타일 크기 그대로). 주먹 FX만 본체와 같은 배율로 겹친다.
// EnemyController가 Begin…/End… 를 부른다. 판정에는 관여하지 않는다.
public class BossSkillMotion : MonoBehaviour
{
    [SerializeField] private EnemyController enemy;
    [SerializeField] private SpriteRenderer body;
    [SerializeField] private Animator animator;
    [SerializeField] private UnitFacing facing;

    [Header("돌진 그림")]
    [Tooltip("Golem2_Charge_48x48 0~9")]
    [SerializeField] private Sprite[] chargeFrames = new Sprite[0];
    [Tooltip("Golem2_Charge_TrailFX 0~2 (질주 중 발밑에서 반복)")]
    [SerializeField] private Sprite[] trailFrames = new Sprite[0];
    [Tooltip("Golem2_Charge_BrakeFX 0~2 (급정지 때 발밑에 한 번)")]
    [SerializeField] private Sprite[] brakeFrames = new Sprite[0];
    [Tooltip("Golem2_Charge_WallFX 0~3 (정면 벽 충돌 때 벽 경계에 한 번)")]
    [SerializeField] private Sprite[] wallFrames = new Sprite[0];

    [Header("강펀치 그림")]
    [Tooltip("Golem2_HeavyPunch_48x48 0~7")]
    [SerializeField] private Sprite[] punchFrames = new Sprite[0];
    [Tooltip("Golem2_HeavyPunch_HandFX_48x48 0~7 (본체 위에 겹침, 6~7은 투명)")]
    [SerializeField] private Sprite[] handFrames = new Sprite[0];
    [Tooltip("Golem2_HeavyPunch_ImpactFX_160x160 0~5 (피벗을 ◎ 칸 중심에)")]
    [SerializeField] private Sprite[] impactFrames = new Sprite[0];
    [Tooltip("착탄점 ◎ 표시 (예고 턴부터 충격파까지)")]
    [SerializeField] private Sprite targetMark;
    [Tooltip("본체 0~7 프레임의 주먹 끝 픽셀 (원본 그림 기준, 왼쪽 위 원점). 주먹 FX를 이 점을 축으로 돌린다")]
    [SerializeField] private Vector2[] fistAnchors =
    {
        new(13, 23), new(13, 24), new(11, 11), new(10, 12), new(9, 35), new(9, 36), new(9, 36), new(13, 23)
    };
    [Tooltip("충격파에서 피해를 주는 프레임 (가장 크게 터지는 순간)")]
    [SerializeField, Min(0)] private int impactHitFrame = 2;

    [Header("낙석 그림")]
    [Tooltip("Golem2_Rockfall_Stomp_48x48 0~4")]
    [SerializeField] private Sprite[] stompFrames = new Sprite[0];
    [Tooltip("Golem2_Rockfall_Shower_128x128 0~15 (0~7, 8~15가 서로 다른 무리)")]
    [SerializeField] private Sprite[] showerFrames = new Sprite[0];
    [Tooltip("Golem2_Rockfall_Chunks_32x48 0~3 (바위 모양 고르기용, 연속 재생 아님)")]
    [SerializeField] private Sprite[] chunkFrames = new Sprite[0];
    [Tooltip("내려찍은 뒤 공중 낙석이 시작될 때까지(초)")]
    [SerializeField, Min(0f)] private float showerDelay = 0.07f;
    [Tooltip("공중 낙석 무리끼리 시작 시간 차이(초, 최소~최대)")]
    [SerializeField] private Vector2 showerStagger = new Vector2(0.04f, 0.08f);
    [Tooltip("굵은 바위가 떨어지는 시간(초). 착지 시각에 끝나도록 시작한다")]
    [SerializeField, Min(0.05f)] private float chunkFallTime = 0.3f;
    [Tooltip("굵은 바위 시작 높이(칸, 최소~최대)")]
    [SerializeField] private Vector2 chunkHeight = new Vector2(2f, 4f);

    [Header("Golem1 등가시 발사 (불덩이 규칙)")]
    [Tooltip("Golem1_SpikeShot_48x48 0~7")]
    [SerializeField] private Sprite[] spikeFrames = new Sprite[0];
    [Tooltip("Golem1_SpikeShot_Projectile_32x32 0~3 (날며 순환, 기본 그림은 왼쪽을 향함)")]
    [SerializeField] private Sprite[] spikeProjectileFrames = new Sprite[0];
    [Tooltip("Golem1_SpikeShot_Impact_96x96 0~5 (3×3 중심)")]
    [SerializeField] private Sprite[] spikeImpactFrames = new Sprite[0];
    [Tooltip("가시가 출발하는 등 앵커 (본체 그림 픽셀, 왼쪽 위 원점). 좌우 반전이면 미러")]
    [SerializeField] private Vector2 spikeAnchor = new Vector2(22, 9);
    [Tooltip("가시가 나는 속도(유닛/초)")]
    [SerializeField, Min(0.5f)] private float spikeSpeed = 7f;
    [Tooltip("가시가 솟는 높이(유닛, 포물선 꼭대기)")]
    [SerializeField, Min(0f)] private float spikeArcHeight = 0.8f;

    [Header("Golem4 돌칼날 박기 (지면 가르기 규칙)")]
    [Tooltip("Golem4_GroundBlade_48x48 0~7")]
    [SerializeField] private Sprite[] bladeFrames = new Sprite[0];
    [Tooltip("Golem4_GroundBlade_Rise_32x48 0~23 (가로 0~5, 세로 6~11, 북동↔남서 12~17, 북서↔남동 18~23)")]
    [SerializeField] private Sprite[] bladeRiseFrames = new Sprite[0];
    [Tooltip("칸 칼날의 마지막 자국(5)을 남겨 두는 시간(초)")]
    [SerializeField, Min(0f)] private float bladeScarLinger = 0.4f;

    [Header("시간·위치")]
    [Tooltip("예고·급정지·벽 충돌·강펀치·복귀 한 프레임 시간(초)")]
    [SerializeField, Min(0.01f)] private float frameTime = 0.1f;
    [Tooltip("질주 한 프레임 시간(초)")]
    [SerializeField, Min(0.01f)] private float runFrameTime = 0.06f;
    [Tooltip("벽 충돌 섬광 높이 (발 기준, 어깨 높이)")]
    [SerializeField] private float wallFxHeight = 0.6f;
    [Tooltip("벽 충돌 화면 흔들기 거리 (CameraFollow.Shake). 0이면 흔들지 않는다")]
    [SerializeField, Min(0f)] private float wallShakeDistance = 0.12f;
    [SerializeField, Min(0f)] private float wallShakeDuration = 0.3f;

    private enum Phase
    {
        None, WindUp, Run, Brake, Wall, WallHold, Recover, PunchCharge, PunchHit, StompHold, Stomp,
        SpikeHold, SpikeFly, SpikeRegrow, BladeHold1, BladeStrike, BladeHold, BladeEnd
    }

    private static readonly int[] WindUpFrames = { 0, 1 };
    private static readonly int[] RunFrames = { 2, 3, 4 };
    private static readonly int[] BrakeFrames = { 5, 6 };
    private static readonly int[] WallFrames = { 7, 8 };
    private static readonly int[] HoldFrames = { 8 };
    private static readonly int[] RecoverFrames = { 9 };
    private static readonly int[] PunchCharge1Frames = { 0, 1 };
    private static readonly int[] PunchCharge2Frames = { 2, 3 };
    // 5(Hit)를 충격파 2번(가장 크게 터지는 순간)까지 유지해 주먹을 뻗은 자세에서 터지게 한다
    private static readonly int[] PunchHitFrames = { 4, 5, 5, 5, 6, 7 };
    private static readonly int[] StompHoldFrames = { 0 };
    private static readonly int[] StompFrames = { 1, 2, 3, 4 };
    private static readonly int[] SpikeHoldFrames = { 0, 1 };
    private static readonly int[] SpikeFlyFrames = { 2, 3 };
    private static readonly int[] SpikeRegrowFrames = { 4, 5, 6, 7 };
    private static readonly int[] BladeWindUpFrames = { 0, 1, 2 };
    private static readonly int[] BladeStrikeFrames = { 3, 4, 5 };
    private static readonly int[] BladeHoldFrames = { 5 };
    private static readonly int[] BladeEndFrames = { 6, 7 };

    private class Fx
    {
        public SpriteRenderer Renderer;
        public Sprite[] Frames;
        public int Index;
        public float Timer;
        public bool Loop;
        public float Wait;        // 이 시간이 지나야 보이고 재생된다
        public bool Falls;        // 굵은 바위: From → To로 가속 낙하하고 도착하면 사라진다
        public Vector3 From;
        public Vector3 To;
        public float FallTime;
        public float Fallen;
        public float ArcHeight;            // > 0이면 포물선으로 날고(등속), 프레임을 순환하며 진행 방향으로 돈다
        public System.Action OnArrive;     // 날아가 도착했을 때
        public float Linger;               // 한 번 재생 뒤 마지막 프레임을 남겨 두는 시간
    }

    private readonly List<Fx> effects = new List<Fx>();
    private Phase phase;
    private Sprite[] sheet;
    private int[] sequence;
    private int step;
    private float timer;
    private bool flip;
    private Vector3Int heading;
    private Vector3Int punchTarget;
    private SpriteRenderer hand;
    private Transform handPivot;
    private float punchAngle;
    private bool punchLeftFist;
    private SpriteRenderer mark;
    private float stompShakeDistance;
    private float stompShakeDuration;

    // 지금 그리는 본체 프레임 번호 (재생하지 않으면 -1). 테스트·디버그용
    public int CurrentFrame => phase == Phase.None ? -1 : sequence[step];
    public bool IsPlaying => phase != Phase.None;
    public int EffectCount => effects.Count;
    public bool IsMarkShown => mark != null && mark.enabled;
    public Sprite HandSprite => hand != null && hand.enabled ? hand.sprite : null;
    // 강펀치 그림 회전(도, 90° 단위)과 충격파 좌우 반전 (테스트·디버그용)
    public float PunchAngle => punchAngle;
    public bool PunchImpactFlip => punchLeftFist;
    public Vector3 HandPivotPosition => handPivot != null ? handPivot.position : Vector3.zero;

    private bool ChargeReady => body != null && chargeFrames != null && chargeFrames.Length >= 10;
    private bool PunchReady => body != null && punchFrames != null && punchFrames.Length >= 8;

    // ── 돌진 ──────────────────────────────────────────────

    public void BeginChargeWindUp(Vector3Int direction)
    {
        if (!ChargeReady) return;
        SetHeading(direction);
        Play(Phase.WindUp, chargeFrames, WindUpFrames);
    }

    public void BeginChargeRun(Vector3Int direction)
    {
        if (!ChargeReady) return;
        SetHeading(direction);
        Play(Phase.Run, chargeFrames, RunFrames);
        SpawnFx(trailFrames, transform.position, true, heading.x > 0, HeadingAngle, -1);
    }

    public void EndChargeRun(ChargeStopReason reason, Vector3Int direction)
    {
        if (!ChargeReady) return;
        SetHeading(direction);
        ClearLoopingFx();

        if (reason == ChargeStopReason.Wall)
        {
            Play(Phase.Wall, chargeFrames, WallFrames);
            Vector3 front = transform.position + (Vector3)direction * (CellSize * 0.5f) + Vector3.up * wallFxHeight;
            SpawnFx(wallFrames, front, false, heading.x > 0, HeadingAngle, 1);
            CameraFollow follow = FindAnyObjectByType<CameraFollow>();
            if (follow != null)
                follow.Shake(wallShakeDistance, wallShakeDuration);
        }
        else
        {
            Play(Phase.Brake, chargeFrames, BrakeFrames);
            SpawnFx(brakeFrames, transform.position, false, heading.x > 0, HeadingAngle, -1);
        }
    }

    // ── 강펀치 ────────────────────────────────────────────

    // stage 0: 예고 턴(0→1), 1: 기 모으는 턴(2→3). 다음 자기 턴까지 마지막 프레임을 유지한다
    public void BeginHeavyPunchCharge(int stage, Vector3Int target)
    {
        if (!PunchReady) return;
        SetPunchTarget(target);
        Play(Phase.PunchCharge, punchFrames, stage == 0 ? PunchCharge1Frames : PunchCharge2Frames);
        ShowMark(true);
    }

    // 실행: 4→7. 돌려주는 값 = 지금부터 충격파가 가장 크게 터지는 순간까지 시간(초). 그때 피해를 준다
    public float BeginHeavyPunchHit(Vector3Int target)
    {
        if (!PunchReady) return 0f;
        SetPunchTarget(target);
        Play(Phase.PunchHit, punchFrames, PunchHitFrames);
        ShowMark(true);
        return frameTime * (1 + impactHitFrame);
    }

    private void SetPunchTarget(Vector3Int target)
    {
        punchTarget = target;
        Vector3Int origin = enemy != null ? enemy.CurrentCell : Vector3Int.zero;
        flip = target.x > origin.x;

        // ◎ = 보스 + 정면 2칸 + 주먹 쪽 1칸 (HeavyPunchRule.Pattern). 거기서 정면과 주먹을 되찾는다
        Vector3Int delta = target - origin;
        Vector3Int facingDir = Mathf.Abs(delta.y) == 2 && Mathf.Abs(delta.x) == 1
            ? new Vector3Int(0, System.Math.Sign(delta.y), 0)
            : new Vector3Int(System.Math.Sign(delta.x), 0, 0);
        Vector3Int right = new Vector3Int(facingDir.y, -facingDir.x, 0);
        Vector3Int side = delta - facingDir * 2;
        punchLeftFist = side.x * right.x + side.y * right.y < 0;
        punchAngle = PunchAngleFor(facingDir);
    }

    // 원본(아래를 봄) 기준: 기둥 위쪽 끝이 주먹(보스) 쪽을 향하도록 돌린다. 반시계 +
    public static float PunchAngleFor(Vector3Int facingDir)
    {
        if (facingDir == Vector3Int.up) return 180f;
        if (facingDir == Vector3Int.right) return 90f;
        if (facingDir == Vector3Int.left) return -90f;
        return 0f;
    }

    // 실행 두 번째 프레임(5)에서 충격파를 ◎에 한 번 재생하고 ◎ 표시를 끈다
    private void OnPunchStep()
    {
        if (phase != Phase.PunchHit || step != 1)
            return;

        SpawnFx(impactFrames, CellCenter(punchTarget), false, punchLeftFist, punchAngle, 1);
        ShowMark(false);
    }

    private void ShowMark(bool show)
    {
        if (targetMark == null || body == null)
            return;

        if (mark == null)
        {
            var markObject = new GameObject("BossSkillMark");
            mark = markObject.AddComponent<SpriteRenderer>();
            mark.sprite = targetMark;
            mark.sortingLayerID = body.sortingLayerID;
            mark.sortingOrder = body.sortingOrder - 2;
        }

        mark.transform.position = CellCenter(punchTarget);
        mark.enabled = show;
    }

    // ── 낙석 ──────────────────────────────────────────────

    private bool StompReady => body != null && stompFrames != null && stompFrames.Length >= 5;

    public void BeginRockfallWindUp()
    {
        if (!StompReady) return;
        flip = facing != null && !facing.IsFacingRight;
        Play(Phase.StompHold, stompFrames, StompHoldFrames);
    }

    // 실행: 발구르기와 굵은 바위. 흔들기는 내려찍는 순간 여기서 한다 → true면 RockfallRule은 첫 착지에 흔들지 않는다
    public bool PlayRockfall(IReadOnlyList<Vector3> chunkPoints, IReadOnlyList<float> chunkDelays, float shakeDistance, float shakeDuration)
    {
        if (!StompReady) return false;
        flip = facing != null && !facing.IsFacingRight;
        stompShakeDistance = shakeDistance;
        stompShakeDuration = shakeDuration;
        Play(Phase.Stomp, stompFrames, StompFrames);

        if (chunkFrames != null && chunkFrames.Length > 0)
        {
            for (int i = 0; i < chunkPoints.Count; i++)
            {
                float fall = Mathf.Min(chunkFallTime, chunkDelays[i]);
                Vector3 from = chunkPoints[i] + Vector3.up * (CellSize * Random.Range(chunkHeight.x, chunkHeight.y));
                Fx chunk = SpawnFx(new[] { chunkFrames[Random.Range(0, chunkFrames.Length)] }, from, false, false, 0f, 2);
                chunk.Wait = chunkDelays[i] - fall;
                chunk.Falls = true;
                chunk.From = from;
                chunk.To = chunkPoints[i];
                chunk.FallTime = Mathf.Max(fall, 0.0001f);
                chunk.Renderer.enabled = chunk.Wait <= 0f;
            }
        }
        return true;
    }

    // 내려찍는 프레임(2): 화면 흔들기와 공중 낙석 무리 2~3개 (보이는 화면 위쪽, 시작을 조금씩 어긋나게)
    private void OnStompSlam()
    {
        if (phase != Phase.Stomp || step != 1)
            return;

        CameraFollow follow = FindAnyObjectByType<CameraFollow>();
        if (follow != null)
            follow.Shake(stompShakeDistance, stompShakeDuration);

        if (showerFrames == null || showerFrames.Length < 16)
            return;

        Camera view = enemy != null && enemy.Player != null ? enemy.Player.MovementCamera : null;
        int count = Random.Range(2, 4);
        float wait = showerDelay;
        for (int i = 0; i < count; i++)
        {
            float across = (i + 1f) / (count + 1f);
            Vector3 top = view != null
                ? view.ViewportToWorldPoint(new Vector3(across, 1f, -view.transform.position.z))
                : transform.position + new Vector3((across - 0.5f) * 8f, 5f, 0f);
            top.z = 0f;
            int set = Random.Range(0, 2) * 8;
            Sprite[] frames = new Sprite[8];
            System.Array.Copy(showerFrames, set, frames, 0, 8);
            Fx shower = SpawnFx(frames, top, false, false, 0f, 3);
            shower.Wait = wait;
            shower.Renderer.enabled = false;
            wait += Random.Range(showerStagger.x, showerStagger.y);
        }
    }

    // ── Golem1 등가시 발사 ─────────────────────────────────

    public bool SpikeReady => body != null && spikeFrames != null && spikeFrames.Length >= 8;
    public bool BladeReady => body != null && bladeFrames != null && bladeFrames.Length >= 8 &&
                              bladeRiseFrames != null && bladeRiseFrames.Length >= 24;
    private Vector3 spikeTarget;

    // 예고 턴: 0→1, 실행까지 1 유지
    public void BeginSpikeWindUp(Vector3Int targetCell)
    {
        if (!SpikeReady) return;
        FaceToward(targetCell);
        Play(Phase.SpikeHold, spikeFrames, SpikeHoldFrames);
    }

    // 실행: 2(발사)에서 가시가 등 앵커에서 출발해 솟았다가 target(예고 3×3 중심)에 떨어진다. 비행 중 3 유지.
    // 도착하면 96×96 착탄 0~5와 본체 4→5→6→7. 돌려주는 값 = 착지까지 시간(초). 피해는 그 뒤에 준다
    public float LaunchSpike(Vector3 target)
    {
        if (!SpikeReady) return 0f;
        target.z = 0f;
        spikeTarget = target;
        if (enemy != null && enemy.MovementGrid != null)
            FaceToward(enemy.MovementGrid.WorldToCell(target));
        Play(Phase.SpikeFly, spikeFrames, SpikeFlyFrames);

        Vector3 from = SheetPoint(spikeFrames[2], spikeAnchor);
        float flight = Mathf.Max(0.2f, Vector3.Distance(from, target) / spikeSpeed);
        Fx spike = SpawnFx(spikeProjectileFrames, from, false, false, 0f, 2);
        if (spike == null)
        {
            OnSpikeLanded();
            return 0f;
        }
        spike.Falls = true;
        spike.From = from;
        spike.To = target;
        spike.FallTime = flight;
        spike.ArcHeight = spikeArcHeight;
        spike.OnArrive = OnSpikeLanded;
        return flight;
    }

    private void OnSpikeLanded()
    {
        SpawnFx(spikeImpactFrames, spikeTarget, false, false, 0f, 2);
        if (phase == Phase.SpikeFly)
            Play(Phase.SpikeRegrow, spikeFrames, SpikeRegrowFrames);
    }

    // 본체 그림 안의 점(왼쪽 위 원점 픽셀) → 월드 위치. 좌우 반전이면 미러
    private Vector3 SheetPoint(Sprite sprite, Vector2 pixel)
    {
        float x = (pixel.x + 0.5f - sprite.pivot.x) / sprite.pixelsPerUnit;
        float y = (sprite.rect.height - pixel.y - 0.5f - sprite.pivot.y) / sprite.pixelsPerUnit;
        Vector3 world = body.transform.TransformPoint(new Vector3(flip ? -x : x, y, 0f));
        world.z = 0f;
        return world;
    }

    // 기술 그림은 화면 왼쪽 기준: 목표가 오른쪽이면 뒤집는다. 같은 열이면 보던 방향을 따른다
    private void FaceToward(Vector3Int targetCell)
    {
        int dx = enemy != null ? targetCell.x - enemy.CurrentCell.x : 0;
        flip = dx > 0 || (dx == 0 && facing != null && facing.IsFacingRight);
    }

    // ── Golem4 돌칼날 박기 ────────────────────────────────

    private bool bladeLast;
    private float bladeEndTimer;

    // 예고 턴: 0→1→2, 예고 동안 2 유지
    public void BeginBladeWindUp(Vector3Int direction)
    {
        if (!BladeReady) return;
        flip = direction.x > 0 || (direction.x == 0 && facing != null && facing.IsFacingRight);
        Play(Phase.BladeHold1, bladeFrames, BladeWindUpFrames);
    }

    // 진행축 → 칸 칼날 묶음 시작 번호 (가로 0, 세로 6, 북동↔남서 12, 북서↔남동 18)
    public static int BladeBundle(Vector3Int direction)
    {
        if (direction.x != 0 && direction.y == 0) return 0;
        if (direction.x == 0) return 6;
        return direction.x * direction.y > 0 ? 12 : 18;
    }

    // 진행 턴: 첫 턴이면 3→4(4에서 칸 칼날 시작)→5, 다음 턴은 5 유지하며 바로 칸 칼날. 마지막이면 칼날이 끝난 뒤 6→7.
    // 돌려주는 값 = 칸 칼날이 가장 높이 솟는 순간(묶음 2번)까지 시간(초). 피해 표시를 그때로 맞춘다
    public float PlayBladeCracks(IReadOnlyList<Vector3> points, Vector3Int direction, bool first, bool last)
    {
        if (!BladeReady) return 0f;
        flip = direction.x > 0 || (direction.x == 0 && facing != null && facing.IsFacingRight);
        float wait = first ? frameTime : 0f;
        if (first || phase != Phase.BladeHold)
            Play(first ? Phase.BladeStrike : Phase.BladeHold, bladeFrames, first ? BladeStrikeFrames : BladeHoldFrames);

        int bundle = BladeBundle(direction);
        var frames = new Sprite[6];
        System.Array.Copy(bladeRiseFrames, bundle, frames, 0, 6);
        foreach (Vector3 point in points)
        {
            Fx rise = SpawnFx(frames, point, false, false, 0f, 1);
            if (rise == null) continue;
            rise.Wait = wait;
            rise.Renderer.enabled = wait <= 0f;
            rise.Linger = bladeScarLinger;
        }

        bladeLast = last;
        bladeEndTimer = last ? wait + frameTime * 6f : 0f;
        return wait + frameTime * 2f;
    }

    // ── 재생 ──────────────────────────────────────────────

    private void Update()
    {
        Tick(Time.deltaTime);
    }

    // 다른 컴포넌트(UnitFacing 등)가 같은 프레임에 바꾼 그림·방향을 덮어쓴다
    private void LateUpdate()
    {
        if (phase != Phase.None)
            Show();
    }

    public void Tick(float deltaTime)
    {
        TickFx(deltaTime);
        if (phase == Phase.None)
            return;

        // 예고가 취소되면(전투 끝·숨은 턴·사망 등) 바로 대기로
        if ((phase == Phase.WindUp && PendingIsNot(EnemyWindUp.Charge)) ||
            (phase == Phase.PunchCharge && PendingIsNot(EnemyWindUp.HeavyPunch)) ||
            (phase == Phase.StompHold && PendingIsNot(EnemyWindUp.Rockfall)) ||
            (phase == Phase.SpikeHold && PendingIsNot(EnemyWindUp.Fireball)) ||
            (phase == Phase.BladeHold1 && PendingIsNot(EnemyWindUp.GroundRift)))
        {
            Stop();
            return;
        }

        // 칼날을 박고 버티는 중: 마지막 진행이면 칸 칼날이 끝난 뒤 뽑는다. 아니면 기술이 끝나면(사망·전투 끝) 대기로
        if (phase == Phase.BladeHold)
        {
            if (bladeLast)
            {
                bladeEndTimer -= deltaTime;
                if (bladeEndTimer <= 0.0001f)
                    Play(Phase.BladeEnd, bladeFrames, BladeEndFrames);
            }
            else if (PendingIsNot(EnemyWindUp.GroundRift))
                Stop();
            return;
        }

        if (phase == Phase.WallHold)
        {
            if (enemy == null || enemy.Memory.StaggerTurnsRemaining <= 0)
                Play(Phase.Recover, chargeFrames, RecoverFrames);
            return;
        }

        timer += deltaTime;
        float duration = phase == Phase.Run ? runFrameTime : frameTime;
        while (phase != Phase.None && phase != Phase.WallHold && timer >= duration)
        {
            timer -= duration;
            if (step + 1 < sequence.Length)
            {
                step++;
                OnPunchStep();
                OnStompSlam();
            }
            else if (phase == Phase.Run)
                step = 0;
            else if (phase != Phase.WindUp && phase != Phase.PunchCharge && phase != Phase.StompHold &&
                     phase != Phase.SpikeHold && phase != Phase.SpikeFly && phase != Phase.BladeHold1)
                FinishPhase();
        }

        if (phase != Phase.None)
            Show();
    }

    private bool PendingIsNot(EnemyWindUp kind) => enemy == null || enemy.Memory.PendingWindUp != kind;

    private void FinishPhase()
    {
        if (phase == Phase.Wall && enemy != null && enemy.Memory.StaggerTurnsRemaining > 0)
            Play(Phase.WallHold, chargeFrames, HoldFrames);
        else if (phase == Phase.Brake || phase == Phase.Wall)
            Play(Phase.Recover, chargeFrames, RecoverFrames);
        else if (phase == Phase.BladeStrike)
        {
            bladeEndTimer -= frameTime * BladeStrikeFrames.Length;
            Play(Phase.BladeHold, bladeFrames, BladeHoldFrames);
        }
        else
            Stop();
    }

    private void Play(Phase next, Sprite[] frames, int[] order)
    {
        phase = next;
        sheet = frames;
        sequence = order;
        step = 0;
        timer = 0f;
        if (animator != null)
            animator.enabled = false;
        Show();
    }

    private void Show()
    {
        body.sprite = sheet[sequence[step]];
        // 복귀(9 = 대기 자세)는 대기 그림과 같은 방향으로 그린다
        body.flipX = phase == Phase.Recover ? IdleFlip : flip;
        ShowHand();
    }

    // 주먹 FX는 강펀치 동안 본체와 같은 프레임 번호로 겹친다 (Visual 자식이라 배율도 같다).
    // 이 프레임의 주먹 앵커를 축으로 충격파와 같은 각도만큼 통째로 돈다 (아래를 볼 때는 0° = 원본 그대로)
    private void ShowHand()
    {
        bool punching = phase == Phase.PunchCharge || phase == Phase.PunchHit;
        if (!punching || handFrames == null || handFrames.Length < 8)
        {
            if (hand != null)
                hand.enabled = false;
            return;
        }

        if (hand == null)
        {
            handPivot = new GameObject("BossSkillHandPivot").transform;
            handPivot.SetParent(body.transform, false);
            hand = new GameObject("BossSkillHand").AddComponent<SpriteRenderer>();
            hand.transform.SetParent(handPivot, false);
            hand.sortingLayerID = body.sortingLayerID;
            hand.sortingOrder = body.sortingOrder + 1;
        }

        int frame = sequence[step];
        Sprite sprite = handFrames[frame];
        hand.enabled = true;
        hand.sprite = sprite;
        hand.flipX = flip;

        Vector3 anchor = AnchorOffset(sprite, frame);
        handPivot.localPosition = anchor;
        handPivot.localRotation = Quaternion.Euler(0f, 0f, punchAngle);
        hand.transform.localPosition = -anchor;
    }

    // 주먹 앵커(원본 픽셀, 왼쪽 위 원점) → 스프라이트 피벗 기준 로컬 위치. Flip X면 좌우를 뒤집는다
    private Vector3 AnchorOffset(Sprite sprite, int frame)
    {
        if (fistAnchors == null || frame >= fistAnchors.Length || sprite == null)
            return Vector3.zero;

        Vector2 pixel = fistAnchors[frame];
        float x = (pixel.x + 0.5f - sprite.pivot.x) / sprite.pixelsPerUnit;
        float y = (sprite.rect.height - pixel.y - 0.5f - sprite.pivot.y) / sprite.pixelsPerUnit;
        return new Vector3(flip ? -x : x, y, 0f);
    }

    private bool IdleFlip => facing != null ? !facing.IsFacingRight : body.flipX;

    // 돌진 그림은 왼쪽이 기본: 오른쪽 성분이 있으면 뒤집는다. 순수 위·아래는 보던 방향을 따른다(UnitFacing과 같은 규칙).
    // FX 방향(heading)은 90° 단위로 가장 가까운 쪽 (비스듬한 조준 선도 받는다)
    private void SetHeading(Vector3Int direction)
    {
        heading = Mathf.Abs(direction.x) >= Mathf.Abs(direction.y)
            ? new Vector3Int(System.Math.Sign(direction.x), 0, 0)
            : new Vector3Int(0, System.Math.Sign(direction.y), 0);
        if (direction.x < 0) flip = false;
        else if (direction.x > 0) flip = true;
        else flip = facing != null && facing.IsFacingRight;
    }

    // FX 그림도 왼쪽 진행이 기본. 위·아래 진행은 그 방향으로 돌린다
    private float HeadingAngle => heading.x == 0 && heading.y != 0 ? (heading.y > 0 ? -90f : 90f) : 0f;

    // 재생을 멈추고 Animator(대기)에 그림을 돌려준다
    public void Stop()
    {
        phase = Phase.None;
        ClearLoopingFx();
        if (hand != null)
            hand.enabled = false;
        if (mark != null)
            mark.enabled = false;
        if (body != null)
            body.flipX = IdleFlip;
        if (animator != null)
            animator.enabled = true;
    }

    private float CellSize => enemy != null && enemy.MovementGrid != null ? enemy.MovementGrid.cellSize.x : 1f;

    private Vector3 CellCenter(Vector3Int cell) =>
        enemy != null && enemy.MovementGrid != null
            ? enemy.MovementGrid.GetCellCenterWorld(cell)
            : new Vector3(cell.x + 0.5f, cell.y + 0.5f, 0f);

    // ── FX ────────────────────────────────────────────────

    private Fx SpawnFx(Sprite[] frames, Vector3 position, bool loop, bool flipX, float angle, int orderOffset)
    {
        if (frames == null || frames.Length == 0)
            return null;

        var fxObject = new GameObject("BossSkillFx");
        fxObject.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, 0f, angle));
        SpriteRenderer renderer = fxObject.AddComponent<SpriteRenderer>();
        renderer.sprite = frames[0];
        renderer.flipX = flipX;
        renderer.sortingLayerID = body.sortingLayerID;
        renderer.sortingOrder = body.sortingOrder + orderOffset;
        var fx = new Fx { Renderer = renderer, Frames = frames, Loop = loop };
        effects.Add(fx);
        return fx;
    }

    private void TickFx(float deltaTime)
    {
        for (int i = effects.Count - 1; i >= 0; i--)
        {
            Fx fx = effects[i];
            if (fx.Renderer == null)
            {
                effects.RemoveAt(i);
                continue;
            }

            float dt = deltaTime;
            if (fx.Wait > 0f)
            {
                fx.Wait -= dt;
                if (fx.Wait > 0f)
                    continue;
                dt = -fx.Wait;
                fx.Wait = 0f;
                fx.Renderer.enabled = true;
            }

            if (fx.Falls)
            {
                fx.Fallen += dt;
                float t = Mathf.Clamp01(fx.Fallen / fx.FallTime);
                if (fx.ArcHeight > 0f)
                {
                    // 등가시: 등속 포물선, 프레임 순환, 진행 방향으로 축 정렬 (그림은 왼쪽 기준)
                    Vector3 position = Vector3.Lerp(fx.From, fx.To, t) + Vector3.up * (fx.ArcHeight * 4f * t * (1f - t));
                    Vector3 velocity = (fx.To - fx.From) + Vector3.up * (fx.ArcHeight * 4f * (1f - 2f * t));
                    fx.Renderer.transform.SetPositionAndRotation(position,
                        Quaternion.Euler(0f, 0f, Mathf.Atan2(velocity.y, velocity.x) * Mathf.Rad2Deg - 180f));
                    fx.Index = Mathf.FloorToInt(fx.Fallen / (frameTime * 0.5f)) % fx.Frames.Length;
                    fx.Renderer.sprite = fx.Frames[fx.Index];
                }
                else
                {
                    fx.Renderer.transform.position = Vector3.LerpUnclamped(fx.From, fx.To, t * t);   // 끝으로 갈수록 빨라진다
                }
                if (t >= 1f)
                {
                    System.Action arrive = fx.OnArrive;
                    DestroyFx(i);
                    arrive?.Invoke();
                }
                continue;
            }

            if (fx.Loop)
                fx.Renderer.transform.position = transform.position;

            fx.Timer += dt;
            float duration = fx.Loop ? runFrameTime : frameTime;
            while (fx.Timer >= duration && fx.Renderer != null)
            {
                fx.Timer -= duration;
                fx.Index++;
                if (fx.Index >= fx.Frames.Length)
                {
                    if (!fx.Loop)
                    {
                        // 마지막 프레임(자국)을 Linger만큼 남겼다가 지운다
                        fx.Index = fx.Frames.Length - 1;
                        fx.Linger -= duration;
                        if (fx.Linger >= 0f)
                            continue;
                        DestroyFx(i);
                        break;
                    }
                    fx.Index = 0;
                }
                fx.Renderer.sprite = fx.Frames[fx.Index];
            }
        }
    }

    private void ClearLoopingFx()
    {
        for (int i = effects.Count - 1; i >= 0; i--)
        {
            if (effects[i].Loop)
                DestroyFx(i);
        }
    }

    private void DestroyFx(int index)
    {
        SpriteRenderer renderer = effects[index].Renderer;
        effects.RemoveAt(index);
        if (renderer != null)
            DestroyObject(renderer.gameObject);
    }

    private static void DestroyObject(GameObject target)
    {
        if (Application.isPlaying)
            Destroy(target);
        else
            DestroyImmediate(target);
    }

    private void OnDestroy()
    {
        for (int i = effects.Count - 1; i >= 0; i--)
            DestroyFx(i);
        if (mark != null)
            DestroyObject(mark.gameObject);
    }
}

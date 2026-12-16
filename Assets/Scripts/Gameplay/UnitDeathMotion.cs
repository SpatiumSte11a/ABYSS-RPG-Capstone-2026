using System;
using UnityEngine;

// 유닛이 쓰러지는 연출: 맞은 반대쪽으로 약 한 칸 밀려나며 → 시트의 프레임이 재생되고 → 마지막 프레임이 시체로 남는다. 그림만 움직이는 연출이다.
//  - UnitStats.Died를 듣기만 한다. 죽음 처리(경험치, 퀘스트, 유닛 삭제, 게임 오버)는 기다리게 하지 않고 순서도 바꾸지 않는다.
//  - 유닛 본체는 Died 직후 사라질 수 있으므로, 그림만 가진 별도 오브젝트(UnitDeathGhost)가 재생하고 바닥에 남는다.
//  - 방향: 피해를 적용하면 Died가 먼저 일어나고, 같은 호출 안에서 공격 코드가 ReportKillingBlow를 부른다. 고스트는 그다음 갱신부터 움직이므로 늦지 않는다.
//    화상·잔불처럼 때린 쪽이 없으면 아무도 부르지 않아서 제자리에서 쓰러진다.
//  - 이 컴포넌트를 끄거나 빼면 연출과 시체 없이 예전처럼 바로 사라진다.
public class UnitDeathMotion : MonoBehaviour
{
    [Serializable]
    public struct Settings
    {
        [Tooltip("튕겨 나가는 거리(칸). 칸 크기는 Grid에서 읽는다")]
        [Min(0f)] public float distanceTiles;

        [Tooltip("튕겨 나가는 시간(초)")]
        [Min(0.01f)] public float travelTime;

        [Tooltip("튕겨 나갈 때 떠오르는 높이 (월드 단위, 1픽셀 = 0.03125)")]
        [Min(0f)] public float hopHeight;

        [Tooltip("연출이 끝난 시체의 Sorting Layer 이름. 바닥 위, 벽과 살아 있는 유닛 아래에 그려지도록 Ground를 쓴다")]
        public string corpseSortingLayer;

        [Tooltip("시체의 Order in Layer. 바닥(Ground 0)보다 위면 된다")]
        public int corpseSortingOrder;
    }

    [Tooltip("죽음을 알려줄 UnitStats. 컴포넌트를 붙이면 같은 오브젝트의 UnitStats가 자동으로 들어간다")]
    [SerializeField] private UnitStats stats;

    [Tooltip("복사할 유닛 그림. 컴포넌트를 붙이면 자식 'Visual'의 SpriteRenderer가 자동으로 들어간다")]
    [SerializeField] private SpriteRenderer sprite;

    [Tooltip("본체가 남는 유닛(플레이어)에서 그림과 함께 숨길 그림자. 비워도 된다")]
    [SerializeField] private UnitShadow shadow;

    [Tooltip("적: 이 유닛의 사망 프레임 (Data/UnitDeaths). 플레이어는 비워 두고 아래 Appearance를 연결한다")]
    [SerializeField] private UnitDeathSequence sequence;

    [Tooltip("플레이어: 출신 외형과 주무기에 맞는 사망 프레임을 물어볼 PlayerAppearance. 적은 비워 둔다")]
    [SerializeField] private PlayerAppearance appearance;

    [SerializeField] private Settings motion = new Settings
    {
        distanceTiles = 1f,
        travelTime = 0.3f,
        hopHeight = 0.1875f,
        corpseSortingLayer = "Ground",
        corpseSortingOrder = 10
    };

    private static bool warnedMissingSequence;

    private Color baseColor;     // 번쩍임(UnitHitFlash) 도중에 죽어도 붉은색이 복사되지 않도록 원래 색을 기억한다
    private UnitDeathGhost ghost;
    private bool hideBody;

    // 쓰러지는 연출이 끝날 때까지 남은 시간(초). 시체가 남아 있어도 연출이 끝나면 0. GameOverScreen이 창을 띄우기 전에 읽는다
    public float TimeLeft => ghost != null ? ghost.TimeLeft : 0f;

    // 공격 코드가 피해를 적용한 직후 부른다. 이번 공격으로 쓰러지지 않았으면 고스트가 없어서 아무 일도 없다
    public static void ReportKillingBlow(Component attacker, Component defender)
    {
        if (attacker != null && defender != null && defender.TryGetComponent(out UnitDeathMotion death) && death.ghost != null)
            death.ghost.SetKick(defender.transform.position - attacker.transform.position);
    }

    private void Awake()
    {
        if (sprite != null)
            baseColor = sprite.color;
    }

    private void OnEnable()
    {
        if (stats != null)
            stats.Died += HandleDied;
    }

    private void OnDisable()
    {
        if (stats != null)
            stats.Died -= HandleDied;
    }

    // 플레이어는 본체가 남으므로 그림을 숨겨 두 몸이 보이지 않게 한다.
    // Died에서 바로 숨기면 뒤이어 오는 막타의 명중 효과(UnitImpactFeedback)가 안 뜨므로 이 프레임의 마지막에 숨긴다
    private void LateUpdate()
    {
        if (!hideBody)
            return;

        hideBody = false;
        sprite.enabled = false;

        if (shadow != null)
            shadow.enabled = false;
    }

    private void HandleDied()
    {
        if (sprite == null || sprite.sprite == null)
            return;

        EnemyController enemy = GetComponent<EnemyController>();

        // 안개 속에서 죽은 적도 시체는 남긴다(보일 때까지 고스트가 숨긴다). 그래서 적은 그림이 꺼져 있어도 진행한다
        if (!sprite.gameObject.activeInHierarchy || (enemy == null && !sprite.enabled))
            return;

        FogOfWar fog = enemy != null ? FindAnyObjectByType<FogOfWar>() : null;

        // 칸 크기와 벽·바닥은 플레이어 이동과 같은 맵을 쓴다
        PlayerController player = enemy != null ? FindAnyObjectByType<PlayerController>() : GetComponent<PlayerController>();

        ghost = UnitDeathGhost.Spawn(sprite, transform, baseColor, motion, CurrentSequence(), player, fog);
        hideBody = true;
    }

    private UnitDeathSequence CurrentSequence()
    {
        UnitDeathSequence current = appearance != null ? appearance.CurrentDeathSequence : sequence;

        if ((current == null || current.FrameCount == 0) && !warnedMissingSequence)
        {
            warnedMissingSequence = true;
            Debug.LogWarning($"{name}: 사망 프레임이 연결되지 않아 지금 그림을 그대로 시체로 남깁니다.", this);
        }

        return current;
    }

    // Inspector에서 컴포넌트를 붙이는 순간 한 번 실행된다
    private void Reset()
    {
        stats = GetComponent<UnitStats>();
        sprite = GetComponentInChildren<SpriteRenderer>();
        shadow = GetComponent<UnitShadow>();
        appearance = GetComponent<PlayerAppearance>();
    }
}

using UnityEngine;

// 지옥불 파동 (4층 보스방 드래곤 보스). InfernoRule이 읽는다.
// 보스 둘레의 가장 큰 사각형을 미리 붉게 예고한 뒤, 보스 칸부터 1x1 → 3x3 → 5x5 → 7x7 → 11x11 순서로
// 한 턴에 한 겹씩 불길이 번져 나간다. 불길이 번질 때 그 테두리에 서 있으면 최대 체력의 큰 비율을 잃는다.
// 예고를 보고 바깥으로 계속 물러나면 피할 수 있다.
public class InfernoSettings : MonoBehaviour
{
    [Tooltip("조건이 맞을 때 쓸 확률 (보스 분노면 배율)")]
    [SerializeField, Range(0f, 1f)] private float chance = 0.45f;

    [Tooltip("플레이어가 이 거리(칸) 안에 있을 때만 쓴다")]
    [SerializeField, Min(1)] private int triggerDistance = 4;

    [Tooltip("차례로 번지는 불길 사각형의 한 변 길이 (홀수여야 보스가 가운데에 온다)")]
    [SerializeField] private int[] sizes = { 1, 3, 5, 7, 11 };

    [Tooltip("불길에 맞으면 잃는 체력 (플레이어 최대 체력의 %). 50이면 보호 효과 적용 전 최대 체력의 절반")]
    [SerializeField, Range(1f, 100f)] private float damagePercentOfMaxHealth = 50f;

    [Tooltip("끝난 뒤 다시 쓰기까지의 턴 수")]
    [SerializeField, Min(0)] private int cooldownTurns = 10;

    [Tooltip("시작할 때 보스 위치 이펙트")]
    [SerializeField] private GameObject castEffect;

    [Tooltip("번지는 칸마다 터지는 불꽃 이펙트 (SkillEffectView)")]
    [SerializeField] private GameObject flameEffect;

    public float Chance => chance;
    public int TriggerDistance => triggerDistance;
    public int[] Sizes => sizes;
    public float DamagePercentOfMaxHealth => damagePercentOfMaxHealth;
    public int CooldownTurns => cooldownTurns;
    public GameObject CastEffect => castEffect;
    public GameObject FlameEffect => flameEffect;
}

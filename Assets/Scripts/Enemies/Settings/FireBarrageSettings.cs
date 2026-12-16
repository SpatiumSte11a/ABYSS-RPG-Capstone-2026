using UnityEngine;

// 화염 폭격 (4층 보스방 드래곤 보스). FireBarrageRule이 읽는다.
// 플레이어 주변의 넓은 사각형(반지름 radius)을 붉게 예고하고, 다음 턴에 그곳에 불덩이를 떨어뜨린다.
// 떨어질 때마다 그 순간 플레이어가 서 있는 곳을 중심으로 다시 예고해서, volleys번 동안 도망가는 길을 계속 쫓아간다.
public class FireBarrageSettings : MonoBehaviour
{
    [Tooltip("조건이 맞을 때 폭격을 시작할 확률 (보스 분노면 배율)")]
    [SerializeField, Range(0f, 1f)] private float chance = 0.55f;

    [Tooltip("플레이어와의 최대 거리 (칸). 시야도 필요하다")]
    [SerializeField, Min(1)] private int maxRange = 8;

    [Tooltip("연속으로 떨어지는 횟수")]
    [SerializeField, Min(1)] private int volleys = 5;

    [Tooltip("예고 범위의 반지름 (2 = 플레이어 중심 5x5)")]
    [SerializeField, Range(0, 4)] private int radius = 2;

    [Tooltip("한 번 맞을 때 공격력 배율")]
    [SerializeField, Range(0.1f, 3f)] private float damageScale = 1.2f;

    [Tooltip("폭격이 끝난 뒤 다시 시작하기까지의 턴 수")]
    [SerializeField, Min(0)] private int cooldownTurns = 6;

    [Tooltip("한 번 떨어질 때 범위 안에 터뜨릴 불꽃 이펙트 수 (중심 포함)")]
    [SerializeField, Min(1)] private int impactsPerVolley = 7;

    [Tooltip("시작할 때 시전자 위치 이펙트")]
    [SerializeField] private GameObject castEffect;

    [Tooltip("드래곤에서 범위 중심으로 날아가는 불덩이 (FireballMissileView)")]
    [SerializeField] private GameObject missileEffect;

    [Tooltip("범위 안 여러 칸에 터지는 불꽃")]
    [SerializeField] private GameObject impactEffect;

    public float Chance => chance;
    public int MaxRange => maxRange;
    public int Volleys => volleys;
    public int Radius => radius;
    public float DamageScale => damageScale;
    public int CooldownTurns => cooldownTurns;
    public int ImpactsPerVolley => impactsPerVolley;
    public GameObject CastEffect => castEffect;
    public GameObject MissileEffect => missileEffect;
    public GameObject ImpactEffect => impactEffect;
}

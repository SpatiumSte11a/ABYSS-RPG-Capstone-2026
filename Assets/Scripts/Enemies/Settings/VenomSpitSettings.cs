using UnityEngine;

// 독침 뱉기 (4층 리자드). VenomSpitRule이 읽는다.
// 플레이어가 일직선(상하좌우·대각)에 있으면 그 줄을 벽까지 붉게 예고하고, 다음 턴에 독침을 뱉는다.
// 줄 밖으로 비켜서면 피한다. 맞으면 피해 + 중독(EnemyPoisonTracker).
public class VenomSpitSettings : MonoBehaviour
{
    [Tooltip("조건이 맞을 때 예고할 확률")]
    [SerializeField, Range(0f, 1f)] private float chance = 0.4f;

    [Tooltip("플레이어와의 최소 거리 (칸)")]
    [SerializeField, Min(1)] private int minRange = 2;

    [Tooltip("독침이 날아가는 최대 거리 (칸)")]
    [SerializeField, Min(2)] private int maxRange = 5;

    [Tooltip("맞았을 때 공격력 배율")]
    [SerializeField, Range(0.1f, 3f)] private float damageScale = 0.8f;

    [Tooltip("중독 동안 플레이어 턴마다 받는 피해")]
    [SerializeField, Min(1)] private int poisonDamagePerTurn = 3;

    [Tooltip("중독이 이어지는 플레이어 턴 수")]
    [SerializeField, Min(1)] private int poisonTurns = 3;

    [Tooltip("예고한 턴부터 세는 쿨타임")]
    [SerializeField, Min(0)] private int cooldownTurns = 4;

    [Tooltip("날아가는 독침 이펙트 (선택)")]
    [SerializeField] private GameObject missileEffect;

    [Tooltip("독침이 떨어진 곳 이펙트 (선택)")]
    [SerializeField] private GameObject impactEffect;

    public float Chance => chance;
    public int MinRange => minRange;
    public int MaxRange => maxRange;
    public float DamageScale => damageScale;
    public int PoisonDamagePerTurn => poisonDamagePerTurn;
    public int PoisonTurns => poisonTurns;
    public int CooldownTurns => cooldownTurns;
    public GameObject MissileEffect => missileEffect;
    public GameObject ImpactEffect => impactEffect;
}

using UnityEngine;

// 날개 강하 (4층 드래곤). WingDiveRule이 읽는다.
// 플레이어가 떨어져 있으면 플레이어 칸과 상하좌우 칸(+자)을 붉게 예고하고, 다음 턴에 날아올라 그곳에 내리꽂는다.
// 대각선으로 한 칸 비키면 피한다. 드래곤은 맞든 안 맞든 그 자리로 내려앉는다.
public class WingDiveSettings : MonoBehaviour
{
    [Tooltip("조건이 맞을 때 예고할 확률")]
    [SerializeField, Range(0f, 1f)] private float chance = 0.4f;

    [Tooltip("플레이어와의 최소 거리 (칸)")]
    [SerializeField, Min(2)] private int minRange = 3;

    [Tooltip("플레이어와의 최대 거리 (칸). 시야도 필요하다")]
    [SerializeField, Min(2)] private int maxRange = 6;

    [Tooltip("맞았을 때 공격력 배율")]
    [SerializeField, Range(0.1f, 3f)] private float damageScale = 1.5f;

    [Tooltip("예고한 턴부터 세는 쿨타임")]
    [SerializeField, Min(0)] private int cooldownTurns = 5;

    [Tooltip("날아오를 때와 내려앉을 때 재생할 이펙트 (선택)")]
    [SerializeField] private GameObject landEffect;

    public float Chance => chance;
    public int MinRange => minRange;
    public int MaxRange => maxRange;
    public float DamageScale => damageScale;
    public int CooldownTurns => cooldownTurns;
    public GameObject LandEffect => landEffect;
}

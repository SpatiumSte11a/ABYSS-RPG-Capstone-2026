using UnityEngine;

// 꼬리 휩쓸기 (4층 리자드). TailSweepRule이 읽는다.
// 플레이어가 붙어 있으면 자기 주변 8칸을 붉게 예고하고, 다음 턴에 꼬리로 휩쓴다. 한 칸 물러나면 피할 수 있다.
public class TailSweepSettings : MonoBehaviour
{
    [Tooltip("조건이 맞을 때 예고할 확률")]
    [SerializeField, Range(0f, 1f)] private float chance = 0.45f;

    [Tooltip("휩쓰는 반지름 (1이면 자기 주변 8칸)")]
    [SerializeField, Range(1, 2)] private int radius = 1;

    [Tooltip("맞았을 때 공격력 배율")]
    [SerializeField, Range(0.1f, 3f)] private float damageScale = 1.4f;

    [Tooltip("예고한 턴부터 세는 쿨타임")]
    [SerializeField, Min(0)] private int cooldownTurns = 3;

    [Tooltip("휩쓸 때 예고 칸마다 재생할 이펙트 (선택)")]
    [SerializeField] private GameObject sweepEffect;

    public float Chance => chance;
    public int Radius => radius;
    public float DamageScale => damageScale;
    public int CooldownTurns => cooldownTurns;
    public GameObject SweepEffect => sweepEffect;
}

using UnityEngine;

// 화염 숨결 (4층 드래곤). FlameBreathRule이 읽는다.
// 플레이어가 가까우면 플레이어 쪽(상하좌우 중 가까운 방향)으로 부채꼴을 붉게 예고하고, 다음 턴에 불을 뿜는다.
// 부채꼴: 바로 앞 1칸, 그 다음부터 좌우로 1칸씩 넓어진다. 옆으로 빠지거나 뒤로 돌아가면 피한다.
public class FlameBreathSettings : MonoBehaviour
{
    [Tooltip("조건이 맞을 때 예고할 확률")]
    [SerializeField, Range(0f, 1f)] private float chance = 0.45f;

    [Tooltip("불이 닿는 길이 (칸)")]
    [SerializeField, Range(2, 5)] private int length = 3;

    [Tooltip("맞았을 때 공격력 배율")]
    [SerializeField, Range(0.1f, 3f)] private float damageScale = 1.4f;

    [Tooltip("예고한 턴부터 세는 쿨타임")]
    [SerializeField, Min(0)] private int cooldownTurns = 4;

    [Tooltip("불을 뿜을 때 예고 칸마다 재생할 이펙트 (선택)")]
    [SerializeField] private GameObject flameEffect;

    public float Chance => chance;
    public int Length => length;
    public float DamageScale => damageScale;
    public int CooldownTurns => cooldownTurns;
    public GameObject FlameEffect => flameEffect;
}

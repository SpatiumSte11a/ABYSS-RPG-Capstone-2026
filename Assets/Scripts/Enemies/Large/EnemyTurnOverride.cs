using System.Collections;
using UnityEngine;

// 규칙(EnemyRuleSet) 대신 자기 방식으로 턴을 진행하는 특수 적 (예: 2x2 슬라임 군주).
// 적 프리팹에 이것을 상속한 컴포넌트를 붙이면 EnemyController.TakeTurn/TakeHiddenTurn이
// 감지 갱신(EnemyPerception.BeginTurn) 뒤에 이쪽으로 턴을 넘긴다. 없으면 기존 동작 그대로다.
[RequireComponent(typeof(EnemyController))]
public abstract class EnemyTurnOverride : MonoBehaviour
{
    // 플레이어에게 보이는 턴 (애니메이션 포함)
    public abstract IEnumerator TakeTurn();

    // 보이지 않는 턴 (애니메이션 없이 즉시)
    public abstract void TakeHiddenTurn();
}

using UnityEngine;

// 보스의 기절·속박·빙결만 막는다. 화상·독·능력치 감소·표식 등은 적용한다.
public static class StatusImmunity
{
    public static bool BlocksControl(Component unit) =>
        unit != null && unit.TryGetComponent(out EnemyController enemy) && enemy.IsBoss;
}

// 보스가 큰 연속 스킬을 쓰는 동안 무적 (4층 드래곤 보스의 화염 폭격·지옥불 파동).
// UnitStats.ApplyDamage가 부른다. 무적이면 0을 돌려주고, UnitStats가 BLOCK만 띄운다.
public static class BossChannelGuard
{
    public static int Reduce(UnitStats unit, int damage)
    {
        if (damage <= 0 || unit == null || !unit.TryGetComponent(out EnemyController enemy) || enemy.Memory == null)
            return damage;
        return IsChanneling(enemy.Memory) ? 0 : damage;
    }

    // 무적인 스킬을 쓰는 중인가 (예고부터 마지막 겹/폭격이 끝날 때까지). HUD 상태 아이콘도 이걸 읽는다
    public static bool IsChanneling(EnemyMemory memory)
    {
        return memory != null &&
               (memory.PendingWindUp == EnemyWindUp.FireBarrage || memory.PendingWindUp == EnemyWindUp.Inferno);
    }
}

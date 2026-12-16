using UnityEngine;

// 화염 숨결 (전투 후보, FlameBreathSettings가 있는 적만, 예고형, 4층 드래곤):
//   플레이어 쪽(상하좌우 중 가까운 축)으로 부채꼴을 만들었을 때 플레이어가 그 안이면 예고 후보를 넣는다.
//   부채꼴: 바로 앞 1칸, 2칸째부터 좌우로 1칸씩 넓어진다 (length 3이면 1 + 3 + 5칸). 벽 뒤로는 번지지 않는다.
//   다음 턴에 플레이어가 그 안이면 피해, 아니면 헛친다. 맞든 빗나가든 칸마다 불꽃이 터진다.
public class FlameBreathRule : ICombatOption
{
    public bool TryDecide(in EnemyContext context, out EnemyAction action)
    {
        return CombatChoiceRule.DecideSingle(this, context, out action);
    }

    public void AddCandidates(in EnemyContext context, CombatCandidates candidates)
    {
        if (!context.IsHostile || !context.Enemy.TryGetSettings(out FlameBreathSettings settings))
            return;

        EnemyMemory memory = context.Memory;

        if (memory.PendingWindUp == EnemyWindUp.FlameBreath)
        {
            if (EnemyTelegraph.Contains(memory, context.PlayerCell))
                candidates.AddSpecial(this, EnemyAction.SpellHit(settings.DamageScale, AbyssEnemyAbility.FlameBreath), 1f, "FlameBreath");
            else
                candidates.AddSpecial(this, EnemyAction.Wait(), 1f, "Whiff");
            return;
        }

        if (!context.IsVisible || memory.PendingWindUp != EnemyWindUp.None ||
            memory.FlameBreathCooldownRemaining > 0 || context.DistanceToPlayer > settings.Length ||
            !ReachableCone(context.Enemy, context.PlayerCell, settings.Length))
            return;

        candidates.AddSpecial(this, EnemyAction.WindUp(context.PlayerCell), BossRage.Apply(settings.Chance, context.Enemy), "FlameBreathWindUp");
    }

    public void OnChosen(in EnemyContext context, in CombatCandidate chosen)
    {
        if (!context.Enemy.TryGetSettings(out FlameBreathSettings settings))
            return;

        EnemyController enemy = context.Enemy;
        EnemyMemory memory = context.Memory;

        if (chosen.Action.Type == EnemyActionType.WindUp)
        {
            EnemyTelegraph.Begin(memory, EnemyWindUp.FlameBreath);
            Vector3Int forward = Forward(context.Cell, chosen.Action.TargetCell);
            Vector3Int side = new Vector3Int(forward.y, forward.x, 0);
            for (int step = 1; step <= settings.Length; step++)
            {
                Vector3Int center = context.Cell + forward * step;
                if (!DungeonCellRules.IsWalkable(center, enemy.Floor, enemy.Walls))
                    break; // 벽에 막히면 그 뒤로는 번지지 않는다
                int width = step - 1;
                for (int s = -width; s <= width; s++)
                    {
                    Vector3Int tile = center + side * s;
                    if (GridVision.HasLineOfSight(context.Cell, tile, enemy.Walls)) EnemyTelegraph.AddIfWalkable(enemy, tile);
                }
            }
            GameSfx.PlayFrom(SfxId.Telegraph, enemy);
            memory.FlameBreathCooldownRemaining = settings.CooldownTurns + 1;
            return;
        }

        if (enemy.MovementGrid != null)
            foreach (Vector3Int cell in memory.TelegraphCells)
            {
                Vector3 point = enemy.MovementGrid.GetCellCenterWorld(cell);
                EnemyController.SpawnEffect(settings.FlameEffect, point, point, Color.white);
            }
        GameSfx.PlayFrom(SfxId.TrapFire, enemy);
        EnemyTelegraph.Clear(memory);
    }

    // 상하좌우 중 플레이어 쪽으로 더 많이 떨어진 축 (같으면 x축)
    private static Vector3Int Forward(Vector3Int from, Vector3Int to)
    {
        Vector3Int delta = to - from;
        return Mathf.Abs(delta.x) >= Mathf.Abs(delta.y)
            ? new Vector3Int(System.Math.Sign(delta.x), 0, 0)
            : new Vector3Int(0, System.Math.Sign(delta.y), 0);
    }

    // 부채꼴 안인지: 앞으로 1~length칸, 옆으로는 (앞 칸 수 - 1)칸 이내
    // Check the same reachable cone used to create the telegraph before selecting the attack.
    private static bool ReachableCone(EnemyController enemy, Vector3Int target, int length)
    {
        Vector3Int from = enemy.CurrentCell;
        if (!InCone(from, target, length) || !DungeonCellRules.IsWalkable(target, enemy.Floor, enemy.Walls) || !GridVision.HasLineOfSight(from, target, enemy.Walls)) return false;
        Vector3Int direction = Forward(from, target);
        Vector3Int delta = target - from;
        int ahead = delta.x * direction.x + delta.y * direction.y;
        for (int i = 1; i <= ahead; i++)
            if (!DungeonCellRules.IsWalkable(from + direction * i, enemy.Floor, enemy.Walls)) return false;
        return true;
    }
    private static bool InCone(Vector3Int from, Vector3Int to, int length)
    {
        Vector3Int forward = Forward(from, to);
        Vector3Int delta = to - from;
        int ahead = delta.x * forward.x + delta.y * forward.y;
        int aside = Mathf.Abs(delta.x * forward.y + delta.y * forward.x);
        return ahead >= 1 && ahead <= length && aside <= ahead - 1;
    }
}

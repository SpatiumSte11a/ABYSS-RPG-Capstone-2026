using UnityEngine;

// 꼬리 휩쓸기 (전투 후보, TailSweepSettings가 있는 적만, 예고형, 4층 리자드):
//   플레이어가 바로 옆(대각 포함)에 있으면 예고 후보를 넣는다. 예고하면 자기 주변 반지름 radius 칸을 붉게 표시한다.
//   다음 턴에 플레이어가 그 안이면 피해, 아니면 헛친다. 맞든 빗나가든 예고 칸마다 이펙트가 터진다.
public class TailSweepRule : ICombatOption
{
    public bool TryDecide(in EnemyContext context, out EnemyAction action)
    {
        return CombatChoiceRule.DecideSingle(this, context, out action);
    }

    public void AddCandidates(in EnemyContext context, CombatCandidates candidates)
    {
        if (!context.IsHostile || !context.Enemy.TryGetSettings(out TailSweepSettings settings))
            return;

        EnemyMemory memory = context.Memory;

        if (memory.PendingWindUp == EnemyWindUp.TailSweep)
        {
            if (EnemyTelegraph.Contains(memory, context.PlayerCell))
                candidates.AddSpecial(this, EnemyAction.SpellHit(settings.DamageScale, AbyssEnemyAbility.TailSweep), 1f, "TailSweep");
            else
                candidates.AddSpecial(this, EnemyAction.Wait(), 1f, "Whiff");
            return;
        }

        if (!context.IsVisible || memory.PendingWindUp != EnemyWindUp.None ||
            memory.TailSweepCooldownRemaining > 0 || context.DistanceToPlayer > 1)
            return;

        candidates.AddSpecial(this, EnemyAction.WindUp(context.PlayerCell), BossRage.Apply(settings.Chance, context.Enemy), "TailSweepWindUp");
    }

    public void OnChosen(in EnemyContext context, in CombatCandidate chosen)
    {
        if (!context.Enemy.TryGetSettings(out TailSweepSettings settings))
            return;

        EnemyController enemy = context.Enemy;
        EnemyMemory memory = context.Memory;

        if (chosen.Action.Type == EnemyActionType.WindUp)
        {
            EnemyTelegraph.Begin(memory, EnemyWindUp.TailSweep);
            for (int y = -settings.Radius; y <= settings.Radius; y++)
                for (int x = -settings.Radius; x <= settings.Radius; x++)
                    if (x != 0 || y != 0)
                        EnemyTelegraph.AddIfWalkable(enemy, context.Cell + new Vector3Int(x, y, 0));

            GameSfx.PlayFrom(SfxId.Telegraph, enemy);
            // BeginTurn이 매 턴 1씩 줄이므로 +1
            memory.TailSweepCooldownRemaining = settings.CooldownTurns + 1;
            return;
        }

        // 실행 턴: 예고 칸 전체를 휩쓰는 이펙트 (피해는 SpellHit이 준다)
        if (enemy.MovementGrid != null)
            foreach (Vector3Int cell in memory.TelegraphCells)
            {
                Vector3 point = enemy.MovementGrid.GetCellCenterWorld(cell);
                EnemyController.SpawnEffect(settings.SweepEffect, point, point, Color.white);
            }
        GameSfx.PlayFrom(SfxId.SwingHeavy, enemy);
        EnemyTelegraph.Clear(memory);
    }
}

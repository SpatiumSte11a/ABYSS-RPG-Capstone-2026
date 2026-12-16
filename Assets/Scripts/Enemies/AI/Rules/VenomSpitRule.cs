using UnityEngine;

// 독침 뱉기 (전투 후보, VenomSpitSettings가 있는 적만, 예고형, 4층 리자드):
//   플레이어가 상하좌우·대각 일직선으로 minRange~maxRange 칸에 있고 보이면 예고 후보를 넣는다.
//   예고하면 그 방향으로 벽(또는 maxRange)까지 줄을 붉게 표시한다.
//   다음 턴에 플레이어가 그 줄 위면 피해 + 중독, 아니면 헛친다. 독침은 맞든 빗나가든 줄 끝(또는 플레이어)까지 날아간다.
public class VenomSpitRule : ICombatOption
{
    private const string HitLabel = "VenomSpit";

    public bool TryDecide(in EnemyContext context, out EnemyAction action)
    {
        return CombatChoiceRule.DecideSingle(this, context, out action);
    }

    public void AddCandidates(in EnemyContext context, CombatCandidates candidates)
    {
        if (!context.IsHostile || !context.Enemy.TryGetSettings(out VenomSpitSettings settings))
            return;

        EnemyMemory memory = context.Memory;

        if (memory.PendingWindUp == EnemyWindUp.VenomSpit)
        {
            if (EnemyTelegraph.Contains(memory, context.PlayerCell))
                candidates.AddSpecial(this, EnemyAction.SpellHit(settings.DamageScale, AbyssEnemyAbility.VenomSpit), 1f, HitLabel);
            else
                candidates.AddSpecial(this, EnemyAction.Wait(), 1f, "Whiff");
            return;
        }

        if (!context.IsVisible || memory.PendingWindUp != EnemyWindUp.None ||
            memory.VenomSpitCooldownRemaining > 0 ||
            context.DistanceToPlayer < settings.MinRange || context.DistanceToPlayer > settings.MaxRange ||
            !TryLineDirection(context.Cell, context.PlayerCell, out _) ||
            !GridVision.HasLineOfSight(context.Cell, context.PlayerCell, context.Enemy.Walls))
            return;

        candidates.AddSpecial(this, EnemyAction.WindUp(context.PlayerCell), BossRage.Apply(settings.Chance, context.Enemy), "VenomSpitWindUp");
    }

    public void OnChosen(in EnemyContext context, in CombatCandidate chosen)
    {
        if (!context.Enemy.TryGetSettings(out VenomSpitSettings settings))
            return;

        EnemyController enemy = context.Enemy;
        EnemyMemory memory = context.Memory;

        if (chosen.Action.Type == EnemyActionType.WindUp)
        {
            EnemyTelegraph.Begin(memory, EnemyWindUp.VenomSpit);
            if (TryLineDirection(context.Cell, chosen.Action.TargetCell, out Vector3Int direction))
            {
                Vector3Int cell = context.Cell;
                for (int i = 0; i < settings.MaxRange; i++)
                {
                    cell += direction;
                    if (!DungeonCellRules.IsWalkable(cell, enemy.Floor, enemy.Walls))
                        break;
                    EnemyTelegraph.AddIfWalkable(enemy, cell);
                }
            }
            GameSfx.PlayFrom(SfxId.Telegraph, enemy);
            memory.VenomSpitCooldownRemaining = settings.CooldownTurns + 1;
            return;
        }

        // 실행 턴: 맞으면 플레이어에게, 빗나가면 줄 끝까지 독침이 날아간다
        if (enemy.MovementGrid != null && memory.TelegraphCells.Count > 0)
        {
            Vector3Int target = chosen.Label == HitLabel ? context.PlayerCell : memory.TelegraphCells[memory.TelegraphCells.Count - 1];
            enemy.LaunchSpellMissile(settings.MissileEffect, settings.ImpactEffect, enemy.MovementGrid.GetCellCenterWorld(target));
        }
        GameSfx.PlayFrom(SfxId.PoisonCloud, enemy);
        EnemyTelegraph.Clear(memory);

        // Stage 06B: poison is applied only after the resolved projectile impact in ExecuteSpellHit.
    }

    // 상하좌우나 정확한 대각선 위에 있으면 그 한 칸 방향
    private static bool TryLineDirection(Vector3Int from, Vector3Int to, out Vector3Int direction)
    {
        Vector3Int delta = to - from;
        direction = new Vector3Int(System.Math.Sign(delta.x), System.Math.Sign(delta.y), 0);
        bool straight = delta.x == 0 || delta.y == 0 || Mathf.Abs(delta.x) == Mathf.Abs(delta.y);
        return straight && direction != Vector3Int.zero;
    }
}

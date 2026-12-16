using UnityEngine;

// 날개 강하 (전투 후보, WingDiveSettings가 있는 적만, 예고형, 4층 드래곤):
//   플레이어가 minRange~maxRange 칸이고 보이면 예고 후보를 넣는다. 예고하면 플레이어 칸과 상하좌우(+자)를 붉게 표시한다.
//   다음 턴: 드래곤이 예고 칸 중 빈 칸(중심에 가까운 순)으로 날아가 내려앉고, 플레이어가 예고 안이면 피해를 준다.
//   대각선으로 한 칸 비키면 피할 수 있다. 내려앉을 빈 칸이 없으면 제자리에서 헛친다.
public class WingDiveRule : ICombatOption
{
    public bool TryDecide(in EnemyContext context, out EnemyAction action)
    {
        return CombatChoiceRule.DecideSingle(this, context, out action);
    }

    public void AddCandidates(in EnemyContext context, CombatCandidates candidates)
    {
        if (!context.IsHostile || !context.Enemy.TryGetSettings(out WingDiveSettings settings))
            return;

        EnemyMemory memory = context.Memory;

        if (memory.PendingWindUp == EnemyWindUp.WingDive)
        {
            if (EnemyTelegraph.Contains(memory, context.PlayerCell))
                candidates.AddSpecial(this, EnemyAction.SpellHit(settings.DamageScale, AbyssEnemyAbility.WingDive), 1f, "WingDive");
            else
                candidates.AddSpecial(this, EnemyAction.Wait(), 1f, "Whiff");
            return;
        }

        if (!context.IsVisible || memory.PendingWindUp != EnemyWindUp.None ||
            memory.WingDiveCooldownRemaining > 0 ||
            context.DistanceToPlayer < settings.MinRange || context.DistanceToPlayer > settings.MaxRange ||
            !GridVision.HasLineOfSight(context.Cell, context.PlayerCell, context.Enemy.Walls))
            return;

        candidates.AddSpecial(this, EnemyAction.WindUp(context.PlayerCell), BossRage.Apply(Mathf.Clamp01(settings.Chance + PresentationCombatSettings.RangedTargetBonus(context.Enemy)), context.Enemy), "WingDiveWindUp");
    }

    public void OnChosen(in EnemyContext context, in CombatCandidate chosen)
    {
        if (!context.Enemy.TryGetSettings(out WingDiveSettings settings))
            return;

        EnemyController enemy = context.Enemy;
        EnemyMemory memory = context.Memory;

        if (chosen.Action.Type == EnemyActionType.WindUp)
        {
            EnemyTelegraph.Begin(memory, EnemyWindUp.WingDive);
            Vector3Int center = chosen.Action.TargetCell;
            EnemyTelegraph.AddIfWalkable(enemy, center);
            foreach (Vector3Int direction in EnemyController.CardinalDirectionArray)
                EnemyTelegraph.AddIfWalkable(enemy, center + direction);

            EnemyController.SpawnEffect(settings.LandEffect, enemy.transform.position, enemy.transform.position, Color.white);
            GameSfx.PlayFrom(SfxId.Telegraph, enemy);
            memory.WingDiveCooldownRemaining = settings.CooldownTurns + 1;
            return;
        }

        // 실행 턴: 예고 칸 중 빈 칸으로 내려앉는다 (예고 목록은 중심 칸이 맨 앞)
        foreach (Vector3Int cell in memory.TelegraphCells)
        {
            if (cell == context.PlayerCell || EnemyController.GetEnemyAtCell(cell) != null || !DungeonCellRules.IsWalkable(cell, enemy.Floor, enemy.Walls))
                continue;
            if (enemy.MovementGrid != null)
            {
                Vector3 from = enemy.transform.position;
                Vector3 to = enemy.MovementGrid.GetCellCenterWorld(cell);
                EnemyController.SpawnEffect(settings.LandEffect, from, from, Color.white);
                EnemyController.SpawnEffect(settings.LandEffect, to, to, Color.white);
            }
            enemy.PlaceAtCell(cell);
            break;
        }

        GameSfx.PlayFrom(SfxId.BoxBreak, enemy);
        CameraFollow follow = Object.FindAnyObjectByType<CameraFollow>();
        if (follow != null) follow.Shake(0.12f, 0.3f);
        EnemyTelegraph.Clear(memory);
    }
}

using UnityEngine;

// 화염 폭격 (전투 후보, FireBarrageSettings가 있는 적만, 예고형, 4층 드래곤 보스):
//   시작: 플레이어가 maxRange 안이고 보이면, 플레이어 중심 (2r+1)x(2r+1) 칸을 붉게 예고한다.
//   다음 턴부터 매 턴: 예고한 곳에 불덩이가 떨어지고(플레이어가 그 안이면 피해), 남은 횟수가 있으면
//   그 순간 플레이어가 서 있는 곳을 중심으로 다시 예고한다 → 도망가는 길을 volleys번 쫓아간다.
//   폭격 중에는 다른 행동을 하지 않고 무적이다 (BossChannelGuard). 전투가 끝나면(예고가 지워지면) 멈춘다.
public class FireBarrageRule : ICombatOption
{
    public bool TryDecide(in EnemyContext context, out EnemyAction action)
    {
        return CombatChoiceRule.DecideSingle(this, context, out action);
    }

    public void AddCandidates(in EnemyContext context, CombatCandidates candidates)
    {
        if (!context.IsHostile || !context.Enemy.TryGetSettings(out FireBarrageSettings settings))
            return;

        EnemyMemory memory = context.Memory;

        // 폭격 중: 반드시 이어서 떨어뜨린다 (맞으면 피해, 아니면 헛친다)
        if (memory.PendingWindUp == EnemyWindUp.FireBarrage)
        {
            if (EnemyTelegraph.Contains(memory, context.PlayerCell))
                candidates.AddSpecial(this, EnemyAction.SpellHit(settings.DamageScale, AbyssEnemyAbility.FireBarrage), 10f, "FireBarrage");
            else
                candidates.AddSpecial(this, EnemyAction.Wait(), 10f, "FireBarrageMiss");
            return;
        }

        if (!context.IsVisible || memory.PendingWindUp != EnemyWindUp.None ||
            memory.FireBarrageCooldownRemaining > 0 || context.DistanceToPlayer > settings.MaxRange ||
            !GridVision.HasLineOfSight(context.Cell, context.PlayerCell, context.Enemy.Walls))
            return;

        float score = BossRage.Apply(settings.Chance, context.Enemy);
        candidates.AddSpecial(this, EnemyAction.WindUp(context.PlayerCell), score, "FireBarrageWindUp");
    }

    public void OnChosen(in EnemyContext context, in CombatCandidate chosen)
    {
        if (!context.Enemy.TryGetSettings(out FireBarrageSettings settings))
            return;

        EnemyController enemy = context.Enemy;
        EnemyMemory memory = context.Memory;

        if (chosen.Action.Type == EnemyActionType.WindUp)
        {
            memory.FireBarrageVolleysLeft = settings.Volleys;
            MarkArea(enemy, settings, context.PlayerCell);
            EnemyController.SpawnEffect(settings.CastEffect, enemy.transform.position);
            Abyss.UI.AbyssHUD.Notify("The dragon breathes in... Get out of the red zone! (It can't be hurt while raining fire)");
            return;
        }

        // 떨어뜨리는 턴: 예고 중심으로 불덩이를 날리고, 범위 여러 칸에 불꽃을 터뜨린다
        if (enemy.MovementGrid != null && memory.TelegraphCells.Count > 0)
        {
            // Capture this volley before MarkArea replaces the telegraph for the next one.
            int bursts = Mathf.Min(settings.ImpactsPerVolley, memory.TelegraphCells.Count);
            var points = new Vector3[bursts];
            for (int i = 0; i < bursts; i++)
            {
                int index = i == 0 ? 0 : (i * memory.TelegraphCells.Count / bursts) % memory.TelegraphCells.Count;
                points[i] = enemy.MovementGrid.GetCellCenterWorld(memory.TelegraphCells[index]);
            }
            GameObject impact = settings.ImpactEffect;
            enemy.LaunchSpellMissile(settings.MissileEffect, null, enemy.MovementGrid.GetCellCenterWorld(memory.TelegraphCells[0]), () =>
            {
                foreach (Vector3 point in points)
                    EnemyController.SpawnEffect(impact, point, point, Color.white);
            });
        }

        memory.FireBarrageVolleysLeft--;
        if (memory.FireBarrageVolleysLeft > 0 && enemy.Player != null)
        {
            // 지금 플레이어가 있는 곳으로 다음 폭격을 예고한다 (다음 내 턴에 떨어진다)
            MarkArea(enemy, settings, enemy.Player.CurrentCell);
            return;
        }

        EnemyTelegraph.Clear(memory);
        memory.FireBarrageVolleysLeft = 0;
        memory.FireBarrageCooldownRemaining = settings.CooldownTurns + 1;
    }

    // 중심 칸을 맨 앞에 넣고, 사각형 범위의 걸을 수 있는 칸을 모두 예고한다
    private static void MarkArea(EnemyController enemy, FireBarrageSettings settings, Vector3Int center)
    {
        EnemyMemory memory = enemy.Memory;
        EnemyTelegraph.Begin(memory, EnemyWindUp.FireBarrage);
        EnemyTelegraph.AddIfWalkable(enemy, center);
        if (memory.TelegraphCells.Count == 0)
            memory.TelegraphCells.Add(center);
        for (int dy = -settings.Radius; dy <= settings.Radius; dy++)
            for (int dx = -settings.Radius; dx <= settings.Radius; dx++)
                if (dx != 0 || dy != 0)
                    EnemyTelegraph.AddIfWalkable(enemy, center + new Vector3Int(dx, dy, 0));
    }
}

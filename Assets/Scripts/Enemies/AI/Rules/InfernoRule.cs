using UnityEngine;

// 지옥불 파동 (전투 후보, InfernoSettings가 있는 적만, 예고형, 4층 드래곤 보스):
//   시작: 플레이어가 triggerDistance 안이면, 보스 둘레 가장 큰 사각형 전체를 붉게 예고한다.
//   다음 턴부터 매 턴: 보스 칸부터 sizes 순서대로 사각형이 한 겹씩 커지며 그 테두리(새로 번진 칸)에 불이 붙는다.
//   새로 번진 칸에 플레이어가 있으면 최대 체력의 damagePercent%를 잃는다 (한 번 시전에 한 번만).
//   불이 지나간 칸은 예고에서 지워져서, 남은 붉은 칸이 아직 위험한 곳이다. 보스는 그동안 제자리에서 다른 행동을 하지 않고 무적이다 (BossChannelGuard).
public class InfernoRule : ICombatOption
{
    public bool TryDecide(in EnemyContext context, out EnemyAction action)
    {
        return CombatChoiceRule.DecideSingle(this, context, out action);
    }

    public void AddCandidates(in EnemyContext context, CombatCandidates candidates)
    {
        if (!context.IsHostile || !context.Enemy.TryGetSettings(out InfernoSettings settings) || settings.Sizes.Length == 0)
            return;

        EnemyMemory memory = context.Memory;

        // 번지는 중: 반드시 다음 겹을 터뜨린다
        if (memory.PendingWindUp == EnemyWindUp.Inferno)
        {
            candidates.AddSpecial(this, EnemyAction.Wait(), 10f, "InfernoWave");
            return;
        }

        if (memory.PendingWindUp != EnemyWindUp.None || memory.InfernoCooldownRemaining > 0 ||
            context.DistanceToPlayer > settings.TriggerDistance)
            return;

        float score = BossRage.Apply(settings.Chance, context.Enemy);
        candidates.AddSpecial(this, EnemyAction.WindUp(context.Cell), score, "InfernoWindUp");
    }

    public void OnChosen(in EnemyContext context, in CombatCandidate chosen)
    {
        if (!context.Enemy.TryGetSettings(out InfernoSettings settings))
            return;

        EnemyController enemy = context.Enemy;
        EnemyMemory memory = context.Memory;
        int[] sizes = settings.Sizes;

        if (chosen.Action.Type == EnemyActionType.WindUp)
        {
            // 가장 큰 사각형 전체를 예고한다. 다음 턴부터 안쪽부터 한 겹씩 터진다
            EnemyTelegraph.Begin(memory, EnemyWindUp.Inferno);
            memory.InfernoCenter = enemy.CurrentCell;
            memory.InfernoStep = 0;
            memory.InfernoPlayerHit = false;
            int largest = Half(sizes[sizes.Length - 1]);
            for (int dy = -largest; dy <= largest; dy++)
                for (int dx = -largest; dx <= largest; dx++)
                    EnemyTelegraph.AddIfWalkable(enemy, memory.InfernoCenter + new Vector3Int(dx, dy, 0));

            EnemyController.SpawnEffect(settings.CastEffect, enemy.transform.position);
            GameSfx.PlayFrom(SfxId.Telegraph, enemy);
            Abyss.UI.AbyssHUD.Notify("The great dragon gathers an inferno! Run out of the red zone!");
            return;
        }

        // 번지는 턴: 이번 겹의 테두리 칸에 불을 붙인다
        int inner = memory.InfernoStep == 0 ? -1 : Half(sizes[memory.InfernoStep - 1]);
        int outer = Half(sizes[memory.InfernoStep]);
        Vector3Int center = memory.InfernoCenter;
        bool bigRing = outer > 3;
        for (int dy = -outer; dy <= outer; dy++)
            for (int dx = -outer; dx <= outer; dx++)
            {
                if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) <= inner) continue;
                Vector3Int cell = center + new Vector3Int(dx, dy, 0);
                memory.TelegraphCells.Remove(cell);
                if (!DungeonCellRules.IsWalkable(cell, enemy.Floor, enemy.Walls) && cell != center) continue;
                // 큰 겹은 이펙트를 한 칸 걸러 하나씩만 터뜨린다 (너무 많으면 무거워서)
                if (enemy.MovementGrid != null && (!bigRing || ((dx + dy) & 1) == 0))
                {
                    Vector3 point = enemy.MovementGrid.GetCellCenterWorld(cell);
                    EnemyController.SpawnEffect(settings.FlameEffect, point, point, Color.white);
                }
            }
        memory.TelegraphVersion++;

        Vector3Int player = context.PlayerCell;
        int distance = Mathf.Max(Mathf.Abs(player.x - center.x), Mathf.Abs(player.y - center.y));
        if (!memory.InfernoPlayerHit && distance > inner && distance <= outer && enemy.Player != null &&
            enemy.Player.TryGetComponent(out UnitStats stats) && !stats.IsDead)
        {
            memory.InfernoPlayerHit = true;
            int damage = AbyssCombatMath.FinalDamage(Mathf.Max(1f, stats.MaxHealth * settings.DamagePercentOfMaxHealth / 100f));
            stats.ApplyCalculatedDamage(damage);
            Abyss.UI.AbyssHUD.Notify("Engulfed by the inferno!");
        }

        GameSfx.PlayFrom(SfxId.FireballImpact, enemy);
        CameraFollow follow = Object.FindAnyObjectByType<CameraFollow>();
        if (follow != null) follow.Shake(0.06f + 0.03f * memory.InfernoStep, 0.35f);

        memory.InfernoStep++;
        if (memory.InfernoStep < sizes.Length)
            return;

        EnemyTelegraph.Clear(memory);
        memory.InfernoStep = 0;
        memory.InfernoCooldownRemaining = settings.CooldownTurns + 1;
    }

    // 한 변 길이 → 가운데에서 가장자리까지 칸 수 (1→0, 3→1, 5→2, 7→3, 11→5)
    private static int Half(int size) => Mathf.Max(0, (size - 1) / 2);
}

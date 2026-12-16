using UnityEngine;

// 돌 피부 (전투 후보, StoneSkinSettings가 있는 적만, 4층 리자드 우두머리):
//   플레이어가 triggerDistance 안이고, 굳어 있지 않고, 쿨타임이 끝났으면 후보(점수 = chance, 분노면 배율)를 넣는다.
//   고르면 그 자리에서 바로 굳는다 (StoneSkinStatus). 이번 턴은 굳는 데 쓴다.
public class StoneSkinRule : ICombatOption
{
    public bool TryDecide(in EnemyContext context, out EnemyAction action)
    {
        return CombatChoiceRule.DecideSingle(this, context, out action);
    }

    public void AddCandidates(in EnemyContext context, CombatCandidates candidates)
    {
        if (!context.IsHostile || !context.IsVisible ||
            !context.Enemy.TryGetSettings(out StoneSkinSettings settings))
            return;

        EnemyMemory memory = context.Memory;
        if (memory.PendingWindUp != EnemyWindUp.None || memory.StoneSkinCooldownRemaining > 0 ||
            StoneSkinStatus.IsActive(context.Enemy) || context.DistanceToPlayer > settings.TriggerDistance)
            return;

        float score = BossRage.Apply(settings.Chance, context.Enemy);
        candidates.AddSpecial(this, EnemyAction.Wait(), score, "StoneSkin");
    }

    public void OnChosen(in EnemyContext context, in CombatCandidate chosen)
    {
        if (!context.Enemy.TryGetSettings(out StoneSkinSettings settings))
            return;

        StoneSkinStatus.Apply(context.Enemy, settings);
        // 굳어 있는 턴 + 쿨타임이 다 지나야 다시 쓴다 (BeginTurn이 매 턴 1씩 줄이므로 +1)
        context.Memory.StoneSkinCooldownRemaining = settings.Turns + settings.CooldownTurns + 1;
    }
}

using System.Collections.Generic;
using UnityEngine;

// 도적 그림자 교대(Shadow Swap)의 '미끼'. 플레이어와 자리를 바꾼 적에게 실행 중에 붙는다.
//  - 미끼가 된 적은 따로 StunnedStatus로 기절한다(WeaponSkillController가 같이 건다).
//  - 미끼가 남아 있는 동안, 근처(LureRadius칸 안)에서 전투 중인 다른 적은 플레이어 대신 미끼를 쫓아가 공격한다
//    (EnemyController.TakeTurn → TargetFor). 보스는 미끼에 속지 않고, 보스는 미끼가 될 수도 없다.
//  - 남은 턴은 적 차례가 한 번 끝날 때(RoundCompleted)마다 1씩 준다. 2면 바로 다음 적 차례 두 번 동안 유지된다.
public sealed class ShadowDecoy : MonoBehaviour
{
    public const int LureRadius = 6;
    private static readonly List<ShadowDecoy> active = new();

    public int TurnsLeft { get; private set; }
    public EnemyController Enemy { get; private set; }
    public UnitStats Stats { get; private set; }
    private TurnManager turns;
    private GameObject marker;   // 머리 위 보라 꺾쇠 (미끼인 동안)

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnPlay() => active.Clear();

    public static bool IsDecoy(Component unit) =>
        unit != null && unit.TryGetComponent(out ShadowDecoy decoy) && decoy.TurnsLeft > 0;

    public static void Apply(EnemyController target, int turnCount)
    {
        if (target == null || target.IsDead || target.IsBoss || turnCount <= 0) return;
        if (!target.TryGetComponent(out ShadowDecoy decoy)) decoy = target.gameObject.AddComponent<ShadowDecoy>();
        decoy.Enemy = target;
        decoy.Stats = target.GetComponent<UnitStats>();
        decoy.TurnsLeft = Mathf.Max(decoy.TurnsLeft, turnCount);
        if (decoy.marker == null) decoy.marker = SkillFlourishVfx.DecoyMarker(target.transform, new Color(0.75f, 0.45f, 1f, 1f));
        if (!active.Contains(decoy)) active.Add(decoy);
        if (decoy.turns != TurnManager.Instance)
        {
            if (decoy.turns != null) decoy.turns.RoundCompleted -= decoy.CountDown;
            decoy.turns = TurnManager.Instance;
            if (decoy.turns != null) decoy.turns.RoundCompleted += decoy.CountDown;
        }
    }

    // 이번 턴에 attacker가 노릴 미끼(가장 가까운 것). 없으면 null → 평소대로 플레이어를 상대한다
    public static ShadowDecoy TargetFor(EnemyController attacker)
    {
        if (attacker == null || attacker.IsDead || attacker.IsBoss || !attacker.IsHostile || active.Count == 0) return null;
        ShadowDecoy best = null;
        int bestDistance = int.MaxValue;
        for (int i = active.Count - 1; i >= 0; i--)
        {
            ShadowDecoy decoy = active[i];
            if (decoy == null || decoy.Enemy == null || decoy.Stats == null || decoy.Stats.IsDead || decoy.TurnsLeft <= 0)
            {
                active.RemoveAt(i);
                continue;
            }
            if (decoy.Enemy == attacker || decoy.Enemy.Walls != attacker.Walls) continue;
            int distance = EnemyController.GridDistance(attacker.CurrentCell, decoy.Enemy.CurrentCell);
            if (distance > LureRadius || distance >= bestDistance) continue;
            best = decoy;
            bestDistance = distance;
        }
        return best;
    }

    private void CountDown()
    {
        if (TurnsLeft > 0 && --TurnsLeft == 0) End();
    }

    private void End()
    {
        TurnsLeft = 0;
        active.Remove(this);
        if (marker != null) Destroy(marker);
        marker = null;
        if (turns != null) turns.RoundCompleted -= CountDown;
        turns = null;
    }

    private void OnDestroy() => End();
}

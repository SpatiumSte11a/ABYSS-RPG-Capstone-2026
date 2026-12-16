using System.Collections.Generic;
using UnityEngine;

// 타일 잔불은 라운드 단위, 화상은 각 유닛의 턴 단위로 관리한다.
public sealed class BattlefieldFire : MonoBehaviour
{
    private sealed class FireTile
    {
        public int remaining;
        public FireballSettings settings;
        public PlayerProgression source;
        public GroundFireView view;
    }

    private sealed class Burn
    {
        public int remaining, damage;
        public PlayerProgression source;
        // 머리 위 화상 불꽃. 바닥 잔불(FireTile.view)과 별개이며 화상 하나에 하나만 둔다.
        public GroundFireView headView;
    }

    private readonly Dictionary<Vector3Int, FireTile> fires = new();
    private readonly Dictionary<UnitStats, Burn> burns = new();
    private TurnManager turns;
    private PlayerController player;
    public int FireCount => fires.Count;
    public int FireRounds(Vector3Int cell) => fires.TryGetValue(cell, out var fire) ? fire.remaining : 0;
    public int BurnTurns(UnitStats unit) => unit != null && burns.TryGetValue(unit, out var burn) ? burn.remaining : 0;

    private void Start()
    {
        turns = TurnManager.Instance;
        if (turns == null) return;
        turns.UnitTurnStarted += BeginUnitTurn;
        turns.RoundCompleted += EndRound;
    }

    public void Bind(PlayerController owner) => player = owner;

    // directDamage: 적이 맞는 직격 피해(시전자 WIS·패시브 반영). 비우면 settings.impactDamage 그대로다.
    public void Impact(Vector3Int cell, FireballSettings settings, PlayerProgression source, UnitStats caster = null,
        System.Func<UnitStats, int> directDamage = null, System.Func<UnitStats, CombatResult> resolvedDamage = null)
    {
        if (player == null || !player.IsFloorTile(cell) || player.IsWallTile(cell)) return;
        // 시전자를 넘기지 않으면 Bind된 플레이어가 쏜 것으로 본다.
        if (caster == null) caster = player.GetComponent<UnitStats>();
        // 같은 칸에 5발이 맞으면 직격은 5번, 잔불 데이터는 하나만 유지한다.
        // 직격만 시전자 자신을 제외한다. 잔불과 화상은 시전자도 맞는다.
        var enemy = EnemyController.GetEnemyAtCell(cell);
        var enemyStats = enemy != null ? enemy.GetComponent<UnitStats>() : null;
        if (enemyStats != null && enemyStats != caster && !enemyStats.IsDead)
        {
            if (resolvedDamage != null) DamageResolved(enemyStats, resolvedDamage(enemyStats), source, caster);
            else Damage(enemyStats, directDamage != null ? directDamage(enemyStats) : settings.impactDamage, source, caster);
        }
        var playerStats = player.GetComponent<UnitStats>();
        if (player.CurrentCell == cell && playerStats != caster) Damage(playerStats, settings.impactDamage, source, caster);
        if (!fires.TryGetValue(cell, out var fire))
        {
            fire = new FireTile();
            fires.Add(cell, fire);
        }
        fire.remaining = settings.groundRounds;
        fire.settings = settings;
        fire.source = source;
        if (fire.view == null && settings.groundPrefab != null)
            fire.view = Instantiate(settings.groundPrefab, player.MovementGrid.GetCellCenterWorld(cell), Quaternion.identity);
    }

    public void BeginUnitTurn(UnitStats unit, Vector3Int cell)
    {
        if (unit == null || unit.IsDead) return;
        // 기존 화상부터 처리한다. 새로 생긴 화상은 다음 자기 턴부터 3회 피해를 준다.
        if (burns.TryGetValue(unit, out var burn))
        {
            Damage(unit, burn.damage, burn.source);
            burn.remaining--;
            if (burn.remaining <= 0 || unit.IsDead) RemoveBurn(unit);
        }
        if (unit.IsDead || !fires.TryGetValue(cell, out var fire)) return;
        Damage(unit, fire.settings.groundDamage, fire.source);
        if (unit.IsDead) return;
        if (!burns.TryGetValue(unit, out burn))
        {
            burn = new Burn();
            burns.Add(unit, burn);
        }
        burn.remaining = fire.settings.burnTurns;
        burn.damage = fire.settings.burnDamage;
        burn.source = fire.source;
        // 다시 걸리면 남은 턴만 갱신하고 불꽃은 새로 만들지 않는다. 유닛 루트의 자식이라 유닛이 사라지거나 꺼지면 같이 사라진다.
        // 몬스터는 UnitStatusView의 화상 아이콘과 남은 턴만 표시한다.
        if (unit.GetComponent<EnemyController>() == null && burn.headView == null && fire.settings.burnPrefab != null)
        {
            burn.headView = Instantiate(fire.settings.burnPrefab, unit.transform);
            burn.headView.transform.localPosition = new Vector3(0f, fire.settings.burnHeight, 0f);
            burn.headView.BindOwner(unit);
        }
    }

    public void EndRound()
    {
        foreach (var cell in new List<Vector3Int>(fires.Keys))
        {
            var fire = fires[cell];
            if (--fire.remaining > 0) continue;
            if (fire.view != null) Destroy(fire.view.gameObject);
            fires.Remove(cell);
        }
        foreach (var unit in new List<UnitStats>(burns.Keys))
            if (unit == null || unit.IsDead) RemoveBurn(unit);
    }

    private void RemoveBurn(UnitStats unit)
    {
        if (!burns.TryGetValue(unit, out var burn)) return;
        RemoveHeadView(burn);
        burns.Remove(unit);
    }

    private static void RemoveHeadView(Burn burn)
    {
        if (burn.headView == null) return;
        // 편집 모드 검사에서도 바로 지워지게 한다
        if (Application.isPlaying) Destroy(burn.headView.gameObject);
        else DestroyImmediate(burn.headView.gameObject);
        burn.headView = null;
    }

    // attacker: 직격의 시전자. 잔불과 화상은 때린 쪽이 없으므로 비워 둔다(제자리에서 쓰러진다)
    private static void DamageResolved(UnitStats unit, CombatResult result, PlayerProgression source, UnitStats attacker)
    {
        if (unit == null || unit.IsDead || result == null) return;
        var reward = unit.GetComponent<EnemyExperienceReward>();
        int applied = unit.ApplyCombatResult(result);
        if (!result.hit) return;
        WarriorLifestealStatus.OnDirectDamage(attacker, unit, applied);
        if (unit.IsDead) UnitDeathMotion.ReportKillingBlow(attacker, unit);
        if (unit.IsDead && reward != null && source != null) source.AddExperience(reward.Experience);
    }

    private static void Damage(UnitStats unit, int amount, PlayerProgression source, UnitStats attacker = null)
    {
        if (unit == null || unit.IsDead || amount <= 0) return;
        var reward = unit.GetComponent<EnemyExperienceReward>();
        int applied = unit.ApplySourcedDamage(amount, source, attacker == null);
        WarriorLifestealStatus.OnDirectDamage(attacker, unit, applied);
        if (unit.IsDead) UnitDeathMotion.ReportKillingBlow(attacker, unit);
        if (unit.IsDead && reward != null && source != null) source.AddExperience(reward.Experience);
    }

    private void OnDestroy()
    {
        if (turns != null)
        {
            turns.UnitTurnStarted -= BeginUnitTurn;
            turns.RoundCompleted -= EndRound;
        }
        foreach (var fire in fires.Values) if (fire.view != null) Destroy(fire.view.gameObject);
        foreach (var burn in burns.Values) RemoveHeadView(burn);
    }
}

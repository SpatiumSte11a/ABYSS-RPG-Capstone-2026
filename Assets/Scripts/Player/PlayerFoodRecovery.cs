using System;
using UnityEngine;

// 음식의 '턴마다 조금씩 회복'만 맡는다 (Player 프리팹 루트에 하나).
// 플레이어 자기 턴이 시작될 때(TurnManager.UnitTurnStarted) 기존 UnitStats.Heal/RestoreMana를 부른다. 시간이나 적 수와는 무관하다.
// HP와 MP는 따로 센다. 같은 자원의 새 음식만 남은 회복을 덮어쓴다(중첩 없음).
// 턴이 시작될 때 자원이 가득 차 있으면 그 자원의 남은 회복을 끝내고, 죽으면 모두 버린다.
public sealed class PlayerFoodRecovery : MonoBehaviour
{
    private struct Pool
    {
        public int Amount;
        public int Turns;
        // 음식을 먹어서 넘어간 턴은 세지 않는다. 첫 회복은 플레이어의 다음 행동 뒤에 온다.
        // 저장하지 않는다: 저장·포탈은 플레이어 턴에만 가능하고, 그때는 이 턴이 이미 지나 있다.
        public bool SkipNextTurn;

        // 둘 중 하나라도 0 이하면 회복 없음으로 둔다
        public Pool(int amount, int turns, bool skipNextTurn)
        {
            bool active = amount > 0 && turns > 0;
            Amount = active ? amount : 0;
            Turns = active ? turns : 0;
            SkipNextTurn = active && skipNextTurn;
        }

        // 이번 턴에 회복할 양을 꺼낸다. 남은 턴에 고르게 나눈다 (총 16을 3턴이면 6, 5, 5)
        public int TakeTurnAmount()
        {
            if (Turns == 0) return 0;
            if (SkipNextTurn)
            {
                SkipNextTurn = false;
                return 0;
            }

            int amount = Mathf.CeilToInt((float)Amount / Turns);
            this = new Pool(Amount - amount, Turns - 1, false);
            return amount;
        }
    }

    [SerializeField] private UnitStats stats;

    private TurnManager turns;
    private Pool health;
    private Pool mana;

    // 남은 회복이 바뀌었을 때. HUD의 회복 예고가 듣는다
    public event Action Changed;

    // 저장·씬 이동이 그대로 옮기는 값. 회복이 없으면 양과 턴이 둘 다 0이다
    public int RemainingHealth => health.Amount;
    public int RemainingHealthTurns => health.Turns;
    public int RemainingMana => mana.Amount;
    public int RemainingManaTurns => mana.Turns;

    private void Start()
    {
        turns = TurnManager.Instance;
        if (turns != null) turns.UnitTurnStarted += HandleUnitTurnStarted;
        if (stats != null) stats.Died += HandleDied;
    }

    private void OnDestroy() => Unsubscribe();

    // 이 음식이 회복하는 자원만 덮어쓴다. 다른 자원의 회복은 그대로 이어진다.
    // 턴을 넘기기 전에 부른다 (적이 안 보이면 턴이 이 함수 다음 줄에서 바로 끝난다)
    public void Begin(ItemData food)
    {
        if (food.recoveryTotalHp > 0) health = new Pool(food.recoveryTotalHp, food.recoveryTurns, true);
        if (food.recoveryTotalMp > 0) mana = new Pool(food.recoveryTotalMp, food.recoveryTurns, true);
        Changed?.Invoke();
    }

    public void Restore(int healthAmount, int healthTurns, int manaAmount, int manaTurns)
    {
        health = new Pool(healthAmount, healthTurns, false);
        mana = new Pool(manaAmount, manaTurns, false);
        Changed?.Invoke();
    }

    private void HandleUnitTurnStarted(UnitStats unit, Vector3Int cell)
    {
        if (stats == null || unit != stats || (health.Turns == 0 && mana.Turns == 0)) return;

        // 남은 양을 먼저 줄인다. HealthChanged·ManaChanged를 받은 HUD가 새 현재 값과 새 남은 양을 함께 읽게 하려는 순서다
        int healthAmount = health.TakeTurnAmount();
        int manaAmount = mana.TakeTurnAmount();
        stats.Heal(healthAmount);
        stats.RestoreMana(manaAmount);

        if (stats.CurrentHealth >= stats.MaxHealth) health = default;
        if (stats.CurrentMana >= stats.MaxMana) mana = default;
        Changed?.Invoke();
    }

    private void HandleDied()
    {
        health = default;
        mana = default;
        Unsubscribe();
        Changed?.Invoke();
    }

    private void Unsubscribe()
    {
        if (turns != null) turns.UnitTurnStarted -= HandleUnitTurnStarted;
        if (stats != null) stats.Died -= HandleDied;
    }
}

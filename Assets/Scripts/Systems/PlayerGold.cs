using System;
using UnityEngine;

// 플레이어 골드. 씬을 옮겨도 유지된다 (게임을 다시 시작하면 초기화). 저장·불러오기는 PlayerPersistence가 Restore로 넣는다.
public static class PlayerGold
{
    public const int StartingGold = 30;

    public static int Amount { get; private set; } = StartingGold;
    public static event Action Changed;

    public static void Add(int amount)
    {
        if (amount <= 0)
            return;

        Amount += amount;
        PlayStats.AddGold(amount);
        Changed?.Invoke();
    }

    public static bool TrySpend(int amount)
    {
        if (amount < 0 || Amount < amount)
            return false;

        Amount -= amount;
        Changed?.Invoke();
        return true;
    }

    // 저장·씬 이동 데이터나 새 게임 시작값으로 바꾼다
    public static void Restore(int amount)
    {
        Amount = Mathf.Max(0, amount);
        Changed?.Invoke();
    }

    // Play를 누를 때마다 처음 값으로 되돌린다 (Domain Reload를 꺼도 안전하게).
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetForPlay()
    {
        Amount = StartingGold;
        Changed = null;
    }
}

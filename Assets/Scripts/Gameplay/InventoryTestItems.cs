using System;
using UnityEngine;

// 임시 지급 전용. 이 컴포넌트를 끄면 새 플레이어에게 테스트 아이템을 지급하지 않는다.
// 새 게임 시작값일 때만 PlayerPersistence가 Grant를 한 번 부른다 (씬 이동·불러오기·RETRY에는 다시 주지 않는다).
// 클래스를 고른 새 게임에도 주지 않는다. DungeonTest를 바로 실행한 테스트에서만 지급한다.
public sealed class InventoryTestItems : MonoBehaviour
{
    [Serializable]
    public struct Entry
    {
        public ItemData item;
        [Min(1)] public int count;
    }

    [SerializeField] private PlayerInventory inventory;
    [SerializeField] private Entry[] items = Array.Empty<Entry>();

    public void Grant()
    {
        if (PlayerClassSession.Selected != null)
            return;

        if (!isActiveAndEnabled || inventory == null) return;
        foreach (Entry entry in items)
        {
            if (entry.item == null) continue;
            int left = inventory.Add(entry.item, entry.count);
            if (left > 0) Debug.LogWarning($"Test inventory full: {entry.item.DisplayName} x{left}", this);
        }
    }
}

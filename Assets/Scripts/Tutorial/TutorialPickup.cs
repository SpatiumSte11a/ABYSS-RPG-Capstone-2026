using Abyss.UI;
using UnityEngine;

// 맵에 떨어진 보물(골드 주머니·물약 등). 플레이어가 이 칸에 올라서면 주고 사라진다.
// 숨겨진 길 끝에 두어 맵을 둘러보는 재미를 준다. 그림은 이 오브젝트의 SpriteRenderer에서 바꾼다.
public sealed class TutorialPickup : MonoBehaviour
{
    [SerializeField] private EntitySpawner entitySpawner;
    [SerializeField, Min(0)] private int gold = 20;
    [SerializeField] private ItemData item;
    [SerializeField, Min(1)] private int itemCount = 1;

    [Header("Look")]
    [SerializeField] private float bobAmount = 0.06f;

    private Vector3 restPosition;

    public bool IsCollected { get; private set; }

    private void Start()
    {
        restPosition = transform.position;
    }

    private void Update()
    {
        transform.position = restPosition + Vector3.up * (Mathf.Sin(Time.time * 3f) * bobAmount);

        PlayerController player = entitySpawner != null ? entitySpawner.CurrentPlayer : null;
        if (player == null || player.MovementGrid == null)
            return;

        if (player.CurrentCell != player.MovementGrid.WorldToCell(restPosition))
            return;

        Collect(player);
    }

    private void Collect(PlayerController player)
    {
        IsCollected = true;
        if (gold > 0)
        {
            PlayerGold.Add(gold);
            AbyssHUD.Notify($"Found {gold} Gold!");
        }

        if (item != null && player.TryGetComponent(out PlayerInventory inventory))
        {
            int left = inventory.Add(item, itemCount);
            if (left < itemCount)
                AbyssHUD.Notify($"Found {item.DisplayName}" + (itemCount > 1 ? $" x{itemCount}" : ""));
        }

        GameSfx.PlayUi(SfxId.Coin);
        Destroy(gameObject);
    }
}

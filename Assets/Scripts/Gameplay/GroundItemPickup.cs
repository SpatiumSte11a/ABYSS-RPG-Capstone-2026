using UnityEngine;
using UnityEngine.SceneManagement;
using Abyss.UI;

[DisallowMultipleComponent]
public sealed class GroundItemPickup : MonoBehaviour
{
    private ItemData item;
    private Grid grid;
    private Vector3Int cell;
    private SpriteRenderer spriteRenderer;
    private Transform visual;
    private PlayerController player;
    private PlayerInventory inventory;
    private FogOfWar fog;
    private Vector3 visualRestPosition;
    private bool collected;
    private bool fullNoticeShown;
    private float nextPickupCheck;

    public static void Spawn(ItemData item, Grid grid, Vector3Int cell,
        Scene scene, SpriteRenderer sourceRenderer)
    {
        if (item == null || item.icon == null || grid == null)
            return;

        GameObject root = new GameObject("GroundItem_" + item.name);
        if (scene.IsValid() && scene.isLoaded)
            SceneManager.MoveGameObjectToScene(root, scene);

        root.transform.position = grid.GetCellCenterWorld(cell);
        GroundItemPickup pickup = root.AddComponent<GroundItemPickup>();
        pickup.Initialize(item, grid, cell, sourceRenderer);
    }

    private void Initialize(ItemData droppedItem, Grid movementGrid,
        Vector3Int targetCell, SpriteRenderer sourceRenderer)
    {
        item = droppedItem;
        grid = movementGrid;
        cell = targetCell;

        GameObject visualObject = new GameObject("ItemVisual");
        visualObject.transform.SetParent(transform, false);
        visual = visualObject.transform;
        spriteRenderer = visualObject.AddComponent<SpriteRenderer>();
        spriteRenderer.sprite = item.icon;

        if (sourceRenderer != null)
        {
            spriteRenderer.sortingLayerID = sourceRenderer.sortingLayerID;
            spriteRenderer.sortingOrder = sourceRenderer.sortingOrder + 2;
        }
        else
        {
            spriteRenderer.sortingOrder = 12;
        }

        // Fit the sprite inside one dungeon cell.
        float spriteSize = Mathf.Max(item.icon.bounds.size.x, item.icon.bounds.size.y);
        float cellWidth = Vector3.Distance(grid.GetCellCenterWorld(cell),
            grid.GetCellCenterWorld(cell + Vector3Int.right));
        float cellHeight = Vector3.Distance(grid.GetCellCenterWorld(cell),
            grid.GetCellCenterWorld(cell + Vector3Int.up));
        float targetSize = Mathf.Min(cellWidth, cellHeight) * 0.55f;
        float scale = targetSize / Mathf.Max(0.001f, spriteSize);
        visual.localScale = Vector3.one * scale;

        // Compensate for different sprite pivots.
        visual.localPosition = -item.icon.bounds.center * scale;
        visualRestPosition = visual.localPosition;
        fog = FindFirstObjectByType<FogOfWar>();
        spriteRenderer.enabled = fog == null || !fog.isActiveAndEnabled ||
            fog.DebugRevealAll || fog.IsCellVisible(cell);
    }

    private void Update()
    {
        if (collected || item == null || grid == null || visual == null)
            return;

        UpdateVisual();
        if (player == null)
        {
            player = FindFirstObjectByType<PlayerController>();
            inventory = player != null ? player.GetComponent<PlayerInventory>() : null;
        }

        if (player == null || inventory == null || !player.isActiveAndEnabled ||
            player.MovementGrid != grid)
            return;

        if (player.CurrentCell != cell)
        {
            fullNoticeShown = false;
            return;
        }

        // Wait until the player physically arrives.
        Vector3 center = grid.GetCellCenterWorld(cell);
        if (Vector2.Distance(player.transform.position, center) > 0.12f)
            return;
        if (player.TryGetComponent(out UnitStats playerStats) && playerStats.IsDead)
            return;
        if (player.TryGetComponent(out PlayerPersistence persistence) && !persistence.IsRestored)
            return;
        if (Time.unscaledTime < nextPickupCheck)
            return;

        nextPickupCheck = Time.unscaledTime + 0.35f;
        TryCollect();
    }

    private void UpdateVisual()
    {
        if (spriteRenderer == null)
            return;

        spriteRenderer.enabled = fog == null || !fog.isActiveAndEnabled ||
            fog.DebugRevealAll || fog.IsCellVisible(cell);
        if (!spriteRenderer.enabled)
            return;

        float bob = Mathf.Sin(Time.time * 3f) * 0.045f;
        visual.localPosition = visualRestPosition + Vector3.up * bob;
    }

    private void TryCollect()
    {
        if (collected || inventory == null)
            return;

        int remaining = inventory.Add(item, 1);
        if (remaining > 0)
        {
            if (!fullNoticeShown)
            {
                AbyssHUD.Notify("Inventory full. Item remains on the ground.");
                fullNoticeShown = true;
                Debug.Log("[Ground Loot] Inventory full. " + item.name + " remains on the ground.");
            }
            return;
        }

        collected = true;
        GameSfx.Play(SfxId.ItemPickup);
        AbyssHUD.Notify("Picked up: " + item.DisplayName);
        Debug.Log("[Ground Loot] Collected " + item.name);
        Destroy(gameObject);
    }
}

using System;
using System.Collections.Generic;
using Abyss.UI;
using UnityEngine;
using UnityEngine.Tilemaps;

// Interaction with existing PropTile assets. Chest contents are rolled on first open,
// not granted directly. Breakable prop rewards are granted only after destruction.
public sealed class PlayerPropInteractor : MonoBehaviour
{
    [Serializable]
    public sealed class ChestLootEntry
    {
        public PropTile chest;
        public ItemData item;
        [Min(1)] public int count = 1;
        [Range(0f, 1f)] public float probability = 1f;
    }

    [Serializable]
    public sealed class ClassEquipmentPool
    {
        public SkillClass classId;
        public ItemData[] bronze = Array.Empty<ItemData>();
        public ItemData[] silver = Array.Empty<ItemData>();
        public ItemData[] diamond = Array.Empty<ItemData>();
        public ItemData[] emerald = Array.Empty<ItemData>();
        public ItemData[] gold = Array.Empty<ItemData>();
    }

    // Existing serialized field retained for compatibility with the original Player.prefab.
    [Header("Optional loot for the three chest types")]
    [SerializeField] private ChestLootEntry[] chestLoot = Array.Empty<ChestLootEntry>();

    [Header("ABYSS demo chest tables")]
    [SerializeField] private PropTile chest01;
    [SerializeField] private PropTile chest02;
    [SerializeField] private PropTile chest03;
    [SerializeField] private ItemData[] foodPool = Array.Empty<ItemData>();
    [SerializeField] private ClassEquipmentPool[] classEquipment = Array.Empty<ClassEquipmentPool>();
    [SerializeField, Range(0f, 1f)] private float chest01FoodChance = 1f;
    [SerializeField, Range(0f, 1f)] private float chest02FoodChance = .50f;
    [SerializeField, Range(0f, 1f)] private float chest02BronzeChance = .10f;
    [SerializeField, Range(0f, 1f)] private float chest03FoodChance = .70f;
    [SerializeField, Range(0f, 1f)] private float chest03SilverChance = .25f;
    [Tooltip("다른 층에서 쓰는 상자 (예: 4층 사막 상자). Chest 02와 같은 음식·장비 확률을 쓰고, 물약은 Chest Loot에서 이 타일로 정한다")]
    [SerializeField] private PropTile[] extraChestTiles = Array.Empty<PropTile>();

    // ABYSS_BOX_TOP_LINKS_V1: caps are visual-only and owned by their exact base.
    [Serializable]
    public sealed class BoxTopLink
    {
        public PropTile baseTile;
        public PropTile topTile;
    }

    [SerializeField] private BoxTopLink[] boxTopLinks = Array.Empty<BoxTopLink>();

    [Header("ABYSS demo breakable rewards")]
    [SerializeField] private PropTile[] barrelTiles = Array.Empty<PropTile>();
    [SerializeField] private PropTile[] boxTiles = Array.Empty<PropTile>();
    [SerializeField, Range(0f, 1f)] private float barrelGoldChance = .15f;
    [SerializeField, Min(0)] private int barrelGoldMin = 2;
    [SerializeField, Min(0)] private int barrelGoldMax = 8;
    [SerializeField, Range(0f, 1f)] private float boxFoodChance = .10f;

    [SerializeField] private ItemData[] smallPotionPool = Array.Empty<ItemData>();
    [SerializeField, Range(0f, 1f)] private float barrelPotionChance = .15f;
    [SerializeField, Range(0f, 1f)] private float boxPotionChance = .12f;
    [SerializeField, Range(0f, 1f)] private float boxBronzeChance = .06f;
    [SerializeField, Range(0f, 1f)] private float boxSilverChance = .02f;
    [SerializeField] private PropTile[] chest01Variants = Array.Empty<PropTile>();
    [SerializeField] private PropTile[] chest02Variants = Array.Empty<PropTile>();
    [SerializeField] private PropTile[] chest03Variants = Array.Empty<PropTile>();
    [SerializeField, Range(0f, 1f)] private float chest01BronzeChance = .20f;
    [SerializeField, Range(0f, 1f)] private float chest01SilverChance = .05f;
    [SerializeField, Range(0f, 1f)] private float chest02SilverChance = .20f;
    [SerializeField, Range(0f, 1f)] private float chest02GoldChance = .10f;
    [SerializeField, Range(0f, 1f)] private float chest02EmeraldChance = .03f;
    [SerializeField, Range(0f, 1f)] private float chest03BronzeChance = .45f;
    [SerializeField, Range(0f, 1f)] private float chest03GoldChance = .20f;
    [SerializeField, Range(0f, 1f)] private float chest03EmeraldChance = .08f;
    [SerializeField, Range(0f, 1f)] private float chest03DiamondChance = .01f;

    // 물약은 지금 HP·MP가 낮을수록 잘 나온다 (아슬아슬할 때 숨통을 틔워 주고, 여유로울 때는 거의 안 나온다).
    //  필요도 = 1 - (지금 / 최대). 확률 = Lerp(가득 찼을 때, 죽기 직전, 필요도^곡선). 곡선이 크면 정말 위험할 때만 확 오른다.
    //  체력 물약은 HP, 마나 물약은 MP를 본다. 상자는 열 때, 박스는 부술 때의 상태로 정한다.
    [Header("Potion drops follow the player's HP / MP")]
    [Tooltip("상자 Chest Loot의 물약 확률(probability)에 곱하는 값: HP·MP가 가득 찼을 때")]
    [SerializeField, Range(0f, 1f)] private float chestPotionAtFullMultiplier = .2f;
    [Tooltip("죽기 직전에는 상자 물약이 적어도 이 확률로 나온다 (원래 확률이 더 높으면 그 값)")]
    [SerializeField, Range(0f, 1f)] private float chestPotionNearDeathChance = .9f;
    [Tooltip("박스를 부술 때 나오는 작은 물약")]
    [SerializeField] private ItemData boxHealthPotion;
    [SerializeField] private ItemData boxManaPotion;
    [SerializeField, Range(0f, 1f)] private float boxPotionAtFullChance = .02f;
    [SerializeField, Range(0f, 1f)] private float boxPotionNearDeathChance = .6f;
    [Tooltip("1 = 깎인 만큼 고르게 오른다, 2 = 반쯤 깎여도 조금, 거의 죽어 갈 때 크게 오른다")]
    [SerializeField, Range(0.5f, 4f)] private float potionNeedCurve = 2f;
    // ABYSS_LOOT_EXPANSION_V2
    private struct PropKey : IEquatable<PropKey>
    {
        public readonly Tilemap Map;
        public readonly Vector3Int Anchor;
        public PropKey(Tilemap map, Vector3Int anchor) { Map = map; Anchor = anchor; }
        public bool Equals(PropKey other) => Map == other.Map && Anchor == other.Anchor;
        public override bool Equals(object other) => other is PropKey key && Equals(key);
        public override int GetHashCode() => ((Map != null ? Map.GetHashCode() : 0) * 397) ^ Anchor.GetHashCode();
    }

    private struct FoundProp
    {
        public Tilemap Map;
        public Vector3Int Anchor;
        public PropTile Tile;
    }

    private static readonly Dictionary<PropKey, int> RemainingHits = new();
    private static readonly HashSet<PropKey> OpenedChests = new();
    private static readonly Dictionary<PropKey, List<ChestStack>> ChestContents = new();
    // Town storage uses scene + tilemap hierarchy + anchor, never a live scene reference.
    private static readonly Dictionary<string, List<ChestStack>> TownChestContents = new();
    private static readonly List<GameObject> OpenedVisuals = new();
    // Tutorial props (DungeonLootTutorial) that always drop something when broken.
    private static readonly HashSet<PropKey> GuaranteedLoot = new();
    private static DungeonMap lastGeneration;

    // A chest stack belongs to the chest, not the player inventory.
    public sealed class ChestStack
    {
        public ItemData Item { get; }
        public int Count { get; internal set; }
        // 가방에서 넣어 둔 장비의 랜덤 추가 능력치. 상자에서 처음 나온 장비는 null(꺼낼 때 굴린다)
        public EquipmentRolls Rolls { get; internal set; }
        // Generate affixes when contents are created; preserve or migrate existing contents
        public ChestStack(ItemData item, int count) : this(item, count, null) { }
        public ChestStack(ItemData item, int count, EquipmentRolls rolls)
        {
            Item = item;
            Count = count;
            Rolls = EquipmentAffixes.Ensure(item, rolls);
        }
    }

    private PropKey activeChest;
    private bool hasActiveChest;
    private List<ChestStack> activeContents;
    private PlayerInventory activeInventory;

    public IReadOnlyList<ChestStack> ActiveContents => activeContents;

    private static readonly string[] Layers =
    {
        "Props", "OpaqueProps", "Walls", "GroundDecor", "Decoration", "Decorations", "Overlays", "DecorationsTop"
    };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetForPlay()
    {
        TownChestContents.Clear();
        RemainingHits.Clear();
        OpenedChests.Clear();
        ChestContents.Clear();
        OpenedVisuals.Clear();
        GuaranteedLoot.Clear();
        lastGeneration = null;
    }

    // A newly generated DungeonMap reuses the scene Tilemaps and their cell coordinates.
    // Stale chest entries must not carry over to the newly generated room at that cell.
    private static void CheckGeneration()
    {
        DungeonBuilder builder = FindAnyObjectByType<DungeonBuilder>();
        DungeonMap current = builder != null ? builder.CurrentMap : null;
        if (current == null || ReferenceEquals(current, lastGeneration)) return;
        lastGeneration = current;
        RemainingHits.Clear();
        OpenedChests.Clear();
        ChestContents.Clear();
        GuaranteedLoot.Clear();
        foreach (GameObject visual in OpenedVisuals)
            if (visual != null) UnityEngine.Object.Destroy(visual);
        OpenedVisuals.Clear();
    }

    // Check a painted cell first, then resolve a virtual footprint of a tall box.
    private bool TryFind(Vector3Int clickedCell, out FoundProp found)
    {
        CheckGeneration();
        found = default;
        PlayerController player = GetComponent<PlayerController>();
        Grid grid = player != null ? player.MovementGrid : null;
        Tilemap[] maps = FindObjectsByType<Tilemap>();

        foreach (string layer in Layers)
        {
            foreach (Tilemap map in maps)
            {
                if (!Matches(map, layer, grid)) continue;
                if (map.GetTile(clickedCell) is PropTile direct && direct.interaction != PropInteractionKind.None)
                {
                    found = new FoundProp { Map = map, Anchor = clickedCell, Tile = direct };
                    return true;
                }
            }
        }

        foreach (string layer in Layers)
        {
            foreach (Tilemap map in maps)
            {
                if (!Matches(map, layer, grid)) continue;
                for (int y = -1; y <= 1; y++)
                    for (int x = -1; x <= 1; x++)
                    {
                        Vector3Int anchor = clickedCell + new Vector3Int(x, y, 0);
                        if (map.GetTile(anchor) is not PropTile candidate ||
                            candidate.interaction == PropInteractionKind.None ||
                            candidate.additionalFootprintCells == null) continue;
                        // A linked cap is visual only: only the Props base can be hit.
                        if (GetLinkedTop(candidate) != null) continue;
                        foreach (Vector2Int offset in candidate.additionalFootprintCells)
                        {
                            if (anchor + new Vector3Int(offset.x, offset.y, 0) != clickedCell) continue;
                            found = new FoundProp { Map = map, Anchor = anchor, Tile = candidate };
                            return true;
                        }
                    }
            }
        }
        return false;
    }

    private static bool Matches(Tilemap map, string name, Grid grid)
    {
        if (map == null || !map.gameObject.activeInHierarchy || map.name != name) return false;
        return grid == null || map.GetComponentInParent<Grid>() == grid;
    }

    // Tutorial: the breakable painted at this anchor always drops loot (box: food, barrel: gold).
    public void GuaranteeLootAt(Tilemap map, Vector3Int anchor)
    {
        CheckGeneration();
        GuaranteedLoot.Add(new PropKey(map, anchor));
    }

    public bool IsBreakable(Vector3Int cell) =>
        TryFind(cell, out FoundProp found) && found.Tile.interaction == PropInteractionKind.Breakable;

    public bool IsChest(Vector3Int cell) =>
        TryFind(cell, out FoundProp found) && found.Tile.interaction == PropInteractionKind.Chest;

    private static PropKey GroupKey(FoundProp found, out Vector3Int otherCell)
    {
        otherCell = found.Anchor;
        Tilemap map = found.Map;
        PropTile tile = found.Tile;

        if (tile.groupPart == PropGroupPart.HorizontalLeft)
        {
            Vector3Int other = found.Anchor + Vector3Int.right;
            if (map.GetTile(other) is PropTile right &&
                right.interaction == PropInteractionKind.Breakable &&
                right.groupPart == PropGroupPart.HorizontalRight)
                otherCell = other;
            return new PropKey(map, found.Anchor);
        }
        if (tile.groupPart == PropGroupPart.HorizontalRight)
        {
            Vector3Int left = found.Anchor + Vector3Int.left;
            if (map.GetTile(left) is PropTile leftTile &&
                leftTile.interaction == PropInteractionKind.Breakable &&
                leftTile.groupPart == PropGroupPart.HorizontalLeft)
            {
                otherCell = left;
                return new PropKey(map, left);
            }
        }
        return new PropKey(map, found.Anchor);
    }

    public bool Hit(Vector3Int clickedCell)
    {
        if (!TryFind(clickedCell, out FoundProp found) ||
            found.Tile.interaction != PropInteractionKind.Breakable) return false;

        PropKey group = GroupKey(found, out Vector3Int partner);
        PropTile anchorTile = group.Map.GetTile(group.Anchor) as PropTile;
        int totalHits = anchorTile != null ? Mathf.Max(1, anchorTile.hitsToBreak) :
            Mathf.Max(1, found.Tile.hitsToBreak);
        int remaining = RemainingHits.TryGetValue(group, out int previous) ? previous : totalHits;
        remaining--;

        if (remaining > 0)
        {
            RemainingHits[group] = remaining;
            GameSfx.Play(SfxId.BoxHit);
            AbyssHUD.Notify($"{found.Tile.name}: {remaining} hit(s) remaining");
            return true;
        }

        RemainingHits.Remove(group);
        bool guaranteed = GuaranteedLoot.Remove(group);
        // Two-cell-wide boxes are one object: a single destruction roll, not two.
        PropTile destroyedTile = anchorTile != null ? anchorTile : found.Tile;
        // Snapshot both bases BEFORE deleting tiles. This also handles horizontal pairs.
        PropTile clickedBase = found.Map.GetTile(found.Anchor) as PropTile;
        PropTile partnerBase = partner != found.Anchor
            ? found.Map.GetTile(partner) as PropTile
            : null;

        // Only remove the matched cap from Overlays at Y+1, NEVER another Props or Walls tile.
        RemoveMatchedTop(found.Map, found.Anchor, clickedBase);
        if (partner != found.Anchor)
            RemoveMatchedTop(found.Map, partner, partnerBase);

        found.Map.SetTile(found.Anchor, null);
        if (partner != found.Anchor)
            found.Map.SetTile(partner, null);
        RefreshStaticCollisions();
        GameSfx.Play(SfxId.BoxBreak);
        RollBreakableReward(destroyedTile, guaranteed, found.Map.gameObject.scene.name);
        return true;
    }

    // ── Alt 정보 표시용 (읽기만 한다. 남은 타격 수, 열린 상자, 타일을 바꾸지 않는다) ─────────────

    public struct PropInfo
    {
        public PropInteractionKind Kind;
        public string Name;
        public int HitsLeft;
        public int HitsTotal;
        public bool Opened;
    }

    // 테두리를 겹쳐 그릴 소품 그림 하나 (소품 본체, 또는 위 칸에 따로 그린 뚜껑)
    public struct PropOutline
    {
        public Vector3Int Cell;
        public PropInteractionKind Kind;
        public bool Opened;
        public Sprite Sprite;
        public Vector3 Position;
        public Vector3 Scale;
        public Tilemap Map;
    }

    // 마우스를 올린 칸의 소품 이름과 상태. 소품이 없으면 false
    public bool TryDescribe(Vector3Int cell, out PropInfo info)
    {
        info = default;
        if (!TryFind(cell, out FoundProp found)) return false;
        info.Kind = found.Tile.interaction;
        info.Name = DisplayName(found.Tile);
        if (info.Kind == PropInteractionKind.Breakable)
        {
            // Hit과 같은 계산: 묶인 큰 상자는 기준 칸의 타격 수를 함께 쓴다
            PropKey group = GroupKey(found, out _);
            PropTile anchorTile = group.Map.GetTile(group.Anchor) as PropTile;
            info.HitsTotal = anchorTile != null ? Mathf.Max(1, anchorTile.hitsToBreak) : Mathf.Max(1, found.Tile.hitsToBreak);
            info.HitsLeft = RemainingHits.TryGetValue(group, out int left) ? left : info.HitsTotal;
        }
        else
        {
            info.Opened = OpenedChests.Contains(new PropKey(found.Map, found.Anchor));
        }
        return true;
    }

    // area 안의 상자·부술 수 있는 소품 그림을 모두 모은다 (위 칸의 뚜껑 그림 포함)
    public void CollectOutlines(BoundsInt area, List<PropOutline> results)
    {
        results.Clear();
        CheckGeneration();
        PlayerController player = GetComponent<PlayerController>();
        Grid grid = player != null ? player.MovementGrid : null;
        Tilemap[] maps = FindObjectsByType<Tilemap>();

        foreach (string layer in Layers)
        {
            foreach (Tilemap map in maps)
            {
                if (!Matches(map, layer, grid)) continue;
                foreach (Vector3Int cell in area.allPositionsWithin)
                {
                    if (map.GetTile(cell) is not PropTile tile || tile.interaction == PropInteractionKind.None) continue;
                    bool opened = tile.interaction == PropInteractionKind.Chest &&
                        OpenedChests.Contains(new PropKey(map, cell));
                    AddOutline(results, map, cell, cell, tile.interaction, opened);

                    PropTile top = GetLinkedTop(tile);
                    if (top == null) continue;
                    Grid mapGrid = map.GetComponentInParent<Grid>();
                    if (mapGrid == null) continue;
                    Vector3Int capCell = cell + Vector3Int.up;
                    foreach (Tilemap topMap in mapGrid.GetComponentsInChildren<Tilemap>())
                    {
                        if (topMap == map || (topMap.name != "Overlays" && topMap.name != "DecorationsTop")) continue;
                        TileBase painted = topMap.GetTile(capCell);
                        if (painted == top || (painted != null && top.sprite != null && topMap.GetSprite(capCell) == top.sprite))
                            AddOutline(results, topMap, capCell, cell, tile.interaction, opened);
                    }
                }
            }
        }
    }

    private static void AddOutline(List<PropOutline> results, Tilemap map, Vector3Int drawnCell, Vector3Int propCell,
        PropInteractionKind kind, bool opened)
    {
        Sprite sprite = map.GetSprite(drawnCell);
        if (sprite == null) return;
        Matrix4x4 tileMatrix = map.GetTransformMatrix(drawnCell);
        results.Add(new PropOutline
        {
            Cell = propCell,
            Kind = kind,
            Opened = opened,
            Sprite = sprite,
            Position = map.GetCellCenterWorld(drawnCell) + map.transform.TransformVector(tileMatrix.GetColumn(3)),
            Scale = Vector3.Scale(map.transform.lossyScale, tileMatrix.lossyScale),
            Map = map
        });
    }

    // "Desert_Barrel_Large_Closed_PropTile" → "Barrel". 종류를 알 수 없으면 일반 이름
    private static string DisplayName(PropTile tile)
    {
        string name = tile != null ? tile.name : "";
        if (name.Contains("Chest")) return "Chest";
        if (name.Contains("Barrel")) return "Barrel";
        if (name.Contains("Minecart")) return "Minecart";
        if (name.Contains("Box")) return "Box";
        return tile != null && tile.interaction == PropInteractionKind.Chest ? "Chest" : "Breakable Object";
    }

    private PropTile GetLinkedTop(PropTile baseTile)
    {
        if (baseTile == null || boxTopLinks == null) return null;
        foreach (BoxTopLink link in boxTopLinks)
            if (link != null && link.baseTile == baseTile)
                return link.topTile;
        return null;
    }

    private void RemoveMatchedTop(Tilemap baseMap, Vector3Int baseCell, PropTile baseTile)
    {
        PropTile topTile = GetLinkedTop(baseTile);
        if (topTile == null || baseMap == null) return;
        Grid grid = baseMap.GetComponentInParent<Grid>();
        if (grid == null) return;

        Vector3Int capCell = baseCell + Vector3Int.up;
        foreach (Tilemap topMap in grid.GetComponentsInChildren<Tilemap>(true))
        {
            if (topMap == baseMap ||
                (topMap.name != "Overlays" && topMap.name != "DecorationsTop"))
                continue;

            // Covers both new Top PropTiles and legacy plain Tile caps with the same Sprite.
            // A different decoration / another box / a Wall is NOT removed.
            TileBase painted = topMap.GetTile(capCell);
            if (painted == topTile ||
                (painted != null && topTile.sprite != null && topMap.GetSprite(capCell) == topTile.sprite))
            {
                topMap.SetTile(capCell, null);
                return;
            }
        }
    }

    private void RollBreakableReward(PropTile tile, bool guaranteed, string sceneName)
    {
        bool any = false;
        if (Contains(barrelTiles, tile))
        {
            if (Roll(guaranteed ? 1f : barrelGoldChance))
            {
                int min = Mathf.Max(0, barrelGoldMin);
                int max = Mathf.Max(min, barrelGoldMax);
                int amount = UnityEngine.Random.Range(min, max + 1);
                if (amount > 0)
                {
                    PlayerGold.Add(amount);
                    AbyssHUD.Notify($"Barrel destroyed: +{amount} Gold.");
                    any = true;
                }
            }
            if (Roll(barrelPotionChance))
                any |= GrantBreakableItem(PickRandom(smallPotionPool), "Barrel");
            if (!any) AbyssHUD.Notify("Barrel destroyed. Nothing found.");
            return;
        }

        if (Contains(boxTiles, tile))
        {
            // 위험할수록 물약이 먼저 나온다. 박스 하나에서는 하나만 나온다 (체력 물약 → 마나 물약 → 음식)
            ItemData potion = RollBoxPotion();
            if (potion != null)
            {
                PlayerInventory bag = GetComponent<PlayerInventory>();
                if (bag != null && bag.Add(potion, 1) == 0)
                {
                    GameSfx.Play(SfxId.ItemPickup);
                    AbyssHUD.Notify($"Box destroyed: +1 {potion.DisplayName}.");
                    return;
                }
            }
            if (Roll(guaranteed ? 1f : boxFoodChance))
                any |= GrantBreakableItem(PickRandom(foodPool), "Box");
            if (Roll(boxPotionChance))
                any |= GrantBreakableItem(PickRandom(smallPotionPool), "Box");
            int floorIndex = EconomyV5FloorIndex(sceneName);
            float bronzeChance = floorIndex < 0 ? boxBronzeChance : EconomyV5BoxGearPercent(floorIndex, 0) / 100f;
            float silverChance = floorIndex < 0 ? boxSilverChance : EconomyV5BoxGearPercent(floorIndex, 1) / 100f;
            if (Roll(bronzeChance))
                any |= GrantBreakableItem(PickTierGear("Bronze"), "Box");
            if (Roll(silverChance))
                any |= GrantBreakableItem(PickTierGear("Silver"), "Box");
            if (!any) AbyssHUD.Notify("Box destroyed. Nothing found.");
            return;
        }
        AbyssHUD.Notify("Prop destroyed (no loot profile).");
    }

    private static bool Contains(PropTile[] array, PropTile item)
    {
        if (array == null || item == null) return false;
        foreach (PropTile candidate in array)
            if (candidate == item) return true;
        return false;
    }

    private static bool Roll(float probability)
    {
        probability = Mathf.Clamp01(probability);
        return probability >= 1f || (probability > 0f && UnityEngine.Random.value < probability);
    }

    private static ItemData PickRandom(ItemData[] options)
    {
        if (options == null || options.Length == 0) return null;
        int available = 0;
        foreach (ItemData candidate in options)
            if (candidate != null) available++;
        if (available == 0) return null;
        int index = UnityEngine.Random.Range(0, available);
        foreach (ItemData candidate in options)
        {
            if (candidate == null) continue;
            if (index-- == 0) return candidate;
        }
        return null;
    }

    // Opens the existing chest inventory window; opening does NOT heal HP or MP.
    public bool Open(Vector3Int cell)
    {
        if (ChestInventoryWindow.IsOpen ||
            !TryFind(cell, out FoundProp found) ||
            found.Tile.interaction != PropInteractionKind.Chest)
            return false;

        if (TurnManager.Instance != null && TurnManager.Instance.IsInCombat)
        {
            AbyssHUD.Notify("Cannot open chests during combat.");
            return false;
        }

        PlayerInventory inventory = GetComponent<PlayerInventory>();
        if (inventory == null)
        {
            Debug.LogError("Chest interaction needs PlayerInventory on Player.", this);
            return false;
        }

        PropKey key = new PropKey(found.Map, found.Anchor);
        string townKey = TownKey(found.Map, found.Anchor);
        bool firstOpen = townKey != null
            ? !TownChestContents.TryGetValue(townKey, out List<ChestStack> contents)
            : !ChestContents.TryGetValue(key, out contents);
        if (firstOpen)
        {
            contents = townKey != null ? new List<ChestStack>() : RollChestLoot(found.Tile, found.Map.gameObject.scene.name);
            // Retain the generated contents even if opening the UI fails
            if (townKey != null) TownChestContents.Add(townKey, contents);
            else ChestContents.Add(key, contents);
        }

        activeChest = key;
        hasActiveChest = true;
        activeContents = contents;
        activeInventory = inventory;

        if (!ChestInventoryWindow.Show(this, inventory))
        {
            ChestWindowClosed();
            return false;
        }
        GameSfx.Play(SfxId.ChestOpen);
        if (townKey == null && OpenedChests.Add(key)) MarkChestOpened(found);
        AbyssHUD.Notify("Chest inventory opened.");
        return true;
    }

    private static string TownKey(Tilemap map, Vector3Int anchor)
    {
        if (map == null || map.gameObject.scene.name != "Town") return null;
        string hierarchy = map.name;
        for (Transform parent = map.transform.parent; parent != null; parent = parent.parent)
            hierarchy = parent.name + "/" + hierarchy;
        return "Town/" + hierarchy + ":" + anchor.x + "," + anchor.y + "," + anchor.z;
    }

    public static List<TownChestSnapshot> CaptureTownChests()
    {
        var result = new List<TownChestSnapshot>();
        foreach (var pair in TownChestContents)
        {
            var items = new ItemStack[pair.Value.Count];
            for (int i = 0; i < items.Length; i++)
            {
                ChestStack stack = pair.Value[i];
                items[i] = new ItemStack(stack.Item, stack.Count, stack.Rolls?.Clone());
            }
            result.Add(new TownChestSnapshot { Key = pair.Key, Items = items });
        }
        return result;
    }

    public static void RestoreTownChests(IReadOnlyList<TownChestSnapshot> saved)
    {
        TownChestContents.Clear();
        if (saved == null) return;
        foreach (TownChestSnapshot chest in saved)
        {
            if (chest == null || string.IsNullOrEmpty(chest.Key) || !chest.Key.StartsWith("Town/")) continue;
            var items = new List<ChestStack>();
            foreach (ItemStack stack in chest.Items ?? Array.Empty<ItemStack>())
                if (stack != null && stack.Item != null && stack.Count > 0)
                    items.Add(new ChestStack(stack.Item, stack.Count, stack.Rolls?.Clone()));
            TownChestContents[chest.Key] = items;
        }
    }

    // ABYSS_ECONOMY_V5_FLOOR_LOOT_BEGIN
    // Chest equipment rolls are independent; food and adaptive potions keep their existing settings.
    private static readonly int[,,] EconomyV5ChestGear = {
        { {15,0,0,0,0}, {25,8,0,0,0}, {35,15,3,0,0} },
        { {20,3,0,0,0}, {30,12,3,0,0}, {40,22,8,1,0} },
        { {20,5,0,0,0}, {35,20,10,3,0}, {45,32,20,8,1} },
        { {20,10,2,0,0}, {30,25,15,5,0}, {40,35,25,10,2} },
        { {15,15,5,1,0}, {25,30,20,8,1}, {35,40,30,15,4} }
    };
    private static readonly int[,] EconomyV5BoxGear = { {4,0}, {6,1}, {6,2}, {5,4}, {4,6} };
    private static readonly string[] EconomyV5GearNames = { "Bronze", "Silver", "Gold", "Emerald", "Diamond" };

    public static int EconomyV5FloorIndex(string sceneName)
    {
        switch (sceneName)
        {
            case "SlimeForest": return 0;
            case "DungeonFloor01_Goblins": return 1;
            case "DungeonTest": return 2;
            case "DungeonFloor03_Golems": return 3;
            case "DungeonFloor04_Desert": return 4;
            default: return -1;
        }
    }

    public static int EconomyV5ChestGearPercent(int floorIndex, int chestIndex, int tierIndex)
    {
        if (floorIndex < 0 || floorIndex >= 5 || chestIndex < 0 || chestIndex >= 3 || tierIndex < 0 || tierIndex >= 5) return -1;
        return EconomyV5ChestGear[floorIndex, chestIndex, tierIndex];
    }

    public static int EconomyV5BoxGearPercent(int floorIndex, int tierIndex)
    {
        if (floorIndex < 0 || floorIndex >= 5 || tierIndex < 0 || tierIndex >= 2) return -1;
        return EconomyV5BoxGear[floorIndex, tierIndex];
    }

    // ABYSS_ECONOMY_V5_FLOOR_LOOT_END

    private List<ChestStack> RollChestLoot(PropTile tile, string sceneName)
    {
        var rolled = new List<ChestStack>();
        PropTile template = ResolveChestTemplate(tile);

        // Colored chests inherit legacy entries from their matching template.
        // Desert chests use their own potion entries but the Chest 02 food and gear rates.
        foreach (ChestLootEntry entry in chestLoot)
        {
            if (entry == null || entry.item == null || entry.count <= 0 ||
                (entry.chest != tile && entry.chest != template))
                continue;

            float chance = entry.probability;
            if (IsPotion(entry.item))
            {
                chance = NeedChance(
                    NeedFor(entry.item),
                    entry.probability * chestPotionAtFullMultiplier,
                    Mathf.Max(entry.probability, chestPotionNearDeathChance));
            }

            if (Roll(chance))
            {
                // Equipment instances are independent even if a loot entry has count > 1
                if (entry.item.category == ItemCategory.Equipment && entry.item.StackLimit == 1)
                {
                    for (int i = 0; i < entry.count; i++) rolled.Add(new ChestStack(entry.item, 1));
                }
                else rolled.Add(new ChestStack(entry.item, entry.count));
            }
        }

        int floorIndex = EconomyV5FloorIndex(sceneName);
        int chestIndex = template == chest01 ? 0 :
            (template == chest02 || Contains(extraChestTiles, tile)) ? 1 :
            template == chest03 ? 2 : -1;
        if (floorIndex >= 0 && chestIndex >= 0)
        {
            // Leave the existing food and adaptive-potion rolls intact. Roll each equipment tier separately.
            float foodChance = chestIndex == 0 ? chest01FoodChance : chestIndex == 1 ? chest02FoodChance : chest03FoodChance;
            AddFood(rolled, foodChance);
            for (int tierIndex = 0; tierIndex < EconomyV5GearNames.Length; tierIndex++)
                AddTierGear(rolled, EconomyV5GearNames[tierIndex], EconomyV5ChestGearPercent(floorIndex, chestIndex, tierIndex) / 100f);
            Debug.Log("[Economy V5 Loot] " + sceneName + " chest=" + (chestIndex + 1) + ": " +
                (rolled.Count == 0 ? "empty" : string.Join(", ", rolled.ConvertAll(stack => stack.Item.name + " x" + stack.Count))), this);
            return rolled;
        }

        if (template == chest01)
        {
            AddFood(rolled, chest01FoodChance);
            AddTierGear(rolled, "Bronze", chest01BronzeChance);
            AddTierGear(rolled, "Silver", chest01SilverChance);
        }
        else if (template == chest02 || Contains(extraChestTiles, tile))
        {
            AddFood(rolled, chest02FoodChance);
            AddTierGear(rolled, "Bronze", chest02BronzeChance);
            AddTierGear(rolled, "Silver", chest02SilverChance);
            AddTierGear(rolled, "Gold", chest02GoldChance);
            AddTierGear(rolled, "Emerald", chest02EmeraldChance);
        }
        else if (template == chest03)
        {
            AddFood(rolled, chest03FoodChance);
            AddTierGear(rolled, "Bronze", chest03BronzeChance);
            AddTierGear(rolled, "Silver", chest03SilverChance);
            AddTierGear(rolled, "Gold", chest03GoldChance);
            AddTierGear(rolled, "Emerald", chest03EmeraldChance);
            AddTierGear(rolled, "Diamond", chest03DiamondChance);
        }

        return rolled;
    }

    private PropTile ResolveChestTemplate(PropTile tile)
    {
        if (tile == chest01 || Contains(chest01Variants, tile)) return chest01;
        if (tile == chest02 || Contains(chest02Variants, tile)) return chest02;
        if (tile == chest03 || Contains(chest03Variants, tile)) return chest03;
        return tile;
    }

    private bool GrantBreakableItem(ItemData item, string source)
    {
        if (item == null) return false;
        PlayerInventory inventory = GetComponent<PlayerInventory>();
        if (inventory == null) return false;
        if (inventory.Add(item, 1) != 0)
        {
            AbyssHUD.Notify(source + " destroyed: inventory full; loot not collected.");
            return true;
        }
        AbyssHUD.Notify(source + " destroyed: +1 " + item.DisplayName + ".");
        return true;
    }

    private void AddTierGear(List<ChestStack> contents, string tier, float probability)
    {
        if (!Roll(probability)) return;
        ItemData item = PickTierGear(tier);
        if (item != null) contents.Add(new ChestStack(item, 1));
    }

    private ItemData PickTierGear(string tier)
    {
        PlayerClassSetup setup = GetComponent<PlayerClassSetup>();
        PlayerClassDefinition definition = setup != null ? setup.Definition : null;
        if (definition == null) definition = PlayerClassSession.Selected;
        ClassEquipmentPool pool = null;
        if (definition != null)
        {
            foreach (ClassEquipmentPool candidate in classEquipment)
                if (candidate != null && candidate.classId == definition.classId)
                {
                    pool = candidate;
                    break;
                }
        }
        // Direct dungeon tests without class selection still get varied equipment.
        if (pool == null && classEquipment != null && classEquipment.Length > 0)
            pool = classEquipment[UnityEngine.Random.Range(0, classEquipment.Length)];
        if (pool == null) return null;
        ItemData[] options;
        switch (tier)
        {
            case "Bronze": options = pool.bronze; break;
            case "Silver": options = pool.silver; break;
            case "Gold": options = pool.gold; break;
            case "Emerald": options = pool.emerald; break;
            case "Diamond": options = pool.diamond; break;
            default: return null;
        }
        return PickRandom(options);
    }

    // ---------------------------------------------------------------- HP·MP에 따른 물약 확률

    private ItemData RollBoxPotion()
    {
        if (boxHealthPotion != null && Roll(NeedChance(NeedFor(boxHealthPotion), boxPotionAtFullChance, boxPotionNearDeathChance)))
            return boxHealthPotion;
        if (boxManaPotion != null && Roll(NeedChance(NeedFor(boxManaPotion), boxPotionAtFullChance, boxPotionNearDeathChance)))
            return boxManaPotion;
        return null;
    }

    private static bool IsPotion(ItemData item) =>
        item != null && item.CanUse && (item.healAmount > 0 || item.manaAmount > 0);

    // 0 = 가득 참(필요 없음), 1 = 바닥(가장 필요). 체력 물약은 HP, 마나 물약은 MP, 둘 다 채우면 더 부족한 쪽
    private float NeedFor(ItemData potion)
    {
        UnitStats stats = GetComponent<UnitStats>();
        if (stats == null || potion == null) return 0f;
        float hpNeed = stats.MaxHealth > 0 ? 1f - (float)stats.CurrentHealth / stats.MaxHealth : 0f;
        float mpNeed = stats.MaxMana > 0 ? 1f - (float)stats.CurrentMana / stats.MaxMana : 0f;
        if (potion.healAmount > 0 && potion.manaAmount > 0) return Mathf.Max(hpNeed, mpNeed);
        return Mathf.Clamp01(potion.healAmount > 0 ? hpNeed : mpNeed);
    }

    private float NeedChance(float need, float atFull, float nearDeath) =>
        Mathf.Lerp(atFull, nearDeath, Mathf.Pow(Mathf.Clamp01(need), potionNeedCurve));

    private void AddFood(List<ChestStack> contents, float probability)
    {
        if (!Roll(probability)) return;
        ItemData food = PickRandom(foodPool);
        if (food != null) contents.Add(new ChestStack(food, 1));
    }

    private void AddClassGear(List<ChestStack> contents, bool silver, float probability)
    {
        if (!Roll(probability)) return;
        PlayerClassSetup setup = GetComponent<PlayerClassSetup>();
        PlayerClassDefinition definition = setup != null ? setup.Definition : null;
        if (definition == null) definition = PlayerClassSession.Selected;
        if (definition == null) return; // Direct dungeon test with no selected class.

        foreach (ClassEquipmentPool pool in classEquipment)
        {
            if (pool == null || pool.classId != definition.classId) continue;
            ItemData item = PickRandom(silver ? pool.silver : pool.bronze);
            if (item != null) contents.Add(new ChestStack(item, 1));
            return;
        }
    }

    // Store only the exact bag stack clicked, without touching other stacks or equipped gear.
    public int StoreInventoryStack(int index, ItemStack expected)
    {
        if (!hasActiveChest || activeContents == null || activeInventory == null || expected == null ||
            index < 0 || index >= activeInventory.Slots.Count) return 0;
        ItemStack stack = activeInventory.Slots[index];
        if (!ReferenceEquals(stack, expected) || stack.Item == null || stack.Count <= 0) return 0;
        ItemData item = stack.Item;
        List<ChestStack> contents = activeContents;
        EquipmentRolls rolls = stack.Rolls;
        int moved = activeInventory.Remove(index, stack.Count);
        // 장비는 추가 능력치를 그대로 지닌 채 한 칸씩 넣는다
        if (rolls != null)
        {
            if (moved > 0) contents.Add(new ChestStack(item, moved, rolls));
            return moved;
        }
        int left = moved;
        int limit = item.StackLimit;
        foreach (ChestStack stored in contents)
        {
            if (stored.Item != item || stored.Count >= limit) continue;
            int count = Mathf.Min(left, limit - stored.Count);
            stored.Count += count;
            left -= count;
            if (left == 0) break;
        }
        while (left > 0)
        {
            int count = Mathf.Min(left, limit);
            contents.Add(new ChestStack(item, count));
            left -= count;
        }
        return moved;
    }
    public int TakeChestStack(int index)
    {
        if (!hasActiveChest || activeContents == null || activeInventory == null ||
            index < 0 || index >= activeContents.Count) return 0;

        ChestStack stack = activeContents[index];
        if (stack.Item == null || stack.Count <= 0) return 0;
        int amount = stack.Count;
        int notAdded = stack.Rolls != null ? activeInventory.Add(stack.Item, stack.Rolls) : activeInventory.Add(stack.Item, amount);
        int moved = amount - notAdded;
        if (moved > 0)
        {
            stack.Count -= moved;
            if (stack.Count <= 0) activeContents.RemoveAt(index);
        }
        return moved;
    }

    public int TakeAllChestItems()
    {
        if (!hasActiveChest || activeContents == null) return 0;
        int moved = 0;
        for (int i = activeContents.Count - 1; i >= 0; i--)
            moved += TakeChestStack(i);
        return moved;
    }

    public void ChestWindowClosed()
    {
        hasActiveChest = false;
        activeContents = null;
        activeInventory = null;
    }

    private static void MarkChestOpened(FoundProp found)
    {
        Color color = found.Map.GetColor(found.Anchor);
        found.Map.SetTileFlags(found.Anchor, TileFlags.None);
        if (found.Tile.openedSprite == null)
        {
            found.Map.SetColor(found.Anchor,
                new Color(color.r * 0.55f, color.g * 0.55f, color.b * 0.55f, color.a));
            return;
        }

        // Preserve the gameplay tile but display an opened sprite above it.
        found.Map.SetColor(found.Anchor, new Color(color.r, color.g, color.b, 0f));
        GameObject visual = new GameObject("Opened_" + found.Tile.name);
        visual.transform.SetParent(found.Map.transform, false);
        visual.transform.position = found.Map.GetCellCenterWorld(found.Anchor);
        SpriteRenderer renderer = visual.AddComponent<SpriteRenderer>();
        renderer.sprite = found.Tile.openedSprite;
        if (found.Map.TryGetComponent(out TilemapRenderer source))
        {
            renderer.sortingLayerID = source.sortingLayerID;
            renderer.sortingOrder = source.sortingOrder + 1;
        }
        OpenedVisuals.Add(visual);
    }

    private static void RefreshStaticCollisions()
    {
        DungeonBuilder builder = FindAnyObjectByType<DungeonBuilder>();
        if (builder != null)
        {
            DungeonCellRules.Rebuild(builder.Props, builder.OpaqueProps);
            return;
        }
        Tilemap props = null;
        Tilemap opaque = null;
        foreach (Tilemap map in FindObjectsByType<Tilemap>())
        {
            if (map.name == "Props") props = map;
            if (map.name == "OpaqueProps") opaque = map;
        }
        DungeonCellRules.Rebuild(props, opaque);
    }
}

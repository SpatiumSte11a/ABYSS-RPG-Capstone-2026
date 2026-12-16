using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

// ABYSS Fog V2: gameplay visibility with optional shadowcasting and a soft visual overlay.
// F8 is handled by the shared AbyssDebugHotkeys, not by this component.
public class FogOfWar : MonoBehaviour
{
    [Header("Tilemaps")]
    [SerializeField] private Tilemap floor;
    [SerializeField] private Tilemap walls;
    [SerializeField] private Tilemap fog;

    [Header("Vision")]
    [SerializeField, Min(1)] private int visionRange = 6;
    [SerializeField, Range(0f, 1f)] private float exploredFogAlpha = 0.65f;
    [Tooltip("Legacy Fog V1/V2 setup flag. Logical visibility always uses unified GridVision.")]
    [SerializeField] private bool useShadowcasting = true;

    [Header("Debug")]
    [SerializeField] private bool debugRevealAll = false;

    // Debug reveal changes presentation only. Combat and targeting retain actual visibility.
    public bool DebugRevealAll => debugRevealAll;

    // Soft fog updates its texture only when this revision changes.
    public int VisibilityRevision { get; private set; }

    private void MarkVisibilityChanged()
    {
        unchecked { VisibilityRevision++; }
    }

    // Called exclusively by AbyssDebugHotkeys when the player presses F8.
    public void ToggleDebugRevealAll()
    {
        debugRevealAll = !debugRevealAll;
        MarkVisibilityChanged();
        if (fogRenderer != null)
            fogRenderer.enabled = !debugRevealAll;
    }

    private TilemapRenderer fogRenderer;
    private Tile fogTile;
    private PlayerController player;
    // Learned vision passive (Keen Eye) of the bound player; null when the player has none.
    private SkillCombatEffects playerPassives;

    private readonly HashSet<Vector3Int> visibleCells = new();
    private readonly HashSet<Vector3Int> exploredCells = new();

    private Vector3Int lastPlayerCell;
    private bool hasLastPlayerCell;
    private int lastCellRulesVersion = -1;
    private int lastEffectiveVisionRange = -1;

    // Inspector vision plus the player's learned Keen Eye tiles. Attack and skill ranges do not use this.
    public int EffectiveVisionRange()
    {
        int attributeBonus = player != null && player.TryGetComponent(out CharacterAttributes attributes)
            ? CharacterStatCalculator.Calculate(attributes).VisionBonusTiles : 0;
        return Mathf.Max(1, visionRange + attributeBonus + (playerPassives != null ? playerPassives.VisionBonusTiles : 0));
    }

    // A new or replaced player (scene entry, respawn) drops the cached cell and vision so the next update recomputes.
    public void BindPlayer(PlayerController next)
    {
        if (next == player) return;
        player = next;
        playerPassives = next != null ? next.GetComponent<SkillCombatEffects>() : null;
        hasLastPlayerCell = false;
    }

    private void Start()
    {
        if (floor == null || walls == null || fog == null)
        {
            Debug.LogError("FogOfWar: Floor, Walls and Fog tilemaps must be assigned.", this);
            enabled = false;
            return;
        }

        fogRenderer = fog.GetComponent<TilemapRenderer>();
        CreateFogTile();
        BuildInitialFog();
    }

    public void RefreshForAction()
    {
        if(player==null)BindPlayer(FindFirstObjectByType<PlayerController>());
        if(player==null || walls==null || floor==null || fog==null)return;
        UpdateVision();UpdateEnemyVisibility();
        lastPlayerCell=player.CurrentCell;hasLastPlayerCell=true;
        lastCellRulesVersion=DungeonCellRules.Version;lastSmokeVersion=SmokeScreen.Version;
    }
    private int lastSmokeVersion = -1;
    private void Update()
    {
        // FogSoftOverlayV2 can hide the legacy renderer later in LateUpdate.
        if (fogRenderer != null)
            fogRenderer.enabled = !debugRevealAll;

        if (player == null)
        {
            BindPlayer(FindFirstObjectByType<PlayerController>());
            if (player == null)
                return;
        }

        // Learning or restoring Keen Eye while standing still changes the range, so it also invalidates the cache.
        if (!hasLastPlayerCell || player.CurrentCell != lastPlayerCell || EffectiveVisionRange() != lastEffectiveVisionRange ||
            lastCellRulesVersion != DungeonCellRules.Version || lastSmokeVersion != SmokeScreen.Version)
        {
            UpdateVision();
            lastPlayerCell = player.CurrentCell;
            hasLastPlayerCell = true;
            lastCellRulesVersion = DungeonCellRules.Version;
            lastSmokeVersion = SmokeScreen.Version;
        }

        UpdateEnemyVisibility();
    }

    private void UpdateVision()
    {
        Color exploredColor = new Color(0f, 0f, 0f, exploredFogAlpha);
        foreach (Vector3Int cell in visibleCells)
        {
            if (fog.HasTile(cell))
                fog.SetColor(cell, exploredColor);
        }

        visibleCells.Clear();
        Vector3Int center = player.CurrentCell;
        int range = EffectiveVisionRange();
        lastEffectiveVisionRange = range;

        // ABYSS V23 S4: one logical visibility algorithm in all scenes.
        FogVisibilityShadowcast.Compute(center, range, walls, fog, visibleCells);

        foreach (Vector3Int cell in visibleCells)
        {
            exploredCells.Add(cell);
            fog.SetColor(cell, Color.clear);
        }

        MarkVisibilityChanged();
    }

    private void CreateFogTile()
    {
        Texture2D texture = new Texture2D(1, 1);
        texture.SetPixel(0, 0, Color.white);
        texture.Apply();
        texture.filterMode = FilterMode.Point;
        texture.wrapMode = TextureWrapMode.Clamp;

        Sprite sprite = Sprite.Create(texture, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
        fogTile = ScriptableObject.CreateInstance<Tile>();
        fogTile.sprite = sprite;
        fogTile.color = Color.white;
        fogTile.flags = TileFlags.None;
    }

    private void BuildInitialFog()
    {
        visibleCells.Clear();
        exploredCells.Clear();
        fog.ClearAllTiles();
        AddFogOverTilemap(floor);
        AddFogOverTilemap(walls);
        MarkVisibilityChanged();
    }

    private void AddFogOverTilemap(Tilemap source)
    {
        foreach (Vector3Int cell in source.cellBounds.allPositionsWithin)
        {
            if (!source.HasTile(cell))
                continue;
            fog.SetTile(cell, fogTile);
            fog.SetTileFlags(cell, TileFlags.None);
            fog.SetColor(cell, Color.black);
        }
    }

    public bool IsCellVisible(Vector3Int cell) => visibleCells.Contains(cell);

    private void UpdateEnemyVisibility()
    {
        foreach (EnemyController enemy in EnemyController.AllEnemies)
        {
            if (enemy == null)
                continue;
            enemy.SetFogVisible(debugRevealAll || IsCellVisible(enemy.CurrentCell));
        }
    }
}

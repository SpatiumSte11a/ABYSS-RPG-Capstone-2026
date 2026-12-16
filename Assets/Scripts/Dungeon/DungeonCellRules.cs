using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

// Scene-level gameplay rules. Do not confuse visual Tilemap ordering with collision.
// Call Rebuild after DungeonTilemapPainter.Paint, and Clear on dungeon cleanup.
public static class DungeonCellRules
{
    private static ulong initializedSceneHandle = ulong.MaxValue;

    // Initialize static collision data when Play Mode starts and listen for later
    // scene transitions (Main Menu -> Prologue, Prologue -> Town, etc.).
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void InitializeFromScene()
    {
        // Safe when Domain Reload is disabled in Unity Editor.
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        initializedSceneHandle = ulong.MaxValue;
        InitializeForScene(SceneManager.GetActiveScene());
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // An additive scene that isn't active must not overwrite the current
        // gameplay scene's movement/vision cache.
        if (mode == LoadSceneMode.Additive && scene != SceneManager.GetActiveScene())
            return;

        InitializeForScene(scene);
    }

    private static void InitializeForScene(Scene scene)
    {
        if (!scene.IsValid() || !scene.isLoaded || initializedSceneHandle == scene.handle.GetRawData())
            return;

        initializedSceneHandle = scene.handle.GetRawData();

        // Preserve the existing dungeon path and generation rules unchanged.
        DungeonBuilder builder = Object.FindFirstObjectByType<DungeonBuilder>();
        if (builder != null)
        {
            Rebuild(builder.Props, builder.OpaqueProps);
            return;
        }

        // Hand-painted prologues, SlimeForest and Town have no DungeonBuilder.
        // Load their Tilemaps once per scene without a separate runtime component.
        if (scene.name == "Prologue_Warrior" || scene.name == "Prologue_Archer" ||
            scene.name == "Prologue_Mage" || scene.name == "Prologue_Rogue" ||
            scene.name == "SlimeForest" || scene.name == "Town")
        {
            Tilemap props = null;
            Tilemap opaqueProps = null;

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name != "Grid" || root.GetComponent<Grid>() == null)
                    continue;

                Transform propsChild = root.transform.Find("Props");
                Transform opaqueChild = root.transform.Find("OpaqueProps");
                props = propsChild != null ? propsChild.GetComponent<Tilemap>() : null;
                opaqueProps = opaqueChild != null ? opaqueChild.GetComponent<Tilemap>() : null;
                if (props != null && opaqueProps != null)
                    break;
            }

            if (props == null || opaqueProps == null)
            {
                Debug.LogWarning("[DungeonCellRules] Missing Props or OpaqueProps " +
                                 "under Grid in " + scene.name + ".");
            }
#if UNITY_EDITOR
            else
            {
                Debug.Log("[DungeonCellRules] Map collision initialized: " + scene.name,
                          props);
            }
#endif
            Rebuild(props, opaqueProps);
            return;
        }

        // Prevent old map collision cells from leaking into other scenes or menus.
        Rebuild(null, null);
    }

    private static readonly HashSet<Vector3Int> movement = new HashSet<Vector3Int>();
    private static readonly HashSet<Vector3Int> vision = new HashSet<Vector3Int>();

    // Static art from the existing WorldTiles Palette: Props blocks walking, OpaqueProps
    // blocks walking AND line of sight. Special PropTile metadata, if present, still works.
    // Rebuild increments Version; consumers that cache paths can detect changes.
    public static int Version { get; private set; }

    public static void Rebuild(Tilemap props, Tilemap opaqueProps)
    {
        Version++;
        movement.Clear();
        vision.Clear();

        if (props != null)
        {
            foreach (Vector3Int anchor in props.cellBounds.allPositionsWithin)
            {
                TileBase tile = props.GetTile(anchor);
                if (tile == null) continue;
                foreach (Vector3Int cell in PropRules.Footprint(tile, anchor))
                {
                    if (PropRules.BlocksMovement(tile)) movement.Add(cell);
                    if (PropRules.BlocksVision(tile)) vision.Add(cell);
                }
            }
        }

        if (opaqueProps != null)
        {
            foreach (Vector3Int cell in opaqueProps.cellBounds.allPositionsWithin)
            {
                if (!opaqueProps.HasTile(cell)) continue;
                movement.Add(cell);
                vision.Add(cell);
            }
        }
    }

    // Backwards-compatible helper for existing callers; new DungeonBuilder passes both.
    public static void Rebuild(Tilemap props) => Rebuild(props, null);

    public static bool BlocksMovement(Vector3Int cell, Tilemap walls) =>
        (walls != null && walls.HasTile(cell)) || movement.Contains(cell);

    public static bool BlocksVision(Vector3Int cell, Tilemap walls) =>
        (walls != null && walls.HasTile(cell)) || vision.Contains(cell);

    public static bool IsWalkable(Vector3Int cell, Tilemap floor, Tilemap walls) =>
        floor != null && floor.HasTile(cell) && !BlocksMovement(cell, walls);
}

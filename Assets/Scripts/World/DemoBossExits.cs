using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

// Opens two independent exits after the existing boss-death portal signal.
// Keeps the original serialized fields and staircase/sign presentation.
[DisallowMultipleComponent]
[DefaultExecutionOrder(-100)]
public sealed class DemoBossExits : MonoBehaviour
{
    [Header("Existing scene objects")]
    [SerializeField] private DungeonBuilder dungeonBuilder;
    [SerializeField] private EntitySpawner entitySpawner;
    [SerializeField] private ScenePortal nextFloorPortal;
    [SerializeField] private ScenePortal townPortalPrefab;

    [Header("Staircase visuals (assign after choosing your palette tile)")]
    [SerializeField] private Tilemap stairsOverlay;
    [SerializeField] private TileBase stairsTile;
    [SerializeField] private Sprite stairsSprite;

    [Header("Boss exits")]
    [SerializeField] private bool markGoblinBossCleared = true;
    [SerializeField] private string nextFloorScene = "DungeonTest";
    [SerializeField] private string townScene = "Town";
    [SerializeField] private string townSpawnId = "Start";
    [SerializeField] private string openedMessage = "The stairs and the Town return portal are now open.";

    [Header("Signs above the exits")]
    [SerializeField] private ExitSign sign = new ExitSign();
    [SerializeField] private string nextFloorSignText = "Floor 2 Stairs";
    [SerializeField] private string townSignText = "To Town";

    private bool processed;
    private bool pending;
    private bool townOpened;
    private PortalOpenedRelay relay;
    private Vector3Int deathCell;
    private SpriteRenderer[] portalRenderers;
    private bool[] rendererStates;

    private void OnEnable()
    {
        if (nextFloorPortal == null) return;
        relay = nextFloorPortal.GetComponent<PortalOpenedRelay>();
        if (relay != null) relay.Opened += OnPortalOpened;
    }

    private void OnDisable()
    {
        if (relay != null) relay.Opened -= OnPortalOpened;
    }

    private void OnPortalOpened(PortalOpenedRelay opened) => BeginPlacement();

    // Compatibility with an older scene without the relay.
    private void Update()
    {
        if (!processed && !pending && nextFloorPortal != null &&
            nextFloorPortal.gameObject.activeInHierarchy)
            BeginPlacement();
    }

    private void BeginPlacement()
    {
        if (processed || pending || nextFloorPortal == null) return;
        if (dungeonBuilder == null || dungeonBuilder.Floor == null || entitySpawner == null || townPortalPrefab == null)
        {
            Debug.LogError("[Boss exits] Missing references. Run the Boss Exit Installer. Original passage left unchanged.", this);
            processed = true;
            return;
        }
        if (!Application.CanStreamedLevelBeLoaded(nextFloorScene) || !Application.CanStreamedLevelBeLoaded(townScene))
        {
            Debug.LogError("[Boss exits] A destination is missing from Build Settings. Original passage left unchanged.", this);
            processed = true;
            return;
        }
        pending = true;
        deathCell = dungeonBuilder.Floor.WorldToCell(nextFloorPortal.transform.position);
        // Disable the transfer synchronously, before the portal can update.
        nextFloorPortal.enabled = false;
        portalRenderers = nextFloorPortal.GetComponentsInChildren<SpriteRenderer>(true);
        rendererStates = new bool[portalRenderers.Length];
        for (int i = 0; i < portalRenderers.Length; i++)
        {
            rendererStates[i] = portalRenderers[i].enabled;
            portalRenderers[i].enabled = false;
        }
        if (markGoblinBossCleared) DemoDungeonFlowState.MarkGoblinBossCleared();
        StartCoroutine(PlaceWhenReady());
    }

    private IEnumerator PlaceWhenReady()
    {
        // All Died listeners, including EnemyLootDrop, must finish first.
        yield return null;
        bool warned = false;
        int attempts = 0;
        while (!processed && nextFloorPortal != null)
        {
            PlayerController player = entitySpawner.CurrentPlayer;
            if (player != null)
            {
                if (!townOpened && BossExitCellSearch.TryFindPair(dungeonBuilder, player,
                    nextFloorPortal, deathCell, out Vector3Int stairs, out Vector3Int town))
                {
                    OpenTown(town);
                    OpenStairs(stairs);
                    yield break;
                }
                if (townOpened && BossExitCellSearch.TryFindSingle(dungeonBuilder, player,
                    nextFloorPortal, deathCell, out Vector3Int remainingStairs))
                {
                    OpenStairs(remainingStairs);
                    yield break;
                }
                // If two exits cannot fit, prioritize a safe escape rather than a soft lock.
                if (!townOpened && attempts >= 3 && BossExitCellSearch.TryFindSingle(dungeonBuilder,
                    player, nextFloorPortal, deathCell, out Vector3Int safeTown))
                {
                    OpenTown(safeTown);
                    Abyss.UI.AbyssHUD.Notify("The Town return portal is open. Waiting for a safe staircase cell.");
                }
            }
            attempts++;
            if (!warned)
            {
                Debug.LogWarning("[Boss exits] No safe reachable pair yet; retrying after movement or obstacles change.", this);
                warned = true;
            }
            yield return new WaitForSecondsRealtime(1f);
        }
    }

    private void OpenStairs(Vector3Int stairCell)
    {
        nextFloorPortal.transform.position = dungeonBuilder.Floor.GetCellCenterWorld(stairCell);
        nextFloorPortal.Configure(entitySpawner, nextFloorScene, string.Empty);

        // Do not modify the floor or walls; staircase art is optional.
        bool visibleStairs = false;
        if (stairsTile != null && stairsOverlay != null &&
            stairsOverlay != dungeonBuilder.Floor && stairsOverlay != dungeonBuilder.Walls &&
            stairsOverlay != dungeonBuilder.Props && stairsOverlay != dungeonBuilder.OpaqueProps &&
            !stairsOverlay.HasTile(stairCell))
        {
            stairsOverlay.SetTile(stairCell, stairsTile);
            visibleStairs = true;
        }
        else if (stairsSprite != null)
        {
            GameObject visual = new GameObject("Unlocked_Down_Stairs");
            visual.transform.SetParent(nextFloorPortal.transform, false);
            SpriteRenderer renderer = visual.AddComponent<SpriteRenderer>();
            renderer.sprite = stairsSprite;
            TilemapRenderer floorRenderer = dungeonBuilder.Floor.GetComponent<TilemapRenderer>();
            if (floorRenderer != null)
            {
                renderer.sortingLayerID = floorRenderer.sortingLayerID;
                renderer.sortingOrder = floorRenderer.sortingOrder + 2;
            }
            visibleStairs = true;
        }
        for (int i = 0; i < portalRenderers.Length; i++)
            if (portalRenderers[i] != null)
                portalRenderers[i].enabled = !visibleStairs && rendererStates[i];

        if (sign != null) sign.Place(nextFloorPortal.transform, nextFloorSignText);
        processed = true;
        pending = false;
        nextFloorPortal.enabled = true;
        Abyss.UI.AbyssHUD.Notify(openedMessage);
        Debug.Log($"[Boss exits] {gameObject.scene.name}: death={deathCell}, stairs={stairCell} -> {nextFloorScene}", this);
    }

    private void OpenTown(Vector3Int returnCell)
    {
        if (townOpened) return;
        ScenePortal townExit = Instantiate(townPortalPrefab,
            dungeonBuilder.Floor.GetCellCenterWorld(returnCell), Quaternion.identity);
        townExit.name = "Portal_ReturnToTown_AfterBoss";
        townExit.Configure(entitySpawner, townScene, townSpawnId);
        townExit.enabled = true;
        townExit.gameObject.SetActive(true);
        if (sign != null) sign.Place(townExit.transform, townSignText);
        townOpened = true;
        Debug.Log($"[Boss exits] {gameObject.scene.name}: death={deathCell}, town={returnCell} -> {townScene}/{townSpawnId}", this);
    }
}

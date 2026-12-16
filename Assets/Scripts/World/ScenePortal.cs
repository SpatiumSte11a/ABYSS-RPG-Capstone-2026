using UnityEngine;
using UnityEngine.SceneManagement;

// Transfers the player to another scene after entering an armed portal cell.
// PlayerPersistence captures progress before the next scene creates its player.
public class ScenePortal : MonoBehaviour
{
    public static string PendingSpawnId { get; private set; }
    public static string ArrivedSpawnId { get; private set; }
    public static string ArrivedScene { get; private set; }

    [SerializeField] private EntitySpawner entitySpawner;
    [Header("Destination")]
    [SerializeField] private string targetScene = "SlimeForest";
    [SerializeField] private string targetSpawnId = "FromTown";
    [Header("Demo Destination")]
    [Tooltip("Used instead of Target Scene only while a Demo run is active (START DEMO on the class screen). Leave empty to always use Target Scene.")]
    [SerializeField] private string demoTargetScene = "";
    [SerializeField] private string demoTargetSpawnId = "Start";
    private bool isLoading;
    private bool entryArmed;
    private bool hasTrackedCell;
    private Vector3Int trackedCell;
    private PlayerController trackedPlayer;
    private Grid trackedGrid;

    public static bool IsPlayerOnCell(PlayerController player, Vector3Int cell)
    {
        if (player == null) return false;
        return player.CurrentCell == cell ||
            (player.MovementGrid != null && player.MovementGrid.WorldToCell(player.transform.position) == cell);
    }
    private void OnEnable() { ResetEntryGuard(); }
    public void Configure(EntitySpawner spawner, string sceneName, string spawnId)
    {
        entitySpawner = spawner;
        targetScene = sceneName;
        targetSpawnId = spawnId;
        ResetEntryGuard();
    }
    private void ResetEntryGuard()
    {
        entryArmed = false;
        hasTrackedCell = false;
        trackedPlayer = null;
        trackedGrid = null;
        PlayerController player = entitySpawner != null ? entitySpawner.CurrentPlayer : null;
        if (player != null && player.MovementGrid != null)
            RefreshEntryGuard(player, player.MovementGrid.WorldToCell(transform.position));
    }
    private void RefreshEntryGuard(PlayerController player, Vector3Int portalCell)
    {
        // A newly spawned player, relocated portal or different grid must first observe an empty cell.
        if (!hasTrackedCell || trackedPlayer != player || trackedGrid != player.MovementGrid || trackedCell != portalCell)
        {
            trackedPlayer = player;
            trackedGrid = player.MovementGrid;
            trackedCell = portalCell;
            hasTrackedCell = true;
            entryArmed = false;
        }
        if (!IsPlayerOnCell(player, portalCell)) entryArmed = true;
    }
    public static void ClearPendingSpawnId() { PendingSpawnId = null; }
    public static void SetPendingSpawnId(string spawnId) { PendingSpawnId = string.IsNullOrEmpty(spawnId) ? null : spawnId; }
    public static void MarkArrived(string spawnId, string sceneName)
    {
        ArrivedSpawnId = spawnId;
        ArrivedScene = sceneName;
        PendingSpawnId = null;
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetArrivalForPlay()
    {
        ArrivedSpawnId = null;
        ArrivedScene = null;
    }
    private void Update()
    {
        if (isLoading || entitySpawner == null) return;
        PlayerController player = entitySpawner.CurrentPlayer;
        if (player == null || player.MovementGrid == null) return;
        Vector3Int portalCell = player.MovementGrid.WorldToCell(transform.position);
        // Preserve Town's exception; add it only to the HUB portal with the original selector.
        bool showcaseSelector = gameObject.scene.name == "Showcase" &&
            TryGetComponent(out DungeonFloorSelect select) && select.isActiveAndEnabled;
        bool requiresEntryGuard = gameObject.scene.name != "Town" && !showcaseSelector;
        if (requiresEntryGuard) RefreshEntryGuard(player, portalCell);
        if ((requiresEntryGuard && !entryArmed) || player.CurrentCell != portalCell) return;
        if (player.IsActing || player.HasQueuedMovement) return;
        if (TurnManager.Instance != null && TurnManager.Instance.CurrentMode == GameMode.Combat) return;
        // A Demo run leaves the class prologue for the Showcase hub instead of the campaign Town.
        bool useDemoTarget = ShowcaseSession.IsActive && !string.IsNullOrEmpty(demoTargetScene);
        string destinationScene = useDemoTarget ? demoTargetScene : targetScene;
        string destinationSpawnId = useDemoTarget ? demoTargetSpawnId : targetSpawnId;
        // Prevent accidental cross-over even if a copied dungeon still has an original target.
        if (ShowcaseSession.IsShowcaseScene(gameObject.scene.name) && !ShowcaseSession.IsShowcaseScene(destinationScene))
        {
            Debug.LogError("[Showcase] Refusing campaign portal destination: " + destinationScene, this);
            enabled = false;
            return;
        }
        if (!Application.CanStreamedLevelBeLoaded(destinationScene))
        {
            Debug.LogError($"Portal target scene '{destinationScene}' is missing from the build scene list.");
            enabled = false;
            return;
        }
        if (!player.TryGetComponent(out PlayerPersistence persistence))
        {
            Debug.LogError("Portal needs PlayerPersistence on the player to carry player data.", this);
            enabled = false;
            return;
        }
        if (!persistence.TryBeginTransfer()) return;
        isLoading = true;
        PendingSpawnId = destinationSpawnId;
        Abyss.UI.PlayerInputLock.Lock(player);
        GameSfx.Play(SfxId.Portal);
        Abyss.UI.SceneFader.LoadScene(destinationScene);
    }
}

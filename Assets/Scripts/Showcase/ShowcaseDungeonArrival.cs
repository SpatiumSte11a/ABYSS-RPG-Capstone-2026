using System.Collections;
using UnityEngine;
using UnityEngine.Tilemaps;

// Added only to Showcase scene copies. The original portal's entry guard
// requires the player to leave the arrival cell before stepping back onto it.
[DisallowMultipleComponent]
public sealed class ShowcaseDungeonArrival : MonoBehaviour
{
    public EntitySpawner spawner;
    public Grid grid;
    public Tilemap floor, walls, props, opaqueProps;
    public ScenePortal portalPrefab;
    public bool fixedMap;
    public Vector3Int fixedEntryCell;
    public Vector3Int ArrivalCell { get; private set; }
    public bool Ready { get; private set; }

    private IEnumerator Start()
    {
        string scene = gameObject.scene.name;
        if (!ShowcaseSession.IsShowcaseScene(scene) || scene == "Showcase") yield break;
        if (spawner == null || grid == null || floor == null || walls == null || portalPrefab == null)
        { Debug.LogError("[Showcase arrival] Missing scene references.", this); yield break; }
        // The global collision initializer does not recognize copied static maps.
        if (fixedMap) DungeonCellRules.Rebuild(props, opaqueProps);
        while (spawner.CurrentPlayer == null) yield return null;
        var player = spawner.CurrentPlayer;
        var persistence = player.GetComponent<PlayerPersistence>();
        if (persistence == null) { Debug.LogError("[Showcase arrival] Missing PlayerPersistence.", this); yield break; }
        while (!persistence.IsRestored) yield return null;
        // Capture the map's actual spawn rather than the player's later position.
        var builder = FindFirstObjectByType<DungeonBuilder>();
        ArrivalCell = fixedMap ? fixedEntryCell : builder != null ? builder.StartCell : player.CurrentCell;
        if (!DungeonCellRules.IsWalkable(ArrivalCell, floor, walls))
        { Debug.LogError("[Showcase arrival] Start cell is blocked: " + ArrivalCell, this); yield break; }
        if (CreateReturn(ArrivalCell, "Showcase Return Portal (Arrival)") == null) yield break;
        Ready = true;
        Debug.Log("[Showcase arrival] Return portal at " + ArrivalCell + "; leave the cell before re-entering.", this);
    }

    public ScenePortal CreateReturn(Vector3Int cell, string objectName)
    {
        if (portalPrefab == null || spawner == null || grid == null || !DungeonCellRules.IsWalkable(cell, floor, walls)) return null;
        var portal = Instantiate(portalPrefab, grid.GetCellCenterWorld(cell), Quaternion.identity);
        portal.name = objectName;
        foreach (var town in portal.GetComponentsInChildren<DemoTownDungeonPortal>(true)) town.enabled = false;
        portal.Configure(spawner, "Showcase", "Start");
        portal.gameObject.SetActive(true);
        portal.enabled = true;
        return portal;
    }
}

using UnityEngine;

// Town entrance always starts a new dungeon visit at Goblin Floor 1.
// Progress between floors is handled by the exit/stairs inside the dungeon.
// This component never moves the Town portal and does not touch the forest portal.
[DisallowMultipleComponent]
public sealed class DemoTownDungeonPortal : MonoBehaviour
{
    [SerializeField] private ScenePortal portal;
    [SerializeField] private EntitySpawner entitySpawner;
    [SerializeField] private string firstFloorScene = "DungeonFloor01_Goblins";
    // Kept for compatibility with existing scene/prefab serialized data.
    [SerializeField] private string secondFloorScene = "DungeonTest";

    private void Awake()
    {
        // PlayerSession.StartNewGame() empties Entry. A return through an in-game
        // portal, on the other hand, carries an Entry snapshot and keeps progress.
        if (!PlayerSession.IsTransferring && PlayerSession.Entry == null)
            DemoDungeonFlowState.ResetRun();
    }

    private void Start()
    {
        if (portal == null) portal = GetComponent<ScenePortal>();
        if (portal == null || entitySpawner == null)
        {
            Debug.LogError("DemoTownDungeonPortal: assign ScenePortal and EntitySpawner.", this);
            return;
        }

        // Do not route Town directly to Floor 2 after defeating the Goblin boss.
        // That flag can stay true during the session, but a new entry always
        // begins from Floor 1. Loading a save directly into Floor 2 is unaffected.
        string target = firstFloorScene;
        portal.Configure(entitySpawner, target, string.Empty);
        Debug.Log("Demo dungeon entrance: Town -> " + target, this);

        // Floor select window (B1-B4). Falls back to the direct Floor 1 entrance above if its settings asset is missing.
        DungeonFloorSelect.Attach(portal, entitySpawner);
    }
}

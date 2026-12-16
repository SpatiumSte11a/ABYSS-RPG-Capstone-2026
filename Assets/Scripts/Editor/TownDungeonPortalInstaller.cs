using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

// Adds a Town -> DungeonTest portal without replacing or rebuilding any existing scene assets.
// Safe to run again: an existing Portal_ToDungeonTest is reused rather than duplicated.
public static class TownDungeonPortalInstaller
{
    private const string TownScenePath = "Assets/Scenes/Town.unity";
    private const string DungeonScenePath = "Assets/Scenes/DungeonTest.unity";
    private const string PortalPrefabPath = "Assets/Prefabs/World/Portal.prefab";
    private const string PortalName = "Portal_ToDungeonTest";

    [MenuItem("AbyssRPG/World/Install Town Dungeon Portal")]
    public static void Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Dungeon Portal", "Exit Play Mode before installing the portal.", "OK");
            return;
        }

        GameObject portalPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PortalPrefabPath);
        SceneAsset townAsset = AssetDatabase.LoadAssetAtPath<SceneAsset>(TownScenePath);
        SceneAsset dungeonAsset = AssetDatabase.LoadAssetAtPath<SceneAsset>(DungeonScenePath);
        if (portalPrefab == null || townAsset == null || dungeonAsset == null)
        {
            EditorUtility.DisplayDialog("Dungeon Portal",
                "Required asset is missing. Check Town.unity, DungeonTest.unity, and World/Portal.prefab.", "OK");
            return;
        }

        // Avoid discarding any currently unsaved changes in the editor.
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        Scene town = EditorSceneManager.OpenScene(TownScenePath, OpenSceneMode.Single);
        if (!town.IsValid() || !town.isLoaded)
        {
            Debug.LogError("Dungeon portal installer: unable to open Town.unity.");
            return;
        }

        EntitySpawner spawner = FindInScene<EntitySpawner>(town);
        if (spawner == null)
        {
            EditorUtility.DisplayDialog("Dungeon Portal", "Town is missing its EntitySpawner. No changes were made.", "OK");
            return;
        }

        ScenePortal originalPortal = FindInScene<ScenePortal>(town, p => p.name == "Portal_ToSlimeForest");
        if (originalPortal == null)
            originalPortal = FindInScene<ScenePortal>(town, p => p.name != PortalName);
        if (originalPortal == null)
        {
            EditorUtility.DisplayDialog("Dungeon Portal", "No existing Town portal was found. No changes were made.", "OK");
            return;
        }

        ScenePortal dungeonPortal = FindInScene<ScenePortal>(town, p => p.name == PortalName);
        bool created = dungeonPortal == null;
        GameObject portalObject;

        if (created)
        {
            portalObject = PrefabUtility.InstantiatePrefab(portalPrefab, town) as GameObject;
            if (portalObject == null)
            {
                Debug.LogError("Dungeon portal installer: unable to instantiate Portal.prefab.");
                return;
            }

            portalObject.name = PortalName;
            portalObject.transform.SetParent(originalPortal.transform.parent, true);
            dungeonPortal = portalObject.GetComponent<ScenePortal>();
            if (dungeonPortal == null)
            {
                Object.DestroyImmediate(portalObject);
                EditorUtility.DisplayDialog("Dungeon Portal", "Portal.prefab is missing ScenePortal. No changes were made.", "OK");
                return;
            }

            // Choose a free walkable cell near the forest portal, not the forest portal itself.
            // The player must step onto the cell; the sprite is only a visual indicator.
            if (TryFindLocation(town, spawner, originalPortal, out Vector3 worldPosition))
            {
                portalObject.transform.position = worldPosition;
            }
            else
            {
                portalObject.transform.position = originalPortal.transform.position + new Vector3(3f, 0f, 0f);
                Debug.LogWarning("Dungeon portal installer: no verified free cell found near the original portal. " +
                    "Select Portal_ToDungeonTest in Town and move it to an unobstructed Floor cell.", portalObject);
            }

            // Distinguish the dungeon portal from the original green forest portal.
            SpriteRenderer glow = portalObject.GetComponentInChildren<SpriteRenderer>(true);
            if (glow != null)
            {
                glow.color = new Color(0.70f, 0.60f, 1f, 1f);
                PrefabUtility.RecordPrefabInstancePropertyModifications(glow);
            }

            PrefabUtility.RecordPrefabInstancePropertyModifications(portalObject.transform);
            Undo.RegisterCreatedObjectUndo(portalObject, "Install Town Dungeon Portal");
        }
        else
        {
            portalObject = dungeonPortal.gameObject;
        }

        // Set the scene-specific references as prefab instance overrides.
        // Empty Target Spawn Id is intentional: DungeonEntityPlacer spawns the player at
        // DungeonBuilder.StartCell after the procedural map has been generated.
        SerializedObject portalSettings = new SerializedObject(dungeonPortal);
        portalSettings.FindProperty("entitySpawner").objectReferenceValue = spawner;
        portalSettings.FindProperty("targetScene").stringValue = "DungeonTest";
        portalSettings.FindProperty("targetSpawnId").stringValue = string.Empty;
        portalSettings.ApplyModifiedProperties();
        PrefabUtility.RecordPrefabInstancePropertyModifications(dungeonPortal);

        // ScenePortal checks Application.CanStreamedLevelBeLoaded before transferring data.
        // Therefore the target scene must be enabled in Unity's build scene list.
        EnsureBuildSceneEnabled(DungeonScenePath);

        EditorSceneManager.MarkSceneDirty(town);
        if (!EditorSceneManager.SaveScene(town))
        {
            Debug.LogError("Dungeon portal installer: could not save Town.unity.");
            return;
        }
        AssetDatabase.SaveAssets();
        Selection.activeGameObject = portalObject;
        EditorGUIUtility.PingObject(portalObject);

        Debug.Log((created ? "Created" : "Updated") + " Town/Portals/" + PortalName +
            " -> DungeonTest. PlayerPersistence carries player data; DungeonEntityPlacer handles the spawn.", portalObject);
        EditorUtility.DisplayDialog("Dungeon Portal",
            "Town -> DungeonTest is configured.\n\n" +
            "- DungeonTest is enabled in Build Scene List.\n" +
            "- Portal_ToDungeonTest is selected in Town.\n" +
            "- Player data uses the existing PlayerPersistence transfer.\n\n" +
            "Check the portal position in Scene View, then test via MainMenu -> Class Selection -> Town.",
            "OK");
    }

    private static void EnsureBuildSceneEnabled(string path)
    {
        List<EditorBuildSettingsScene> scenes = EditorBuildSettings.scenes.ToList();
        int index = scenes.FindIndex(s => s.path == path);
        if (index < 0)
        {
            scenes.Add(new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
        else if (!scenes[index].enabled)
        {
            scenes[index] = new EditorBuildSettingsScene(path, true);
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }

    private static T FindInScene<T>(Scene scene, System.Predicate<T> predicate = null)
        where T : Component
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (T component in root.GetComponentsInChildren<T>(true))
            {
                if (predicate == null || predicate(component))
                    return component;
            }
        }
        return null;
    }

    private static bool TryFindLocation(Scene scene, EntitySpawner spawner,
        ScenePortal anchor, out Vector3 worldPosition)
    {
        worldPosition = default;
        SerializedObject spawnerSettings = new SerializedObject(spawner);
        Grid grid = spawnerSettings.FindProperty("grid")?.objectReferenceValue as Grid;
        Tilemap floor = spawnerSettings.FindProperty("floor")?.objectReferenceValue as Tilemap;
        Tilemap walls = spawnerSettings.FindProperty("walls")?.objectReferenceValue as Tilemap;
        if (grid == null || floor == null || walls == null)
            return false;

        Vector3Int anchorCell = grid.WorldToCell(anchor.transform.position);
        var occupied = new HashSet<Vector3Int>();
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (ScenePortal portal in root.GetComponentsInChildren<ScenePortal>(true))
                occupied.Add(grid.WorldToCell(portal.transform.position));
            foreach (SceneSpawnPoint spawn in root.GetComponentsInChildren<SceneSpawnPoint>(true))
                occupied.Add(grid.WorldToCell(spawn.transform.position));
        }

        // This order favors a new portal beside the forest portal, not on top of it.
        Vector3Int[] offsets =
        {
            new Vector3Int(3, 0, 0), new Vector3Int(4, 0, 0),
            new Vector3Int(-3, 0, 0), new Vector3Int(-4, 0, 0),
            new Vector3Int(0, 3, 0), new Vector3Int(0, -3, 0),
            new Vector3Int(3, 1, 0), new Vector3Int(-3, 1, 0),
            new Vector3Int(2, 2, 0), new Vector3Int(-2, 2, 0)
        };
        foreach (Vector3Int offset in offsets)
        {
            Vector3Int cell = anchorCell + offset;
            if (!IsFree(cell, floor, walls, occupied, scene, grid))
                continue;
            worldPosition = grid.GetCellCenterWorld(cell);
            return true;
        }
        return false;
    }

    private static bool IsFree(Vector3Int cell, Tilemap floor, Tilemap walls,
        HashSet<Vector3Int> occupied, Scene scene, Grid grid)
    {
        if (!floor.HasTile(cell) || walls.HasTile(cell) || occupied.Contains(cell))
            return false;

        foreach (Vector3Int other in occupied)
        {
            int distance = Mathf.Abs(cell.x - other.x) + Mathf.Abs(cell.y - other.y);
            if (distance < 2)
                return false;
        }

        // Avoid decorative objects and props if they are drawn on separate tilemaps.
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Tilemap map in root.GetComponentsInChildren<Tilemap>(true))
            {
                if (map == floor || map == walls)
                    continue;
                if ((map.name == "Objects" || map.name == "Props" || map.name == "OpaqueProps") &&
                    map.HasTile(cell))
                    return false;
            }
        }
        return true;
    }
}

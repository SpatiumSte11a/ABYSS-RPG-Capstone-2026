using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Non-destructive, repeatable editor installer for the Demo 1.0 scene sequence.
// It reuses the existing Goblin Floor 2 portal and the existing Town entrance.
public static class DemoDungeonFlowInstaller
{
    private const string TownScene = "Assets/Scenes/Town.unity";
    private const string GoblinScene = "Assets/Scenes/DungeonFloor01_Goblins.unity";
    private const string SkeletonScene = "Assets/Scenes/DungeonTest.unity";
    private const string PortalPrefabPath = "Assets/Prefabs/World/Portal.prefab";

    [MenuItem("AbyssRPG/World/Install Demo 1.0 Dungeon Flow")]
    public static void Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Demo Dungeon Flow", "Exit Play Mode first.", "OK");
            return;
        }

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PortalPrefabPath);
        if (prefab == null || prefab.GetComponent<ScenePortal>() == null ||
            AssetDatabase.LoadAssetAtPath<SceneAsset>(TownScene) == null ||
            AssetDatabase.LoadAssetAtPath<SceneAsset>(GoblinScene) == null ||
            AssetDatabase.LoadAssetAtPath<SceneAsset>(SkeletonScene) == null)
        {
            EditorUtility.DisplayDialog("Demo Dungeon Flow",
                "A scene or Portal.prefab is missing. No scenes were opened.", "OK");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        ScenePortal portalPrefab = prefab.GetComponent<ScenePortal>();

        // 1) Town: the current DungeonTest entrance now starts at Goblin Floor 1.
        Scene town = EditorSceneManager.OpenScene(TownScene, OpenSceneMode.Single);
        EntitySpawner townSpawner = Find<EntitySpawner>(town);
        ScenePortal dungeonEntrance = Find<ScenePortal>(town, p => p.name == "Portal_ToDungeonTest");
        if (townSpawner == null || dungeonEntrance == null)
        {
            EditorUtility.DisplayDialog("Demo Dungeon Flow",
                "Town requires EntitySpawner and Portal_ToDungeonTest. Nothing saved yet.", "OK");
            return;
        }
        DemoTownDungeonPortal router = dungeonEntrance.GetComponent<DemoTownDungeonPortal>();
        if (router == null) router = Undo.AddComponent<DemoTownDungeonPortal>(dungeonEntrance.gameObject);
        Configure(router, new Dictionary<string, Object>
        {
            { "portal", dungeonEntrance }, { "entitySpawner", townSpawner }
        });
        SetPortal(dungeonEntrance, townSpawner, "DungeonFloor01_Goblins", string.Empty);
        EditorSceneManager.MarkSceneDirty(town);
        EditorSceneManager.SaveScene(town);

        // 2) Goblin Floor: the existing post-boss portal becomes a hidden staircase
        // trigger. DemoBossExits paints a stair tile when assigned and opens Town exit.
        Scene goblin = EditorSceneManager.OpenScene(GoblinScene, OpenSceneMode.Single);
        DungeonBuilder goblinBuilder = Find<DungeonBuilder>(goblin);
        EntitySpawner goblinSpawner = Find<EntitySpawner>(goblin);
        DungeonEntityPlacer goblinPlacer = Find<DungeonEntityPlacer>(goblin);
        if (goblinBuilder == null || goblinSpawner == null || goblinPlacer == null)
        {
            EditorUtility.DisplayDialog("Demo Dungeon Flow", "Goblin Floor is missing a required component.", "OK");
            return;
        }
        ScenePortal goblinPassage = GetExit(goblinPlacer);
        if (goblinPassage == null)
        {
            EditorUtility.DisplayDialog("Demo Dungeon Flow",
                "Goblin DungeonEntityPlacer.nextFloorPortal must reference the existing inactive Passage_To_Floor_02.", "OK");
            return;
        }
        goblinPassage.gameObject.SetActive(false);
        SetPortal(goblinPassage, goblinSpawner, "DungeonTest", string.Empty);
        DemoBossExits bossExits = goblinPlacer.GetComponent<DemoBossExits>();
        if (bossExits == null) bossExits = Undo.AddComponent<DemoBossExits>(goblinPlacer.gameObject);
        Configure(bossExits, new Dictionary<string, Object>
        {
            { "dungeonBuilder", goblinBuilder }, { "entitySpawner", goblinSpawner },
            { "nextFloorPortal", goblinPassage }, { "townPortalPrefab", portalPrefab },
            { "stairsOverlay", goblinBuilder.GroundDecor }
        });
        EditorSceneManager.MarkSceneDirty(goblin);
        EditorSceneManager.SaveScene(goblin);

        // 3) Skeleton Floor: create/reuse an inactive Town portal on boss death.
        Scene skeleton = EditorSceneManager.OpenScene(SkeletonScene, OpenSceneMode.Single);
        EntitySpawner skeletonSpawner = Find<EntitySpawner>(skeleton);
        DungeonEntityPlacer skeletonPlacer = Find<DungeonEntityPlacer>(skeleton);
        if (skeletonSpawner == null || skeletonPlacer == null)
        {
            EditorUtility.DisplayDialog("Demo Dungeon Flow", "DungeonTest is missing EntitySpawner or DungeonEntityPlacer.", "OK");
            return;
        }
        ScenePortal skeletonExit = GetExit(skeletonPlacer);
        if (skeletonExit == null)
        {
            skeletonExit = Find<ScenePortal>(skeleton, p => p.name == "Portal_ReturnToTown_AfterNecromancer");
            if (skeletonExit == null)
            {
                GameObject instance = PrefabUtility.InstantiatePrefab(prefab, skeleton) as GameObject;
                if (instance == null) throw new System.InvalidOperationException("Could not instantiate Portal.prefab.");
                instance.name = "Portal_ReturnToTown_AfterNecromancer";
                skeletonExit = instance.GetComponent<ScenePortal>();
                Undo.RegisterCreatedObjectUndo(instance, "Install Demo Skeleton Exit");
            }
            SerializedObject placerSO = new SerializedObject(skeletonPlacer);
            placerSO.FindProperty("nextFloorPortal").objectReferenceValue = skeletonExit;
            placerSO.ApplyModifiedPropertiesWithoutUndo();
        }
        skeletonExit.gameObject.SetActive(false);
        SetPortal(skeletonExit, skeletonSpawner, "Town", "Start");
        EditorSceneManager.MarkSceneDirty(skeleton);
        EditorSceneManager.SaveScene(skeleton);

        foreach (string path in new[] { TownScene, GoblinScene, SkeletonScene })
            EnsureBuildScene(path);
        AssetDatabase.SaveAssets();
        EditorUtility.DisplayDialog("Demo Dungeon Flow",
            "Configured Town -> Goblins -> DungeonTest -> Town.\n\n" +
            "Goblin boss unlocks the existing Floor 2 portal and an extra Town portal.\n" +
            "To use the stair art, assign the stair Tile or Sprite to DemoBossExits " +
            "on DungeonFloor01_Goblins/DungeonEntityPlacer.\n\n" +
            "Test all transitions in Play Mode before building.", "OK");
        Debug.Log("Demo Dungeon Flow installed. Open the Goblin scene to assign staircase art.");
    }

    private static void Configure(Component component, Dictionary<string, Object> refs)
    {
        SerializedObject so = new SerializedObject(component);
        foreach (var kv in refs)
        {
            SerializedProperty prop = so.FindProperty(kv.Key);
            if (prop == null)
                throw new System.InvalidOperationException(component.GetType().Name + " has no serialized field '" + kv.Key + "'.");
            prop.objectReferenceValue = kv.Value;
        }
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(component);
    }

    private static ScenePortal GetExit(DungeonEntityPlacer placer)
    {
        SerializedObject so = new SerializedObject(placer);
        SerializedProperty field = so.FindProperty("nextFloorPortal");
        return field == null ? null : field.objectReferenceValue as ScenePortal;
    }

    private static void SetPortal(ScenePortal portal, EntitySpawner spawner, string scene, string spawnId)
    {
        SerializedObject so = new SerializedObject(portal);
        so.FindProperty("entitySpawner").objectReferenceValue = spawner;
        so.FindProperty("targetScene").stringValue = scene;
        so.FindProperty("targetSpawnId").stringValue = spawnId;
        so.ApplyModifiedPropertiesWithoutUndo();
        PrefabUtility.RecordPrefabInstancePropertyModifications(portal);
        EditorUtility.SetDirty(portal);
    }

    private static T Find<T>(Scene scene, System.Predicate<T> predicate = null) where T : Component
    {
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (T component in root.GetComponentsInChildren<T>(true))
                if (predicate == null || predicate(component)) return component;
        return null;
    }

    private static void EnsureBuildScene(string path)
    {
        List<EditorBuildSettingsScene> scenes = EditorBuildSettings.scenes.ToList();
        int at = scenes.FindIndex(s => s.path == path);
        if (at < 0) scenes.Add(new EditorBuildSettingsScene(path, true));
        else if (!scenes[at].enabled) scenes[at] = new EditorBuildSettingsScene(path, true);
        EditorBuildSettings.scenes = scenes.ToArray();
    }
}

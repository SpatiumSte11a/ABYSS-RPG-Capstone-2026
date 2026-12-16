using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Configures the existing dungeon scene to spawn a reward portal after boss death.
// This tool edits only DungeonTest.unity and the build scene list; it never rebuilds the dungeon.
public static class BossVictoryPortalInstaller
{
    private const string DungeonScenePath = "Assets/Scenes/DungeonTest.unity";
    private const string TownScenePath = "Assets/Scenes/Town.unity";
    private const string PortalPrefabPath = "Assets/Prefabs/World/Portal.prefab";

    [MenuItem("AbyssRPG/World/Install Boss Victory Portal")]
    public static void Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Boss Victory Portal", "Exit Play Mode before installing the portal.", "OK");
            return;
        }

        GameObject portalPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PortalPrefabPath);
        SceneAsset dungeonAsset = AssetDatabase.LoadAssetAtPath<SceneAsset>(DungeonScenePath);
        SceneAsset townAsset = AssetDatabase.LoadAssetAtPath<SceneAsset>(TownScenePath);
        if (portalPrefab == null || dungeonAsset == null || townAsset == null ||
            portalPrefab.GetComponent<ScenePortal>() == null)
        {
            EditorUtility.DisplayDialog("Boss Victory Portal",
                "Required asset is missing or invalid. Check DungeonTest.unity, Town.unity and World/Portal.prefab.", "OK");
            return;
        }

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        Scene dungeon = EditorSceneManager.OpenScene(DungeonScenePath, OpenSceneMode.Single);
        DungeonEntityPlacer placer = FindInScene<DungeonEntityPlacer>(dungeon);
        EntitySpawner spawner = FindInScene<EntitySpawner>(dungeon);
        DungeonBuilder builder = FindInScene<DungeonBuilder>(dungeon);
        if (placer == null || spawner == null || builder == null)
        {
            EditorUtility.DisplayDialog("Boss Victory Portal",
                "DungeonTest must contain DungeonEntityPlacer, EntitySpawner and DungeonBuilder. No changes were made.", "OK");
            return;
        }

        SerializedObject settings = new SerializedObject(placer);
        SerializedProperty prefabField = settings.FindProperty("victoryPortalPrefab");
        SerializedProperty sceneField = settings.FindProperty("victoryTargetScene");
        SerializedProperty spawnField = settings.FindProperty("victoryTargetSpawnId");
        if (prefabField == null || sceneField == null || spawnField == null)
        {
            EditorUtility.DisplayDialog("Boss Victory Portal",
                "DungeonEntityPlacer.cs is not the updated version. Copy the included files before installing.", "OK");
            return;
        }

        Undo.RecordObject(placer, "Configure Boss Victory Portal");
        prefabField.objectReferenceValue = portalPrefab.GetComponent<ScenePortal>();
        sceneField.stringValue = "Town";
        spawnField.stringValue = "Start";
        settings.ApplyModifiedProperties();
        EditorUtility.SetDirty(placer);

        EnsureBuildSceneEnabled(DungeonScenePath);
        EnsureBuildSceneEnabled(TownScenePath);

        EditorSceneManager.MarkSceneDirty(dungeon);
        if (!EditorSceneManager.SaveScene(dungeon))
        {
            Debug.LogError("Boss victory portal installer: could not save DungeonTest.unity.");
            return;
        }

        AssetDatabase.SaveAssets();
        Selection.activeGameObject = placer.gameObject;
        EditorGUIUtility.PingObject(placer.gameObject);

        Debug.Log("Boss victory portal installed: DungeonTest boss death -> Portal_BossVictory -> Town/Start.", placer);
        EditorUtility.DisplayDialog("Boss Victory Portal",
            "Installed successfully.\n\n" +
            "- Portal.prefab is assigned to DungeonEntityPlacer.\n" +
            "- The portal appears in a free tile within the boss room AFTER the boss dies.\n" +
            "- Walking into it returns the player to Town/Start.\n" +
            "- Character progress is transferred using PlayerPersistence.\n\n" +
            "Run MainMenu -> Town -> DungeonTest and defeat the boss to test.", "OK");
    }

    private static void EnsureBuildSceneEnabled(string scenePath)
    {
        List<EditorBuildSettingsScene> scenes = EditorBuildSettings.scenes.ToList();
        int index = scenes.FindIndex(scene => scene.path == scenePath);
        if (index < 0)
            scenes.Add(new EditorBuildSettingsScene(scenePath, true));
        else if (!scenes[index].enabled)
            scenes[index] = new EditorBuildSettingsScene(scenePath, true);
        EditorBuildSettings.scenes = scenes.ToArray();
    }

    private static T FindInScene<T>(Scene scene) where T : Component
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            T component = root.GetComponentInChildren<T>(true);
            if (component != null)
                return component;
        }
        return null;
    }
}

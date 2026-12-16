#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

// Fog V2 scene setup; separate actions for dungeon floors and the slime forest.
public static class FogV2Installer
{
    private static readonly string[] DungeonScenes =
    {
        "Assets/Scenes/DungeonFloor01_Goblins.unity",
        "Assets/Scenes/DungeonTest.unity"
    };

    private static readonly string[] SlimeForestScene =
    {
        "Assets/Scenes/SlimeForest.unity"
    };

    [MenuItem("AbyssRPG/World/Install Fog V2 (Goblins + Skeletons)")]
    private static void InstallDungeons() => Configure(DungeonScenes, enableV2: true);

    [MenuItem("AbyssRPG/World/Restore Fog V1 (Goblins + Skeletons)")]
    private static void RestoreDungeons() => Configure(DungeonScenes, enableV2: false);

    [MenuItem("AbyssRPG/World/Install Fog V2 (Slime Forest)")]
    private static void InstallSlimeForest() => Configure(SlimeForestScene, enableV2: true);

    [MenuItem("AbyssRPG/World/Restore Fog V1 (Slime Forest)")]
    private static void RestoreSlimeForest() => Configure(SlimeForestScene, enableV2: false);

    private static void Configure(string[] paths, bool enableV2)
    {
        foreach (string path in paths)
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null)
            {
                EditorUtility.DisplayDialog("ABYSS Fog V2", "Scene not found: " + path, "OK");
                return;
            }
        }

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        int configured = 0;
        foreach (string path in paths)
        {
            Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            FogOfWar source = FindFog(scene);
            if (source == null)
            {
                Debug.LogError("ABYSS Fog V2: FogOfWar not found in " + path);
                continue;
            }

            SerializedObject fogSO = new SerializedObject(source);
            SerializedProperty fogProperty = fogSO.FindProperty("fog");
            Tilemap fogTilemap = fogProperty != null ? fogProperty.objectReferenceValue as Tilemap : null;
            if (fogTilemap == null)
            {
                Debug.LogError("ABYSS Fog V2: Fog tilemap reference is missing in " + path);
                continue;
            }

            SerializedProperty shadowcasting = fogSO.FindProperty("useShadowcasting");
            SerializedProperty exploredAlpha = fogSO.FindProperty("exploredFogAlpha");
            if (shadowcasting == null || exploredAlpha == null)
            {
                Debug.LogError("ABYSS Fog V2: expected FogOfWar fields are missing in " + path);
                continue;
            }

            shadowcasting.boolValue = enableV2;
            // Fog V2 keeps already explored rooms dimmer than the legacy setting.
            exploredAlpha.floatValue = enableV2 ? 0.82f : 0.65f;
            fogSO.ApplyModifiedPropertiesWithoutUndo();

            FogSoftOverlayV2 overlay = source.GetComponent<FogSoftOverlayV2>();
            if (enableV2 && overlay == null)
                overlay = Undo.AddComponent<FogSoftOverlayV2>(source.gameObject);

            if (overlay != null)
            {
                SerializedObject overlaySO = new SerializedObject(overlay);
                SerializedProperty sourceProperty = overlaySO.FindProperty("sourceFog");
                SerializedProperty tilemapProperty = overlaySO.FindProperty("fogTilemap");
                if (sourceProperty == null || tilemapProperty == null)
                {
                    Debug.LogError("ABYSS Fog V2: FogSoftOverlayV2 reference fields not found in " + path);
                    continue;
                }

                sourceProperty.objectReferenceValue = source;
                tilemapProperty.objectReferenceValue = fogTilemap;
                overlaySO.ApplyModifiedPropertiesWithoutUndo();
                overlay.enabled = enableV2;
                EditorUtility.SetDirty(overlay);
            }

            EditorUtility.SetDirty(source);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            configured++;
        }

        EditorUtility.DisplayDialog("ABYSS Fog V2",
            (enableV2 ? "Fog V2 installed" : "Fog V1 restored") +
            " in " + configured + " / " + paths.Length + " scene(s).\n\n" +
            "F8 still toggles debug reveal. Test visibility, wall corners and canopy overhangs in Play Mode.",
            "OK");
    }

    private static FogOfWar FindFog(Scene scene)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            FogOfWar component = root.GetComponentInChildren<FogOfWar>(true);
            if (component != null)
                return component;
        }
        return null;
    }
}
#endif

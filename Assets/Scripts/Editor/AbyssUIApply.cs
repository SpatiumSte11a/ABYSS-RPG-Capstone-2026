using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;

namespace Abyss.UI.Editor
{
    [InitializeOnLoad]
    public static class AbyssUIApply
    {
        const string ScenePath = "Assets/Scenes/DungeonScene.unity";
        const string Request = "Library/abyss-ui-apply.request";
        static AbyssUIApply() { EditorApplication.delayCall += ApplyRequested; }
        static void ApplyRequested()
        {
            if (!File.Exists(Request)) return;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)
            { EditorApplication.delayCall += ApplyRequested; return; }
            File.Delete(Request);
            try { Apply(); } catch (Exception error) { Debug.LogException(error); }
        }

        [MenuItem("Abyss UI/Apply UI to Dungeon")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play mode first.");
            var scene = SceneManager.GetSceneByPath(ScenePath);
            if (scene.IsValid() && scene.isDirty) throw new InvalidOperationException("Save DungeonScene changes before applying UI.");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AbyssUIBuilder.PrefabPath);
            if (prefab == null) throw new InvalidOperationException("Restore the UI prefab first.");
            var previous = SceneManager.GetActiveScene();
            bool openedForApply = !scene.IsValid() || !scene.isLoaded;
            if (openedForApply) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
            var roots = scene.GetRootGameObjects();
            // Keep the latest dungeon and all manually edited UI layout values.
            if (!roots.Any(root => root.GetComponentInChildren<AbyssHUD>(true) != null))
                PrefabUtility.InstantiatePrefab(prefab, scene);
            if (!roots.Any(root => root.GetComponentInChildren<EventSystem>(true) != null))
            {
                var events = new GameObject("UI EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
                SceneManager.MoveGameObjectToScene(events, scene);
                events.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
            }
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Unable to save DungeonScene.");
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/abyss-ui-apply.txt", "PASS: UI integrated into current DungeonScene without replacing gameplay objects or prefab layout.");
            Debug.Log("ABYSS_UI_APPLIED_TO_DUNGEON");
            }
            finally
            {
                // Do not leave the dungeon loaded over an already open main menu.
                if (openedForApply && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true);
                if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
            }
        }
    }
}

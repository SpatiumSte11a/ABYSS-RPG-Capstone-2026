#if UNITY_EDITOR
using System;
using System.Linq;
using Abyss.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Install only into the existing Showcase HUB. No shared prefab, campaign scene,
// language table, menu, prologue or NPC dialogue script is modified.
public static class ShowcaseWelcomeInstaller
{
    private const string HubPath = "Assets/Scenes/Showcase.unity";

    [MenuItem("AbyssRPG/Showcase/9 - Install Developer Welcome")]
    public static void Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        try
        {
            Require(AssetDatabase.LoadAssetAtPath<SceneAsset>(HubPath) != null, "Missing Showcase HUB scene.");
            var scene = SceneManager.GetActiveScene();
            if (scene.path != HubPath) scene = EditorSceneManager.OpenScene(HubPath, OpenSceneMode.Single);
            var layouts = All<ShowcaseLayout>(scene);
            var jesters = All<DevJesterNpc>(scene);
            var guides = All<ShowcaseWelcomeGuide>(scene);
            Require(layouts.Length == 1, "Expected exactly one ShowcaseLayout.");
            Require(jesters.Length == 1, "Expected exactly one developer NPC (DevJesterNpc) in Showcase.");
            Require(guides.Length <= 1, "Duplicate ShowcaseWelcomeGuide components; inspect the scene.");
            var layout = layouts[0];
            var jester = jesters[0];
            Require(layout.grid != null && layout.floor != null && layout.walls != null && layout.spawner != null,
                "Missing HUB map or player references.");
            Require(jester.gameObject.activeInHierarchy && jester.enabled, "The developer NPC must be active.");
            var property = new SerializedObject(jester).FindProperty("dialogueBox");
            var dialogue = property != null ? property.objectReferenceValue as DialogueBox : null;
            Require(dialogue != null && dialogue.gameObject.scene == scene, "Developer NPC's existing DialogueBox reference is missing or outside Showcase.");
            var guide = guides.Length == 1 ? guides[0] : Undo.AddComponent<ShowcaseWelcomeGuide>(layout.gameObject);
            Undo.RecordObject(guide, "Configure Showcase developer welcome");
            guide.Configure(layout, jester, dialogue);
            guide.enabled = true;
            EditorUtility.SetDirty(guide);
            if (PrefabUtility.IsPartOfPrefabInstance(guide)) PrefabUtility.RecordPrefabInstancePropertyModifications(guide);
            EditorSceneManager.MarkSceneDirty(scene);
            Require(EditorSceneManager.SaveScene(scene), "Could not save Showcase. Inspect the scene and save manually.");
            Selection.activeGameObject = guide.gameObject;
            Debug.Log("=== SHOWCASE DEVELOPER WELCOME INSTALLED ===\nNPC: " + jester.NpcName +
                "\nFirst HUB entry only; EN/KR/RU; original dialogue UI; walk to player and return home.\nCampaign, shared prefabs, existing localization tables, menu and prologues untouched.", guide);
        }
        catch (Exception ex) { Debug.LogError("[Showcase welcome installer] " + ex.Message); }
    }

    private static T[] All<T>(Scene scene) where T : Component =>
        scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true)).ToArray();

    private static void Require(bool condition, string error)
    {
        if (!condition) throw new InvalidOperationException(error);
    }
}
#endif

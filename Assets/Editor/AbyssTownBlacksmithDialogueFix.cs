using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Apply after V1. Copies only the existing, already localized blacksmith lines.
public static class AbyssTownBlacksmithDialogueFix
{
    private const string Hub = "Assets/Scenes/Showcase.unity";
    private const string Town = "Assets/Scenes/Town.unity";
    private const string Name = "Dev_Blacksmith";

    [MenuItem("AbyssRPG/Tools/Final NPC Polish/Apply Town Blacksmith Fix")]
    public static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        { Debug.LogError("[Town blacksmith] Exit Play Mode first."); return; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(Hub) == null || AssetDatabase.LoadAssetAtPath<SceneAsset>(Town) == null)
        { Debug.LogError("[Town blacksmith] Required scene missing. No changes applied."); return; }

        var setup = EditorSceneManager.GetSceneManagerSetup();
        try
        {
            var hub = EditorSceneManager.OpenScene(Hub, OpenSceneMode.Single);
            var source = FindSmith(hub);
            var sourceObject = new SerializedObject(source);
            string[] lines = ReadLines(sourceObject).Where(s => !string.IsNullOrWhiteSpace(s)).Distinct(StringComparer.Ordinal).ToArray();
            if (lines.Length < 18)
                throw new InvalidOperationException("Expected at least 18 unique V1 lines in Showcase. Apply V1 first. No Town changes made.");

            // Reuse English keys verbatim so the existing Korean and Russian tables still apply.
            var town = EditorSceneManager.OpenScene(Town, OpenSceneMode.Single);
            var smith = FindSmith(town);
            var target = new SerializedObject(smith);
            string[] previous = ReadLines(target);
            var merged = new List<string>(previous.Where(s => !string.IsNullOrWhiteSpace(s)));
            var seen = new HashSet<string>(merged, StringComparer.Ordinal);
            foreach (string line in lines)
                if (seen.Add(line)) merged.Add(line);

            if (!previous.SequenceEqual(merged))
            {
                var array = target.FindProperty("talkLines");
                array.arraySize = merged.Count;
                for (int i = 0; i < merged.Count; i++)
                    array.GetArrayElementAtIndex(i).stringValue = merged[i];
                target.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.RecordPrefabInstancePropertyModifications(smith);
                EditorUtility.SetDirty(smith);
                EditorSceneManager.MarkSceneDirty(town);
                if (!EditorSceneManager.SaveScene(town))
                    throw new InvalidOperationException("Could not save Town scene.");
            }
            var actual = ReadLines(new SerializedObject(smith));
            if (!actual.SequenceEqual(merged)) throw new InvalidOperationException("Serialized line verification failed.");
            Debug.Log("=== ABYSS TOWN BLACKSMITH FIX APPLIED ===\n" +
                      "Showcase unique source lines: " + lines.Length + "\n" +
                      "Town talk lines: " + actual.Length + "\n" +
                      "Added: " + (merged.Count - previous.Count(s => !string.IsNullOrWhiteSpace(s))) + "\n" +
                      "Existing localization keys reused. Only Town scene edited. Play Mode not tested.");
        }
        catch (Exception e) { Debug.LogError("[Town blacksmith] " + e); }
        finally { EditorSceneManager.RestoreSceneManagerSetup(setup); }
    }

    private static ShopkeeperNpc FindSmith(Scene scene)
    {
        var matches = scene.GetRootGameObjects()
            .SelectMany(o => o.GetComponentsInChildren<ShopkeeperNpc>(true))
            .Where(n => n.gameObject.name == Name).ToArray();
        if (matches.Length != 1)
            throw new InvalidOperationException("Expected exactly one " + Name + " in " + scene.name + "; found " + matches.Length);
        var reforge = new SerializedObject(matches[0]).FindProperty("offersReforge");
        if (reforge == null || !reforge.boolValue)
            throw new InvalidOperationException("Blacksmith reforge option is missing in " + scene.name + ". No automatic shop changes made.");
        return matches[0];
    }

    private static string[] ReadLines(SerializedObject obj)
    {
        var array = obj.FindProperty("talkLines");
        if (array == null || !array.isArray) throw new InvalidOperationException("Missing talkLines field.");
        var result = new string[array.arraySize];
        for (int i = 0; i < result.Length; i++) result[i] = array.GetArrayElementAtIndex(i).stringValue;
        return result;
    }
}

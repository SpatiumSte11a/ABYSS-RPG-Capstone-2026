using System.Linq;
using Abyss.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Applies the shared UI font theme (Assets/Art/Fonts/UIFontTheme.asset) to existing Text components.
// To change or revert the font: edit the theme asset, then run one of these commands where needed.
public static class UIFontTools
{
    [MenuItem("AbyssRPG/Fonts/Select Font Theme")]
    public static void SelectTheme()
    {
        Selection.activeObject = LoadOrCreateTheme();
        EditorGUIUtility.PingObject(Selection.activeObject);
    }

    [MenuItem("AbyssRPG/Fonts/Apply Font Theme to Open Scenes")]
    public static void ApplyToOpenScenes()
    {
        var font = LoadOrCreateTheme().Resolve();
        int count = 0;
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            var scene = SceneManager.GetSceneAt(i);
            if (!scene.isLoaded) continue;
            int changed = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<Text>(true))
                .Count(text => Apply(text, font));
            if (changed > 0) EditorSceneManager.MarkSceneDirty(scene);
            count += changed;
        }
        Debug.Log($"UI font '{font.name}' applied to {count} Text component(s) in open scenes. Save the scenes to keep it.");
    }

    [MenuItem("AbyssRPG/Fonts/Apply Font Theme to Selected Prefabs")]
    public static void ApplyToSelectedPrefabs()
    {
        var font = LoadOrCreateTheme().Resolve();
        int count = 0;
        foreach (var path in Selection.assetGUIDs.Select(AssetDatabase.GUIDToAssetPath).Where(p => p.EndsWith(".prefab")))
        {
            var root = PrefabUtility.LoadPrefabContents(path);
            int changed = root.GetComponentsInChildren<Text>(true).Count(text => Apply(text, font));
            if (changed > 0) PrefabUtility.SaveAsPrefabAsset(root, path);
            PrefabUtility.UnloadPrefabContents(root);
            count += changed;
        }
        Debug.Log($"UI font '{font.name}' applied to {count} Text component(s) in selected prefabs.");
    }

    [MenuItem("AbyssRPG/Fonts/Apply Font Theme to Selected Prefabs", true)]
    private static bool CanApplyToSelectedPrefabs() =>
        Selection.assetGUIDs.Any(guid => AssetDatabase.GUIDToAssetPath(guid).EndsWith(".prefab"));

    public static UIFontTheme LoadOrCreateTheme()
    {
        var theme = AssetDatabase.LoadAssetAtPath<UIFontTheme>(UIFontTheme.DefaultAssetPath);
        if (theme != null) return theme;
        theme = ScriptableObject.CreateInstance<UIFontTheme>();
        AssetDatabase.CreateAsset(theme, UIFontTheme.DefaultAssetPath);
        AssetDatabase.SaveAssets();
        return theme;
    }

    private static bool Apply(Text text, Font font)
    {
        if (text.font == font) return false;
        Undo.RecordObject(text, "Apply UI Font");
        text.font = font;
        PrefabUtility.RecordPrefabInstancePropertyModifications(text);
        return true;
    }
}

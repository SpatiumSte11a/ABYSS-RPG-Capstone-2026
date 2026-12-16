using UnityEditor;
using UnityEngine;

// Editor-only helper retained for StoryTrailerBuilder after the destructive
// prologue scene generator is removed.
public static class ABYSS_PrologueSpriteResolver
{
    public static Sprite FirstSprite(string sheetPath)
    {
        Sprite first = null;
        foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(sheetPath))
        {
            if (asset is not Sprite sprite) continue;
            if (sprite.name.EndsWith("_0")) return sprite;
            if (first == null) first = sprite;
        }
        return first;
    }
}

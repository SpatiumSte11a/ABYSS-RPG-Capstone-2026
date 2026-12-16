using UnityEngine;

namespace Abyss.UI
{
    // The project-wide UI font, kept in one asset so it can be swapped or reverted in one place.
    // Assign the Regular file; legacy Text picks the family's Bold file for FontStyle.Bold.
    // Leave the font empty to fall back to Unity's built-in font.
    [CreateAssetMenu(menuName = "Abyss/UI/Font Theme", fileName = "UIFontTheme")]
    public sealed class UIFontTheme : ScriptableObject
    {
        public const string DefaultAssetPath = "Assets/Art/Fonts/UIFontTheme.asset";

        public Font font;
        [Tooltip("Multiplier for font sizes; fonts with small glyphs need a larger value to match the layout.")]
        [Range(0.5f, 2f)] public float sizeScale = 1f;

        public Font Resolve() => font != null ? font : BuiltinFont;

        public static Font BuiltinFont => Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    }
}

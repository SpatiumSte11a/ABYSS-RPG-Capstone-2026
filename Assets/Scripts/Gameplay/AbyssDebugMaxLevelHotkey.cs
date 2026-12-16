using UnityEngine;

// Legacy compatibility component. F10 is handled solely by AbyssDebugHotkeys.
// Keep this class/file so any existing Unity component references stay valid.
// Do not install a second global F10 listener: it caused duplicate handling
// in Editor and Development builds.
public sealed class AbyssDebugMaxLevelHotkey : MonoBehaviour
{
}

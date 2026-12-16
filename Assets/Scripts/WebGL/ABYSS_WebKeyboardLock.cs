using System.Runtime.InteropServices;
using UnityEngine;

namespace Abyss.UI
{
    // Best-effort Escape capture for browsers with the Keyboard Lock API.
    // Other browsers use the P shortcut installed in AbyssHUD as a fallback.
    internal static class ABYSS_WebKeyboardLock
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")]
        private static extern void ABYSS_InstallWebKeyboardLock();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Initialize()
        {
            ABYSS_InstallWebKeyboardLock();
        }
#endif
    }
}

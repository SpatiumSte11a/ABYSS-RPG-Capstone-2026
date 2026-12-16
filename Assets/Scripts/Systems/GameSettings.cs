using UnityEngine;

namespace Abyss
{
    // 저장 값(PlayerPrefs)이 번호라서 새 언어는 맨 뒤에만 추가한다
    public enum GameLanguage { English, Korean, Russian }

    // Player-facing options persisted in PlayerPrefs and applied before the first scene loads.
    // Music and SFX volumes are stored for the audio system to read; only master volume is applied here.
    public static class GameSettings
    {
        private const string MasterKey = "settings.masterVolume";
        private const string MusicKey = "settings.musicVolume";
        private const string SfxKey = "settings.sfxVolume";
        private const string FullscreenKey = "settings.fullscreen";
        private const string VSyncKey = "settings.vsync";
        private const string LanguageKey = "settings.language";

        public static float MasterVolume { get; set; } = 0.8f;
        public static float MusicVolume { get; set; } = 0.7f;
        public static float SfxVolume { get; set; } = 0.8f;
        public static bool Fullscreen { get; set; } = true;
        public static bool VSync { get; set; } = true;
        // 화면 글자 언어. 바꿀 때는 Localization.SetLanguage를 쓴다 (열린 화면의 글자도 바로 바뀐다)
        public static GameLanguage Language { get; set; } = GameLanguage.English;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Initialize()
        {
            Load();
            Apply();
        }

        public static void Load()
        {
            MasterVolume = PlayerPrefs.GetFloat(MasterKey, MasterVolume);
            MusicVolume = PlayerPrefs.GetFloat(MusicKey, MusicVolume);
            SfxVolume = PlayerPrefs.GetFloat(SfxKey, SfxVolume);
            Fullscreen = PlayerPrefs.GetInt(FullscreenKey, Fullscreen ? 1 : 0) == 1;
            VSync = PlayerPrefs.GetInt(VSyncKey, VSync ? 1 : 0) == 1;
            // 처음 실행하는 사람(저장된 언어가 없음)이나 알 수 없는 값은 항상 영어로 시작한다
            int savedLanguage = PlayerPrefs.GetInt(LanguageKey, (int)GameLanguage.English);
            Language = System.Enum.IsDefined(typeof(GameLanguage), savedLanguage) ? (GameLanguage)savedLanguage : GameLanguage.English;
        }

        public static void Save()
        {
            PlayerPrefs.SetFloat(MasterKey, MasterVolume);
            PlayerPrefs.SetFloat(MusicKey, MusicVolume);
            PlayerPrefs.SetFloat(SfxKey, SfxVolume);
            PlayerPrefs.SetInt(FullscreenKey, Fullscreen ? 1 : 0);
            PlayerPrefs.SetInt(VSyncKey, VSync ? 1 : 0);
            PlayerPrefs.SetInt(LanguageKey, (int)Language);
            PlayerPrefs.Save();
        }

        // ABYSS V23 S3: apply only when the fullscreen preference changes.
        private static bool? appliedFullscreen;
        private static void ApplyDisplayMode()
        {
#if !UNITY_EDITOR
            if (appliedFullscreen == Fullscreen) return;
            appliedFullscreen = Fullscreen;
#if UNITY_WEBGL
            Screen.fullScreen = Fullscreen;
#else
            if (!Fullscreen)
            {
                Screen.fullScreenMode = FullScreenMode.Windowed;
                return;
            }
            Resolution desktop = Screen.currentResolution;
            int width = 0, height = 0;
            long bestArea = 0;
            foreach (Resolution mode in Screen.resolutions)
            {
                if (mode.width <= 0 || mode.height <= 0 ||
                    (long)mode.width * 9 != (long)mode.height * 16) continue;
                if (desktop.width > 0 && mode.width > desktop.width) continue;
                if (desktop.height > 0 && mode.height > desktop.height) continue;
                long area = (long)mode.width * mode.height;
                if (area <= bestArea) continue;
                bestArea = area;
                width = mode.width;
                height = mode.height;
            }
            if (bestArea == 0)
            {
                // No supported 16:9 mode was reported: preserve native fullscreen.
                Screen.fullScreenMode = FullScreenMode.FullScreenWindow;
                Debug.LogWarning("[Display] No supported 16:9 mode; using native fullscreen.");
                return;
            }
#if UNITY_STANDALONE_WIN
            Screen.SetResolution(width, height, FullScreenMode.ExclusiveFullScreen);
#else
            Screen.SetResolution(width, height, FullScreenMode.FullScreenWindow);
#endif
#endif
#endif
        }

        public static void Apply()
        {
            AudioListener.volume = Mathf.Clamp01(MasterVolume);
            QualitySettings.vSyncCount = VSync ? 1 : 0;
            ApplyDisplayMode();
        }
    }
}

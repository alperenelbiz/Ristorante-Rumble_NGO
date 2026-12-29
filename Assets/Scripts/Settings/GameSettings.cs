using System;
using UnityEngine;

namespace RistoranteRumble
{
    /// <summary>The choices of the player on this computer. Every change is saved at once and counts at once.</summary>
    public static class GameSettings
    {
        private const string PREFIX = "Settings.";

        public static GameOptionsSO Options { get; private set; }

        private static string prefix = PREFIX;
        private static float masterVolume = 1f;
        private static float musicVolume = 1f;
        private static float effectsVolume = 1f;
        private static float lookSensitivity = 1f;
        private static bool invertLook;
        private static bool vSync;
        private static int quality;
        private static int hintsDone;

        /// <summary>Reads what was saved. Tests use another prefix to keep the player's own settings.</summary>
        public static void Load(GameOptionsSO options, string keyPrefix = PREFIX)
        {
            Options = options;
            prefix = keyPrefix;
            masterVolume = PlayerPrefs.GetFloat(prefix + nameof(MasterVolume), options.masterVolume);
            musicVolume = PlayerPrefs.GetFloat(prefix + nameof(MusicVolume), options.musicVolume);
            effectsVolume = PlayerPrefs.GetFloat(prefix + nameof(EffectsVolume), options.effectsVolume);
            lookSensitivity = PlayerPrefs.GetFloat(prefix + nameof(LookSensitivity), options.lookSensitivity);
            invertLook = PlayerPrefs.GetInt(prefix + nameof(InvertLook), 0) != 0;
            vSync = PlayerPrefs.GetInt(prefix + nameof(VSync), options.vSync ? 1 : 0) != 0;
            quality = PlayerPrefs.GetInt(prefix + nameof(Quality), options.quality);
            hintsDone = PlayerPrefs.GetInt(prefix + HINTS, 0);

            Application.focusChanged -= OnFocusChanged;
            Application.focusChanged += OnFocusChanged;
            ApplyVSync();
            ApplyQuality();
            if (PlayerPrefs.HasKey(prefix + WIDTH))
                ApplyScreen(PlayerPrefs.GetInt(prefix + WIDTH), PlayerPrefs.GetInt(prefix + HEIGHT), PlayerPrefs.GetInt(prefix + FULL_SCREEN) != 0);
        }

        // --- Sound and mouse ---

        public static float MasterVolume { get => masterVolume; set => Save(nameof(MasterVolume), masterVolume = Mathf.Clamp01(value)); }
        public static float MusicVolume { get => musicVolume; set => Save(nameof(MusicVolume), musicVolume = Mathf.Clamp01(value)); }
        public static float EffectsVolume { get => effectsVolume; set => Save(nameof(EffectsVolume), effectsVolume = Mathf.Clamp01(value)); }
        public static float LookSensitivity { get => lookSensitivity; set => Save(nameof(LookSensitivity), lookSensitivity = Mathf.Max(0.01f, value)); }
        public static bool InvertLook { get => invertLook; set => Save(nameof(InvertLook), invertLook = value); }

        /// <summary>Ears hear loudness by ratio, so a slider at half needs less than half the amplitude.</summary>
        public static float Gain(float slider) => slider * slider;

        // --- Display ---
        // The Editor is left alone: there these calls would change the project's own settings

        private const string WIDTH = "Width";
        private const string HEIGHT = "Height";
        private const string FULL_SCREEN = "FullScreen";

        public static bool VSync
        {
            get => vSync;
            set
            {
                Save(nameof(VSync), vSync = value);
                ApplyVSync();
            }
        }

        /// <summary>Position in GameOptionsSO.qualities.</summary>
        public static int Quality
        {
            get => Options != null ? Mathf.Clamp(quality, 0, Mathf.Max(0, Options.qualities.Length - 1)) : 0;
            set
            {
                quality = value;
                Save(nameof(Quality), value);
                ApplyQuality();
            }
        }

        public static void SetScreen(int width, int height, bool fullScreen)
        {
            Save(WIDTH, width);
            Save(HEIGHT, height);
            Save(FULL_SCREEN, fullScreen);
            ApplyScreen(width, height, fullScreen);
        }

        private static void OnFocusChanged(bool inFront) => ApplyVSync();

        // With VSync every frame counts as one refresh of the screen. macOS draws a hidden window only about 20 times
        // a second, so all clocks of a hidden host ran at a third of the real speed, and with them the match of everyone.
        private static void ApplyVSync()
        {
            if (Application.isEditor) return;
            QualitySettings.vSyncCount = vSync && Application.isFocused ? 1 : 0;
            Application.targetFrameRate = Application.isFocused ? -1 : Options.backgroundFrameRate;
        }

        private static void ApplyQuality()
        {
            if (!Application.isEditor && Options.qualities.Length > 0) QualitySettings.renderPipeline = Options.qualities[Quality].pipeline;
        }

        private static void ApplyScreen(int width, int height, bool fullScreen)
        {
            if (Application.isEditor) return;
            Screen.SetResolution(width, height, fullScreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
        }

        // --- First game hints ---

        private const string HINTS = "HintsDone";

        public static bool IsHintDone(HintId hint) => (hintsDone & 1 << (int)hint) != 0;

        public static void SetHintDone(HintId hint)
        {
            hintsDone |= 1 << (int)hint;
            PlayerPrefs.SetInt(prefix + HINTS, hintsDone);
            PlayerPrefs.Save();
        }

        public static void ResetHints()
        {
            hintsDone = 0;
            PlayerPrefs.SetInt(prefix + HINTS, 0);
            PlayerPrefs.Save();
        }

        // --- Storage: written to disk when the game quits, and by SaveNow ---

        private static void Save(string key, float value) => PlayerPrefs.SetFloat(prefix + key, value);
        private static void Save(string key, int value) => PlayerPrefs.SetInt(prefix + key, value);
        private static void Save(string key, bool value) => PlayerPrefs.SetInt(prefix + key, value ? 1 : 0);

        /// <summary>A game that crashes later must not lose the choices, but a dragged slider must not write a file every frame.</summary>
        public static void SaveNow() => PlayerPrefs.Save();
    }
}

#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using static RistoranteRumble.Tests.NetworkTestSession;

namespace RistoranteRumble.Tests
{
    public class SettingsTests
    {
        private const BindingFlags PRIVATE = BindingFlags.Instance | BindingFlags.NonPublic;

        private GameOptionsSO options;
        private PauseMenuUI menu;
        private InputActionMap controls;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            options = AssetDatabase.LoadAssetAtPath<GameOptionsSO>("Assets/Data/Settings/GameOptions.asset");
            yield return StartHost("Assets/Scenes/Game.unity");
            menu = Object.FindFirstObjectByType<PauseMenuUI>();
            controls = InputSystem.actions.FindActionMap("Player");
        }

        [UnityTearDown]
        public IEnumerator TearDown() => Stop();

        private static float Yaw(PlayerMovement movement) => (float)typeof(PlayerMovement).GetField("yaw", PRIVATE).GetValue(movement);
        private static float Pitch(PlayerMovement movement) => (float)typeof(PlayerMovement).GetField("pitch", PRIVATE).GetValue(movement);

        [UnityTest]
        public IEnumerator Mouse_SensitivityAndInversionReachTheView()
        {
            var movement = Player.GetComponent<PlayerMovement>();
            var look = typeof(PlayerMovement).GetMethod("Look", PRIVATE);
            var move = new object[] { new Vector2(50f, 50f) };

            float yaw = Yaw(movement), pitch = Pitch(movement);
            look.Invoke(movement, move);
            float turned = Yaw(movement) - yaw, tilted = Pitch(movement) - pitch;
            Assert.That(tilted, Is.LessThan(0f), "mouse up looks up");

            GameSettings.LookSensitivity = 2f;
            GameSettings.InvertLook = true;
            yaw = Yaw(movement);
            pitch = Pitch(movement);
            look.Invoke(movement, move);
            Assert.That(Yaw(movement) - yaw, Is.EqualTo(turned * 2f).Within(0.01f), "twice as far");
            Assert.That(Pitch(movement) - pitch, Is.EqualTo(-tilted * 2f).Within(0.01f), "and upside down");
            yield break;
        }

        [UnityTest]
        public IEnumerator Settings_AreStillThereAfterARestart()
        {
            GameSettings.MasterVolume = 0.3f;
            GameSettings.MusicVolume = 0f;
            GameSettings.EffectsVolume = 0.4f;
            GameSettings.LookSensitivity = 1.7f;
            GameSettings.InvertLook = true;
            GameSettings.VSync = !options.vSync;
            GameSettings.Quality = 0;
            GameSettings.SetHintDone(HintId.Serve);

            ReloadSettings();

            Assert.That(GameSettings.MasterVolume, Is.EqualTo(0.3f));
            Assert.That(GameSettings.MusicVolume, Is.Zero);
            Assert.That(GameSettings.EffectsVolume, Is.EqualTo(0.4f));
            Assert.That(GameSettings.LookSensitivity, Is.EqualTo(1.7f));
            Assert.That(GameSettings.InvertLook);
            Assert.That(GameSettings.VSync, Is.EqualTo(!options.vSync));
            Assert.That(GameSettings.Quality, Is.Zero);
            Assert.That(GameSettings.IsHintDone(HintId.Serve));
            Assert.That(!GameSettings.IsHintDone(HintId.Cook));
            yield break;
        }

        [UnityTest]
        public IEnumerator Screen_ShowsAndChangesTheSettings()
        {
            GameSettings.MusicVolume = 0.25f;
            var screen = menu.GetComponentInChildren<SettingsUI>();
            screen.Open();
            var slider = (UnityEngine.UI.Slider)typeof(SettingsUI).GetField("musicSlider", PRIVATE).GetValue(screen);
            Assert.That(slider.value, Is.EqualTo(0.25f));

            slider.value = 0.75f;
            Assert.That(GameSettings.MusicVolume, Is.EqualTo(0.75f));
            screen.Close();
            Assert.That(!screen.IsOpen);
            yield break;
        }

        [UnityTest]
        public IEnumerator Screen_OnlyLookingChangesNothing()
        {
            GameSettings.MasterVolume = 0.3f;
            GameSettings.MusicVolume = 0.6f;
            GameSettings.EffectsVolume = 0.4f;
            GameSettings.LookSensitivity = 1.7f;
            GameSettings.InvertLook = true;
            GameSettings.VSync = !options.vSync;
            GameSettings.Quality = 1;
            GameSettings.SetHintDone(HintId.Serve);
            var before = Saved();

            var screen = menu.GetComponentInChildren<SettingsUI>();
            for (int i = 0; i < 2; i++)
            {
                screen.Open();
                yield return null;
                screen.Close();
            }

            Assert.That(Saved(), Is.EqualTo(before));
            ReloadSettings();
            Assert.That(Saved(), Is.EqualTo(before), "after a restart");
            Assert.That(!PlayerPrefs.HasKey("Tests.Width"), "a window size nobody chose");
        }

        // Every public setting, so a new one is compared too
        private static string Saved() => string.Join(", ", typeof(GameSettings).GetProperties(BindingFlags.Static | BindingFlags.Public)
            .Where(property => property.Name != nameof(GameSettings.Options))
            .Select(property => $"{property.Name} {property.GetValue(null)}")
            .Append($"Hint {GameSettings.IsHintDone(HintId.Serve)} {GameSettings.IsHintDone(HintId.Cook)}"));

        [Test]
        public void Resolutions_AreListedOnceWithTheCurrentOne()
        {
            var fullHd = new Vector2Int(1920, 1080);
            var small = new Vector2Int(1280, 720);
            var window = new Vector2Int(1000, 700);

            Assert.That(SettingsUI.DistinctSizes(new[] { small, fullHd, fullHd }, window), Is.EqualTo(new[] { fullHd, small, window }));
            Assert.That(SettingsUI.DistinctSizes(new Vector2Int[0], window), Is.EqualTo(new[] { window }), "no list from the monitor");
        }

        [UnityTest]
        public IEnumerator PauseMenu_StopsTheControlsButNotTheMatch()
        {
            GameManager.Instance.DebugForceState(GameState.DayPhase);
            Assert.That(controls.enabled, "before");

            menu.Open();
            Assert.That(!controls.enabled, "while open");
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            float left = GameManager.Instance.PhaseTimer.Value;
            yield return WaitUntil(() => GameManager.Instance.PhaseTimer.Value < left, "the clock to go on");

            menu.Close();
            Assert.That(controls.enabled, "after");
        }

        [UnityTest]
        public IEnumerator PauseMenu_KeepsTheCursorFreeWhenTheNightBegins()
        {
            // Without a window lockState never says Locked, visible is set together with it
            GameManager.Instance.DebugForceState(GameState.DayPhase);
            menu.Open();
            GameManager.Instance.DebugForceState(GameState.NightPhase);
            yield return null;
            yield return null;
            Assert.That(Cursor.visible, Is.True, "open at night");

            menu.Close();
            Assert.That(Cursor.visible, Is.False, "closed at night");

            menu.Open();
            GameManager.Instance.DebugForceState(GameState.DayPhase);
            menu.Close();
            Assert.That(Cursor.visible, Is.True, "closed by day");
        }

        [UnityTest]
        public IEnumerator PauseMenu_MakesRoomForTheResultButStillOpensThere()
        {
            GameManager.Instance.DebugForceState(GameState.NightPhase);
            menu.Open();
            GameManager.Instance.DebugForceState(GameState.GameOver);
            Assert.That(!PauseMenuUI.IsOpen, "when the match ends");
            Assert.That(controls.enabled);

            menu.Open();
            yield return null;
            Assert.That(PauseMenuUI.IsOpen, "opened on the result");
            menu.Close();
            Assert.That(Cursor.visible, "the result needs the cursor");
        }

        [UnityTest]
        public IEnumerator Escape_ClosesTheRecipesBeforeItOpensTheMenu()
        {
            var escape = typeof(PauseMenuUI).GetMethod("OnEscape", PRIVATE);
            var own = RestaurantRegistry.All[0];
            RecipeSelectUI.Instance.Open(own.CookingStations[0], Player);
            escape.Invoke(menu, null);
            Assert.That(!PauseMenuUI.IsOpen, "recipes open");

            RecipeSelectUI.Instance.Close();
            escape.Invoke(menu, null);
            Assert.That(PauseMenuUI.IsOpen, "nothing open");

            var settings = menu.GetComponentInChildren<SettingsUI>();
            settings.Open();
            escape.Invoke(menu, null);
            Assert.That(PauseMenuUI.IsOpen, "settings open");

            settings.Close();
            escape.Invoke(menu, null);
            Assert.That(!PauseMenuUI.IsOpen, "again");
            yield break;
        }

        [UnityTest]
        public IEnumerator Escape_IsIgnoredRightAfterAPhaseChangeClosedAWindow()
        {
            var escape = typeof(PauseMenuUI).GetMethod("OnEscape", PRIVATE);
            GameManager.Instance.DebugForceState(GameState.DayPhase);
            var station = RestaurantRegistry.All[0].CookingStations[0];
            MoveTo(station.transform.position + Vector3.back);
            RecipeSelectUI.Instance.Open(station, Player);
            yield return null;
            Assert.That(RecipeSelectUI.Instance.IsOpen);
            GameManager.Instance.DebugForceState(GameState.Transition);
            Assert.That(!RecipeSelectUI.Instance.IsOpen);

            escape.Invoke(menu, null);
            Assert.That(!PauseMenuUI.IsOpen, "meant the recipes");

            yield return new WaitForSecondsRealtime(0.6f);
            escape.Invoke(menu, null);
            Assert.That(PauseMenuUI.IsOpen, "later");
        }

        [UnityTest]
        public IEnumerator Leaving_EndsTheSessionAndGivesTheControlsBack()
        {
            menu.Open();
            typeof(PauseMenuUI).GetMethod("Leave", PRIVATE).Invoke(menu, null);
            yield return WaitUntil(() => !Unity.Netcode.NetworkManager.Singleton.IsListening, "the end of the session");

            Object.Destroy(menu.gameObject); // what the change to the menu scene does
            yield return null;
            Assert.That(controls.enabled);
            Assert.That(!PauseMenuUI.IsOpen);
        }
    }
}
#endif

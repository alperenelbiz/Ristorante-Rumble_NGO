#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace RistoranteRumble.Tests
{
    /// <summary>The real loading screen, taken out of the menu scene, which would sign in online.</summary>
    public class LoadingScreenTests
    {
        private LoadingScreenUI screen;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            var empty = SceneManager.CreateScene($"Loading {System.Guid.NewGuid()}");
            var preview = EditorSceneManager.OpenPreviewScene("Assets/Scenes/MainMenu.unity");
            var original = preview.GetRootGameObjects().Single(o => o.GetComponent<LoadingScreenUI>() != null);
            SceneManager.SetActiveScene(empty);
            screen = Object.Instantiate(original).GetComponent<LoadingScreenUI>();
            EditorSceneManager.ClosePreviewScene(preview);
            yield return null;
        }

        [TearDown]
        public void TearDown() => Object.Destroy(screen.gameObject);

        private Button Cancel => screen.GetComponentsInChildren<Button>().SingleOrDefault();

        [UnityTest]
        public IEnumerator Cancel_IsOnlyThereWhenItDoesSomething_AndWorksOnce()
        {
            Assert.That(Cancel, Is.Null, "nothing is loading");

            int cancelled = 0;
            screen.Show("Joining the game...", () => cancelled++);
            var button = Cancel;
            Assert.That(button, Is.Not.Null);
            button.onClick.Invoke();
            Assert.That(cancelled, Is.EqualTo(1));
            Assert.That(Cancel, Is.Null, "can be pressed twice");

            screen.Show("Trying again (2 of 3)...", () => cancelled++);
            Assert.That(Cancel, Is.Not.Null);
            screen.Show("Preparing the game...");
            Assert.That(Cancel, Is.Null, "the host has nothing to cancel");
            yield return null;
        }
    }
}
#endif

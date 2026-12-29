#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using static RistoranteRumble.Tests.NetworkTestSession;

namespace RistoranteRumble.Tests
{
    /// <summary>What is seen for the first time in a fight has to be drawn once before, or the game stands still for it.</summary>
    public class WarmUpTests
    {
        private const string DROPPED_MONEY = "Assets/Prefabs/Night/DroppedMoney.prefab";

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return StartHost("Assets/Scenes/Game.unity");
        }

        [UnityTearDown]
        public IEnumerator TearDown() => Stop();

        [UnityTest]
        public IEnumerator SceneStart_DrawsWhatAFightShowsAndTakesItAwayAgain()
        {
            var fight = Player.GetComponentsInChildren<Renderer>(true)
                .Concat(AssetDatabase.LoadAssetAtPath<GameObject>(DROPPED_MONEY).GetComponentsInChildren<Renderer>(true))
                .Where(r => r is not SkinnedMeshRenderer).ToArray();
            var view = Camera.main.transform;
            // The scene's own one may have started before the test could look
            yield return WaitUntil(() => view.Find("WarmUp") == null, "the end of the first warm-up");

            var again = Object.Instantiate(Object.FindAnyObjectByType<FirstUseWarmUp>());
            yield return null;

            var stage = view.Find("WarmUp");
            Assert.That(stage, Is.Not.Null);
            var drawn = stage.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToArray();
            foreach (var part in fight)
                Assert.That(drawn.Any(d => LooksLike(d, part)), $"{part.name} is not drawn");
            Assert.That(stage.GetComponentsInChildren<Light>(), Is.Empty);
            Assert.That(stage.localPosition.z, Is.GreaterThan(Camera.main.nearClipPlane));

            yield return WaitUntil(() => view.Find("WarmUp") == null, "the end of the warm-up");
            Object.Destroy(again.gameObject);
        }

        private static bool LooksLike(Renderer a, Renderer b) =>
            a.GetType() == b.GetType() && MeshOf(a) == MeshOf(b) && a.shadowCastingMode == b.shadowCastingMode
            && a.sharedMaterials.SequenceEqual(b.sharedMaterials);

        private static Mesh MeshOf(Renderer r) => r.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null;
    }
}
#endif

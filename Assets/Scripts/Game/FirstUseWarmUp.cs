using System.Collections;
using UnityEngine;

namespace RistoranteRumble
{
    /// <summary>
    /// The graphics driver prepares a look when it is drawn for the first time, and the game stands still for it.
    /// This draws what stays hidden until the fight, too small to see, in the first frames of the scene.
    /// </summary>
    public class FirstUseWarmUp : MonoBehaviour
    {
        [Tooltip("Everything on these prefabs that is not skinned is drawn, also what starts hidden")]
        [SerializeField] private GameObject[] prefabs;

        private const int FRAMES = 3;
        private const float DISTANCE = 2f;
        private const float SIZE = 0.001f;

        private IEnumerator Start()
        {
            // The camera of the game: another one could need other pipelines
            var view = Camera.main;
            if (view == null) yield break;

            var stage = new GameObject("WarmUp").transform;
            stage.SetParent(view.transform, false);
            stage.localPosition = Vector3.forward * DISTANCE;
            stage.localScale = Vector3.one * SIZE;

            foreach (var prefab in prefabs)
                foreach (var part in prefab.GetComponentsInChildren<Renderer>(true))
                    if (part is not SkinnedMeshRenderer) // drawn by day, and the copy would have no bones
                        Show(part, stage);

            for (int i = 0; i < FRAMES; i++)
                yield return null;
            Destroy(stage.gameObject);
        }

        private static void Show(Renderer part, Transform stage)
        {
            var copy = Instantiate(part, stage, false);
            // Renderers below this one get their own copy, and a light should not shine here
            foreach (Transform child in copy.transform)
                Destroy(child.gameObject);
            copy.transform.localPosition = Vector3.zero;
            copy.gameObject.SetActive(true);
            copy.enabled = true;
            if (copy is not LineRenderer line) return;

            line.useWorldSpace = false;
            line.widthMultiplier *= SIZE; // the scale of the object does not count for the width
            line.SetPositions(new[] { Vector3.zero, Vector3.right });
        }
    }
}

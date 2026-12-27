using System;
using UnityEngine;

namespace RistoranteRumble
{
    // The number is saved on the player's computer: add new hints at the end
    public enum HintId
    {
        Cook = 0,
        TakeDish = 1,
        Serve = 2,
        Steal = 3,
        BringHome = 4,
        FetchIngredient = 5,
        BringIngredient = 6,
    }

    [Serializable]
    public class Hint
    {
        public HintId id;
        [TextArea] public string text;
    }

    [CreateAssetMenu(fileName = "HintSettings", menuName = "RistoranteRumble/HintSettings")]
    public class HintSettingsSO : ScriptableObject
    {
        [Tooltip("How high above its target a hint floats, in metres.")]
        public float height = 2.4f;
        [Tooltip("A hint whose target is not in view stays this far from the edge of the screen, as a part of the screen.")]
        [Range(0f, 0.5f)] public float screenMargin = 0.12f;
        public Hint[] hints;

        public string TextOf(HintId id)
        {
            foreach (var hint in hints)
                if (hint.id == id) return hint.text;
            return "";
        }
    }
}

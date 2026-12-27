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
        [Tooltip("How high above its target the lower edge of a hint floats, in metres. High enough to leave the order bubble or the list of ingredients free.")]
        public float height = 5.2f;
        [Tooltip("Where the lower edge of a hint may be by day, in parts of the screen from the lower left corner. Keeps it off the HUD.")]
        public Rect dayArea = new(0.14f, 0.18f, 0.72f, 0.53f);
        [Tooltip("The same at night: above the crosshair and below the reputation.")]
        public Rect nightArea = new(0.14f, 0.545f, 0.72f, 0.09f);
        public Hint[] hints;

        public string TextOf(HintId id)
        {
            foreach (var hint in hints)
                if (hint.id == id) return hint.text;
            return "";
        }
    }
}

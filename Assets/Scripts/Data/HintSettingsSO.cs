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
        [Tooltip("How high above its target the lower edge of a hint floats, in metres. Low, so that it does not seem to belong to the next box.")]
        public float height = 2.4f;
        [Tooltip("The same above a customer with an order or a station with a dish or a list of ingredients: high enough to leave those free.")]
        public float heightAboveLabel = 5.2f;
        [Tooltip("How far left of the middle of a box its hint ends, in metres. Beside the box, because above it stands the label of the next one.")]
        public float besideBox = 0.7f;
        [Tooltip("Where the lower edge of a hint may be by day, in parts of the screen from the lower left corner. Keeps it off the HUD.")]
        public Rect dayArea = new(0.14f, 0.18f, 0.72f, 0.53f);
        [Tooltip("The same at night: above the crosshair and below the reputation.")]
        public Rect nightArea = new(0.14f, 0.545f, 0.72f, 0.09f);
        public Hint[] hints;

        public float HeightOf(HintId id) =>
            id is HintId.TakeDish or HintId.Serve or HintId.BringIngredient ? heightAboveLabel : height;

        public string TextOf(HintId id)
        {
            foreach (var hint in hints)
                if (hint.id == id) return hint.text;
            return "";
        }
    }
}

using UnityEngine;

namespace RistoranteRumble
{
    [CreateAssetMenu(fileName = "ShopSettings", menuName = "RistoranteRumble/ShopSettings")]
    public class ShopSettingsSO : ScriptableObject
    {
        [Header("Kitchen")]
        [Tooltip("On: players carry every ingredient from its box to the station, cooking starts with the last one. Off: cooking takes the ingredients straight from the stock. Read when a match starts.")]
        public bool carryIngredients = true;

        [Header("Stock")]
        [Tooltip("How many of each ingredient a team has when the match starts.")]
        [Min(0)] public int startingStock = 6;
        [Tooltip("Every morning each ingredient is filled up to this number for free, so a team without money can still cook. A team that has more keeps it.")]
        [Min(1)] public int morningStock = 3;

        [Header("Shop")]
        [Tooltip("How many ingredients one purchase gives. The price of one is on the ingredient itself.")]
        [Min(1)] public int packSize = 5;

        [Header("Boosts for One Night")]
        [Tooltip("More health for the whole team during the next night. A restaurant earns $700 to $1200 a day after ingredients; both boosts together should cost about a good day.")]
        [Min(0)] public int extraHealthPrice = 600;
        [Tooltip("Health on top of the normal maximum.")]
        [Min(0)] public int extraHealth = 50;
        [Tooltip("More speed for the whole team during the next night.")]
        [Min(0)] public int fastShoesPrice = 500;
        [Tooltip("Speed with fast shoes. 1.25 = a quarter faster.")]
        [Min(1f)] public float fastShoesSpeed = 1.25f;
    }
}

using UnityEngine;

namespace RistoranteRumble
{
    [CreateAssetMenu(fileName = "DayPhaseSettings", menuName = "RistoranteRumble/DayPhaseSettings")]
    public class DayPhaseSettingsSO : ScriptableObject
    {
        [Header("Economy")]
        public int startingMoney = 200;

        [Header("Kitchen")]
        public float burnTimeAfterDone = 15f;
        [Min(1)] public int maxDishesOnCounter = 3;

        [Header("Customers")]
        public float customerSpawnInterval = 4f;
        public int maxCustomers = 8;
        public float customerPatience = 45f;
        public float eatingDuration = 6f;
        [Tooltip("How long a customer stays at the table to get up. Part of the eating time when it was served.")]
        [Min(0f)] public float standUpDuration = 1f;
        [Tooltip("Orders with less time left are marked as urgent.")]
        public float hurryBelowSeconds = 10f;
    }
}

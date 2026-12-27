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
        [Tooltip("Seconds between two customers in a match of 1 vs 1.")]
        public float customerSpawnInterval = 4f;
        [Tooltip("How much more often customers come for every player beyond 1 vs 1. 0.2 = 40 % more often in 2 vs 2.")]
        [Min(0f)] public float moreOftenPerExtraPlayer = 0.2f;
        [Tooltip("The most customers at once in a match of 1 vs 1, both restaurants and those on their way together.")]
        public int maxCustomers = 8;
        [Tooltip("How much this limit grows for every player beyond 1 vs 1. 0.15 = 10 in 2 vs 2 and 18 in 5 vs 5. Far more customers than seats give up at the entrance.")]
        [Min(0f)] public float moreCustomersPerExtraPlayer = 0.15f;
        [Tooltip("Seconds a customer waits for its dish when one player runs the restaurant.")]
        public float customerPatience = 45f;
        [Tooltip("Seconds less patience for every team mate of that player. 4 = 41 s for two players, 29 s for five.")]
        [Min(0f)] public float lessPatiencePerTeamMate = 4f;
        [Tooltip("How strongly reputation decides where customers go. 1 = 70 % reputation brings 70 of 100 customers, 0.25 = 55 of 100, 0 = always half.")]
        [Range(0f, 1f)] public float reputationPull = 0.25f;
        public float eatingDuration = 6f;
        [Tooltip("How long a customer stays at the table to get up. Part of the eating time when it was served.")]
        [Min(0f)] public float standUpDuration = 1f;
        [Tooltip("Orders with less time left are marked as urgent.")]
        public float hurryBelowSeconds = 10f;

        public float GetSpawnInterval(int players) => customerSpawnInterval / (1f + moreOftenPerExtraPlayer * ExtraPlayers(players));

        public int GetMaxCustomers(int players) => Mathf.RoundToInt(maxCustomers * (1f + moreCustomersPerExtraPlayer * ExtraPlayers(players)));

        public float GetPatience(int teamSize) => Mathf.Max(0f, customerPatience - lessPatiencePerTeamMate * Mathf.Max(0, teamSize - 1));

        private static int ExtraPlayers(int players) => Mathf.Max(0, players - 2);
    }
}

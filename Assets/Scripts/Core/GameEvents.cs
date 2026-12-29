using System;

namespace RistoranteRumble
{
    public enum GameState
    {
        WaitingForPlayers,
        Starting,
        DayPhase,
        Transition,
        NightPhase,
        RoundEnd,
        GameOver
    }

    public static class GameEvents
    {
        public static event Action<GameState, GameState> OnGameStateChanged;
        public static event Action<float> OnPhaseTimerUpdated;
        public static event Action<ulong, int> OnPlayerTeamAssigned;

        // Day Phase events
        public static event Action<int, int> OnCookingStarted;
        public static event Action<int, int, int> OnCookingCompleted;
        public static event Action<int, int> OnMoneyChanged;
        /// <summary>Server only, once: just before a day ends, for whatever reason.</summary>
        public static event Action OnDayPhaseCleanup;
        public static event Action<int, OrderData> OnOrderCreated;
        public static event Action<int, OrderData> OnOrderCompleted;
        public static event Action<int, OrderData> OnOrderCancelled;
        /// <summary>Only on the computer of the player who chose: the server took the recipe for a station.</summary>
        public static event Action OnRecipeAccepted;

        // Night and match events
        /// <summary>Server only, once: just before a night ends, for whatever reason. Carried money has to go somewhere now.</summary>
        public static event Action OnNightPhaseCleanup;
        /// <summary>Server only. The killer is ulong.MaxValue when nobody shot.</summary>
        public static event Action<ulong, ulong> OnPlayerKilled;
        /// <summary>On every computer: how much of the 100 points each team has.</summary>
        public static event Action<int, int> OnReputationChanged;
        /// <summary>On every computer: team, ingredient, how many are left.</summary>
        public static event Action<int, int, int> OnStockChanged;
        /// <summary>On every computer: the winning team, or -1 for a draw.</summary>
        public static event Action<int> OnMatchEnded;

        public static void GameStateChanged(GameState prev, GameState cur) => OnGameStateChanged?.Invoke(prev, cur);
        public static void PhaseTimerUpdated(float t) => OnPhaseTimerUpdated?.Invoke(t);
        public static void PlayerTeamAssigned(ulong id, int team) => OnPlayerTeamAssigned?.Invoke(id, team);

        // Day Phase fire methods
        public static void CookingStarted(int teamId, int stationId) => OnCookingStarted?.Invoke(teamId, stationId);
        public static void CookingCompleted(int teamId, int stationId, int recipeIndex) => OnCookingCompleted?.Invoke(teamId, stationId, recipeIndex);
        public static void RecipeAccepted() => OnRecipeAccepted?.Invoke();
        public static void MoneyChanged(int teamId, int newAmount) => OnMoneyChanged?.Invoke(teamId, newAmount);
        public static void DayPhaseCleanup() => OnDayPhaseCleanup?.Invoke();
        public static void NightPhaseCleanup() => OnNightPhaseCleanup?.Invoke();
        public static void OrderCreated(int teamId, OrderData order) => OnOrderCreated?.Invoke(teamId, order);
        public static void OrderCompleted(int teamId, OrderData order) => OnOrderCompleted?.Invoke(teamId, order);
        public static void PlayerKilled(ulong victimId, ulong killerId) => OnPlayerKilled?.Invoke(victimId, killerId);
        public static void ReputationChanged(int teamA, int teamB) => OnReputationChanged?.Invoke(teamA, teamB);
        public static void StockChanged(int teamId, int ingredientIndex, int amount) => OnStockChanged?.Invoke(teamId, ingredientIndex, amount);
        public static void MatchEnded(int winner) => OnMatchEnded?.Invoke(winner);
        public static void OrderCancelled(int teamId, OrderData order) => OnOrderCancelled?.Invoke(teamId, order);
    }
}

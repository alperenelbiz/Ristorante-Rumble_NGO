using System.Globalization;
using UnityEngine;

namespace RistoranteRumble
{
    /// <summary>The same words for the same things on every screen.</summary>
    public static class HudText
    {
        public static string Money(int amount) => "$" + amount.ToString("N0", CultureInfo.InvariantCulture);

        public static string Time(float seconds)
        {
            int whole = Mathf.CeilToInt(Mathf.Max(0f, seconds));
            return $"{whole / 60}:{whole % 60:D2}";
        }

        public static string Team(int team) => team switch
        {
            TeamManager.TEAM_A => "red team",
            TeamManager.TEAM_B => "blue team",
            _ => "other team"
        };

        /// <summary>The game has no player names yet.</summary>
        public static string Player(ulong clientId, int team) => $"Player {clientId + 1} ({Team(team)})";

        /// <summary>What the clock counts, also shown while nothing counts.</summary>
        public static string Phase(GameState state, int round) => state switch
        {
            GameState.WaitingForPlayers => "WAITING FOR PLAYERS",
            GameState.Starting => "GET READY",
            GameState.DayPhase => $"DAY {round}",
            GameState.Transition => "NIGHT FALLS",
            GameState.NightPhase => $"NIGHT {round}",
            GameState.GameOver => "MATCH OVER",
            _ => $"ROUND {round}"
        };

        public static string PhaseOfMatch(GameState state, int round, int maxRounds)
        {
            string phase = Phase(state, round);
            return state is GameState.DayPhase or GameState.NightPhase ? $"{phase} OF {maxRounds}" : phase;
        }

        /// <summary>What to do in a phase, or null when there is nothing to say.</summary>
        public static string Task(GameState state) => state switch
        {
            GameState.Starting => "The restaurants open in a moment.",
            GameState.DayPhase => "Cook what your customers order and serve it before they leave.",
            GameState.Transition => "The kitchens close. Get ready to rob the other restaurant.",
            GameState.NightPhase => "Hold E at the other vault to take money, press E at yours to put it in.",
            _ => null
        };
    }
}

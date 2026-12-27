using System;
using System.Collections.Generic;
using System.Globalization;
using Unity.Services.Lobbies.Models;

namespace RistoranteRumble
{
    public enum RoomStep
    {
        None,
        /// <summary>Host: the last match is over, let everyone prepare the next one.</summary>
        OpenRoom,
        /// <summary>Tell the others that this player is in the room.</summary>
        MarkBack,
        /// <summary>The host waits in the game.</summary>
        JoinMatch
    }

    /// <summary>
    /// What the lobby data means. A lobby is used for several matches and counts them. "Ready" and "in the room" hold
    /// the number of the match they are for, so nothing from the last match counts, also not from a player who crashed.
    /// </summary>
    public static class LobbyRoom
    {
        public const string RELAY_CODE = "RelayJoinCode"; // lobby
        public const string MATCH = "Match"; // lobby; missing before the second match
        public const string READY = "ready"; // player
        public const string IN_ROOM = "room"; // player

        public static int GetMatch(Lobby lobby) =>
            lobby.Data != null && lobby.Data.TryGetValue(MATCH, out var match) && match != null ? Parse(match.Value) : 1;

        public static string GetRelayCode(Lobby lobby) =>
            lobby.Data != null && lobby.Data.TryGetValue(RELAY_CODE, out var code) ? code?.Value : null;

        /// <summary>False for a member who has not come back from the last match.</summary>
        public static bool IsInRoom(Lobby lobby, Player player) =>
            GetMatch(lobby) == 1 || GetMatchOf(player, IN_ROOM) == GetMatch(lobby);

        public static bool IsReady(Lobby lobby, Player player) =>
            IsInRoom(lobby, player) && GetMatchOf(player, READY) == GetMatch(lobby);

        /// <param name="playedMatch">The last match this player was in, 0 before the first.</param>
        public static RoomStep GetNextStep(Lobby lobby, string playerId, int playedMatch)
        {
            // The relay code still belongs to the last match
            if (GetMatch(lobby) <= playedMatch)
                return lobby.HostId == playerId ? RoomStep.OpenRoom : RoomStep.None;

            Player player = lobby.Players.Find(p => p.Id == playerId);
            if (player != null && !IsInRoom(lobby, player)) return RoomStep.MarkBack;

            return string.IsNullOrEmpty(GetRelayCode(lobby)) ? RoomStep.None : RoomStep.JoinMatch;
        }

        private static int GetMatchOf(Player player, string key) =>
            player.Data != null && player.Data.TryGetValue(key, out var match) && match != null ? Parse(match.Value) : 0;

        private static int Parse(string number) =>
            int.TryParse(number, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) ? value : 0;
    }

    /// <summary>Finds members who are gone without a goodbye. The service keeps them in the lobby.</summary>
    public class LobbyWatch
    {
        private readonly Dictionary<string, float> missingSince = new();
        private string hostId;
        private DateTime lastSign;
        private float lastSignAt;
        private int lastVersion;
        private bool heartbeatSeen;

        /// <summary>A member who did not come back from the last match in time, or null.</summary>
        public string FindMissingPlayer(Lobby lobby, float now, float timeout)
        {
            string found = null;
            foreach (Player player in lobby.Players)
            {
                if (LobbyRoom.IsInRoom(lobby, player))
                    missingSince.Remove(player.Id);
                else if (!missingSince.TryGetValue(player.Id, out float since))
                    missingSince[player.Id] = now;
                else if (now - since >= timeout)
                    found ??= player.Id;
            }
            return found;
        }

        /// <summary>
        /// Every heartbeat of the host changes LastUpdated. So does any other change, which only delays the answer.
        /// Never true before one heartbeat was seen: should the service stop showing them, nobody loses a healthy room.
        /// </summary>
        public bool IsHostSilent(Lobby lobby, float now, float timeout)
        {
            if (hostId != lobby.HostId || lastSign != lobby.LastUpdated)
            {
                // Any other change also gives the lobby a new version
                heartbeatSeen |= hostId == lobby.HostId && lastVersion == lobby.Version;
                lastVersion = lobby.Version;
                hostId = lobby.HostId;
                lastSign = lobby.LastUpdated;
                lastSignAt = now;
            }
            return heartbeatSeen && now - lastSignAt >= timeout;
        }

        public void Reset()
        {
            missingSince.Clear();
            hostId = null;
        }
    }
}

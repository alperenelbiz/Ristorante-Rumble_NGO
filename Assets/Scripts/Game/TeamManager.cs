using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace RistoranteRumble
{
    public class TeamManager : NetworkBehaviour
    {
        public static TeamManager Instance { get; private set; }

        public const int TEAM_A = 0;
        public const int TEAM_B = 1;

        private NetworkList<ulong> teamAPlayers;
        private NetworkList<ulong> teamBPlayers;
        // What every reader uses. A client that joins mid-change gets the full list and the change again, so the
        // synced lists can hold a player twice there.
        private readonly List<ulong>[] members = { new(), new() };
        private readonly bool[] abandoned = new bool[2]; // server only

        /// <summary>Server only: how many players had a team in this match and left.</summary>
        public int LeftCount { get; private set; }

        // W9 — stored delegates for proper unsub
        private NetworkList<ulong>.OnListChangedDelegate onTeamAChanged;
        private NetworkList<ulong>.OnListChangedDelegate onTeamBChanged;

        private void Awake()
        {
            // W1 — singleton guard
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            teamAPlayers = new NetworkList<ulong>();
            teamBPlayers = new NetworkList<ulong>();
        }

        public override void OnNetworkSpawn()
        {
            foreach (ulong player in teamAPlayers) AddOnce(player, TEAM_A);
            foreach (ulong player in teamBPlayers) AddOnce(player, TEAM_B);

            onTeamAChanged = change => OnTeamChanged(change, TEAM_A);
            onTeamBChanged = change => OnTeamChanged(change, TEAM_B);

            teamAPlayers.OnListChanged += onTeamAChanged;
            teamBPlayers.OnListChanged += onTeamBChanged;
        }

        public override void OnNetworkDespawn()
        {
            teamAPlayers.OnListChanged -= onTeamAChanged;
            teamBPlayers.OnListChanged -= onTeamBChanged;
            foreach (var team in members) team.Clear();
        }

        // Runs on every peer, so clients learn their own team too
        private void OnTeamChanged(NetworkListEvent<ulong> change, int team)
        {
            if (change.Type == NetworkListEvent<ulong>.EventType.Add)
                AddOnce(change.Value, team);
            else if (change.Type == NetworkListEvent<ulong>.EventType.Remove)
                members[team].Remove(change.Value);

            Debug.Log($"[TeamManager] Team{(team == TEAM_A ? "A" : "B")} count: {GetTeamCount(team)}");

            if (change.Type == NetworkListEvent<ulong>.EventType.Add)
                GameEvents.PlayerTeamAssigned(change.Value, team);
        }

        private void AddOnce(ulong clientId, int team)
        {
            if (!members[team].Contains(clientId))
                members[team].Add(clientId);
        }

        public void AutoAssignPlayer(ulong clientId)
        {
            if (!IsServer)
            {
                Debug.LogError($"[TeamManager] Player {clientId} got no team: not the server, or not spawned yet");
                return;
            }

            int team = GetTeamCount(TEAM_A) <= GetTeamCount(TEAM_B) ? TEAM_A : TEAM_B;
            AssignPlayerToTeam(clientId, team);
        }

        public void AssignPlayerToTeam(ulong clientId, int team)
        {
            if (!IsServer) return;

            RemoveFromAllTeams(clientId);
            abandoned[team] = false;

            if (team == TEAM_A)
                teamAPlayers.Add(clientId);
            else
                teamBPlayers.Add(clientId);

            Debug.Log($"[TeamManager] Player {clientId} assigned to Team {(team == TEAM_A ? "A" : "B")}");
        }

        public void RemovePlayer(ulong clientId)
        {
            if (!IsServer) return;

            int team = GetPlayerTeam(clientId);
            RemoveFromAllTeams(clientId);
            if (team < 0) return;

            abandoned[team] = GetTeamCount(team) == 0;
            LeftCount++;
        }

        /// <summary>The player who joined this team last. Only for a team with players.</summary>
        public ulong GetLastJoined(int team) => members[team][^1];

        /// <summary>Server only: everyone in this team left the game. False for a team that never had players.</summary>
        public bool IsAbandoned(int team) => abandoned[team];

        public static int OtherTeam(int team) => team == TEAM_A ? TEAM_B : TEAM_A;

        private void RemoveFromAllTeams(ulong clientId)
        {
            if (teamAPlayers.Contains(clientId))
                teamAPlayers.Remove(clientId);
            if (teamBPlayers.Contains(clientId))
                teamBPlayers.Remove(clientId);
        }

        public int GetPlayerTeam(ulong clientId)
        {
            if (members[TEAM_A].Contains(clientId)) return TEAM_A;
            if (members[TEAM_B].Contains(clientId)) return TEAM_B;
            return -1;
        }

        public int GetTeamCount(int team) => members[team].Count;

        public int PlayerCount => GetTeamCount(TEAM_A) + GetTeamCount(TEAM_B);
    }
}

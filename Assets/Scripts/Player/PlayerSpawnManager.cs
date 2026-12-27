using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace RistoranteRumble
{
    public class PlayerSpawnManager : NetworkBehaviour
    {
        public static PlayerSpawnManager Instance { get; private set; }

        [Header("Spawn Points")]
        [SerializeField] private Transform[] teamASpawnPoints;
        [SerializeField] private Transform[] teamBSpawnPoints;

        [Header("Player Prefab")]
        [SerializeField] private GameObject playerPrefab;

        private HashSet<ulong> spawnedPlayers = new();
        private int teamAIndex;
        private int teamBIndex;

        private void Awake()
        {
            // W1 — singleton guard
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        public override void OnNetworkSpawn()
        {
            if (!IsServer) return;

            NetworkManager.OnClientConnectedCallback += OnClientConnected;
            NetworkManager.OnClientDisconnectCallback += OnClientDisconnected;
        }

        // The host is already connected when the scene loads. Not in OnNetworkSpawn: scene objects spawn in
        // no fixed order, and without a spawned TeamManager the host would get no team.
        protected override void OnInSceneObjectsSpawned()
        {
            base.OnInSceneObjectsSpawned();

            if (IsHost)
                OnClientConnected(NetworkManager.LocalClientId);
        }

        public override void OnNetworkDespawn()
        {
            if (NetworkManager.Singleton != null)
            {
                NetworkManager.Singleton.OnClientConnectedCallback -= OnClientConnected;
                NetworkManager.Singleton.OnClientDisconnectCallback -= OnClientDisconnected;
            }
        }

        private void OnClientConnected(ulong clientId)
        {
            if (!IsServer) return;
            if (spawnedPlayers.Contains(clientId)) return;

            TeamManager.Instance.AutoAssignPlayer(clientId);
            int team = TeamManager.Instance.GetPlayerTeam(clientId);
            Vector3 spawnPos = GetSpawnPosition(team);

            SpawnPlayer(clientId, spawnPos, team);
        }

        private void OnClientDisconnected(ulong clientId)
        {
            if (!IsServer) return;

            // NGO has already despawned the player object
            spawnedPlayers.Remove(clientId);
            TeamManager.Instance.RemovePlayer(clientId);
            Debug.Log($"[SpawnManager] Player {clientId} disconnected and cleaned up");
        }

        /// <summary>Server only: changes the team and brings the player to its side.</summary>
        public void MoveToTeam(ulong clientId, int team)
        {
            TeamManager.Instance.AssignPlayerToTeam(clientId, team);

            NetworkObject player = NetworkManager.SpawnManager.GetPlayerNetworkObject(clientId);
            if (player != null)
                player.GetComponent<PlayerHealth>().GoHome();
        }

        /// <summary>The next spawn point on the team's side.</summary>
        public Vector3 GetSpawnPosition(int team)
        {
            Transform[] spawnPoints = team == TeamManager.TEAM_A ? teamASpawnPoints : teamBSpawnPoints;
            ref int index = ref (team == TeamManager.TEAM_A ? ref teamAIndex : ref teamBIndex);

            if (spawnPoints == null || spawnPoints.Length == 0)
            {
                Debug.LogWarning($"[SpawnManager] No spawn points for team {team}, using origin");
                return Vector3.zero;
            }

            Vector3 pos = spawnPoints[index % spawnPoints.Length].position;
            index++;
            return pos;
        }

        private void SpawnPlayer(ulong clientId, Vector3 position, int team)
        {
            GameObject player = Instantiate(playerPrefab, position, Quaternion.identity);
            NetworkObject netObj = player.GetComponent<NetworkObject>();
            if (netObj == null)
            {
                Debug.LogError($"[SpawnManager] Player prefab missing NetworkObject component!");
                Destroy(player);
                return;
            }
            netObj.SpawnAsPlayerObject(clientId);

            spawnedPlayers.Add(clientId);
            Debug.Log($"[SpawnManager] Player {clientId} spawned at Team {(team == TeamManager.TEAM_A ? "A" : "B")}");
        }
    }
}

using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace RistoranteRumble
{
    [RequireComponent(typeof(NetworkObject))]
    public class CustomerSpawner : NetworkBehaviour
    {
        [Header("Spawning")]
        [SerializeField] private NetworkObject customerPrefab;
        [SerializeField] private DayPhaseSettingsSO settings;

        [Header("Placement")]
        [SerializeField] private Transform[] spawnPoints;
        [SerializeField] private Transform exitPoint;

        private readonly List<NetworkObject> _alive = new List<NetworkObject>();
        private Coroutine _spawnLoop;

        private static readonly System.Predicate<NetworkObject> _isDespawned = n => n == null || !n.IsSpawned;

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                _spawnLoop = StartCoroutine(SpawnLoop());
            }
        }

        // Matched unsubscribe lifecycle with subscribe (OnNetworkSpawn → OnNetworkDespawn).
        public override void OnNetworkDespawn()
        {
            if (IsServer)
            {
                if (_spawnLoop != null)
                {
                    StopCoroutine(_spawnLoop);
                    _spawnLoop = null;
                }
            }
        }

        private static bool IsOpen =>
            GameManager.Instance == null || GameManager.Instance.CurrentState.Value == GameState.DayPhase;

        private IEnumerator SpawnLoop()
        {
            var wait = new WaitForSeconds(settings.customerSpawnInterval);
            var untilOpen = new WaitUntil(() => IsOpen);
            while (true)
            {
                yield return untilOpen;

                // Cull null/despawned references
                _alive.RemoveAll(_isDespawned);

                if (_alive.Count < settings.maxCustomers)
                    SpawnOne();

                yield return wait;
            }
        }

        private void SpawnOne()
        {
            var spawnT = ChooseSpawnPoint();
            var no = Instantiate(customerPrefab, spawnT.position, spawnT.rotation);
            if (no.TryGetComponent(out CustomerAgent customer))
                customer.SetExitPoint(exitPoint);
            no.Spawn(true); // server spawns; visible to all clients

            _alive.Add(no);
        }

        private Transform ChooseSpawnPoint()
        {
            if (spawnPoints != null && spawnPoints.Length > 0)
            {
                return spawnPoints[Random.Range(0, spawnPoints.Length)];
            }
            return transform;
        }
    }
}

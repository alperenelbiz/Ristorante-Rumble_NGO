using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace RistoranteRumble
{
    /// <summary>
    /// A bag of stolen money on the ground. The server gives it to the first living player who walks over it.
    /// It never moves, so its spawn position is all that late joiners need.
    /// </summary>
    public class DroppedMoney : NetworkBehaviour
    {
        private const float DROP_START_HEIGHT = 0.5f;
        private const float DROP_DISTANCE = 100f;
        private const float PICKUP_HEIGHT = 2f;

        [SerializeField] private NightPhaseSettingsSO settings;
        [Tooltip("What a falling bag lands on.")]
        [SerializeField] private LayerMask groundLayers;

        public NetworkVariable<int> Amount = new(
            0,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        /// <summary>Every bag that lies around now.</summary>
        public static readonly List<DroppedMoney> All = new();

        // Server only
        private int startAmount;
        private int stolenFrom;

        /// <summary>Called on the prefab, server only. False when there is no ground below, so nobody could reach the bag.</summary>
        public bool TryDrop(Vector3 from, int amount, int team)
        {
            if (!Physics.Raycast(from + Vector3.up * DROP_START_HEIGHT, Vector3.down, out var ground, DROP_DISTANCE,
                    groundLayers, QueryTriggerInteraction.Ignore))
                return false;

            var bag = Instantiate(this, ground.point, Quaternion.identity);
            bag.startAmount = amount;
            bag.stolenFrom = team;
            bag.NetworkObject.Spawn(true);
            return true;
        }

        public override void OnNetworkSpawn()
        {
            All.Add(this);
            if (!IsServer) return;

            Amount.Value = startAmount;
            GameEvents.OnGameStateChanged += OnGameStateChanged;
        }

        public override void OnNetworkDespawn()
        {
            All.Remove(this);
            GameEvents.OnGameStateChanged -= OnGameStateChanged;
        }

        private void Update()
        {
            if (!IsSpawned || !IsServer) return;

            foreach (var player in PlayerHeist.All)
            {
                if (!IsTouchedBy(player.transform.position) || !player.TryPickUp(Amount.Value, stolenFrom)) continue;

                NetworkObject.Despawn();
                return;
            }
        }

        private bool IsTouchedBy(Vector3 position)
        {
            Vector3 offset = position - transform.position;
            bool sameHeight = Mathf.Abs(offset.y) <= PICKUP_HEIGHT;
            offset.y = 0f;
            return sameHeight && offset.magnitude <= settings.pickupRadius;
        }

        private void OnGameStateChanged(GameState prev, GameState current)
        {
            if (prev != GameState.NightPhase || current == GameState.NightPhase) return;

            if (EconomyManager.Instance != null)
                EconomyManager.Instance.ReturnStolen(stolenFrom, Amount.Value);
            NetworkObject.Despawn();
        }
    }
}

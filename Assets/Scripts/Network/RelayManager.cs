using System;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Networking.Transport.Relay;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using UnityEngine;

namespace RistoranteRumble
{
    public class RelayManager : MonoBehaviour
    {
        public static RelayManager Instance { get; private set; }

        [SerializeField] private LobbySettingsSO settings;

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
                DontDestroyOnLoad(gameObject);
                UnityTransport.s_DriverConstructor = new PacketSizeLimit(settings.maxPacketSize);
            }
            else
            {
                Destroy(gameObject);
            }
        }

        public async Task<string> CreateRelay(int maxConnections = 9)
        {
            try
            {
                Debug.Log($"[RelayManager] Creating relay for {maxConnections} connections...");
            
                Allocation allocation = await RelayService.Instance.CreateAllocationAsync(maxConnections);
                string joinCode = await RelayService.Instance.GetJoinCodeAsync(allocation.AllocationId);
            
                UseRelay(AllocationUtils.ToRelayServerData(allocation, "dtls"));
            
                Debug.Log("[RelayManager] Relay created");
            
                return joinCode;
            }
            catch (Exception e)
            {
                Debug.LogError($"[RelayManager] Create relay failed: {e.Message}");
                return null;
            }
        }

        /// <param name="isWanted">Asked after the answer: the player may have cancelled, or be in another session already.</param>
        public async Task<bool> JoinRelay(string joinCode, Func<bool> isWanted)
        {
            try
            {
                Debug.Log("[RelayManager] Joining relay...");
            
                JoinAllocation joinAllocation = await RelayService.Instance.JoinAllocationAsync(joinCode);
            
                if (!isWanted()) return false;

                UseRelay(AllocationUtils.ToRelayServerData(joinAllocation, "dtls"));
            
                Debug.Log("[RelayManager] Successfully joined relay!");
            
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"[RelayManager] Join relay failed: {e.Message}");
                return false;
            }
        }

        private void UseRelay(RelayServerData server)
        {
            NetworkManager.Singleton.GetComponent<UnityTransport>().SetRelayServerData(server);
            // The host refuses another number at once. With different packet sizes the join would never end.
            NetworkManager.Singleton.NetworkConfig.ProtocolVersion = (ushort)settings.maxPacketSize;
        }
    }
}

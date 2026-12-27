using System;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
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
            
                UnityTransport transport = NetworkManager.Singleton.GetComponent<UnityTransport>();
                transport.SetRelayServerData(AllocationUtils.ToRelayServerData(allocation, "dtls"));
            
                Debug.Log("[RelayManager] Relay created");
            
                return joinCode;
            }
            catch (Exception e)
            {
                Debug.LogError($"[RelayManager] Create relay failed: {e.Message}");
                return null;
            }
        }

        public async Task<bool> JoinRelay(string joinCode)
        {
            try
            {
                Debug.Log("[RelayManager] Joining relay...");
            
                JoinAllocation joinAllocation = await RelayService.Instance.JoinAllocationAsync(joinCode);
            
                UnityTransport transport = NetworkManager.Singleton.GetComponent<UnityTransport>();
                transport.SetRelayServerData(AllocationUtils.ToRelayServerData(joinAllocation, "dtls"));
            
                Debug.Log("[RelayManager] Successfully joined relay!");
            
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"[RelayManager] Join relay failed: {e.Message}");
                return false;
            }
        }
    }
}

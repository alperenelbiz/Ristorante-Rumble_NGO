using System.Collections;
using Unity.Netcode;
using UnityEngine;

namespace RistoranteRumble
{
    /// <summary>
    /// Auto-starts host on Play for test scenes. Drop into any test scene.
    /// Test scenes are host-only: they are not in the build list, so a client cannot sync them.
    /// Test multiplayer through MainMenu.
    /// </summary>
    public class TestBootstrap : MonoBehaviour
    {
        [SerializeField] private bool autoStartHost = true;
        [SerializeField] private bool autoAssignTeam = true;

        private IEnumerator Start()
        {
            if (NetworkManager.Singleton == null)
            {
                Debug.LogError("[TestBootstrap] No NetworkManager in scene");
                yield break;
            }

            if (autoStartHost)
            {
                NetworkManager.Singleton.StartHost();
                Debug.Log("[TestBootstrap] Host started");
            }

            // Wait one frame for NetworkBehaviours to spawn
            yield return null;

            if (autoAssignTeam && TeamManager.Instance != null)
            {
                ulong localId = NetworkManager.Singleton.LocalClientId;
                TeamManager.Instance.AssignPlayerToTeam(localId, TeamManager.TEAM_A);
                Debug.Log($"[TestBootstrap] Local client {localId} assigned to TeamA");
            }

            Debug.Log("[TestBootstrap] Host started, ready for testing");
        }
    }
}

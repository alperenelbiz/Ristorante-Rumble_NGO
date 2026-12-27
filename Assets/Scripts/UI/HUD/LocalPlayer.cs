using Unity.Netcode;

namespace RistoranteRumble
{
    /// <summary>The player of this computer, for screens. Both answers are empty until the match has given them.</summary>
    public static class LocalPlayer
    {
        public static int Team
        {
            get
            {
                var network = NetworkManager.Singleton;
                if (network == null || !network.IsListening || TeamManager.Instance == null || !TeamManager.Instance.IsSpawned) return -1;
                return TeamManager.Instance.GetPlayerTeam(network.LocalClientId);
            }
        }

        public static NetworkObject Object
        {
            get
            {
                var network = NetworkManager.Singleton;
                return network != null && network.LocalClient != null ? network.LocalClient.PlayerObject : null;
            }
        }
    }
}

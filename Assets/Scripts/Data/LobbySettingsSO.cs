using UnityEngine;

namespace RistoranteRumble
{
    [CreateAssetMenu(fileName = "LobbySettings", menuName = "RistoranteRumble/LobbySettings")]
    public class LobbySettingsSO : ScriptableObject
    {
        [Header("Requests to the Lobby service")]
        [Tooltip("Seconds between two signs of life of the host. The service hides a lobby after 30 seconds without one.")]
        [Range(5f, 25f)] public float heartbeatInterval = 15f;
        [Tooltip("Seconds between two looks at the lobby. The service allows one per second.")]
        [Min(1.1f)] public float pollInterval = 1.5f;

        [Header("Players who are gone without a goodbye, for example after a crash")]
        [Tooltip("After a match, the host removes a member who is not back in the room after this many seconds. Nobody can start before that.")]
        [Min(5f)] public float memberReturnTimeout = 20f;
        [Tooltip("The others leave the room when the host gave no sign of life for this many seconds. Keep it above two heartbeats.")]
        [Min(20f)] public float hostSilenceTimeout = 45f;

        [Header("Connecting to the host")]
        [Tooltip("How often a player tries to connect to the host before giving up. A failed try takes more than 10 seconds, and a match of three or more starts without them after Load Timeout (PhaseSettings).")]
        [Range(1, 5)] public int connectionTries = 3;
        [Tooltip("No new try starts after this many seconds. One try can take 20 more, and the host gives up after Give Up Waiting After (PhaseSettings).")]
        [Min(0f)] public float connectionTimeLimit = 35f;
        [Tooltip("Bytes of the largest packet. Players with different values can not play together. With Unity's default of 1400 some connections, seen behind a VPN, lose every full packet and the join never ends. Smaller costs a little more traffic.")]
        [Range(548, 1400)] public int maxPacketSize = 1200;

        public bool AllowsTry(int number, float elapsed) => number <= connectionTries && elapsed < connectionTimeLimit;
    }
}

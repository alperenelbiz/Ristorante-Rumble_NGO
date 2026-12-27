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
    }
}

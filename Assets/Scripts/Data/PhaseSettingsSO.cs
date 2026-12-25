using UnityEngine;

namespace RistoranteRumble
{
    [CreateAssetMenu(fileName = "PhaseSettings", menuName = "RistoranteRumble/PhaseSettings")]
    public class PhaseSettingsSO : ScriptableObject
    {
        [Header("Timers")]
        public float dayPhaseDuration = 120f;
        public float nightPhaseDuration = 60f;
        public float startCountdown = 5f;
        public float transitionDuration = 3f;

        [Header("Players")]
        public int minPlayersToStart = 2;
        [Tooltip("Stop waiting for lobby members who have not loaded after this many seconds.")]
        public float loadTimeout = 30f;
    }
}

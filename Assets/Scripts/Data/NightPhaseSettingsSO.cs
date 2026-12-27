using UnityEngine;

namespace RistoranteRumble
{
    [CreateAssetMenu(fileName = "NightPhaseSettings", menuName = "RistoranteRumble/NightPhaseSettings")]
    public class NightPhaseSettingsSO : ScriptableObject
    {
        [Header("Heist")]
        [Tooltip("Part of the rival's money one player takes at a time.")]
        [Range(0f, 1f)] public float stolenShare = 0.2f;
    }
}

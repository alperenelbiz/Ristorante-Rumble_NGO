using UnityEngine;

namespace RistoranteRumble
{
    [CreateAssetMenu(fileName = "NightPhaseSettings", menuName = "RistoranteRumble/NightPhaseSettings")]
    public class NightPhaseSettingsSO : ScriptableObject
    {
        [Header("Heist")]
        [Tooltip("The most a team can lose in one night, as a part of what its vault held when the night began.")]
        [Range(0f, 1f)] public float nightlyStealShare = 0.3f;
        [Tooltip("Part of that nightly limit a thief takes in one trip. 0.5 = two trips.")]
        [Range(0f, 1f)] public float tripStealShare = 0.5f;
        [Tooltip("Seconds E must be held at the rival's vault.")]
        [Min(0f)] public float stealSeconds = 2f;
        [Tooltip("Metres a thief may move while taking money before it is cancelled. Below about 1 a slow connection cancels honest thieves.")]
        [Min(0f)] public float stealMoveLimit = 1.5f;
        [Tooltip("Speed while carrying money. 0.7 = 70 % of normal.")]
        [Range(0.1f, 1f)] public float carrySpeedMultiplier = 0.7f;
        [Tooltip("How close a player must walk to a dropped bag to pick it up.")]
        [Min(0f)] public float pickupRadius = 1.2f;
        [Tooltip("Tells a team as soon as a rival has taken money out of its vault, so that it can chase the thief.")]
        public bool stealAlarm = true;
    }
}

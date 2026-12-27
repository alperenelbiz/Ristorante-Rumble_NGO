using UnityEngine;

namespace RistoranteRumble
{
    [CreateAssetMenu(fileName = "CombatSettings", menuName = "RistoranteRumble/CombatSettings")]
    public class CombatSettingsSO : ScriptableObject
    {
        [Header("Health")]
        [Min(1)] public int maxHealth = 100;
        [Tooltip("Seconds between dying and standing at the own side again.")]
        [Min(0f)] public float respawnDelay = 4f;

        [Header("Pistol")]
        [Tooltip("Health one hit takes. The defaults need four hits.")]
        [Min(1)] public int damage = 25;
        [Tooltip("Seconds between two shots.")]
        [Min(0.02f)] public float fireInterval = 0.3f;
        [Tooltip("How far a bullet flies, in metres.")]
        [Min(1f)] public float range = 40f;
        [Min(1)] public int magazineSize = 8;
        [Tooltip("Seconds a reload takes. The animation gets faster or slower with it.")]
        [Min(0.1f)] public float reloadTime = 1.4f;
        [Tooltip("Height above the feet where the bullet starts, in the middle of the body. A low wall below this height gives no cover to shoot from.")]
        [Min(0f)] public float muzzleHeight = 1.1f;
        [Tooltip("What stops a bullet.")]
        public LayerMask hitMask = Physics.DefaultRaycastLayers;

        [Header("What the server forgives a slow connection")]
        [Tooltip("How far the shooter may be from where the server sees them, in metres.")]
        [Min(0f)] public float originTolerance = 3f;
        [Tooltip("The same, but only up and down. Smaller, or someone behind cover could shoot over it.")]
        [Min(0f)] public float originHeightTolerance = 1.5f;
        [Tooltip("How much too early one shot may arrive, in seconds. The average rate stays the same.")]
        [Min(0f)] public float fireIntervalGrace = 0.1f;
    }
}

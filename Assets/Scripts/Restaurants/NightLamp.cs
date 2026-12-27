using UnityEngine;

namespace RistoranteRumble
{
    /// <summary>A lamp that comes on when the night falls.</summary>
    [RequireComponent(typeof(Light))]
    public class NightLamp : MonoBehaviour
    {
        private Light lamp;
        private float fullIntensity;

        private void Awake()
        {
            lamp = GetComponent<Light>();
            fullIntensity = lamp.intensity;
        }

        private void Update()
        {
            lamp.intensity = fullIntensity * LightingManager.NightAmount;
            lamp.enabled = lamp.intensity > 0f;
        }
    }
}

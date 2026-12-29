using UnityEngine;
using UnityEngine.Rendering;

namespace RistoranteRumble
{
    [CreateAssetMenu(fileName = "LightingSettings", menuName = "RistoranteRumble/LightingSettings")]
    public class LightingSettingsSO : ScriptableObject
    {
        [System.Serializable]
        public struct Mood
        {
            [Header("Sun or moon")]
            public Color sunColor;
            [Min(0f)] public float sunIntensity;
            [Tooltip("Degrees above the horizon, and the compass direction the light goes to.")]
            public Vector2 sunAngles;

            [Header("Light from everywhere")]
            public Color ambientSky;
            public Color ambientHorizon;
            public Color ambientGround;

            [Header("Sky")]
            public Color skyTop;
            public Color skyHorizon;
            [Tooltip("Alpha is how visible the clouds are.")]
            public Color clouds;
            [Range(0f, 1f)] public float stars;
        }

        public Mood day;
        public Mood night;

        [Header("Change between them")]
        [Tooltip("How long the light takes from day to night and back, in seconds.")]
        [Min(0.01f)] public float changeTime = 2.5f;

        [Header("Camera look: tone mapping, bloom, colours")]
        [Tooltip("Always on.")]
        public VolumeProfile dayLook;
        [Tooltip("Comes on top at night.")]
        public VolumeProfile nightLook;
        public Material sky;
    }
}

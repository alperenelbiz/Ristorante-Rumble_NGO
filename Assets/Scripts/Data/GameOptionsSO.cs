using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace RistoranteRumble
{
    [Serializable]
    public class QualityPreset
    {
        public string name;
        [Tooltip("The render pipeline asset this choice uses. Keep the same features switched on in all of them: " +
                 "a build only contains the shaders that the asset in the project's quality settings needs.")]
        public RenderPipelineAsset pipeline;
    }

    /// <summary>What the settings screen offers, and what counts until the player chooses something else.</summary>
    [CreateAssetMenu(fileName = "GameOptions", menuName = "RistoranteRumble/GameOptions")]
    public class GameOptionsSO : ScriptableObject
    {
        [Header("Sound")]
        [Range(0f, 1f)] public float masterVolume = 0.8f;
        [Range(0f, 1f)] public float musicVolume = 0.7f;
        [Range(0f, 1f)] public float effectsVolume = 1f;

        [Header("Mouse")]
        [Tooltip("1 = the sensitivity of the PlayerSettings asset.")]
        [Min(0.01f)] public float lookSensitivity = 1f;
        [Min(0.01f)] public float minLookSensitivity = 0.2f;
        [Min(0.01f)] public float maxLookSensitivity = 3f;

        [Header("Display")]
        public bool vSync = true;
        [Tooltip("Frames per second while another window is in front. VSync is off then, because it slows the whole match down on a hidden Mac window.")]
        [Min(30)] public int backgroundFrameRate = 60;
        [Tooltip("From fast to beautiful.")]
        public QualityPreset[] qualities;
        [Tooltip("Position in the list above, starting at 0.")]
        [Min(0)] public int quality;
    }
}

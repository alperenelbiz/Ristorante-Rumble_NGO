using System;
using UnityEngine;

namespace RistoranteRumble
{
    // The numbers are saved in the library: add new sounds at the end
    public enum SoundId
    {
        CookingLoop = 0,
        DishReady = 1,
        Burned = 2,
        Take = 3,
        Put = 4,
        Served = 5,
        Money = 6,
        CustomerAngry = 7,
        OrderArrived = 8,
        Shot = 9,
        Reload = 10,
        Hit = 11,
        HitConfirmed = 12,
        Death = 13,
        Respawn = 14,
        MoneyGrab = 15,
        Footstep = 16,
        PhaseNight = 17,
        PhaseDay = 18,
        Tick = 19,
        Click = 20,
        Win = 21,
        Lose = 22,
    }

    [Serializable]
    public class SoundEntry
    {
        public SoundId id;
        [Tooltip("One of these is picked at random.")]
        public AudioClip[] clips;
        [Range(0f, 1f)] public float volume = 1f;
        [Tooltip("0.1 = up to 10% higher or lower each time.")]
        [Range(0f, 0.5f)] public float pitchVariation;
        [Tooltip("Off: the same everywhere, for sounds that belong to the player or the interface.")]
        public bool is3D;
        [Tooltip("Full volume up to this many metres from the player.")]
        [Min(0f)] public float fullVolumeDistance = 4f;
        [Tooltip("Not played at all from this many metres on.")]
        [Min(0.1f)] public float silentDistance = 20f;
        [Tooltip("When more would play at once, only the nearest ones do.")]
        [Min(1)] public int maxSimultaneous = 3;
    }

    [CreateAssetMenu(fileName = "AudioLibrary", menuName = "RistoranteRumble/AudioLibrary")]
    public class AudioLibrarySO : ScriptableObject
    {
        [Header("Music")]
        public AudioClip menuMusic;
        public AudioClip dayMusic;
        public AudioClip nightMusic;
        [Range(0f, 1f)] public float musicVolume = 0.6f;
        [Tooltip("Seconds one piece needs to fade into the next.")]
        [Min(0.01f)] public float musicCrossfade = 1.5f;

        [Header("Rules")]
        [Tooltip("The last seconds of a phase tick.")]
        [Min(0)] public int tickFromSeconds = 10;
        [Tooltip("Metres a player moves between two footsteps.")]
        [Min(0.1f)] public float stepLength = 1.9f;
        [Tooltip("The own footsteps are always closest to the ear, so they are played more quietly.")]
        [Range(0f, 1f)] public float ownStepVolume = 0.4f;

        [Header("Sounds")]
        public SoundEntry[] sounds;

        public SoundEntry Get(SoundId id)
        {
            foreach (var sound in sounds)
                if (sound.id == id) return sound;
            return null;
        }
    }
}

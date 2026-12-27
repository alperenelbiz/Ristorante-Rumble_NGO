using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RistoranteRumble
{
    public enum MusicTrack
    {
        None,
        Menu,
        Day,
        Night,
    }

    /// <summary>
    /// Plays sounds and music from the AudioLibrary. Lives through scene changes, so there is one per computer.
    /// Decides nothing about the game: GameSounds, PlayerSounds and CustomerSounds say what to play.
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        [SerializeField] private AudioLibrarySO library;
        [Tooltip("Replaces the listener of the camera: it stands where the player stands and looks where the camera looks.")]
        [SerializeField] private AudioListener ears;

        private const float EAR_HEIGHT = 1.5f;

        private class Voice
        {
            public AudioSource Source;
            public SoundEntry Sound;
            public float Scale;
            public float EndsAt; // own clock: AudioSource.isPlaying is false on a computer without a sound card
        }

        private readonly List<Voice> voices = new();
        private readonly AudioSource[] music = new AudioSource[2];
        private readonly float[] musicLevel = new float[2];
        private int activeMusic;

        public AudioLibrarySO Library => library;
        public MusicTrack Track { get; private set; }

        private void Awake()
        {
            // W1 — singleton guard
            if (Instance != null && Instance != this)
            {
                // Also keeps the other components of this copy from starting
                gameObject.SetActive(false);
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);

            for (int i = 0; i < music.Length; i++)
            {
                music[i] = NewSource("Music");
                music[i].loop = true;
            }
            SceneManager.sceneLoaded += OnSceneLoaded;
            UseOwnEars();
        }

        private void OnDestroy()
        {
            if (Instance != this) return;

            Instance = null;
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode) => UseOwnEars();

        // By day the camera hangs 12 m above the player, at night 3 m behind: heard from there, no distance would fit both
        private void UseOwnEars()
        {
            foreach (var listener in FindObjectsByType<AudioListener>(FindObjectsSortMode.None))
                listener.enabled = listener == ears;
            ears.enabled = true;
        }

        private AudioSource NewSource(string label)
        {
            var go = new GameObject(label);
            go.transform.SetParent(transform);
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.dopplerLevel = 0f;
            return source;
        }

        private void LateUpdate()
        {
            MoveEars();

            AudioListener.volume = GameSettings.Gain(GameSettings.MasterVolume);
            float effects = GameSettings.Gain(GameSettings.EffectsVolume);
            foreach (var voice in voices)
                if (IsBusy(voice)) voice.Source.volume = voice.Sound.volume * voice.Scale * effects;

            FadeMusic();
        }

        private void MoveEars()
        {
            var view = Camera.main;
            if (view == null) return;

            var nm = NetworkManager.Singleton;
            var player = nm != null && nm.LocalClient != null ? nm.LocalClient.PlayerObject : null;
            ears.transform.SetPositionAndRotation(
                player != null ? player.transform.position + Vector3.up * EAR_HEIGHT : view.transform.position,
                view.transform.rotation);
        }

        // --- Sounds ---

        /// <summary>For sounds without a place.</summary>
        public bool Play(SoundId id) => Play(id, ears.transform.position);

        /// <summary>False when the sound is too far away or enough nearer ones are playing.</summary>
        public bool Play(SoundId id, Vector3 position, float scale = 1f) => StartVoice(id, position, scale, false) != null;

        /// <summary>Plays until StopLoop gets the returned source back. Null when it can not play.</summary>
        public AudioSource StartLoop(SoundId id, Vector3 position) => StartVoice(id, position, 1f, true)?.Source;

        public void StopLoop(AudioSource source)
        {
            foreach (var voice in voices)
                if (source != null && voice.Source == source) Silence(voice);
        }

        /// <summary>How many of these are playing now.</summary>
        public int CountPlaying(SoundId id)
        {
            int count = 0;
            foreach (var voice in voices)
                if (IsBusy(voice) && voice.Sound.id == id) count++;
            return count;
        }

        private Voice StartVoice(SoundId id, Vector3 position, float scale, bool loop)
        {
            var sound = library.Get(id);
            if (sound == null || sound.clips == null || sound.clips.Length == 0) return null;

            // A loop starts even far away, because the player may walk up to it
            float distance = sound.is3D ? DistanceToEars(position) : 0f;
            if (!loop && distance >= sound.silentDistance) return null;

            if (CountPlaying(id) >= sound.maxSimultaneous)
            {
                var farthest = FarthestVoice(id);
                if (loop || !sound.is3D || DistanceToEars(farthest.Source.transform.position) <= distance) return null;
                Silence(farthest);
            }

            var clip = sound.clips[Random.Range(0, sound.clips.Length)];
            var voice = FreeVoice();
            voice.Sound = sound;
            voice.Scale = scale;

            var source = voice.Source;
            source.transform.position = position;
            source.clip = clip;
            source.loop = loop;
            source.pitch = 1f + Random.Range(-sound.pitchVariation, sound.pitchVariation);
            source.volume = sound.volume * scale * GameSettings.Gain(GameSettings.EffectsVolume);
            source.spatialBlend = sound.is3D ? 1f : 0f;
            source.minDistance = sound.fullVolumeDistance;
            source.maxDistance = Mathf.Max(sound.silentDistance, sound.fullVolumeDistance + 0.1f);
            // Two stations that start together must not hiss in step
            source.timeSamples = loop ? Random.Range(0, clip.samples) : 0;
            source.Play();

            voice.EndsAt = loop ? float.PositiveInfinity : Time.realtimeSinceStartup + clip.length / source.pitch;
            return voice;
        }

        private float DistanceToEars(Vector3 position) => Vector3.Distance(position, ears.transform.position);

        private static bool IsBusy(Voice voice) => voice.EndsAt > Time.realtimeSinceStartup;

        private static void Silence(Voice voice)
        {
            voice.Source.Stop();
            voice.EndsAt = 0f;
        }

        private Voice FreeVoice()
        {
            foreach (var voice in voices)
                if (!IsBusy(voice)) return voice;

            var added = new Voice { Source = NewSource("Sound") };
            voices.Add(added);
            return added;
        }

        private Voice FarthestVoice(SoundId id)
        {
            Voice farthest = null;
            float distance = -1f;
            foreach (var voice in voices)
            {
                if (!IsBusy(voice) || voice.Sound.id != id) continue;

                float d = DistanceToEars(voice.Source.transform.position);
                if (d <= distance) continue;
                distance = d;
                farthest = voice;
            }
            return farthest;
        }

        // --- Music ---

        public void PlayMusic(MusicTrack track)
        {
            if (track == Track) return;
            Track = track;

            // The other source may still be fading out the very piece that is wanted again
            activeMusic = 1 - activeMusic;
            var clip = ClipOf(track);
            var source = music[activeMusic];
            if (source.clip == clip && source.isPlaying) return;

            source.Stop();
            source.clip = clip;
            musicLevel[activeMusic] = 0f;
            if (clip != null) source.Play();
        }

        private AudioClip ClipOf(MusicTrack track) => track switch
        {
            MusicTrack.Menu => library.menuMusic,
            MusicTrack.Day => library.dayMusic,
            MusicTrack.Night => library.nightMusic,
            _ => null,
        };

        private void FadeMusic()
        {
            float volume = library.musicVolume * GameSettings.Gain(GameSettings.MusicVolume);
            for (int i = 0; i < music.Length; i++)
            {
                musicLevel[i] = Mathf.MoveTowards(musicLevel[i], i == activeMusic ? 1f : 0f, Time.unscaledDeltaTime / library.musicCrossfade);
                music[i].volume = musicLevel[i] * volume;
                if (musicLevel[i] <= 0f && i != activeMusic && music[i].isPlaying) music[i].Stop();
            }
        }
    }
}

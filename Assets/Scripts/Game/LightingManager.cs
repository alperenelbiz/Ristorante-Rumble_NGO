using UnityEngine;
using UnityEngine.Rendering;

namespace RistoranteRumble
{
    /// <summary>Blends sun, ambient light, sky and camera look between day and night.</summary>
    public class LightingManager : MonoBehaviour
    {
        [SerializeField] private Light directionalLight;
        [SerializeField] private LightingSettingsSO settings;

        private static readonly int NIGHT_AMOUNT = Shader.PropertyToID("_NightAmount");
        private static readonly int TOP = Shader.PropertyToID("_Top");
        private static readonly int HORIZON = Shader.PropertyToID("_Horizon");
        private static readonly int CLOUDS = Shader.PropertyToID("_Clouds");
        private static readonly int STARS = Shader.PropertyToID("_Stars");

        private Volume nightVolume;
        private Material sky;
        private float target;

        /// <summary>0 by day, 1 at night. Lamps follow it.</summary>
        public static float NightAmount { get; private set; }

        // Awake, not Start: Start could overwrite the state GameManager announces on spawn
        private void Awake()
        {
            AddVolume(settings.dayLook, 0f);
            nightVolume = AddVolume(settings.nightLook, 1f);
            sky = new Material(settings.sky);
            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            Show(0f);
        }

        private void OnEnable()
        {
            GameEvents.OnGameStateChanged += OnGameStateChanged;
        }

        private void OnDisable()
        {
            GameEvents.OnGameStateChanged -= OnGameStateChanged;
        }

        private void OnDestroy() => Destroy(sky);

        private void OnGameStateChanged(GameState prev, GameState current)
        {
            switch (current)
            {
                case GameState.WaitingForPlayers:
                case GameState.Starting:
                case GameState.DayPhase:
                case GameState.GameOver:
                    target = 0f;
                    break;
                case GameState.Transition:
                case GameState.NightPhase:
                    target = 1f;
                    break;
            }
        }

        private void Update()
        {
            if (!Mathf.Approximately(NightAmount, target))
                Show(Mathf.MoveTowards(NightAmount, target, Time.deltaTime / settings.changeTime));
        }

        private Volume AddVolume(VolumeProfile profile, float priority)
        {
            var volume = gameObject.AddComponent<Volume>();
            volume.sharedProfile = profile;
            volume.priority = priority;
            return volume;
        }

        private void Show(float amount)
        {
            NightAmount = amount;
            Shader.SetGlobalFloat(NIGHT_AMOUNT, amount);
            float t = Mathf.SmoothStep(0f, 1f, amount);
            nightVolume.weight = t;

            var day = settings.day;
            var night = settings.night;
            directionalLight.color = Color.Lerp(day.sunColor, night.sunColor, t);
            directionalLight.intensity = Mathf.Lerp(day.sunIntensity, night.sunIntensity, t);
            directionalLight.transform.rotation = Quaternion.Slerp(Quaternion.Euler(day.sunAngles), Quaternion.Euler(night.sunAngles), t);

            RenderSettings.ambientSkyColor = Color.Lerp(day.ambientSky, night.ambientSky, t);
            RenderSettings.ambientEquatorColor = Color.Lerp(day.ambientHorizon, night.ambientHorizon, t);
            RenderSettings.ambientGroundColor = Color.Lerp(day.ambientGround, night.ambientGround, t);

            sky.SetColor(TOP, Color.Lerp(day.skyTop, night.skyTop, t));
            sky.SetColor(HORIZON, Color.Lerp(day.skyHorizon, night.skyHorizon, t));
            sky.SetColor(CLOUDS, Color.Lerp(day.clouds, night.clouds, t));
            sky.SetFloat(STARS, Mathf.Lerp(day.stars, night.stars, t));
        }
    }
}

using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace RistoranteRumble
{
    /// <summary>The settings screen, the same prefab in the main menu and in the pause menu.</summary>
    public class SettingsUI : MonoBehaviour
    {
        [SerializeField] private GameObject panel;

        [Header("Sound")]
        [SerializeField] private Slider masterSlider;
        [SerializeField] private TMP_Text masterValue;
        [SerializeField] private Slider musicSlider;
        [SerializeField] private TMP_Text musicValue;
        [SerializeField] private Slider effectsSlider;
        [SerializeField] private TMP_Text effectsValue;

        [Header("Display")]
        [SerializeField] private TMP_Dropdown resolutionDropdown;
        [SerializeField] private TMP_Dropdown windowDropdown;
        [SerializeField] private TMP_Dropdown qualityDropdown;
        [SerializeField] private Toggle vSyncToggle;

        [Header("Mouse")]
        [SerializeField] private Slider sensitivitySlider;
        [SerializeField] private TMP_Text sensitivityValue;
        [SerializeField] private Toggle invertToggle;

        [Header("Buttons")]
        [SerializeField] private Button resetHintsButton;
        [SerializeField] private TMP_Text resetHintsText;
        [SerializeField] private Button closeButton;

        private const int FULL_SCREEN = 0; // position in the window dropdown

        private List<Vector2Int> sizes = new();
        private string resetHintsLabel;
        private bool isListening;

        public bool IsOpen => panel.activeSelf;

        private void Awake()
        {
            panel.SetActive(false);
            resetHintsLabel = resetHintsText.text;

            resetHintsButton.onClick.AddListener(ResetHints);
            closeButton.onClick.AddListener(Close);
        }

        // Not before the first Open has set the limits: a slider reports the value it moves into its limits
        private void ListenOnce()
        {
            if (isListening) return;
            isListening = true;

            masterSlider.onValueChanged.AddListener(v => { GameSettings.MasterVolume = v; ShowValues(); });
            musicSlider.onValueChanged.AddListener(v => { GameSettings.MusicVolume = v; ShowValues(); });
            effectsSlider.onValueChanged.AddListener(v => { GameSettings.EffectsVolume = v; ShowValues(); });
            sensitivitySlider.onValueChanged.AddListener(v => { GameSettings.LookSensitivity = v; ShowValues(); });
            invertToggle.onValueChanged.AddListener(on => GameSettings.InvertLook = on);
            vSyncToggle.onValueChanged.AddListener(on => GameSettings.VSync = on);
            qualityDropdown.onValueChanged.AddListener(i => GameSettings.Quality = i);
            resolutionDropdown.onValueChanged.AddListener(_ => ChangeScreen());
            windowDropdown.onValueChanged.AddListener(_ => ChangeScreen());
        }

        private void Update()
        {
            if (IsOpen && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                Close();
        }

        public void Open()
        {
            var options = GameSettings.Options;
            sensitivitySlider.minValue = options.minLookSensitivity;
            sensitivitySlider.maxValue = options.maxLookSensitivity;

            masterSlider.SetValueWithoutNotify(GameSettings.MasterVolume);
            musicSlider.SetValueWithoutNotify(GameSettings.MusicVolume);
            effectsSlider.SetValueWithoutNotify(GameSettings.EffectsVolume);
            sensitivitySlider.SetValueWithoutNotify(GameSettings.LookSensitivity);
            invertToggle.SetIsOnWithoutNotify(GameSettings.InvertLook);
            vSyncToggle.SetIsOnWithoutNotify(GameSettings.VSync);

            Fill(qualityDropdown, options.qualities.Select(q => q.name), GameSettings.Quality);
            Fill(windowDropdown, new[] { "Full screen", "Window" }, Screen.fullScreen ? FULL_SCREEN : 1);

            var current = new Vector2Int(Screen.width, Screen.height);
            sizes = DistinctSizes(Screen.resolutions.Select(r => new Vector2Int(r.width, r.height)), current);
            Fill(resolutionDropdown, sizes.Select(s => $"{s.x} x {s.y}"), sizes.IndexOf(current));

            resetHintsText.text = resetHintsLabel;
            resetHintsButton.interactable = true;
            ShowValues();
            ListenOnce();
            panel.SetActive(true);
        }

        public void Close()
        {
            GameSettings.SaveNow();
            panel.SetActive(false);
        }

        /// <summary>Largest first. A monitor lists every size once per refresh rate, and a window can have any other size.</summary>
        public static List<Vector2Int> DistinctSizes(IEnumerable<Vector2Int> offered, Vector2Int current) =>
            offered.Append(current).Distinct().OrderByDescending(s => s.x).ThenByDescending(s => s.y).ToList();

        private static void Fill(TMP_Dropdown dropdown, IEnumerable<string> choices, int chosen)
        {
            dropdown.ClearOptions();
            dropdown.AddOptions(choices.ToList());
            dropdown.SetValueWithoutNotify(chosen);
        }

        private void ChangeScreen()
        {
            var size = sizes[resolutionDropdown.value];
            GameSettings.SetScreen(size.x, size.y, windowDropdown.value == FULL_SCREEN);
        }

        private void ResetHints()
        {
            GameSettings.ResetHints();
            resetHintsText.text = "Hints will show again";
            resetHintsButton.interactable = false;
        }

        private void ShowValues()
        {
            masterValue.text = $"{Mathf.RoundToInt(GameSettings.MasterVolume * 100f)}%";
            musicValue.text = $"{Mathf.RoundToInt(GameSettings.MusicVolume * 100f)}%";
            effectsValue.text = $"{Mathf.RoundToInt(GameSettings.EffectsVolume * 100f)}%";
            sensitivityValue.text = $"{GameSettings.LookSensitivity:0.0}x";
        }
    }
}

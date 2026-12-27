using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace RistoranteRumble
{
    /// <summary>
    /// Esc in the game. The match goes on for everyone, only this player's controls stop meanwhile.
    /// Runs before the other windows, so one press of Esc never closes a window and opens this one.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class PauseMenuUI : MonoBehaviour
    {
        [SerializeField] private GameObject panel;
        [SerializeField] private SettingsUI settings;
        [SerializeField] private Button resumeButton;
        [SerializeField] private Button settingsButton;
        [SerializeField] private Button leaveButton;
        [Tooltip("Only the host sees this.")]
        [SerializeField] private TMP_Text hostWarning;
        [Tooltip("When a phase change closes a window, Esc does nothing for this many seconds: the player meant that window.")]
        [SerializeField, Min(0f)] private float escapePause = 0.5f;

        private bool wasWindowOpen;
        private float escapeWorksAt;
        private InputActionMap playerInput;

        public static bool IsOpen { get; private set; }

        private void Awake()
        {
            playerInput = InputSystem.actions.FindActionMap("Player");
            panel.SetActive(false);
            resumeButton.onClick.AddListener(Close);
            settingsButton.onClick.AddListener(settings.Open);
            leaveButton.onClick.AddListener(Leave);
        }

        private void OnEnable()
        {
            GameEvents.OnGameStateChanged += OnGameStateChanged;
        }

        // Also when the scene goes away: the switched off controls would stay off in the next match
        private void OnDisable()
        {
            GameEvents.OnGameStateChanged -= OnGameStateChanged;
            if (!IsOpen) return;

            IsOpen = false;
            playerInput.Enable();
        }

        private void OnGameStateChanged(GameState prev, GameState current)
        {
            // The windows may have closed themselves before this call
            if (wasWindowOpen || IsAnotherWindowOpen()) escapeWorksAt = Time.unscaledTime + escapePause;

            // The result belongs to everyone, also to those who were in the menu
            if (IsOpen && current == GameState.GameOver) Close();
        }

        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                OnEscape();
            wasWindowOpen = IsAnotherWindowOpen();
        }

        private void OnEscape()
        {
            if (settings.IsOpen) return; // it closes itself and leaves this menu open

            if (IsOpen)
                Close();
            else if (!IsAnotherWindowOpen() && Time.unscaledTime >= escapeWorksAt)
                Open();
        }

        private static bool IsAnotherWindowOpen()
        {
            return (RecipeSelectUI.Instance != null && RecipeSelectUI.Instance.IsOpen) ||
                   (ShopUI.Instance != null && ShopUI.Instance.IsOpen);
        }

        // The camera locks the cursor when the night begins, also below an open menu
        private void LateUpdate()
        {
            if (IsOpen) SetCursor(true);
        }

        public void Open()
        {
            IsOpen = true;
            playerInput.Disable();
            hostWarning.gameObject.SetActive(NetworkManager.Singleton != null && NetworkManager.Singleton.IsHost);
            panel.SetActive(true);
            SetCursor(true);
        }

        public void Close()
        {
            IsOpen = false;
            playerInput.Enable();
            settings.Close();
            panel.SetActive(false);

            // The phase may have changed since the menu was opened
            bool night = GameManager.Instance != null &&
                         GameManager.Instance.CurrentState.Value is GameState.Transition or GameState.NightPhase;
            SetCursor(!night);
        }

        private static void SetCursor(bool free)
        {
            Cursor.lockState = free ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = free;
        }

        private void Leave()
        {
            leaveButton.interactable = false;
            // Without a SceneController the game scene was started on its own, as tests do
            if (SceneController.Instance != null)
                SceneController.Instance.ReturnToMenu();
            else if (NetworkManager.Singleton != null)
                NetworkManager.Singleton.Shutdown();
        }
    }
}

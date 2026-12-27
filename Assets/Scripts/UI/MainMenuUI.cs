using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace RistoranteRumble
{
    public class MainMenuUI : MonoBehaviour
    {
        [SerializeField] private Button playButton;
        [SerializeField] private Button settingsButton;
        [SerializeField] private Button quitButton;
    
        [SerializeField] private GameObject mainMenuPanel;
        [SerializeField] private GameObject lobbyBrowserPanel;
        [SerializeField] private GameObject lobbyRoomPanel;
        [SerializeField] private SettingsUI settings;

        [Header("Shared by all menu panels")]
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private TMP_Text statusText;
        [SerializeField] private GameObject statusPanel;
    
        private void Start()
        {
            playButton.onClick.AddListener(OnPlayClicked);
            settingsButton.onClick.AddListener(OnSettingsClicked);
            quitButton.onClick.AddListener(OnQuitClicked);
        
            ShowMainMenu();
            if (LobbyManager.Instance.IsInLobby) // back from a match
            {
                mainMenuPanel.SetActive(false);
                lobbyRoomPanel.SetActive(true);
            }
            ShowStatus(SceneController.Instance.TakeMenuMessage());
        }

        public void ShowStatus(string message)
        {
            statusText.text = message ?? "";
            statusPanel.SetActive(!string.IsNullOrEmpty(message));
        }

        /// <summary>
        /// Blocks every menu control while a lobby request runs and shows the message if it fails.
        /// </summary>
        public async Task<bool> RunRequest(Task<bool> request, string failureMessage)
        {
            ShowStatus(null);
            canvasGroup.interactable = false;

            bool success = await request;

            // The menu scene may be gone by now
            if (this == null) return success;

            canvasGroup.interactable = true;
            if (!success)
                ShowStatus(failureMessage);
            return success;
        }
    
        private void OnPlayClicked()
        {
            ShowStatus(null);
            mainMenuPanel.SetActive(false);
            lobbyBrowserPanel.SetActive(true);
        }
    
        private void OnSettingsClicked()
        {
            settings.Open();
        }
    
        private void OnQuitClicked()
        {
            #if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
            #else
            Application.Quit();
            #endif
        }
    
        public void ShowMainMenu()
        {
            mainMenuPanel.SetActive(true);
            lobbyBrowserPanel.SetActive(false);
        }
    }
}


using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Unity.Services.Lobbies.Models;

namespace RistoranteRumble
{
    public class LobbyBrowserUI : MonoBehaviour
    {
        [Header("Panels")]
        [SerializeField] private GameObject lobbyBrowserPanel;
        [SerializeField] private GameObject createLobbyPanel;
        [SerializeField] private GameObject lobbyRoomPanel;
        [SerializeField] private MainMenuUI mainMenu;
    
        [Header("Lobby List")]
        [SerializeField] private Transform lobbyListContent;
        [SerializeField] private GameObject lobbyItemPrefab;
        [Tooltip("Shown while the list is empty.")]
        [SerializeField] private GameObject emptyListText;
    
        [Header("Buttons")]
        [SerializeField] private Button refreshButton;
        [SerializeField] private Button createLobbyButton;
        [SerializeField] private Button quickJoinButton;
        [SerializeField] private Button backButton;
    
        [Header("Join By Code")]
        [SerializeField] private TMP_InputField joinCodeInput;
        [SerializeField] private Button joinByCodeButton;

        private void OnEnable()
        {
            refreshButton.onClick.AddListener(RefreshLobbies);
            createLobbyButton.onClick.AddListener(OpenCreateLobbyPanel);
            quickJoinButton.onClick.AddListener(QuickJoin);
            backButton.onClick.AddListener(GoBack);
            joinByCodeButton.onClick.AddListener(JoinByCode);
        
            LobbyManager.Instance.OnLobbyListUpdated += UpdateLobbyList;
            LobbyManager.Instance.OnLobbyJoined += OnLobbyJoined;
        
            RefreshLobbies();
        }

        private void OnDisable()
        {
            refreshButton.onClick.RemoveListener(RefreshLobbies);
            createLobbyButton.onClick.RemoveListener(OpenCreateLobbyPanel);
            quickJoinButton.onClick.RemoveListener(QuickJoin);
            backButton.onClick.RemoveListener(GoBack);
            joinByCodeButton.onClick.RemoveListener(JoinByCode);
        
            if (LobbyManager.Instance != null)
            {
                LobbyManager.Instance.OnLobbyListUpdated -= UpdateLobbyList;
                LobbyManager.Instance.OnLobbyJoined -= OnLobbyJoined;
            }
        }

        private void OnLobbyJoined(Unity.Services.Lobbies.Models.Lobby lobby)
        {
            lobbyBrowserPanel.SetActive(false);
            if (lobbyRoomPanel != null)
                lobbyRoomPanel.SetActive(true);
        }

        private async void RefreshLobbies()
        {
            // Only this button is blocked: the list also loads when the panel opens
            refreshButton.interactable = false;
            bool success = await LobbyManager.Instance.ListLobbies();
            if (this == null) return;

            refreshButton.interactable = true;
            if (!success)
                mainMenu.ShowStatus("Could not load the lobby list. Check your internet connection, then refresh.");
        }

        private void UpdateLobbyList(List<Lobby> lobbies)
        {
            foreach (Transform child in lobbyListContent)
            {
                Destroy(child.gameObject);
            }
        
            emptyListText.SetActive(lobbies.Count == 0);

            foreach (var lobby in lobbies)
            {
                GameObject item = Instantiate(lobbyItemPrefab, lobbyListContent);
                item.GetComponent<LobbyItemUI>().Setup(lobby, JoinById);
            }
        }

        private void OpenCreateLobbyPanel()
        {
            lobbyBrowserPanel.SetActive(false);
            createLobbyPanel.SetActive(true);
        }

        private async void JoinById(string lobbyId)
        {
            await mainMenu.RunRequest(LobbyManager.Instance.JoinLobbyById(lobbyId), "Could not join. The lobby may be full or closed.");
        }

        private async void QuickJoin()
        {
            await mainMenu.RunRequest(LobbyManager.Instance.QuickJoin(), "No open lobby found. You can create one.");
        }

        private async void JoinByCode()
        {
            string code = joinCodeInput.text.Trim().ToUpper();
            if (!string.IsNullOrEmpty(code))
            {
                await mainMenu.RunRequest(
                    LobbyManager.Instance.JoinLobbyByCode(code), "Could not join. Check the code. The lobby may also be full, closed or already playing.");
            }
        }

        private void GoBack()
        {
            mainMenu.ShowStatus(null);
            mainMenu.ShowMainMenu();
        }
    }
}


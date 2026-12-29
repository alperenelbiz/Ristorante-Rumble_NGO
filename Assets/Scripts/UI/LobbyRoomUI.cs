using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Unity.Services.Lobbies.Models;

namespace RistoranteRumble
{
    public class LobbyRoomUI : MonoBehaviour
    {
        [Header("Panels")]
        [SerializeField] private GameObject lobbyRoomPanel;
        [SerializeField] private GameObject lobbyBrowserPanel;
        [SerializeField] private MainMenuUI mainMenu;

        [Header("Info")]
        [SerializeField] private TMP_Text lobbyNameText;
        [SerializeField] private TMP_Text lobbyCodeText;
        [SerializeField] private Button copyCodeButton;

        [Header("Player List")]
        [SerializeField] private Transform playerListContent;
        [SerializeField] private PlayerItemUI playerItemPrefab;

        [Header("Buttons")]
        [SerializeField] private Button readyButton;
        [SerializeField] private Button startGameButton;
        [SerializeField] private Button leaveButton;

        [Header("Ready State")]
        [SerializeField] private TMP_Text readyButtonText;

        private void OnEnable()
        {
            LobbyManager.Instance.OnLobbyUpdated += OnLobbyUpdated;
            LobbyManager.Instance.OnLobbyLeft += OnLobbyLeft;
            LobbyManager.Instance.OnGameStarting += OnGameStarting;

            readyButton.onClick.AddListener(ToggleReady);
            startGameButton.onClick.AddListener(StartGame);
            leaveButton.onClick.AddListener(LeaveLobby);
            copyCodeButton.onClick.AddListener(CopyLobbyCode);

            UpdateUI();
        }

        private void OnDisable()
        {
            if (LobbyManager.Instance != null)
            {
                LobbyManager.Instance.OnLobbyUpdated -= OnLobbyUpdated;
                LobbyManager.Instance.OnLobbyLeft -= OnLobbyLeft;
                LobbyManager.Instance.OnGameStarting -= OnGameStarting;
            }

            readyButton.onClick.RemoveListener(ToggleReady);
            startGameButton.onClick.RemoveListener(StartGame);
            leaveButton.onClick.RemoveListener(LeaveLobby);
            copyCodeButton.onClick.RemoveListener(CopyLobbyCode);
        }

        private void OnLobbyUpdated(Lobby lobby)
        {
            UpdateUI();
        }

        private void UpdateUI()
        {
            var lobby = LobbyManager.Instance.JoinedLobby;
            if (lobby == null) return;

            lobbyNameText.text = lobby.Name;
            lobbyCodeText.text = $"Code: {lobby.LobbyCode}";

            bool isHost = LobbyManager.Instance.IsHost;
            startGameButton.gameObject.SetActive(isHost);

            if (isHost)
                startGameButton.interactable = LobbyManager.Instance.AreAllPlayersReady();

            readyButton.interactable = LobbyManager.Instance.CanGetReady;
            if (readyButtonText != null)
                readyButtonText.text = LobbyManager.Instance.IsPlayerReady(LobbyManager.Instance.PlayerId) ? "Not Ready" : "Ready";

            UpdatePlayerList(lobby.Players);
        }

        private void UpdatePlayerList(List<Player> players)
        {
            foreach (Transform child in playerListContent)
            {
                Destroy(child.gameObject);
            }

            string hostId = LobbyManager.Instance.JoinedLobby?.HostId;
            for (int i = 0; i < players.Count; i++)
            {
                string id = players[i].Id;
                Instantiate(playerItemPrefab, playerListContent).Setup(
                    i + 1, id == LobbyManager.Instance.PlayerId, id == hostId,
                    LobbyManager.Instance.IsPlayerInRoom(id), LobbyManager.Instance.IsPlayerReady(id));
            }
        }

        private async void ToggleReady()
        {
            bool isReady = LobbyManager.Instance.IsPlayerReady(LobbyManager.Instance.PlayerId);
            await mainMenu.RunRequest(
                LobbyManager.Instance.SetPlayerReady(!isReady), "Could not tell the others. Check your internet connection and try again.");
        }

        private async void StartGame()
        {
            await mainMenu.RunRequest(LobbyManager.Instance.StartGame(), "Could not start the game. Check your internet connection and try again.");
        }

        private async void LeaveLobby()
        {
            await LobbyManager.Instance.LeaveLobby();
        }

        // The only way from the room back to the browser: leaving, a closed lobby or a failed join
        private void OnLobbyLeft(string reason)
        {
            lobbyRoomPanel.SetActive(false);
            if (lobbyBrowserPanel != null)
                lobbyBrowserPanel.SetActive(true);
            mainMenu.ShowStatus(reason);
        }

        private void CopyLobbyCode()
        {
            var lobby = LobbyManager.Instance.JoinedLobby;
            if (lobby != null)
            {
                GUIUtility.systemCopyBuffer = lobby.LobbyCode;
                mainMenu.ShowStatus("Code copied. Send it to your friends.");
                Debug.Log("[LobbyRoomUI] Copied the lobby code");
            }
        }

        private void OnGameStarting()
        {
            Debug.Log("[LobbyRoomUI] Game is starting!");
            lobbyRoomPanel.SetActive(false);
        }
    }
}


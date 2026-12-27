using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RistoranteRumble
{
    public class SceneController : MonoBehaviour
    {
        public static SceneController Instance { get; private set; }

        [SerializeField] private string gameSceneName = "Game";
        [SerializeField] private string menuSceneName = "MainMenu";

        // Shown by MainMenuUI after the next return to the menu
        private string menuMessage;

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
                DontDestroyOnLoad(gameObject);
            }
            else
            {
                Destroy(gameObject);
            }
        }

        private void OnEnable()
        {
            GameEvents.OnMatchEnded += OnMatchEnded;
        }

        private void OnDisable()
        {
            GameEvents.OnMatchEnded -= OnMatchEnded;
        }

        // Kept right away: whoever closes the session from now on, this player returns with the result
        private void OnMatchEnded(int winner)
        {
            menuMessage = winner switch
            {
                TeamManager.TEAM_A => "The match is over. The red team won.",
                TeamManager.TEAM_B => "The match is over. The blue team won.",
                _ => "The match is over. It is a draw."
            };
        }

        // Call after every StartHost/StartClient: NGO creates a new SceneManager each session.
        // W3 — unsub before sub (idempotent)
        public void SubscribeToSessionEvents()
        {
            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null || nm.SceneManager == null) return;

            nm.SceneManager.OnLoadComplete -= OnSceneLoadComplete;
            nm.SceneManager.OnLoadComplete += OnSceneLoadComplete;
            nm.OnClientStopped -= OnSessionStopped;
            nm.OnClientStopped += OnSessionStopped;
        }

        public bool LoadGameScene()
        {
            if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer)
            {
                Debug.LogWarning("[SceneController] Only server can load game scene");
                return false;
            }

            Debug.Log("[SceneController] Loading game scene...");
            SceneEventProgressStatus status = NetworkManager.Singleton.SceneManager.LoadScene(gameSceneName, LoadSceneMode.Single);
            if (status == SceneEventProgressStatus.Started) return true;

            Debug.LogError($"[SceneController] Game scene did not start loading: {status}");
            return false;
        }

        /// <summary>
        /// Ends the running session. OnSessionStopped does the actual return to the menu.
        /// Without a message the menu shows the result of the match, if it is over.
        /// </summary>
        public void ReturnToMenu(string message = null)
        {
            if (NetworkManager.Singleton == null) return;

            Debug.Log("[SceneController] Returning to menu...");
            menuMessage = message ?? menuMessage ?? "";

            // The clients come back to their menu too, and should read the same
            NetworkManager nm = NetworkManager.Singleton;
            if (nm.IsServer && !string.IsNullOrEmpty(message))
                foreach (ulong clientId in new List<ulong>(nm.ConnectedClientsIds))
                    if (clientId != nm.LocalClientId)
                        nm.DisconnectClient(clientId, message);

            nm.Shutdown();
        }

        public string TakeMenuMessage()
        {
            string message = menuMessage;
            menuMessage = null;
            return message;
        }

        // Raised for host and client once the session is over: own shutdown, host loss, failed connection.
        // It is also raised while the app quits; the coroutine then never gets its next frame.
        private void OnSessionStopped(bool wasHost)
        {
            // Without a message from the host, NGO describes the event here, which is nothing for a player
            string reason = NetworkManager.Singleton != null ? NetworkManager.Singleton.DisconnectReason : null;
            Debug.Log($"[SceneController] Session stopped. {reason}");
            if (!wasHost && !string.IsNullOrEmpty(reason) && !reason.StartsWith("[Disconnect Event]"))
                menuMessage ??= reason;

            StartCoroutine(TearDownSession(!wasHost));
        }

        private IEnumerator TearDownSession(bool wasClient)
        {
            yield return null;

            if (menuMessage == null)
            {
                bool wasInGame = SceneManager.GetActiveScene().name == gameSceneName;
                if (wasClient && !wasInGame && LobbyManager.Instance != null && LobbyManager.Instance.TryJoinGameAgain())
                    yield break;

                menuMessage = wasInGame ? "Connection to the host was lost." : "Could not connect to the host.";
            }

            if (LobbyManager.Instance != null)
                _ = LobbyManager.Instance.LeaveLobby();
            LoadingScreenUI.Instance?.Hide();
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            // MainMenu contains its own NetworkManager and NGO does not remove duplicates
            if (NetworkManager.Singleton != null)
                Destroy(NetworkManager.Singleton.gameObject);

            SceneManager.LoadScene(menuSceneName);
        }

        private void OnSceneLoadComplete(ulong clientId, string sceneName, LoadSceneMode loadSceneMode)
        {
            Debug.Log($"[SceneController] Scene loaded: {sceneName} for client {clientId}");

            if (clientId != NetworkManager.Singleton.LocalClientId) return;

            LoadingScreenUI.Instance?.Hide();

            if (NetworkManager.Singleton.IsHost && sceneName == gameSceneName)
                LobbyManager.Instance.PublishRelayCode();
        }
    }
}

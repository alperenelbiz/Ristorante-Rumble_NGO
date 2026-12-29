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
        private bool matchEnded;
        private bool leaving; // this player ended the session, or it can not go on
        private bool tearingDown;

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
            matchEnded = true;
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
        /// Ends the running session, or the preparations for one. OnSessionStopped does the actual return to the menu.
        /// Without a message the menu shows the result of the match, if it is over.
        /// </summary>
        public void ReturnToMenu(string message = null)
        {
            if (NetworkManager.Singleton == null) return;

            Debug.Log("[SceneController] Returning to menu...");
            menuMessage = message ?? menuMessage ?? "";
            leaving = true;

            // The clients come back to their menu too, and should read the same
            NetworkManager nm = NetworkManager.Singleton;
            if (!nm.IsListening && !nm.ShutdownInProgress)
            {
                TearDown(false);
                return;
            }

            if (nm.IsServer)
                foreach (ulong clientId in new List<ulong>(nm.ConnectedClientsIds))
                    if (clientId != nm.LocalClientId)
                        nm.DisconnectClient(clientId, string.IsNullOrEmpty(message) ? "The host left the match." : message);

            nm.Shutdown();
        }

        /// <summary>
        /// Host, after the end of a match: ends the session, and everyone comes back to the lobby room with the result.
        /// </summary>
        public void ReturnToRoom()
        {
            if (NetworkManager.Singleton == null) return;

            Debug.Log("[SceneController] Returning to the lobby room...");
            NetworkManager.Singleton.Shutdown();
        }

        public string TakeMenuMessage()
        {
            string message = menuMessage;
            menuMessage = null;
            return message;
        }

        /// <summary>Only after a match that ended. Without its host, or before its end, a session ends in the main menu.</summary>
        public bool WillReturnToRoom => matchEnded && !leaving;

        // Raised for host and client once the session is over: own shutdown, host loss, failed connection.
        // It is also raised while the app quits; the coroutine then never gets its next frame.
        private void OnSessionStopped(bool wasHost)
        {
            // Without a message from the host, NGO describes the event here, which is nothing for a player
            string reason = NetworkManager.Singleton != null ? NetworkManager.Singleton.DisconnectReason : null;
            Debug.Log($"[SceneController] Session stopped. {reason}");
            if (!wasHost && !string.IsNullOrEmpty(reason) && !reason.StartsWith("[Disconnect Event]"))
                menuMessage ??= reason;

            TearDown(!wasHost);
        }

        private void TearDown(bool wasClient)
        {
            if (tearingDown) return;

            tearingDown = true;
            StartCoroutine(TearDownSession(wasClient));
        }

        private IEnumerator TearDownSession(bool wasClient)
        {
            yield return null;
            tearingDown = false;

            if (menuMessage == null)
            {
                bool wasInGame = SceneManager.GetActiveScene().name == gameSceneName;
                if (wasClient && !wasInGame && LobbyManager.Instance != null && LobbyManager.Instance.TryJoinGameAgain())
                    yield break;

                menuMessage = wasInGame ? "Connection to the host was lost." : "Could not connect to the host.";
            }

            if (LobbyManager.Instance != null)
            {
                if (WillReturnToRoom)
                    LobbyManager.Instance.ReturnToRoom();
                else
                    _ = LobbyManager.Instance.LeaveLobby();
            }
            matchEnded = false;
            leaving = false;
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

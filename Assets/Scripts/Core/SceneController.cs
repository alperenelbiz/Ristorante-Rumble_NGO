using System.Collections;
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
        /// </summary>
        public void ReturnToMenu(string message = "")
        {
            if (NetworkManager.Singleton == null) return;

            Debug.Log("[SceneController] Returning to menu...");
            menuMessage = message;
            NetworkManager.Singleton.Shutdown();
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
            StartCoroutine(TearDownSession());
        }

        private IEnumerator TearDownSession()
        {
            yield return null;

            if (menuMessage == null)
            {
                bool wasInGame = SceneManager.GetActiveScene().name == gameSceneName;
                menuMessage = wasInGame ? "Connection to the host was lost." : "Could not connect to the host.";
            }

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

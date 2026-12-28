using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Lobbies;
using Unity.Services.Lobbies.Models;
using UnityEngine;

namespace RistoranteRumble
{
    public class LobbyManager : MonoBehaviour
    {
        public static LobbyManager Instance { get; private set; }

        [SerializeField] private LobbySettingsSO settings;

        public event Action<Lobby> OnLobbyJoined;
        public event Action<Lobby> OnLobbyUpdated;
        public event Action<string> OnLobbyLeft; // reason to show, null when the player chose to leave
        public event Action<List<Lobby>> OnLobbyListUpdated;
        public event Action OnGameStarting;

        private Lobby joinedLobby;
        private readonly LobbyWatch watch = new();
        private int playedMatch; // number of the last match in this lobby
        // In real time: deltaTime counts only a third of it while the window is hidden, and the others would miss the host
        private float nextHeartbeatAt;
        private float nextPollAt;
        private bool gameStarted;
        private bool isHeartbeating;
        private bool isPolling;
        private string pendingRelayCode;
        private string lastRelayCode; // of a client that is joining or playing; null cancels the join
        private int connectionTry;
        private float joiningSince;
        private Task<bool> initTask;

        private const int JOIN_ATTEMPTS = 3;
        private const int JOIN_RETRY_DELAY_MS = 3000;
        private const int QUIT_WAIT_MS = 2000;

        public Lobby JoinedLobby => joinedLobby;
        // The Lobby service promotes another member when the host leaves, so never cache this
        public bool IsHost => joinedLobby != null && joinedLobby.HostId == PlayerId;
        public bool IsInLobby => joinedLobby != null;
        /// <summary>False for a moment after a match, until the host has opened the room again and knows that this player is back.</summary>
        public bool CanGetReady => IsPlayerInRoom(PlayerId);
        private bool IsRoomOpen => joinedLobby != null && LobbyRoom.GetMatch(joinedLobby) > playedMatch;
        private string Version => LobbyRoom.DescribeVersion(Application.version, settings.maxPacketSize);
        public string PlayerId => AuthenticationService.Instance?.PlayerId;
        /// <summary>Lobby members when the match started; 0 when no match was started from a lobby.</summary>
        public int MatchPlayerCount => gameStarted && joinedLobby != null ? joinedLobby.Players.Count : 0;

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
                DontDestroyOnLoad(gameObject);
                Application.wantsToQuit += OnWantsToQuit;
            }
            else
            {
                Destroy(gameObject);
            }
        }

        private void OnDestroy()
        {
            Application.wantsToQuit -= OnWantsToQuit;
        }

        private async void Start()
        {
            await EnsureInitialized();
        }

        private void Update()
        {
            HandleHeartbeat();
            HandleLobbyPoll();
        }

        #region Initialization

        // Shares one running attempt between callers and allows a new one after a failure
        private async Task<bool> EnsureInitialized()
        {
            Task<bool> attempt = initTask ??= InitializeServices();
            bool initialized = await attempt;
            if (!initialized && initTask == attempt)
                initTask = null;
            return initialized;
        }

        private async Task<bool> InitializeServices()
        {
            try
            {
                if (UnityServices.State != ServicesInitializationState.Initialized)
                {
                    var options = new InitializationOptions();
            
                    // for unity editor, use different profile for each clone
                    #if UNITY_EDITOR
                    if (ParrelSync.ClonesManager.IsClone())
                    {
                        string customArgument = ParrelSync.ClonesManager.GetArgument();
                        options.SetProfile($"Clone_{customArgument}");
                    }
                    #endif
                    // can be deleted later, only for testing
            
                    await UnityServices.InitializeAsync(options);
                }

                if (!AuthenticationService.Instance.IsSignedIn)
                {
                    await AuthenticationService.Instance.SignInAnonymouslyAsync();
                }

                Debug.Log("[LobbyManager] Signed in");
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"[LobbyManager] Init failed: {e.Message}");
                return false;
            }
        }

        #endregion

        #region Heartbeat & Polling

        private async void HandleHeartbeat()
        {
            // Also during a match: the service gives up a lobby without it, and everyone returns to it afterwards
            if (!IsHost || isHeartbeating) return;

            if (Time.realtimeSinceStartup >= nextHeartbeatAt)
            {
                nextHeartbeatAt = Time.realtimeSinceStartup + settings.heartbeatInterval;
                isHeartbeating = true;
                try
                {
                    await LobbyService.Instance.SendHeartbeatPingAsync(joinedLobby.Id);
                }
                catch (LobbyServiceException e)
                {
                    Debug.LogError($"[LobbyManager] Heartbeat failed: {e.Message}");
                }
                finally
                {
                    isHeartbeating = false;
                }
            }
        }

        private async void HandleLobbyPoll()
        {
            if (joinedLobby == null || gameStarted || isPolling) return;

            if (Time.realtimeSinceStartup >= nextPollAt)
            {
                nextPollAt = Time.realtimeSinceStartup + settings.pollInterval;
                isPolling = true;
                string lobbyId = joinedLobby.Id;
                try
                {
                    Lobby lobby = await LobbyService.Instance.GetLobbyAsync(lobbyId);

                    // The player left, changed lobby or started the game while the request was running
                    if (gameStarted || !TakeAnswer(lobby)) return;

                    switch (LobbyRoom.GetNextStep(lobby, PlayerId, playedMatch))
                    {
                        case RoomStep.OpenRoom:
                            await OpenRoom(lobbyId);
                            break;
                        case RoomStep.MarkBack:
                            await SetPlayerReady(false);
                            break;
                        case RoomStep.JoinMatch:
                            gameStarted = true;
                            lastRelayCode = LobbyRoom.GetRelayCode(lobby);
                            connectionTry = 1;
                            joiningSince = Time.realtimeSinceStartup;
                            _ = JoinGame("Joining the game...");
                            break;
                        default:
                            await CheckForLostMembers(lobby);
                            break;
                    }
                }
                catch (LobbyServiceException e)
                {
                    Debug.LogError($"[LobbyManager] Poll failed: {e.Message}");

                    if (IsLobbyGone(e.Reason) && IsCurrentLobby(lobbyId))
                        ClearLobby("The lobby was closed.");
                }
                finally
                {
                    isPolling = false;
                }
            }
        }

        #endregion

        #region Lobby Operations

        private bool IsCurrentLobby(string lobbyId) => joinedLobby != null && joinedLobby.Id == lobbyId;

        // Answers can overtake each other
        private bool TakeAnswer(Lobby lobby)
        {
            if (!IsCurrentLobby(lobby.Id) || LobbyRoom.IsOutdated(lobby, joinedLobby)) return false;

            joinedLobby = lobby;
            OnLobbyUpdated?.Invoke(joinedLobby);
            return true;
        }

        private static bool IsLobbyGone(LobbyExceptionReason reason) =>
            reason is LobbyExceptionReason.LobbyNotFound
                or LobbyExceptionReason.EntityNotFound
                or LobbyExceptionReason.Forbidden;

        public async Task<bool> CreateLobby(string lobbyName, int maxPlayers = 10)
        {
            if (!await EnsureInitialized()) return false;

            try
            {
                CreateLobbyOptions options = new CreateLobbyOptions
                {
                    IsPrivate = false,
                    Data = new Dictionary<string, DataObject>
                    {
                        { LobbyRoom.RELAY_CODE, new DataObject(DataObject.VisibilityOptions.Member, "") },
                        { LobbyRoom.VERSION, new DataObject(DataObject.VisibilityOptions.Member, Version) }
                    }
                };

                joinedLobby = await LobbyService.Instance.CreateLobbyAsync(lobbyName, maxPlayers, options);
                Debug.Log($"[LobbyManager] Lobby created: {joinedLobby.Name}");

                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"[LobbyManager] Create lobby failed: {e.Message}");
                return false;
            }
        }

        public async Task<bool> ListLobbies()
        {
            if (!await EnsureInitialized()) return false;

            try
            {
                QueryLobbiesOptions options = new QueryLobbiesOptions
                {
                    Filters = new List<QueryFilter>
                    {
                        new QueryFilter(QueryFilter.FieldOptions.AvailableSlots, "0", QueryFilter.OpOptions.GT)
                    },
                    Order = new List<QueryOrder>
                    {
                        new QueryOrder(false, QueryOrder.FieldOptions.Created)
                    }
                };

                QueryResponse response = await LobbyService.Instance.QueryLobbiesAsync(options);

                // A locked lobby is a running match, nobody can join it
                List<Lobby> openLobbies = response.Results.FindAll(lobby => !lobby.IsLocked);
                OnLobbyListUpdated?.Invoke(openLobbies);

                Debug.Log($"[LobbyManager] Found {openLobbies.Count} lobbies");
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"[LobbyManager] List lobbies failed: {e.Message}");
                return false;
            }
        }

        public Task<bool> JoinLobbyById(string lobbyId) =>
            JoinLobby(() => LobbyService.Instance.JoinLobbyByIdAsync(lobbyId));

        public Task<bool> JoinLobbyByCode(string lobbyCode) =>
            JoinLobby(async () =>
            {
                try
                {
                    return await LobbyService.Instance.JoinLobbyByCodeAsync(lobbyCode);
                }
                catch (LobbyServiceException e) when (e.Reason == LobbyExceptionReason.LobbyConflict)
                {
                    // After a crash the service still counts this player as a member. The SDK solves that only for a join by id.
                    foreach (string lobbyId in await LobbyService.Instance.GetJoinedLobbiesAsync())
                        await LobbyService.Instance.RemovePlayerAsync(lobbyId, PlayerId);
                    return await LobbyService.Instance.JoinLobbyByCodeAsync(lobbyCode);
                }
            });

        public Task<bool> QuickJoin() =>
            JoinLobby(() => LobbyService.Instance.QuickJoinLobbyAsync());

        private async Task<bool> JoinLobby(Func<Task<Lobby>> request)
        {
            if (!await EnsureInitialized()) return false;

            try
            {
                joinedLobby = await request();
                Debug.Log($"[LobbyManager] Joined lobby: {joinedLobby.Name}");
                OnLobbyJoined?.Invoke(joinedLobby);
                if (!LobbyRoom.HasVersion(joinedLobby, Version))
                    await LeaveLobby("Your game version is different from the host's. Everyone needs the same one to play together.");
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"[LobbyManager] Join lobby failed: {e.Message}");
                return false;
            }
        }

        /// <summary>
        /// Leaves locally right away, then tells the service. Leaving can not fail for the player.
        /// </summary>
        public async Task LeaveLobby(string reason = null)
        {
            if (joinedLobby == null) return;

            string lobbyId = joinedLobby.Id;
            ClearLobby(reason);

            try
            {
                await LobbyService.Instance.RemovePlayerAsync(lobbyId, PlayerId);
                Debug.Log("[LobbyManager] Left lobby");
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[LobbyManager] Leave request failed: {e.Message}");
            }
        }

        private void ClearLobby(string reason)
        {
            joinedLobby = null;
            pendingRelayCode = null;
            lastRelayCode = null;
            gameStarted = false;
            playedMatch = 0;
            watch.Reset();
            OnLobbyLeft?.Invoke(reason);
        }

        #endregion

        #region Next Match

        /// <summary>The match is over and everyone stays in the lobby. The next look at the lobby does the rest.</summary>
        public void ReturnToRoom()
        {
            if (joinedLobby == null) return;

            playedMatch = LobbyRoom.GetMatch(joinedLobby);
            gameStarted = false;
            pendingRelayCode = null;
            lastRelayCode = null;
            nextPollAt = 0f;
            watch.Reset();
        }

        // Whoever is the host now: the one of the match may have left
        private async Task OpenRoom(string lobbyId)
        {
            try
            {
                Lobby lobby = await LobbyService.Instance.UpdateLobbyAsync(lobbyId, new UpdateLobbyOptions
                {
                    IsLocked = false,
                    Data = new Dictionary<string, DataObject>
                    {
                        { LobbyRoom.RELAY_CODE, new DataObject(DataObject.VisibilityOptions.Member, "") },
                        { LobbyRoom.MATCH, new DataObject(DataObject.VisibilityOptions.Member, (playedMatch + 1).ToString()) }
                    }
                });
                if (!IsCurrentLobby(lobbyId)) return;

                TakeAnswer(lobby);
                Debug.Log($"[LobbyManager] Room open for match {playedMatch + 1}");
                await SetPlayerReady(false);
            }
            catch (LobbyServiceException e)
            {
                Debug.LogWarning($"[LobbyManager] Opening the room failed, trying again: {e.Message}");
            }
        }

        private async Task CheckForLostMembers(Lobby lobby)
        {
            if (!IsHost)
            {
                if (watch.IsHostSilent(lobby, Time.realtimeSinceStartup, settings.hostSilenceTimeout))
                    await LeaveLobby("The host is gone, so the lobby was closed. Join another one or create your own.");
                return;
            }

            string missing = watch.FindMissingPlayer(lobby, Time.realtimeSinceStartup, settings.memberReturnTimeout);
            if (missing == null) return;

            try
            {
                await LobbyService.Instance.RemovePlayerAsync(lobby.Id, missing);
                Debug.Log("[LobbyManager] Removed a member who did not come back");
            }
            catch (LobbyServiceException e)
            {
                Debug.LogWarning($"[LobbyManager] Removing a member failed, trying again: {e.Message}");
            }
        }

        #endregion

        #region Game Start

        public async Task<bool> StartGame()
        {
            if (!IsHost)
            {
                Debug.LogError("[LobbyManager] Only host can start the game!");
                return false;
            }
            if (gameStarted) return false;

            gameStarted = true;
            LoadingScreenUI.Instance?.Show("Preparing the game...");

            try
            {
                string relayCode = await RelayManager.Instance.CreateRelay(joinedLobby.MaxPlayers - 1);

                if (!string.IsNullOrEmpty(relayCode) && NetworkManager.Singleton.StartHost())
                {
                    pendingRelayCode = relayCode;
                    SceneController.Instance.SubscribeToSessionEvents();

                    if (!SceneController.Instance.LoadGameScene())
                    {
                        SceneController.Instance.ReturnToMenu("Could not load the game.");
                        return false;
                    }

                    OnGameStarting?.Invoke();
                    Debug.Log("[LobbyManager] Game started as HOST!");
                    return true;
                }
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }

            // Nothing is running yet, so the host stays in the lobby and can try again
            Debug.LogError("[LobbyManager] Start game failed");
            gameStarted = false;
            LoadingScreenUI.Instance?.Hide();
            return false;
        }

        /// <summary>
        /// Lets the lobby members in and locks the lobby. SceneController calls it when the host has loaded the
        /// Game scene: a client that connects earlier would never get a team or a player.
        /// </summary>
        public async void PublishRelayCode()
        {
            if (joinedLobby == null || string.IsNullOrEmpty(pendingRelayCode)) return;

            string lobbyId = joinedLobby.Id;
            string relayCode = pendingRelayCode;
            pendingRelayCode = null;

            try
            {
                Lobby lobby = await LobbyService.Instance.UpdateLobbyAsync(lobbyId, new UpdateLobbyOptions
                {
                    IsLocked = true,
                    Data = new Dictionary<string, DataObject>
                    {
                        { LobbyRoom.RELAY_CODE, new DataObject(DataObject.VisibilityOptions.Member, relayCode) }
                    }
                });

                // Final member list of the match, see MatchPlayerCount
                TakeAnswer(lobby);
            }
            catch (Exception e)
            {
                Debug.LogError($"[LobbyManager] Publishing the relay code failed: {e.Message}");
                if (IsCurrentLobby(lobbyId))
                    SceneController.Instance.ReturnToMenu("Could not open the game to the lobby.");
            }
        }

        /// <summary>
        /// For a client whose connection failed before it reached the game: the lobby is locked, so there is no other
        /// way back in.
        /// </summary>
        public bool TryJoinGameAgain()
        {
            if (joinedLobby == null || lastRelayCode == null
                || !settings.AllowsTry(connectionTry + 1, Time.realtimeSinceStartup - joiningSince)) return false;

            connectionTry++;
            Debug.LogWarning($"[LobbyManager] Connecting to the host failed, try {connectionTry} of {settings.connectionTries}");
            _ = JoinGame($"Trying again ({connectionTry} of {settings.connectionTries})...");
            return true;
        }

        private async Task JoinGame(string status)
        {
            string relayCode = lastRelayCode;
            bool IsWanted() => lastRelayCode == relayCode;
            LoadingScreenUI.Instance?.Show(status, CancelJoin);

            try
            {
                // The lobby is locked by now, so leaving after one relay error would end the match for this player
                bool joined = await RelayManager.Instance.JoinRelay(relayCode, IsWanted);
                for (int attempt = 1; attempt < JOIN_ATTEMPTS && !joined && IsWanted()
                                      && Time.realtimeSinceStartup - joiningSince < settings.connectionTimeLimit; attempt++)
                {
                    await Task.Delay(JOIN_RETRY_DELAY_MS);
                    joined = IsWanted() && await RelayManager.Instance.JoinRelay(relayCode, IsWanted);
                }
                if (!IsWanted()) return;

                // True only means the transport started. A failed connection ends in SceneController.OnSessionStopped.
                if (joined && NetworkManager.Singleton.StartClient())
                {
                    SceneController.Instance.SubscribeToSessionEvents();
                    OnGameStarting?.Invoke();
                    Debug.Log("[LobbyManager] Joined game as CLIENT!");
                    return;
                }
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }

            if (!IsWanted()) return;

            Debug.LogError("[LobbyManager] Join game failed");
            SceneController.Instance.ReturnToMenu("Could not join the game.");
        }

        private void CancelJoin()
        {
            lastRelayCode = null;
            SceneController.Instance.ReturnToMenu();
        }

        #endregion

        #region Ready System

        public async Task<bool> SetPlayerReady(bool isReady)
        {
            if (joinedLobby == null) return false;

            string lobbyId = joinedLobby.Id;
            string match = LobbyRoom.GetMatch(joinedLobby).ToString();
            try
            {
                var options = new UpdatePlayerOptions
                {
                    Data = new Dictionary<string, PlayerDataObject>
                    {
                        { LobbyRoom.READY, new PlayerDataObject(PlayerDataObject.VisibilityOptions.Member, isReady ? match : "0") },
                        { LobbyRoom.IN_ROOM, new PlayerDataObject(PlayerDataObject.VisibilityOptions.Member, match) }
                    }
                };

                Lobby lobby = await LobbyService.Instance.UpdatePlayerAsync(lobbyId, PlayerId, options);
                TakeAnswer(lobby);
                Debug.Log($"[LobbyManager] Player ready: {isReady}");
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"[LobbyManager] Set ready failed: {e.Message}");
                return false;
            }
        }

        public bool AreAllPlayersReady() =>
            IsRoomOpen && joinedLobby.Players.Count >= 2 && joinedLobby.Players.TrueForAll(p => LobbyRoom.IsReady(joinedLobby, p));

        public bool IsPlayerReady(string playerId) =>
            IsRoomOpen && FindPlayer(playerId) is { } player && LobbyRoom.IsReady(joinedLobby, player);

        /// <summary>False for a member who is still on the way back from the last match.</summary>
        public bool IsPlayerInRoom(string playerId) =>
            IsRoomOpen && FindPlayer(playerId) is { } player && LobbyRoom.IsInRoom(joinedLobby, player);

        private Player FindPlayer(string playerId) => joinedLobby?.Players.Find(p => p.Id == playerId);

        #endregion

        #region Cleanup

        // A request that starts while the game closes is never sent, and the others would wait for a player who is gone.
        // Unity asks again after Quit, and then there is no lobby any more. The editor does not ask.
        private bool OnWantsToQuit()
        {
            if (joinedLobby == null) return true;

            LeaveAndQuit();
            return false;
        }

        private async void LeaveAndQuit()
        {
            await Task.WhenAny(LeaveLobby(), Task.Delay(QUIT_WAIT_MS));
            Application.Quit();
        }

        private void OnApplicationQuit()
        {
            if (joinedLobby != null)
            {
                _ = LeaveLobby();
            }
        }

        #endregion
    }
}
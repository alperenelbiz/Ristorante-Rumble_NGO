using Unity.Netcode;
using UnityEngine;

namespace RistoranteRumble
{
    public class GameManager : NetworkBehaviour
    {
        public static GameManager Instance { get; private set; }

        [SerializeField] private PhaseSettingsSO settings;
        [SerializeField] private float loadTimeout = 30f; // stop waiting for lobby members who have not loaded

        public NetworkVariable<GameState> CurrentState = new(
            GameState.WaitingForPlayers,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        public NetworkVariable<float> PhaseTimer = new(
            0f,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        public NetworkVariable<int> CurrentRound = new(
            1,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        // C2 — throttle PhaseTimer writes
        private float localTimer;
        private float waitingTime;
        private float timerSyncTimer;
        private const float TIMER_SYNC_INTERVAL = 0.1f;

        // I5 — smooth client-side timer
        private float clientLocalTimer;

        private void Awake()
        {
            // W1 — singleton guard
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        public override void OnNetworkSpawn()
        {
            CurrentState.OnValueChanged += OnStateValueChanged;

            // C3 — clients get timer via OnValueChanged
            PhaseTimer.OnValueChanged += OnTimerValueChanged;

            if (IsServer)
                CurrentState.Value = GameState.WaitingForPlayers;
            else
                clientLocalTimer = PhaseTimer.Value;

            // The initial sync does not raise OnValueChanged, so announce the state we start with
            GameEvents.GameStateChanged(CurrentState.Value, CurrentState.Value);
        }

        public override void OnNetworkDespawn()
        {
            CurrentState.OnValueChanged -= OnStateValueChanged;
            PhaseTimer.OnValueChanged -= OnTimerValueChanged;
        }

        private void OnStateValueChanged(GameState prev, GameState current)
        {
            GameEvents.GameStateChanged(prev, current);
            Debug.Log($"[GameManager] {prev} -> {current}");
        }

        // I5 — snap client timer on network sync
        private void OnTimerValueChanged(float prev, float current)
        {
            if (!IsServer)
                clientLocalTimer = current;
        }

        private void Update()
        {
            if (!IsSpawned) return;

            if (IsServer)
            {
                switch (CurrentState.Value)
                {
                    case GameState.WaitingForPlayers:
                        CheckMinPlayers();
                        break;
                    case GameState.Starting:
                        TickCountdown();
                        break;
                    case GameState.DayPhase:
                    case GameState.NightPhase:
                        TickPhaseTimer();
                        break;
                    case GameState.Transition:
                        TickTransition();
                        break;
                    case GameState.RoundEnd:
                    case GameState.GameOver:
                        // No tick — transient states
                        break;
                }
            }
            else
            {
                TickClientTimer();
            }
        }

        private void CheckMinPlayers()
        {
            waitingTime += Time.deltaTime;

            // Wait for everyone who was in the lobby, but not forever for someone who never loads
            int lobbyPlayers = LobbyManager.Instance != null ? LobbyManager.Instance.MatchPlayerCount : 0;
            int required = waitingTime < loadTimeout
                ? Mathf.Max(settings.minPlayersToStart, lobbyPlayers)
                : settings.minPlayersToStart;

            if (GetLoadedPlayerCount() >= required)
            {
                CurrentState.Value = GameState.Starting;
                localTimer = settings.startCountdown;
                PhaseTimer.Value = localTimer;
                Debug.Log($"[GameManager] Players loaded, starting countdown: {settings.startCountdown}s");
            }
        }

        // ConnectedClientsIds also counts clients that are still loading; a team is assigned after that
        private int GetLoadedPlayerCount()
        {
            return TeamManager.Instance.GetTeamCount(TeamManager.TEAM_A)
                 + TeamManager.Instance.GetTeamCount(TeamManager.TEAM_B);
        }

        private void TickCountdown()
        {
            if (GetLoadedPlayerCount() < settings.minPlayersToStart)
            {
                CurrentState.Value = GameState.WaitingForPlayers;
                localTimer = 0f;
                PhaseTimer.Value = 0f;
                GameEvents.PhaseTimerUpdated(0f);
                Debug.Log("[GameManager] Not enough players left, countdown cancelled");
                return;
            }

            localTimer -= Time.deltaTime;
            GameEvents.PhaseTimerUpdated(localTimer); // server fires at full rate
            SyncTimerThrottled();

            if (localTimer <= 0f)
                StartDayPhase();
        }

        private void StartDayPhase()
        {
            CurrentState.Value = GameState.DayPhase;
            localTimer = settings.dayPhaseDuration;
            PhaseTimer.Value = localTimer;
            Debug.Log($"[GameManager] Day phase started (Round {CurrentRound.Value})");
        }

        private void StartTransition()
        {
            GameEvents.DayPhaseCleanup();
            CurrentState.Value = GameState.Transition;
            localTimer = settings.transitionDuration;
            PhaseTimer.Value = localTimer;
            Debug.Log("[GameManager] Transition started");
        }

        private void StartNightPhase()
        {
            CurrentState.Value = GameState.NightPhase;
            localTimer = settings.nightPhaseDuration;
            PhaseTimer.Value = localTimer;
            Debug.Log($"[GameManager] Night phase started (Round {CurrentRound.Value})");
        }

        private void TickPhaseTimer()
        {
            localTimer -= Time.deltaTime;
            GameEvents.PhaseTimerUpdated(localTimer);
            SyncTimerThrottled();

            if (localTimer <= 0f)
            {
                if (CurrentState.Value == GameState.DayPhase)
                    StartTransition();
                else
                    EndRound();
            }
        }

        private void TickTransition()
        {
            localTimer -= Time.deltaTime;
            GameEvents.PhaseTimerUpdated(localTimer);
            SyncTimerThrottled();

            if (localTimer <= 0f)
                StartNightPhase();
        }

        // C2 — throttle NetworkVariable writes to ~10Hz
        private void SyncTimerThrottled()
        {
            timerSyncTimer += Time.deltaTime;
            if (timerSyncTimer >= TIMER_SYNC_INTERVAL)
            {
                timerSyncTimer = 0f;
                PhaseTimer.Value = localTimer;
            }
        }

        // I5 — smooth client-side timer interpolation
        private void TickClientTimer()
        {
            clientLocalTimer -= Time.deltaTime;
            GameEvents.PhaseTimerUpdated(clientLocalTimer);
        }

        private void EndRound()
        {
            // No RoundEnd write here: DayPhase follows in the same tick, so clients would never see it
            GameEvents.DayPhaseCleanup();
            CurrentRound.Value++;
            Debug.Log($"[GameManager] Round ended, starting round {CurrentRound.Value}");
            StartDayPhase();
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        /// <summary>
        /// Debug-only: force state transition using proper game logic.
        /// </summary>
        public void DebugForceState(GameState target)
        {
            if (!IsServer) return;
            switch (target)
            {
                case GameState.DayPhase:
                    StartDayPhase();
                    break;
                case GameState.NightPhase:
                    StartNightPhase();
                    break;
                case GameState.RoundEnd:
                    EndRound();
                    break;
                case GameState.GameOver:
                    CurrentState.Value = GameState.GameOver;
                    break;
                default:
                    CurrentState.Value = target;
                    break;
            }
        }
#endif
    }
}

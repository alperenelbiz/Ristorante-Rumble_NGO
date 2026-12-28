using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;
using UnityEngine;

namespace RistoranteRumble
{
    public class GameManager : NetworkBehaviour
    {
        public static GameManager Instance { get; private set; }

        public const int NO_TEAM = -1;

        [SerializeField] private PhaseSettingsSO settings;
        [SerializeField] private MatchSettingsSO matchSettings;

        // Above CurrentState: clients receive the values in this order, and GameOver announces the winner
        /// <summary>Only valid in GameOver. NO_TEAM is a draw.</summary>
        public NetworkVariable<int> Winner = new(
            NO_TEAM,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        /// <summary>The team that must recover before the match ends, or NO_TEAM.</summary>
        public NetworkVariable<int> LastChanceTeam = new(
            NO_TEAM,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        /// <summary>The round whose end is the end of the last chance. Only valid while there is a LastChanceTeam.</summary>
        public NetworkVariable<int> LastChanceRound = new(
            0,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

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
        private float timeSinceLastArrival;
        private int loadedPlayers;
        private float timerSyncTimer;
        private const float TIMER_SYNC_INTERVAL = 0.1f;

        private float emptyTeamTime;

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
            {
                Winner.Value = NO_TEAM;
                LastChanceTeam.Value = NO_TEAM;
                CurrentState.Value = GameState.WaitingForPlayers;
                GameEvents.OnReputationChanged += OnReputationChanged;
            }
            else
                clientLocalTimer = PhaseTimer.Value;

            // The initial sync does not raise OnValueChanged, so announce the state we start with
            GameEvents.GameStateChanged(CurrentState.Value, CurrentState.Value);
        }

        public override void OnNetworkDespawn()
        {
            CurrentState.OnValueChanged -= OnStateValueChanged;
            PhaseTimer.OnValueChanged -= OnTimerValueChanged;
            GameEvents.OnReputationChanged -= OnReputationChanged;
        }

        private void OnStateValueChanged(GameState prev, GameState current)
        {
            GameEvents.GameStateChanged(prev, current);
            if (current == GameState.GameOver)
                GameEvents.MatchEnded(Winner.Value);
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
                TickEmptyTeam();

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
                    case GameState.GameOver:
                        TickGameOver();
                        break;
                    case GameState.RoundEnd:
                        // No tick — transient state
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
            FillEmptyTeam(TeamManager.TEAM_A);
            FillEmptyTeam(TeamManager.TEAM_B);

            waitingTime += Time.deltaTime;
            int loaded = GetLoadedPlayerCount();
            timeSinceLastArrival = loaded > loadedPlayers ? 0f : timeSinceLastArrival + Time.deltaTime;
            loadedPlayers = loaded;

            // Wait for everyone who was in the lobby, but not forever for someone who never loads
            int lobbyPlayers = LobbyManager.Instance != null ? LobbyManager.Instance.MatchPlayerCount : 0;
            int required = waitingTime < settings.loadTimeout
                ? Mathf.Max(settings.minPlayersToStart, lobbyPlayers - TeamManager.Instance.LeftCount)
                : settings.minPlayersToStart;

            if (CanStartWith(required))
            {
                timeSinceLastArrival = 0f;
                CurrentState.Value = GameState.Starting;
                localTimer = settings.startCountdown;
                PhaseTimer.Value = localTimer;
                Debug.Log($"[GameManager] Players loaded, starting countdown: {settings.startCountdown}s");
            }
            // The lobby is locked by now, so a host who is left alone would wait forever
            else if (timeSinceLastArrival >= settings.giveUpWaitingAfter && !CanStartWith(settings.minPlayersToStart)
                     && SceneController.Instance != null)
            {
                SceneController.Instance.ReturnToMenu("The match did not start: not enough players.");
            }
        }

        // Only while waiting: a leave in the countdown or right after it goes back to that, and later nobody changes sides
        private void FillEmptyTeam(int team)
        {
            int other = TeamManager.OtherTeam(team);
            if (TeamManager.Instance.GetTeamCount(team) > 0) return;

            var moved = new List<ulong>();
            while (TeamManager.Instance.GetTeamCount(other) - TeamManager.Instance.GetTeamCount(team) > 1)
            {
                ulong player = TeamManager.Instance.GetLastJoined(other);
                PlayerSpawnManager.Instance.MoveToTeam(player, team);
                moved.Add(player);
            }
            if (moved.Count > 0)
                PlayersMovedRpc(moved.ToArray(), team);
        }

        [Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server)]
        private void PlayersMovedRpc(ulong[] clientIds, int team)
        {
            if (NoticeUI.Instance == null) return;

            string teamName = team == TeamManager.TEAM_A ? "red" : "blue";
            NoticeUI.Instance.Show(clientIds.Contains(NetworkManager.LocalClientId)
                ? $"The {teamName} team was empty, so you play for it now"
                : $"The {teamName} team was empty, so {(clientIds.Length == 1 ? "a player" : $"{clientIds.Length} players")} moved there");
        }

        private bool CanStartWith(int players) =>
            GetLoadedPlayerCount() >= players
            && !TeamManager.Instance.IsAbandoned(TeamManager.TEAM_A)
            && !TeamManager.Instance.IsAbandoned(TeamManager.TEAM_B);

        // ConnectedClientsIds also counts clients that are still loading; a team is assigned after that
        private int GetLoadedPlayerCount()
        {
            return TeamManager.Instance.PlayerCount;
        }

        private void TickCountdown()
        {
            if (!CanStartWith(settings.minPlayersToStart))
            {
                WaitForPlayersAgain();
                return;
            }

            localTimer -= Time.deltaTime;
            GameEvents.PhaseTimerUpdated(localTimer); // server fires at full rate
            SyncTimerThrottled();

            if (localTimer <= 0f)
                StartDayPhase();
        }

        private void WaitForPlayersAgain()
        {
            CleanUpPhase();
            CurrentState.Value = GameState.WaitingForPlayers;
            localTimer = 0f;
            PhaseTimer.Value = 0f;
            GameEvents.PhaseTimerUpdated(0f);
            Debug.Log("[GameManager] Not enough players left, waiting again");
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
            CleanUpPhase();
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
            bool lastChanceOver = LastChanceTeam.Value != NO_TEAM && CurrentRound.Value >= LastChanceRound.Value;
            if (lastChanceOver || CurrentRound.Value >= matchSettings.maxRounds)
            {
                EndMatch();
                return;
            }

            // No RoundEnd write here: DayPhase follows in the same tick, so clients would never see it
            CleanUpPhase();
            CurrentRound.Value++;
            Debug.Log($"[GameManager] Round ended, starting round {CurrentRound.Value}");
            StartDayPhase();
        }

        // The only place that ends a day or a night, before the state changes
        private void CleanUpPhase()
        {
            if (CurrentState.Value == GameState.DayPhase)
                GameEvents.DayPhaseCleanup();
            else if (CurrentState.Value == GameState.NightPhase)
                GameEvents.NightPhaseCleanup();
        }

        /// <summary>Without a given winner, the team with more reputation wins, then the one with more money.</summary>
        private void EndMatch(int? winner = null)
        {
            // First, because carried money goes back and counts
            CleanUpPhase();

            Winner.Value = winner ?? GetLeadingTeam();
            CurrentState.Value = GameState.GameOver;
            localTimer = matchSettings.returnDelay;
            PhaseTimer.Value = localTimer;
            Debug.Log($"[GameManager] Match ended in round {CurrentRound.Value}, winner: {Winner.Value}");
        }

        private static int GetLeadingTeam()
        {
            int lead = 0;
            if (ReputationManager.Instance != null)
                lead = ReputationManager.Instance.GetReputation(TeamManager.TEAM_A)
                     - ReputationManager.Instance.GetReputation(TeamManager.TEAM_B);
            if (lead == 0 && EconomyManager.Instance != null)
                lead = EconomyManager.Instance.GetMoney(TeamManager.TEAM_A)
                     - EconomyManager.Instance.GetMoney(TeamManager.TEAM_B);

            if (lead == 0) return NO_TEAM;
            return lead > 0 ? TeamManager.TEAM_A : TeamManager.TEAM_B;
        }

        // The rest of this round and the whole next one: always at least one full day and night
        private void OnReputationChanged(int teamA, int teamB)
        {
            if (CurrentState.Value == GameState.GameOver) return;

            int behind = NO_TEAM;
            if (teamA >= matchSettings.reputationToWin) behind = TeamManager.TEAM_B;
            else if (teamB >= matchSettings.reputationToWin) behind = TeamManager.TEAM_A;
            else if (LastChanceTeam.Value != NO_TEAM)
            {
                int leader = LastChanceTeam.Value == TeamManager.TEAM_A ? teamB : teamA;
                if (leader >= matchSettings.ReputationToStayAhead) return;
            }
            if (behind == LastChanceTeam.Value) return;

            LastChanceTeam.Value = behind;
            LastChanceRound.Value = Mathf.Min(CurrentRound.Value + 1, matchSettings.maxRounds);
            Debug.Log($"[GameManager] Last chance for team {behind} (-1 = nobody), until round {LastChanceRound.Value} ends");
        }

        private void TickEmptyTeam()
        {
            bool playing = CurrentState.Value is GameState.DayPhase or GameState.Transition or GameState.NightPhase;
            int empty = NO_TEAM;
            if (playing && TeamManager.Instance != null)
            {
                if (TeamManager.Instance.IsAbandoned(TeamManager.TEAM_A)) empty = TeamManager.TEAM_A;
                else if (TeamManager.Instance.IsAbandoned(TeamManager.TEAM_B)) empty = TeamManager.TEAM_B;
            }

            if (empty != NO_TEAM && HasJustBegun() && GetLoadedPlayerCount() >= settings.minPlayersToStart)
            {
                WaitForPlayersAgain();
                return;
            }

            emptyTeamTime = empty == NO_TEAM ? 0f : emptyTeamTime + Time.deltaTime;
            if (empty != NO_TEAM && emptyTeamTime >= matchSettings.emptyTeamTimeout)
                EndMatch(TeamManager.OtherTeam(empty));
        }

        private bool HasJustBegun() =>
            CurrentState.Value == GameState.DayPhase
            && CurrentRound.Value == 1
            && settings.dayPhaseDuration - localTimer < matchSettings.restartWithin
            && EconomyManager.Instance.GetEarnedByDay(TeamManager.TEAM_A) == 0
            && EconomyManager.Instance.GetEarnedByDay(TeamManager.TEAM_B) == 0;

        private void TickGameOver()
        {
            if (localTimer <= 0f) return;

            localTimer -= Time.deltaTime;
            GameEvents.PhaseTimerUpdated(localTimer);
            SyncTimerThrottled();

            // Ends the session for everyone: each computer goes back to the lobby room by itself
            if (localTimer <= 0f && SceneController.Instance != null)
                SceneController.Instance.ReturnToRoom();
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
                    CleanUpPhase();
                    StartDayPhase();
                    break;
                case GameState.NightPhase:
                    CleanUpPhase();
                    StartNightPhase();
                    break;
                case GameState.RoundEnd:
                    EndRound();
                    break;
                case GameState.GameOver:
                    EndMatch();
                    break;
                default:
                    CurrentState.Value = target;
                    break;
            }
        }
#endif
    }
}

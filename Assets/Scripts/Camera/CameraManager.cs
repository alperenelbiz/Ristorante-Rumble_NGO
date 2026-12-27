using Unity.Cinemachine;
using Unity.Netcode;
using UnityEngine;

namespace RistoranteRumble
{
    public class CameraManager : MonoBehaviour
    {
        public static CameraManager Instance { get; private set; }

        [Header("Cameras")]
        [SerializeField] private CinemachineCamera dayCamera;
        [SerializeField] private CinemachineCamera nightCamera;

        [Header("Priority")]
        [SerializeField] private int activePriority = 10;
        [SerializeField] private int inactivePriority = 0;

        private void Awake()
        {
            // W1 — singleton guard
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            // Not in Start: that could overwrite the state GameManager announces on spawn
            ActivateDayCamera();
        }

        private void OnEnable()
        {
            GameEvents.OnGameStateChanged += OnGameStateChanged;
            GameEvents.OnPlayerTeamAssigned += OnPlayerTeamAssigned;
        }

        private void OnDisable()
        {
            GameEvents.OnGameStateChanged -= OnGameStateChanged;
            GameEvents.OnPlayerTeamAssigned -= OnPlayerTeamAssigned;
        }

        /// <summary>The camera behind the player, also while the night falls.</summary>
        public static bool IsNightView(GameState state) => state is GameState.Transition or GameState.NightPhase;

        private void OnGameStateChanged(GameState prev, GameState current)
        {
            switch (current)
            {
                case GameState.WaitingForPlayers:
                case GameState.Starting:
                case GameState.DayPhase:
                case GameState.GameOver:
                    ActivateDayCamera();
                    break;
                case GameState.Transition:
                case GameState.NightPhase:
                    ActivateNightCamera();
                    break;
            }
        }

        private void ActivateDayCamera()
        {
            if (dayCamera != null)
                dayCamera.Priority = activePriority;
            if (nightCamera != null)
                nightCamera.Priority = inactivePriority;

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            Debug.Log("[CameraManager] Day camera activated");
        }

        private void ActivateNightCamera()
        {
            if (dayCamera != null)
                dayCamera.Priority = inactivePriority;
            if (nightCamera != null)
                nightCamera.Priority = activePriority;

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            Debug.Log("[CameraManager] Night camera activated");
        }

        private void OnPlayerTeamAssigned(ulong clientId, int teamId)
        {
            var nm = NetworkManager.Singleton;
            if (nm != null && clientId == nm.LocalClientId)
                ShowRestaurant(teamId);
        }

        // The day camera stands still, so every order and station of the own restaurant stays in view
        private void ShowRestaurant(int teamId)
        {
            var restaurant = RestaurantRegistry.GetByTeamId(teamId);
            if (dayCamera == null || restaurant == null || restaurant.DayViewpoint == null) return;

            restaurant.DayViewpoint.GetPositionAndRotation(out var position, out var rotation);
            dayCamera.transform.SetPositionAndRotation(position, rotation);
            dayCamera.PreviousStateIsValid = false; // jump there, no damping
        }

        /// <summary>Called for the local player once it has spawned.</summary>
        public void SetFollowTarget(Transform target)
        {
            // W2 — null guard
            if (target == null) return;

            if (nightCamera != null)
                nightCamera.Follow = target;

            // The team can arrive with the first sync, which raises no event
            if (TeamManager.Instance != null && NetworkManager.Singleton != null)
                ShowRestaurant(TeamManager.Instance.GetPlayerTeam(NetworkManager.Singleton.LocalClientId));

            Debug.Log($"[CameraManager] Follow target set: {target.name}");
        }
    }
}
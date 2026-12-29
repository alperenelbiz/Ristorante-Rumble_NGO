using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace RistoranteRumble
{
    /// <summary>
    /// Sounds of the match, the kitchens and the menus. Most day events only exist on the server,
    /// so stations and orders are watched through what every computer knows about them.
    /// </summary>
    [RequireComponent(typeof(AudioManager))]
    public class GameSounds : MonoBehaviour
    {
        private class KnownStation
        {
            public CookingStatus Status;
            public AudioSource Sizzle;
        }

        private AudioManager sounds;
        private readonly Dictionary<CookingStation, KnownStation> stations = new();
        private readonly List<RaycastResult> underPointer = new();

        private Restaurant ownRestaurant;
        private int knownOrders;
        private int knownMoney;
        private GameState state;
        private int lastTick;

        private void Awake()
        {
            sounds = GetComponent<AudioManager>();
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
            GameEvents.OnGameStateChanged += OnGameStateChanged;
            GameEvents.OnPhaseTimerUpdated += OnPhaseTimerUpdated;
            GameEvents.OnMatchEnded += OnMatchEnded;
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            GameEvents.OnGameStateChanged -= OnGameStateChanged;
            GameEvents.OnPhaseTimerUpdated -= OnPhaseTimerUpdated;
            GameEvents.OnMatchEnded -= OnMatchEnded;
        }

        // Nothing reports the end of a session, but it always loads the menu
        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            foreach (var known in stations.Values)
                sounds.StopLoop(known.Sizzle);
            stations.Clear();
            ownRestaurant = null;

            if (GameManager.Instance == null)
            {
                state = GameState.WaitingForPlayers;
                sounds.PlayMusic(MusicTrack.Menu);
            }
        }

        private void Update()
        {
            // By index: the enumerator of an interface is garbage in every frame
            var restaurants = RestaurantRegistry.All;
            for (int i = 0; i < restaurants.Count; i++)
                foreach (var station in restaurants[i].CookingStations)
                    if (station != null) ListenTo(station);

            ListenToOwnTeam();

            var mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked)
                Click(mouse.position.ReadValue());
        }

        private static int OwnTeam()
        {
            var nm = NetworkManager.Singleton;
            return nm != null && nm.IsListening && TeamManager.Instance != null && TeamManager.Instance.IsSpawned
                ? TeamManager.Instance.GetPlayerTeam(nm.LocalClientId)
                : -1;
        }

        // --- Match ---

        private void OnGameStateChanged(GameState prev, GameState current)
        {
            state = current;
            lastTick = int.MaxValue;

            // The same state twice is what GameManager reports when it appears, not a change
            if (prev != current)
            {
                if (current == GameState.Transition) sounds.Play(SoundId.PhaseNight);
                if (current == GameState.DayPhase) sounds.Play(SoundId.PhaseDay);
            }

            switch (current)
            {
                case GameState.WaitingForPlayers:
                case GameState.Starting:
                case GameState.GameOver:
                    sounds.PlayMusic(MusicTrack.Menu);
                    break;
                case GameState.DayPhase:
                    sounds.PlayMusic(MusicTrack.Day);
                    break;
                case GameState.Transition:
                case GameState.NightPhase:
                    sounds.PlayMusic(MusicTrack.Night);
                    break;
            }
        }

        private void OnPhaseTimerUpdated(float time)
        {
            if (state is not (GameState.DayPhase or GameState.NightPhase)) return;

            // Only downwards: a correction from the server can push a client's clock back over the same second
            int seconds = Mathf.CeilToInt(time);
            if (seconds < 1 || seconds > sounds.Library.tickFromSeconds || seconds >= lastTick) return;

            lastTick = seconds;
            sounds.Play(SoundId.Tick);
        }

        private void OnMatchEnded(int winner)
        {
            // A draw is nobody's defeat, so it gets the neutral bell
            if (winner < 0) sounds.Play(SoundId.PhaseDay);
            else sounds.Play(winner == OwnTeam() ? SoundId.Win : SoundId.Lose);
        }

        // --- Kitchens ---

        private void ListenTo(CookingStation station)
        {
            var status = station.StationState.Value.Status;
            bool isNew = !stations.TryGetValue(station, out var known);
            if (isNew)
                stations[station] = known = new KnownStation();
            else if (known.Status == status)
                return;

            known.Status = status;
            sounds.StopLoop(known.Sizzle);
            known.Sizzle = status == CookingStatus.Cooking
                ? sounds.StartLoop(SoundId.CookingLoop, station.transform.position)
                : null;

            // Someone who joins late must not hear everything that happened before
            if (isNew) return;
            if (status == CookingStatus.Done) sounds.Play(SoundId.DishReady, station.transform.position);
            if (status == CookingStatus.Burned) sounds.Play(SoundId.Burned, station.transform.position);
        }

        private void ListenToOwnTeam()
        {
            int team = OwnTeam();
            var restaurant = RestaurantRegistry.GetByTeamId(team);
            int orders = restaurant != null ? restaurant.OrderCount : 0;
            int money = team >= 0 && EconomyManager.Instance != null && EconomyManager.Instance.IsSpawned
                ? EconomyManager.Instance.GetMoney(team)
                : 0;

            // What was already there when the player got this team is not news. Before the first day there is only start money.
            if (restaurant != null && restaurant == ownRestaurant && state is GameState.DayPhase or GameState.NightPhase)
            {
                if (orders > knownOrders) sounds.Play(SoundId.OrderArrived);
                if (money > knownMoney) sounds.Play(SoundId.Money);
            }

            ownRestaurant = restaurant;
            knownOrders = orders;
            knownMoney = money;
        }

        // --- Menus ---

        // For every button there is, so a new one needs no sound of its own
        private void Click(Vector2 position)
        {
            var events = EventSystem.current;
            if (events == null) return;

            events.RaycastAll(new PointerEventData(events) { position = position }, underPointer);
            if (underPointer.Count == 0) return;

            var control = underPointer[0].gameObject.GetComponentInParent<Selectable>();
            if (control != null && control is not (Slider or Scrollbar) && control.IsInteractable())
                sounds.Play(SoundId.Click);
        }
    }
}

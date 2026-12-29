using System.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace RistoranteRumble
{
    public enum CustomerState : byte
    {
        Walking,
        Seated,
        Eating,
        Leaving,
    }

    // Before CustomerLook and the order bubble, which read the position in the same LateUpdate
    [DefaultExecutionOrder(-10)]
    [RequireComponent(typeof(NetworkObject))]
    [RequireComponent(typeof(NavMeshAgent))]
    public class CustomerAgent : NetworkBehaviour
    {
        [Header("Movement")]
        [SerializeField] private float sitSnapDistance = 0.35f;
        [SerializeField] private float repathInterval = 0.5f;
        [SerializeField] private float arriveThreshold = 0.6f;

        [Header("Behavior")]
        [SerializeField] private float giveUpIfNoSeatAfterSeconds = 10f;

        [Header("Ordering")]
        [SerializeField] private DayPhaseSettingsSO settings;

        [Header("Exit")]
        [SerializeField] private float maxExitTravelSeconds = 20f;

        [Header("Timeouts")]
        [SerializeField] private float maxWaitUntilReachedSeconds = 30f;

        private const float ENTRY_ARRIVE_THRESHOLD = 1.25f;
        private const float MOVED = 0.05f;

        private NavMeshAgent _agent;
        private SeatAnchor _reservedSeat;
        private Restaurant _targetRestaurant;
        private float _seatSearchStart;
        private Coroutine _mainRoutine;
        private Transform _exitPoint;

        private ulong _netObjectId;

        private readonly NetworkVariable<CustomerState> _state = new();
        private readonly NetworkVariable<NetworkBehaviourReference> _seat = new();

        public CustomerState State => _state.Value;

        /// <summary>The seat this customer sat down on, on every computer. Null before that.</summary>
        public SeatAnchor Seat => _seat.Value.TryGet(out SeatAnchor seat) ? seat : null;

        // Clients only
        private bool _heldAtSeat;
        private Vector3 _receivedPosition;

        private static readonly WaitForSeconds _seatRetryWait = new WaitForSeconds(0.5f);

        private void Awake()
        {
            _agent = GetComponent<NavMeshAgent>();
        }

        /// <summary>Server only: call before Spawn. Without an exit point the customer despawns where it stands.</summary>
        public void SetExitPoint(Transform exitPoint)
        {
            _exitPoint = exitPoint;
        }

        public override void OnNetworkSpawn()
        {
            // Off in the prefab: on clients only NetworkTransform may move the customer
            _agent.enabled = IsServer;

            _netObjectId = GetComponent<NetworkObject>().NetworkObjectId;

            if (IsServer)
            {
                GameEvents.OnDayPhaseCleanup += OnDayPhaseCleanup;
                StartServerBehavior();
            }
        }

        public override void OnNetworkDespawn()
        {
            if (IsServer)
            {
                GameEvents.OnDayPhaseCleanup -= OnDayPhaseCleanup;
                CancelOpenOrder();

                if (_mainRoutine != null)
                {
                    StopCoroutine(_mainRoutine);
                    _mainRoutine = null;
                }

                if (_reservedSeat != null)
                {
                    _reservedSeat.ReleaseServer(_netObjectId);
                    _reservedSeat = null;
                }
            }
        }

        // A client that joins can miss the last movement before the customer sat down, and nothing corrects it until the
        // next one. So clients take the place from the seat until the customer has got up and really moves.
        // NetworkTransform writes its own position every frame before LateUpdate.
        private void LateUpdate()
        {
            if (!IsSpawned || IsServer) return;

            Vector3 received = transform.position;
            if (State is CustomerState.Seated or CustomerState.Eating)
            {
                _heldAtSeat = true;
                _receivedPosition = received;
            }
            else if (_heldAtSeat && Vector3.Distance(received, _receivedPosition) > MOVED)
                _heldAtSeat = false;

            var seat = _heldAtSeat ? Seat : null;
            if (seat != null)
                transform.SetPositionAndRotation(seat.SitPoint.position, seat.SitPoint.rotation);
        }

        private void StartServerBehavior()
        {
            if (_mainRoutine != null) StopCoroutine(_mainRoutine);
            _mainRoutine = StartCoroutine(ServerLifecycle());
        }

        private IEnumerator ServerLifecycle()
        {
            _seatSearchStart = Time.time;

            // Pick a restaurant that currently has a free seat (claim immediately).
            if (!TryPickRestaurantWithFreeSeat(out _targetRestaurant, out _reservedSeat))
            {
                // No free seats anywhere; wait and keep re-evaluating globally.
                yield return WaitForAnySeatThenMove();
            }

            // If we still have no seat after waiting (timeout despawned us), stop.
            if (_reservedSeat == null)
                yield break;

            // Move to seat
            yield return MoveToSeatRoutine();

            yield return OrderAndEatRoutine();

            // Leave through the exit point and despawn
            yield return LeaveAndDespawnRoutine();
        }

        private IEnumerator ServerDespawnNextFrame()
        {
            yield return null;
            if (this != null && NetworkObject != null && NetworkObject.IsSpawned)
                NetworkObject.Despawn(true);
        }

        // Atomic seat selection using Restaurant.TryClaimRandomFreeSeat.
        // Single-pass with weighted reservoir sampling across all restaurants — no race condition.
        private bool TryPickRestaurantWithFreeSeat(out Restaurant restaurant, out SeatAnchor seat)
        {
            restaurant = null;
            seat = null;

            var all = RestaurantRegistry.All;
            if (all == null || all.Count == 0) return false;

            // Single pass: try to atomically claim a seat in each restaurant.
            // The better the reputation of a restaurant, the more likely it keeps the customer.
            float totalWeight = 0f;

            for (int i = 0; i < all.Count; i++)
            {
                var r = all[i];
                if (r == null) continue;

                if (!r.TryClaimRandomFreeSeat(_netObjectId, out var candidateSeat))
                    continue;

                float weight = Attraction(r);
                totalWeight += weight;
                if (seat == null || Random.Range(0f, totalWeight) < weight)
                {
                    // Release previous pick if we had one
                    if (seat != null)
                        seat.ReleaseServer(_netObjectId);

                    restaurant = r;
                    seat = candidateSeat;
                }
                else
                {
                    // Release this one, keeping the earlier pick
                    candidateSeat.ReleaseServer(_netObjectId);
                }
            }

            return seat != null;
        }

        // Never 0, so a team with no reputation left still gets a customer now and then
        private float Attraction(Restaurant restaurant)
        {
            if (ReputationManager.Instance == null) return 1f;

            const float EQUAL = ReputationManager.TOTAL / 2f;
            return Mathf.Max(1f, Mathf.Lerp(EQUAL, ReputationManager.Instance.GetReputation(restaurant.TeamId), settings.reputationPull));
        }

        private IEnumerator WaitForAnySeatThenMove()
        {
            while (Time.time - _seatSearchStart < giveUpIfNoSeatAfterSeconds)
            {
                if (TryPickRestaurantWithFreeSeat(out _targetRestaurant, out _reservedSeat))
                    yield break;

                yield return _seatRetryWait;
            }

            // Timeout: no seats anywhere; despawn.
            yield return ServerDespawnNextFrame();
        }

        private IEnumerator MoveToSeatRoutine()
        {
            // Optional entry flow
            var entry = _targetRestaurant != null ? _targetRestaurant.GetRandomEntry() : null;
            if (entry != null)
            {
                _agent.isStopped = false;
                _agent.SetDestination(entry.position);
                yield return WaitUntilReached(entry.position, ENTRY_ARRIVE_THRESHOLD);
            }

            float nextRepath = 0f;
            float seatNavDeadline = Time.time + maxWaitUntilReachedSeconds;

            while (true)
            {
                if (_reservedSeat == null)
                {
                    // Seat removed; reselect globally.
                    _seatSearchStart = Time.time;
                    if (!TryPickRestaurantWithFreeSeat(out _targetRestaurant, out _reservedSeat))
                    {
                        yield return WaitForAnySeatThenMove();
                        if (_reservedSeat == null)
                            yield break; // despawned already
                    }
                    nextRepath = 0f;
                    seatNavDeadline = Time.time + maxWaitUntilReachedSeconds;
                }

                // Timeout: can't reach seat — release it and despawn
                if (Time.time >= seatNavDeadline)
                {
                    _agent.isStopped = true;
                    if (_reservedSeat != null)
                    {
                        _reservedSeat.ReleaseServer(_netObjectId);
                        _reservedSeat = null;
                    }
                    yield return ServerDespawnNextFrame();
                    yield break;
                }

                Vector3 seatPos = _reservedSeat.SitPoint.position;

                if (Time.time >= nextRepath)
                {
                    nextRepath = Time.time + repathInterval;
                    _agent.isStopped = false;
                    _agent.SetDestination(seatPos);
                }

                if (Vector3.Distance(transform.position, seatPos) <= sitSnapDistance)
                {
                    // Arrive and sit
                    transform.position = seatPos;
                    _agent.isStopped = true;
                    transform.rotation = _reservedSeat.SitPoint.rotation;

                    _seat.Value = _reservedSeat;
                    _state.Value = CustomerState.Seated;
                    yield break;
                }

                yield return null;
            }
        }

        private IEnumerator OrderAndEatRoutine()
        {
            if (_reservedSeat == null || RecipeDatabase.Instance == null) yield break;

            int recipe = Random.Range(0, RecipeDatabase.Instance.RecipeCount);
            float patience = settings.GetPatience(TeamManager.Instance.GetTeamCount(_targetRestaurant.TeamId));
            if (!_targetRestaurant.TryCreateOrder(_netObjectId, recipe, patience)) yield break;

            while (_targetRestaurant.TryGetOrder(_netObjectId, out var order))
            {
                if (order.SecondsLeft(NetworkManager.ServerTime.Time) <= 0f) yield break;
                yield return null;
            }

            _state.Value = CustomerState.Eating;
            yield return new WaitForSeconds(Mathf.Max(0f, settings.eatingDuration - settings.standUpDuration));
        }

        private void CancelOpenOrder()
        {
            if (_targetRestaurant != null) _targetRestaurant.TryCancelOrder(_netObjectId);
        }

        private IEnumerator LeaveAndDespawnRoutine()
        {
            CancelOpenOrder();

            bool wasSeated = State == CustomerState.Seated || State == CustomerState.Eating;
            _state.Value = CustomerState.Leaving;

            // Release seat before leaving so others can use it
            if (_reservedSeat != null)
            {
                _reservedSeat.ReleaseServer(_netObjectId);
                _reservedSeat = null;
            }

            if (wasSeated)
                yield return new WaitForSeconds(settings.standUpDuration);

            if (_exitPoint == null)
            {
                // No exit point configured -> just despawn safely
                yield return ServerDespawnNextFrame();
                yield break;
            }

            _agent.isStopped = false;
            _agent.SetDestination(_exitPoint.position);

            float giveUpAt = Time.time + Mathf.Max(1f, maxExitTravelSeconds);

            // Move until reached (or timeout)
            while (Time.time < giveUpAt)
            {
                if (Vector3.Distance(transform.position, _exitPoint.position) <= arriveThreshold)
                {
                    yield return ServerDespawnNextFrame();
                    yield break;
                }
                yield return null;
            }

            // If pathing fails, force despawn
            yield return ServerDespawnNextFrame();
        }

        private IEnumerator WaitUntilReached(Vector3 target, float threshold)
        {
            float deadline = Time.time + maxWaitUntilReachedSeconds;
            while (Vector3.Distance(transform.position, target) > threshold)
            {
                if (Time.time >= deadline)
                {
                    // Timeout: stop agent and bail out
                    _agent.isStopped = true;
                    yield break;
                }
                yield return null;
            }
        }

        private void OnDayPhaseCleanup()
        {
            if (_mainRoutine != null) StopCoroutine(_mainRoutine);
            _mainRoutine = StartCoroutine(LeaveAndDespawnRoutine());
        }

        // Guard against accessing IsServer after network teardown.
        public override void OnDestroy()
        {
            if (IsSpawned && IsServer && _reservedSeat != null)
            {
                _reservedSeat.ReleaseServer(_netObjectId);
            }

            base.OnDestroy();
        }
    }
}

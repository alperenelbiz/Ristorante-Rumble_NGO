using UnityEngine;

namespace RistoranteRumble
{
    /// <summary>
    /// Shows a customer walking, sitting down, ordering, waiting, eating and leaving, on every computer.
    /// The customer itself stands on its seat from the moment it arrives. The body gets there by itself:
    /// it walks to the front of the chair, sits down, and catches up with the customer after getting up.
    /// </summary>
    public class CustomerLook : MonoBehaviour
    {
        [SerializeField] private CustomerAgent customer;
        [SerializeField] private CharacterBody body;
        [SerializeField] private DayPhaseSettingsSO settings;
        [SerializeField] private Material[] outfits;

        [Header("Chair, in metres")]
        [Tooltip("How far in front of the chair the clips start and end")]
        [SerializeField, Min(0f)] private float standDistance = 0.4f;
        [Tooltip("How far the chair moves to the table")]
        [SerializeField, Min(0f)] private float slideDistance = 0.18f;
        [SerializeField, Min(0.01f)] private float slideTime = 0.25f;
        [Tooltip("Where the plate stands: x is the height, y how far in front of the chair")]
        [SerializeField] private Vector2 platePlace = new Vector2(0.87f, 0.62f);
        [Tooltip("Until the player has put the plate down, in seconds")]
        [SerializeField, Min(0f)] private float plateDelay = 0.27f;

        [Header("Walking to and from the chair")]
        [SerializeField, Min(0.1f)] private float walkSpeed = 2f;
        [SerializeField, Min(0.1f)] private float catchUpSpeed = 6f;
        [SerializeField, Min(1f)] private float turnSpeed = 540f;

        [Tooltip("The angry gesture starts this long before the patience ends, in seconds")]
        [SerializeField, Min(0f)] private float angryBefore = 1.5f;

        private enum Phase { Following, GoingToChair, SittingDown, Seated, GettingUp, CatchingUp }

        private const float ARRIVED = 0.02f;

        private static readonly int SITTING = Animator.StringToHash("Sitting");
        private static readonly int WAITING = Animator.StringToHash("Waiting");
        private static readonly int EATING = Animator.StringToHash("Eating");
        private static readonly int ORDER = Animator.StringToHash("Order");
        private static readonly int HAPPY = Animator.StringToHash("Happy");
        private static readonly int ANGRY = Animator.StringToHash("Angry");
        private static readonly int SIT_DOWN = Animator.StringToHash("SitDown");
        private static readonly int STAND_UP = Animator.StringToHash("StandUp");

        private Phase phase;
        private Vector3 position;
        private Quaternion rotation;
        private Transform chair;
        private Vector3 chairHome;
        private Vector3 seatPosition;
        private Quaternion seatRotation;
        private float slide;
        private bool clipStarted;
        private bool hasOrdered;
        private bool wasAngry;
        private bool isEating;
        private int recipeIndex = -1;
        private GameObject plate;

        /// <summary>True while the body is on the chair, also while sitting down and getting up.</summary>
        public bool IsOnChair => phase == Phase.SittingDown || phase == Phase.Seated || phase == Phase.GettingUp;

        private Vector3 StandPoint => seatPosition + seatRotation * Vector3.forward * standDistance;

        private bool WantsToSit => customer.IsSpawned && customer.Seat != null &&
            (customer.State == CustomerState.Seated || customer.State == CustomerState.Eating);

        private void Start()
        {
            body.SetOutfit(outfits[(int)(customer.NetworkObjectId % (ulong)outfits.Length)]);
            body.transform.GetPositionAndRotation(out position, out rotation);
        }

        private void OnDisable()
        {
            RemovePlate();
            if (chair != null) chair.position = chairHome;
            chair = null;
        }

        private void Update() => ShowMood();

        // After the animator: the clips move the body between the chair and the spot in front of it,
        // so the object has to jump the same way in the frame a clip starts or ends
        private void LateUpdate()
        {
            Move();
            body.transform.SetPositionAndRotation(position, rotation);
        }

        private void Move()
        {
            int clip = body.Animator.GetCurrentAnimatorStateInfo(0).shortNameHash;
            switch (phase)
            {
                case Phase.Following:
                    transform.GetPositionAndRotation(out position, out rotation);
                    if (WantsToSit) GoToChair();
                    break;

                case Phase.GoingToChair:
                    if (!WantsToSit)
                        phase = Phase.CatchingUp;
                    else if (StepTowards(StandPoint, seatRotation, walkSpeed))
                    {
                        body.Animator.SetBool(SITTING, true);
                        clipStarted = false;
                        phase = Phase.SittingDown;
                    }
                    break;

                case Phase.SittingDown:
                    if (clip == SIT_DOWN)
                    {
                        clipStarted = true;
                        position = seatPosition;
                        rotation = seatRotation;
                    }
                    else if (clipStarted)
                        phase = Phase.Seated;
                    break;

                case Phase.Seated:
                    bool stays = WantsToSit;
                    Slide(stays ? 1f : 0f);
                    if (stays || slide > 0f) break;
                    body.Animator.SetBool(SITTING, false);
                    clipStarted = false;
                    phase = Phase.GettingUp;
                    break;

                case Phase.GettingUp:
                    if (clip == STAND_UP)
                        clipStarted = true;
                    else if (clipStarted)
                    {
                        position = StandPoint;
                        chair = null;
                        phase = Phase.CatchingUp;
                    }
                    break;

                case Phase.CatchingUp:
                    if (StepTowards(transform.position, transform.rotation, catchUpSpeed))
                        phase = Phase.Following;
                    break;
            }
        }

        private void GoToChair()
        {
            Transform sitPoint = customer.Seat.SitPoint;
            seatPosition = sitPoint.position;
            seatRotation = sitPoint.rotation;
            chair = customer.Seat.Chair;
            if (chair != null) chairHome = chair.position;
            slide = 0f;
            phase = Phase.GoingToChair;
        }

        private bool StepTowards(Vector3 target, Quaternion endRotation, float speed)
        {
            Vector3 way = target - position;
            position = Vector3.MoveTowards(position, target, speed * Time.deltaTime);
            bool arrived = way.magnitude <= ARRIVED;
            way.y = 0f;
            Quaternion wanted = arrived || way.magnitude < standDistance ? endRotation : Quaternion.LookRotation(way);
            rotation = Quaternion.RotateTowards(rotation, wanted, turnSpeed * Time.deltaTime);
            return arrived && Quaternion.Angle(rotation, endRotation) < 5f;
        }

        private void Slide(float target)
        {
            slide = Mathf.MoveTowards(slide, target, Time.deltaTime / slideTime);
            Vector3 offset = seatRotation * Vector3.forward * (slideDistance * Mathf.SmoothStep(0f, 1f, slide));
            position = seatPosition + offset;
            if (chair != null) chair.position = chairHome + offset;
        }

        private void ShowMood()
        {
            if (!customer.IsSpawned) return;

            if (RestaurantRegistry.TryGetOrder(customer.NetworkObjectId, out var order))
            {
                recipeIndex = order.RecipeIndex;
                if (phase == Phase.Seated)
                {
                    float left = order.SecondsLeft(customer.NetworkManager.ServerTime.Time);
                    if (!hasOrdered) body.Animator.SetTrigger(ORDER);
                    hasOrdered = true;
                    if (!wasAngry && left <= angryBefore)
                    {
                        wasAngry = true;
                        body.Animator.SetTrigger(ANGRY);
                    }
                    body.Animator.SetBool(WAITING, left <= settings.hurryBelowSeconds);
                }
            }

            bool eats = phase == Phase.Seated && customer.State == CustomerState.Eating;
            if (eats == isEating) return;

            isEating = eats;
            body.Animator.SetBool(WAITING, false);
            body.Animator.SetBool(EATING, eats);
            if (eats)
            {
                body.Animator.SetTrigger(HAPPY);
                Invoke(nameof(ShowPlate), plateDelay);
            }
            else
                RemovePlate();
        }

        private void ShowPlate()
        {
            var recipe = RecipeDatabase.Instance != null ? RecipeDatabase.Instance.GetRecipe(recipeIndex) : null;
            if (recipe == null || recipe.model == null) return;

            Vector3 place = seatPosition + seatRotation * new Vector3(0f, platePlace.x, slideDistance + platePlace.y);
            plate = Instantiate(recipe.model, place, seatRotation);
        }

        private void RemovePlate()
        {
            CancelInvoke(nameof(ShowPlate));
            if (plate != null) Destroy(plate);
        }
    }
}

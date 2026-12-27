using UnityEngine;

namespace RistoranteRumble
{
    /// <summary>
    /// Draws the pistol, puts it away, reloads and shoots. The clips move the hands; this moves the pistol
    /// and its magazine between the holster, the hands and the belt at the right moment.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public class CharacterPistol : MonoBehaviour
    {
        [Tooltip("Hangs at the hip and holds the pistol while it is not in the hand. Hidden by day.")]
        [SerializeField] private Transform holster;
        [Tooltip("Where the right hand holds the pistol")]
        [SerializeField] private Transform rightGrip;
        [Tooltip("Where the left hand holds a magazine")]
        [SerializeField] private Transform leftGrip;
        [SerializeField] private Transform pistol;
        [Tooltip("Child of the pistol")]
        [SerializeField] private Transform magazine;
        [Tooltip("Child of the pistol, moves back along its x axis")]
        [SerializeField] private Transform slide;
        [Tooltip("Child of the pistol, shown for a moment with every shot")]
        [SerializeField] private Transform flash;

        [Header("Feel")]
        [SerializeField, Min(0f)] private float slideTravel = 0.045f;
        [SerializeField, Min(0.01f)] private float flashTime = 0.06f;

        private enum Step { None, Draw, Holster, Reload }

        // Moments in the clips, in seconds
        private const float DRAW_LENGTH = 30f / 60f;
        private const float DRAW_GRAB = 10f / 60f;
        private const float RELOAD_LENGTH = 84f / 60f;
        private const float MAGAZINE_OUT = 10f / 60f;
        private const float MAGAZINE_FROM_BELT = 26f / 60f;
        private const float MAGAZINE_IN = 47f / 60f;
        private const float SLIDE_PULL = 62f / 60f;
        private const float SLIDE_BACK = 68f / 60f;
        private const float SLIDE_FREE = 70f / 60f;
        private const float SHORTEST_RELOAD = 0.3f;
        private const float SETTLE_TIME = 0.06f;
        private const float PITCH_BLEND_TIME = 0.05f;
        // Higher, and the pistol goes through the face
        private const float MAX_PITCH = 25f;

        private static readonly int AIMING = Animator.StringToHash("Aiming");
        private static readonly int DRAW = Animator.StringToHash("Draw");
        private static readonly int HOLSTER = Animator.StringToHash("Holster");
        private static readonly int RELOAD = Animator.StringToHash("Reload");
        private static readonly int RELOAD_SPEED = Animator.StringToHash("ReloadSpeed");
        private static readonly int SHOOT = Animator.StringToHash("Shoot");
        private static readonly int AIM_PITCH = Animator.StringToHash("AimPitch");

        private Animator animator;
        private Step step;
        private float time;
        private float reloadedAt; // of a reload that waits for the draw, else 0
        private float speed = 1f;
        private float flashLeft;
        private bool inHand;
        private Vector3 magazineHome;
        private Quaternion magazineTurn;
        private Vector3 slideHome;

        private Transform settling;
        private Vector3 settleFrom;
        private Quaternion settleFromTurn;
        private Vector3 settleTo;
        private Quaternion settleToTurn;
        private float settled;

        public bool IsInHand => inHand;
        public Vector3 Muzzle => flash.position;

        private void Awake()
        {
            animator = GetComponent<Animator>();
            magazine.GetLocalPositionAndRotation(out magazineHome, out magazineTurn);
            slideHome = slide.localPosition;
            flash.gameObject.SetActive(false);
            PutAwayAtOnce();
        }

        public void Draw()
        {
            holster.gameObject.SetActive(true);
            PutMagazineIn();
            animator.SetBool(AIMING, true);
            Begin(Step.Draw, DRAW, 1f);
        }

        public void PutAway()
        {
            PutMagazineIn();
            animator.SetBool(AIMING, false);
            Begin(Step.Holster, HOLSTER, 1f);
        }

        /// <summary>Without a move, also in the middle of one: for someone who is knocked out.</summary>
        public void PutAwayAtOnce()
        {
            step = Step.None;
            reloadedAt = 0f;
            settling = null;
            animator.SetBool(AIMING, false);
            ResetTriggers();
            PutMagazineIn();
            Hang();
            holster.gameObject.SetActive(false);
        }

        public void Reload(float duration)
        {
            // First the pistol has to be in the hand
            if (step == Step.Draw)
            {
                reloadedAt = Time.time + duration;
                return;
            }

            float clipSpeed = RELOAD_LENGTH / Mathf.Max(0.01f, duration);
            animator.SetFloat(RELOAD_SPEED, clipSpeed);
            Begin(Step.Reload, RELOAD, clipSpeed);
        }

        public void Shoot()
        {
            animator.SetTrigger(SHOOT);
            flashLeft = flashTime;
            // No two stars look the same
            flash.localRotation = Quaternion.Euler(Random.Range(0f, 360f), 0f, 0f);
        }

        /// <summary>Degrees up from level.</summary>
        public void Aim(float pitch) => animator.SetFloat(AIM_PITCH, Mathf.Min(pitch, MAX_PITCH), PITCH_BLEND_TIME, Time.deltaTime);

        private void Begin(Step next, int trigger, float clipSpeed)
        {
            step = next;
            time = 0f;
            reloadedAt = 0f;
            speed = clipSpeed;
            ResetTriggers();
            animator.SetTrigger(trigger);
        }

        private void ResetTriggers()
        {
            animator.ResetTrigger(DRAW);
            animator.ResetTrigger(HOLSTER);
            animator.ResetTrigger(RELOAD);
            animator.ResetTrigger(SHOOT);
        }

        private void Update()
        {
            Settle(Time.deltaTime);
            if (step != Step.None)
                TickMove(Time.deltaTime * speed);

            float kick = Mathf.Clamp01(flashLeft / flashTime);
            flash.gameObject.SetActive(kick > 0f);
            flash.localScale = Vector3.one * (0.6f + 0.6f * kick);
            flashLeft -= Time.deltaTime; // last, so that even a slow computer shows it for one frame
            slide.localPosition = slideHome + Vector3.left * (slideTravel * Mathf.Max(kick, ReloadPull()));
        }

        private float ReloadPull()
        {
            if (step != Step.Reload) return 0f;
            return time < SLIDE_BACK
                ? Mathf.InverseLerp(SLIDE_PULL, SLIDE_BACK, time)
                : Mathf.InverseLerp(SLIDE_FREE, SLIDE_BACK, time);
        }

        private void TickMove(float deltaTime)
        {
            float before = time;
            time += deltaTime;
            bool Passed(float moment) => before < moment && time >= moment;

            switch (step)
            {
                case Step.Draw:
                    if (Passed(DRAW_GRAB))
                    {
                        inHand = true;
                        MoveTo(pistol, rightGrip, Vector3.zero, Quaternion.identity);
                    }
                    if (time >= DRAW_LENGTH)
                    {
                        step = Step.None;
                        if (reloadedAt > 0f)
                            Reload(Mathf.Max(SHORTEST_RELOAD, reloadedAt - Time.time));
                    }
                    break;
                case Step.Holster:
                    if (Passed(DRAW_LENGTH - DRAW_GRAB))
                    {
                        inHand = false;
                        MoveTo(pistol, holster, Vector3.zero, Quaternion.identity);
                    }
                    if (time >= DRAW_LENGTH)
                        PutAwayAtOnce();
                    break;
                case Step.Reload:
                    if (Passed(MAGAZINE_OUT))
                        magazine.gameObject.SetActive(false);
                    if (Passed(MAGAZINE_FROM_BELT))
                        TakeMagazine();
                    if (Passed(MAGAZINE_IN - SETTLE_TIME))
                        MoveTo(magazine, pistol, magazineHome, magazineTurn);
                    if (time >= RELOAD_LENGTH)
                        step = Step.None;
                    break;
            }
        }

        private void Hang()
        {
            inHand = false;
            pistol.SetParent(holster, false);
            pistol.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        }

        // The clip holds the magazine by its lower half, so it stands out of the top of the fist
        private void TakeMagazine()
        {
            magazine.SetParent(leftGrip, false);
            magazine.SetLocalPositionAndRotation(Vector3.up * magazineHome.magnitude, Quaternion.identity);
            magazine.gameObject.SetActive(true);
        }

        private void PutMagazineIn()
        {
            if (settling == magazine) settling = null;
            magazine.SetParent(pistol, false);
            magazine.SetLocalPositionAndRotation(magazineHome, magazineTurn);
            magazine.gameObject.SetActive(true);
        }

        // Changes the parent without a jump: the item keeps its place in the world and glides to the new one
        private void MoveTo(Transform item, Transform parent, Vector3 to, Quaternion toTurn)
        {
            item.SetParent(parent, true);
            settling = item;
            settled = 0f;
            settleFrom = item.localPosition;
            settleFromTurn = item.localRotation;
            settleTo = to;
            settleToTurn = toTurn;
        }

        private void Settle(float deltaTime)
        {
            if (settling == null) return;

            settled = Mathf.MoveTowards(settled, 1f, deltaTime / SETTLE_TIME);
            float t = Mathf.SmoothStep(0f, 1f, settled);
            settling.SetLocalPositionAndRotation(Vector3.Lerp(settleFrom, settleTo, t), Quaternion.Slerp(settleFromTurn, settleToTurn, t));
            if (settled >= 1f)
                settling = null;
        }
    }
}

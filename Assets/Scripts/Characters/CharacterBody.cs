using UnityEngine;

namespace RistoranteRumble
{
    /// <summary>
    /// Plays idle, walk, run and sprint from how fast this object really moves. Every computer works that out
    /// for itself, so the network has no animations to send.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public class CharacterBody : MonoBehaviour
    {
        [SerializeField] private Renderer[] renderers;
        [Tooltip("How long a change of speed takes to show, in seconds")]
        [SerializeField, Min(0f)] private float blendTime = 0.08f;

        // A step longer than this in one frame is a spawn or a correction by the network, not running
        private const float TELEPORT_SPEED = 25f;

        private static readonly int SPEED = Animator.StringToHash("Speed");
        private static readonly int MOVE_X = Animator.StringToHash("MoveX");
        private static readonly int MOVE_Z = Animator.StringToHash("MoveZ");
        private static readonly int GROUNDED = Animator.StringToHash("Grounded");

        private Vector3 lastPosition;

        public Animator Animator { get; private set; }

        private void Awake()
        {
            Animator = GetComponent<Animator>();
            Animator.SetBool(GROUNDED, true);
        }

        private void OnEnable() => lastPosition = transform.position;

        private void Update()
        {
            if (Time.deltaTime <= 0f) return;

            Vector3 step = transform.position - lastPosition;
            lastPosition = transform.position;
            step.y = 0f;
            float speed = step.magnitude / Time.deltaTime;
            if (speed >= TELEPORT_SPEED) return;

            Animator.SetFloat(SPEED, speed, blendTime, Time.deltaTime);
            // At night the body looks where it aims and walks another way
            Vector3 velocity = transform.InverseTransformDirection(step) / Time.deltaTime;
            Animator.SetFloat(MOVE_X, velocity.x, blendTime, Time.deltaTime);
            Animator.SetFloat(MOVE_Z, velocity.z, blendTime, Time.deltaTime);
        }

        public void SetGrounded(bool grounded) => Animator.SetBool(GROUNDED, grounded);

        public void SetOutfit(Material outfit)
        {
            foreach (var part in renderers)
                part.sharedMaterial = outfit;
        }
    }
}

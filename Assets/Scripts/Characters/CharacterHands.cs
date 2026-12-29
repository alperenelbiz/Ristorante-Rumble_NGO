using UnityEngine;

namespace RistoranteRumble
{
    /// <summary>
    /// Takes a plate from a counter with both hands, carries it level and puts it down again.
    /// Works on top of the clips: the legs do what they want meanwhile.
    /// </summary>
    [DefaultExecutionOrder(100)]
    [RequireComponent(typeof(Animator))]
    public class CharacterHands : MonoBehaviour
    {
        [Header("Bones")]
        [Tooltip("The bone a carried plate hangs on")]
        [SerializeField] private Transform plateBone;
        [SerializeField] private Limb leftArm;
        [SerializeField] private Limb rightArm;

        [Header("Where the clips take the plate from, in metres")]
        [SerializeField, Min(0f)] private float counterHeight = 0.87f;
        [SerializeField, Min(0f)] private float reach = 0.56f;

        [System.Serializable]
        private struct Limb
        {
            public Transform upper;
            public Transform lower;
            public Transform hand;
        }

        private enum Move { None, Take, Put }

        // Length of the take clip and the moment the hands close. The put clip is the same one backwards.
        private const float CLIP_LENGTH = 0.5f;
        private const float GRAB_TIME = 14f / 60f;
        private const float CLOSE_TIME = 0.12f;

        private static readonly int TAKE = Animator.StringToHash("Take");
        private static readonly int PUT = Animator.StringToHash("Put");

        private Animator animator;
        private int carryLayer;
        private int handsLayer;
        private Transform item;
        private bool inHands;
        private Vector3 grabbedAt;
        private Quaternion grabbedTurn;
        private Quaternion plateToBody;
        private Quaternion boneAnimated;
        private Quaternion boneWritten;
        private Move move;
        private float moveTime;
        private float handsOnPlate;

        public bool IsHolding => item != null;

        private void Awake()
        {
            animator = GetComponent<Animator>();
            carryLayer = animator.GetLayerIndex("Carry");
            handsLayer = animator.GetLayerIndex("Hands");
            Quaternion upright = Quaternion.FromToRotation(plateBone.up, transform.up) * plateBone.rotation;
            plateToBody = Quaternion.Inverse(upright) * transform.rotation;
            boneAnimated = boneWritten = plateBone.localRotation;
        }

        /// <summary>Takes a copy of the model from the counter in front.</summary>
        public void Take(GameObject model)
        {
            Drop();
            if (model == null) return;

            item = Instantiate(model, transform).transform;
            item.SetLocalPositionAndRotation(new Vector3(0f, counterHeight, reach), Quaternion.identity);
            Begin(Move.Take, TAKE);
        }

        /// <summary>Puts the item down in front, where it disappears: what stands there now is up to the game.</summary>
        public void Put()
        {
            if (item == null || move == Move.Put) return;

            if (!inHands) Attach();
            Begin(Move.Put, PUT);
        }

        /// <summary>Lets go at once, without a move.</summary>
        public void Clear()
        {
            if (move != Move.None)
            {
                animator.ResetTrigger(TAKE);
                animator.ResetTrigger(PUT);
                animator.CrossFadeInFixedTime("None", CLOSE_TIME, handsLayer);
            }
            Drop();
        }

        private void Drop()
        {
            if (item != null) Destroy(item.gameObject);
            item = null;
            inHands = false;
            move = Move.None;
        }

        private void Begin(Move next, int trigger)
        {
            move = next;
            moveTime = 0f;
            animator.ResetTrigger(TAKE);
            animator.ResetTrigger(PUT);
            animator.SetTrigger(trigger);
        }

        private void Update()
        {
            float carrying = item != null ? 1f : 0f;
            handsOnPlate = Mathf.MoveTowards(handsOnPlate, carrying, Time.deltaTime / CLOSE_TIME);
            if (move != Move.None)
                carrying = TickMove();
            else
                carrying = handsOnPlate;
            animator.SetLayerWeight(carryLayer, Mathf.SmoothStep(0f, 1f, carrying));
        }

        // Returns how much the carry pose shows: the take and put clips have the arms to themselves until their end
        private float TickMove()
        {
            moveTime += Time.deltaTime;
            bool taking = move == Move.Take;
            float clip = taking ? moveTime : CLIP_LENGTH - moveTime;

            if (taking && !inHands && clip >= GRAB_TIME)
                Attach();
            if (inHands && taking)
            {
                float t = Mathf.SmoothStep(0f, 1f, (clip - GRAB_TIME) / CLOSE_TIME);
                item.SetLocalPositionAndRotation(Vector3.Lerp(grabbedAt, Vector3.zero, t), Quaternion.Slerp(grabbedTurn, plateToBody, t));
            }
            if (!taking && inHands && clip <= GRAB_TIME)
            {
                Destroy(item.gameObject);
                item = null;
                inHands = false;
            }

            handsOnPlate = Mathf.Clamp01(1f - (GRAB_TIME - clip) / CLOSE_TIME);
            if (moveTime >= CLIP_LENGTH)
                move = Move.None;
            return Mathf.Clamp01(1f - (CLIP_LENGTH - CLOSE_TIME - clip) / CLOSE_TIME);
        }

        private void Attach()
        {
            item.SetParent(plateBone, true);
            grabbedAt = item.localPosition;
            grabbedTurn = item.localRotation;
            inHands = true;
        }

        private void LateUpdate()
        {
            if (handsOnPlate > 0f)
                HoldLevel(Mathf.SmoothStep(0f, 1f, handsOnPlate));
        }

        // The chest leans while running, the plate must not. The hands keep the grip the clip gave them.
        private void HoldLevel(float weight)
        {
            // A clip that never turns this bone does not write it either: then last frame's turn is still on it
            if (plateBone.localRotation == boneWritten)
                plateBone.localRotation = boneAnimated;
            boneAnimated = plateBone.localRotation;

            Quaternion toPlate = Quaternion.Inverse(plateBone.rotation);
            Vector3 leftGrip = toPlate * (leftArm.hand.position - plateBone.position);
            Vector3 rightGrip = toPlate * (rightArm.hand.position - plateBone.position);
            Quaternion leftTurn = toPlate * leftArm.hand.rotation;
            Quaternion rightTurn = toPlate * rightArm.hand.rotation;

            Quaternion level = Quaternion.FromToRotation(plateBone.up, Vector3.up) * plateBone.rotation;
            plateBone.rotation = Quaternion.Slerp(plateBone.rotation, level, weight);
            boneWritten = plateBone.localRotation;

            Reach(leftArm, plateBone.position + plateBone.rotation * leftGrip, plateBone.rotation * leftTurn);
            Reach(rightArm, plateBone.position + plateBone.rotation * rightGrip, plateBone.rotation * rightTurn);
        }

        // Two bones and a target: the triangle gives the bend, the elbow stays on the side the clip bent it to
        private static void Reach(Limb arm, Vector3 target, Quaternion handRotation)
        {
            Vector3 shoulder = arm.upper.position;
            float upper = Vector3.Distance(shoulder, arm.lower.position);
            float lower = Vector3.Distance(arm.lower.position, arm.hand.position);
            Vector3 toTarget = target - shoulder;
            float distance = Mathf.Clamp(toTarget.magnitude, Mathf.Abs(upper - lower) + 0.001f, upper + lower - 0.001f);
            Vector3 direction = toTarget.normalized;

            Vector3 side = Vector3.ProjectOnPlane(arm.lower.position - shoulder, direction).normalized;
            float along = (upper * upper - lower * lower + distance * distance) / (2f * distance);
            float outward = Mathf.Sqrt(Mathf.Max(0f, upper * upper - along * along));
            Vector3 elbow = shoulder + direction * along + side * outward;

            arm.upper.rotation = Quaternion.FromToRotation(arm.lower.position - shoulder, elbow - shoulder) * arm.upper.rotation;
            Vector3 end = shoulder + direction * distance;
            arm.lower.rotation = Quaternion.FromToRotation(arm.hand.position - arm.lower.position, end - arm.lower.position) * arm.lower.rotation;
            arm.hand.rotation = handRotation;
        }
    }
}

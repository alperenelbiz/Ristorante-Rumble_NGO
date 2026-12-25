using System;
using UnityEngine;

/// <summary>How two hands hold an item in front of the body.</summary>
public enum CarryGrip
{
    /// <summary>A plate: fingers under it, thumbs over the rim. The item stands on its origin.</summary>
    Plate,
    /// <summary>A crate or box: fingers under it, thumbs up the sides. The item stands on its origin.</summary>
    Under,
    /// <summary>A pot: a fist around each handle. The origin lies between the two handles.</summary>
    Handles,
}

/// <summary>
/// Puts an item in one hand or in front of the body in both, and closes the fingers around it.
/// In one hand the fingers close as far as the item is thick, with two hands the arms open as far as it is wide.
/// </summary>
[RequireComponent(typeof(Animator), typeof(ChefIk))]
public class ChefHands : MonoBehaviour
{
    [Header("Grip")]
    [Tooltip("Handle radius of the HoldThin clip, in metres")]
    [SerializeField, Min(0.001f)] private float thinRadius = 0.018f;
    [Tooltip("Handle radius of the HoldThick clip, in metres")]
    [SerializeField, Min(0.001f)] private float thickRadius = 0.042f;
    [SerializeField, Min(0.01f)] private float closeTime = 0.12f;

    [Header("Two hands: the size each clip was made for, in metres (x: width, y: depth)")]
    [SerializeField] private Vector2 plateSize = new Vector2(0.54f, 0.54f);
    [SerializeField] private Vector2 underSize = new Vector2(0.44f, 0.28f);
    [SerializeField] private Vector2 handlesSize = new Vector2(0.48f, 0.30f);

    [Header("Lifting from the floor: the times in the Lift clip, SetDown is the same clip backwards")]
    [SerializeField, Min(0.1f)] private float liftTime = 62f / 60f;
    [SerializeField, Min(0f)] private float grabTime = 22f / 60f;
    [Tooltip("How far in front of the chef the middle of the item stands when it is lifted, in metres")]
    [SerializeField, Min(0f)] private float liftDistance = 0.5f;

    private enum Move
    {
        None,
        Lift,
        SetDown,
    }

    private class Hand
    {
        public Transform Grip;
        public Vector3 Fingers;
        public Vector3 Palm;
        public Transform Item;
        public int Layer;
        public int Size;
        public float Weight;
    }

    // The handle lies this far back from the grip point, in radii: the same number the clips were fitted with
    private const float TOWARDS_WRIST = 0.6f;

    private static readonly int CARRY_GRIP = Animator.StringToHash("CarryGrip");
    private static readonly int LIFT = Animator.StringToHash("Lift");
    private static readonly int SET_DOWN = Animator.StringToHash("SetDown");

    private Animator animator;
    private ChefIk ik;
    private int carryLayer;
    private Transform carried;
    private float carryWeight;
    private Vector3 carriedPlace;
    private Move move;
    private float moveTime;
    private bool attached;
    private Vector3 grabbedPlace;
    private Quaternion grabbedTurn;

    /// <summary>The item has left the hands and stands on the floor.</summary>
    public event Action<Transform> OnSetDown;

    /// <summary>True while the chef lifts or sets something down. He has to stand still for that.</summary>
    public bool IsLifting => move != Move.None;
    private Hand left;
    private Hand right;

    private void Awake() => FindHands();

    private void Update() => Tick(Time.deltaTime);

    public void FindHands()
    {
        animator = GetComponent<Animator>();
        ik = GetComponent<ChefIk>();
        if (ik.Prop == null)
            ik.FindBones();
        carryLayer = animator.GetLayerIndex("Carry");
        left = FindHand("Left");
        right = FindHand("Right");
    }

    /// <summary>Holds an item in front with both hands. Width is from side to side, or from handle to handle.
    /// Depth is from front to back: a deep item is held further from the body.</summary>
    public void Carry(Transform item, CarryGrip grip, float width, float depth)
    {
        Fit(item, grip, width, depth);
        Attach();
        item.localPosition = carriedPlace;
        item.localRotation = ik.PropToBody;
    }

    /// <summary>Where the middle of the item's underside has to be for <see cref="Lift"/>. Deep items stand further away.</summary>
    public Vector3 LiftPoint(float depth) => transform.position + transform.forward * (liftDistance + Push(CarryGrip.Under, depth));

    /// <summary>Bends down, takes a crate or box from the floor and stands up with it.</summary>
    public void Lift(Transform item, float width, float depth)
    {
        if (carried != null || IsLifting)
            return;
        Fit(item, CarryGrip.Under, width, depth);
        attached = false;
        Begin(Move.Lift);
    }

    /// <summary>Bends down and leaves the carried crate or box on the floor.</summary>
    public void SetDown()
    {
        if (carried == null || IsLifting)
            return;
        Begin(Move.SetDown);
    }

    /// <summary>Lets go with both hands at once, also in the middle of a lift, and gives back what they held.</summary>
    public Transform PutDown()
    {
        Transform item = carried;
        carried = null;
        move = Move.None;
        if (item != null && attached)
            item.SetParent(null, true);
        attached = false;
        return item;
    }

    /// <summary>Holds an item in one hand, along its own up axis. Tilt turns its top towards the finger tips, in degrees.</summary>
    public void Hold(Transform item, float radius, float tilt = 0f, bool inLeftHand = false)
    {
        Hand hand = inLeftHand ? left : right;
        hand.Item = item;
        item.SetParent(hand.Grip, false);
        item.localPosition = hand.Palm * radius - hand.Fingers * (radius * TOWARDS_WRIST);
        Quaternion upright = Quaternion.LookRotation(hand.Palm, Vector3.up);
        item.localRotation = Quaternion.FromToRotation(Vector3.up, Vector3.RotateTowards(Vector3.up, hand.Fingers, tilt * Mathf.Deg2Rad, 0f)) * upright;
        animator.SetFloat(hand.Size, Mathf.InverseLerp(thinRadius, thickRadius, radius));
    }

    /// <summary>Opens the hand and gives back what it held.</summary>
    public Transform Release(bool fromLeftHand = false)
    {
        Hand hand = fromLeftHand ? left : right;
        Transform item = hand.Item;
        hand.Item = null;
        if (item != null)
            item.SetParent(null, true);
        return item;
    }

    public void Tick(float deltaTime)
    {
        Close(left, deltaTime);
        Close(right, deltaTime);

        if (IsLifting)
        {
            TickLift(deltaTime);
            return;
        }

        carryWeight = Mathf.MoveTowards(carryWeight, carried != null ? 1f : 0f, deltaTime / closeTime);
        float weight = Mathf.SmoothStep(0f, 1f, carryWeight);
        animator.SetLayerWeight(carryLayer, weight);
        ik.CarryWeight = weight;
    }

    // The whole body plays the clip. The carry layer takes over the arms only while the chef stands upright with the item
    private void TickLift(float deltaTime)
    {
        moveTime += deltaTime;
        bool lifting = move == Move.Lift;
        float clip = lifting ? moveTime : liftTime - moveTime;

        if (lifting && !attached && clip >= grabTime)
            Attach();
        if (attached && lifting)
        {
            float t = Mathf.SmoothStep(0f, 1f, (clip - grabTime) / closeTime);
            carried.localPosition = Vector3.Lerp(grabbedPlace, carriedPlace, t);
            carried.localRotation = Quaternion.Slerp(grabbedTurn, ik.PropToBody, t);
        }
        if (!lifting && attached && clip <= grabTime)
            LeaveOnFloor();

        // The hands are on the item from the grab on, and find their way to it just before
        ik.CarryWeight = Mathf.SmoothStep(0f, 1f, 1f - (grabTime - clip) / closeTime);
        carryWeight = Mathf.Clamp01(1f - (liftTime - closeTime - clip) / closeTime);
        animator.SetLayerWeight(carryLayer, Mathf.SmoothStep(0f, 1f, carryWeight));

        if (moveTime < liftTime)
            return;
        move = Move.None;
        carryWeight = carried != null ? 1f : 0f;
    }

    private void LeaveOnFloor()
    {
        Transform item = carried;
        carried = null;
        attached = false;
        item.SetParent(null, true);
        OnSetDown?.Invoke(item);
    }

    private void Begin(Move next)
    {
        move = next;
        moveTime = 0f;
        animator.SetTrigger(next == Move.Lift ? LIFT : SET_DOWN);
    }

    private void Attach()
    {
        carried.SetParent(ik.Prop, true);
        grabbedPlace = carried.localPosition;
        grabbedTurn = carried.localRotation;
        attached = true;
    }

    private void Fit(Transform item, CarryGrip grip, float width, float depth)
    {
        float push = Push(grip, depth);
        carried = item;
        carriedPlace = ik.PropToBody * Vector3.forward * push;
        animator.SetFloat(CARRY_GRIP, (float)grip);
        ik.ExtraWidth = width - SizeOf(grip).x;
        ik.ExtraReach = push;
    }

    private float Push(CarryGrip grip, float depth) => Mathf.Max(0f, (depth - SizeOf(grip).y) * 0.5f);

    private Vector2 SizeOf(CarryGrip grip) => grip switch
    {
        CarryGrip.Under => underSize,
        CarryGrip.Handles => handlesSize,
        _ => plateSize,
    };

    private void Close(Hand hand, float deltaTime)
    {
        hand.Weight = Mathf.MoveTowards(hand.Weight, hand.Item != null ? 1f : 0f, deltaTime / closeTime);
        animator.SetLayerWeight(hand.Layer, Mathf.SmoothStep(0f, 1f, hand.Weight));
    }

    // The grip bone points along a held handle. The palm is the side of the hand the bone lies on.
    private Hand FindHand(string side)
    {
        Transform hand = Bone(side + "Hand");
        Transform grip = Bone(side + "Grip");
        Vector3 fingers = grip.InverseTransformPoint(Bone(side + "Middle1").position) - grip.InverseTransformPoint(hand.position);
        fingers = Vector3.ProjectOnPlane(fingers, Vector3.up).normalized;
        Vector3 palm = -grip.InverseTransformPoint(hand.position);
        palm = Vector3.ProjectOnPlane(Vector3.ProjectOnPlane(palm, Vector3.up), fingers).normalized;
        return new Hand
        {
            Grip = grip,
            Fingers = fingers,
            Palm = palm,
            Layer = animator.GetLayerIndex(side + "Hand"),
            Size = Animator.StringToHash(side + "GripSize"),
        };
    }

    private Transform Bone(string boneName)
    {
        foreach (Transform child in GetComponentsInChildren<Transform>(true))
        {
            if (child.name == boneName)
                return child;
        }
        Debug.LogError($"[ChefHands] Bone {boneName} is missing.", this);
        return null;
    }
}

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

/// <summary>Where an item is taken from or put on. The clips were made for a counter 0.87 m high.</summary>
public enum Surface
{
    Floor,
    Counter,
    Oven,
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

    [Header("Over a counter crates and pots are carried higher, in metres")]
    [SerializeField, Min(0f)] private float underRaise = 0.162f;
    [SerializeField, Min(0f)] private float handlesRaise = 0.217f;
    [SerializeField, Min(0.01f)] private float raiseTime = 0.25f;
    [Tooltip("The item comes down again this far from the counter it was taken from")]
    [SerializeField, Min(0f)] private float clearDistance = 0.3f;

    private enum Move
    {
        None,
        Take,
        Put,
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

    private const float FRAME_RATE = 60f;
    private const float PLATE_REACH = 0.56f;
    private const float OVEN_REACH = 0.64f;

    private static readonly int CARRY_GRIP = Animator.StringToHash("CarryGrip");

    private Animator animator;
    private ChefIk ik;
    private int carryLayer;
    private Transform carried;
    private float carryWeight;
    private Vector3 carriedPlace;
    private Move move;
    private float moveTime;
    private CarryGrip carriedGrip;
    private bool attached;
    private Vector3 grabbedPlace;
    private Quaternion grabbedTurn;

    private float moveLength;
    private float raised;
    private Vector3 takenAt;
    private bool leaving;
    private float grabTime;

    /// <summary>The item has left the hands and stands where it was put.</summary>
    public event Action<Transform> OnPut;

    /// <summary>True while the chef takes or puts something. Only plates can be handled while walking.</summary>
    public bool IsMoving => move != Move.None;

    /// <summary>Set while a counter is in front: keeps a crate or a pot above the top. Taking from a counter sets it, walking away clears it.</summary>
    public bool OverCounter { get; set; }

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
        carriedGrip = grip;
        Fit(item, grip, width, depth);
        Attach();
        item.localPosition = carriedPlace;
        item.localRotation = ik.PropToBody;
    }

    /// <summary>How far in front of the chef the middle of the item has to be for <see cref="Take"/>. Deep items stand further away.</summary>
    public float ReachOf(CarryGrip grip, Surface surface, float depth)
    {
        float reach = grip switch
        {
            CarryGrip.Plate => surface == Surface.Oven ? OVEN_REACH : PLATE_REACH,
            CarryGrip.Under when surface == Surface.Counter => 0.52f,
            _ => 0.5f,
        };
        return reach + Push(grip, depth);
    }

    /// <summary>Takes an item with both hands. Crates, boxes and pots come from the floor or a counter, plates from a counter or an oven.</summary>
    public void Take(Transform item, CarryGrip grip, Surface surface, float width, float depth)
    {
        if (carried != null || IsMoving || !HasClip(grip, surface))
            return;
        carriedGrip = grip;
        Fit(item, grip, width, depth);
        attached = false;
        OverCounter = leaving = surface == Surface.Counter;
        raised = OverCounter ? 1f : 0f;
        takenAt = transform.position;
        Begin(Move.Take, surface);
    }

    /// <summary>Puts the carried item down with both hands.</summary>
    public void Put(Surface surface)
    {
        if (carried == null || IsMoving || !HasClip(carriedGrip, surface))
            return;
        OverCounter = surface == Surface.Counter;
        leaving = false;
        Begin(Move.Put, surface);
    }

    /// <summary>Lets go with both hands at once, also in the middle of taking it, and gives back what they held.</summary>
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
        Raise(deltaTime);

        if (IsMoving)
        {
            TickMove(deltaTime);
            return;
        }

        carryWeight = Mathf.MoveTowards(carryWeight, carried != null ? 1f : 0f, deltaTime / closeTime);
        float weight = Mathf.SmoothStep(0f, 1f, carryWeight);
        animator.SetLayerWeight(carryLayer, weight);
        ik.CarryWeight = weight;
    }

    // The clips at a counter end this much higher than the carry pose, so the two fit together
    private void Raise(float deltaTime)
    {
        if (leaving && Vector3.Distance(transform.position, takenAt) > clearDistance)
            OverCounter = leaving = false;
        raised = Mathf.MoveTowards(raised, OverCounter ? 1f : 0f, deltaTime / raiseTime);
        float height = carriedGrip switch
        {
            CarryGrip.Under => underRaise,
            CarryGrip.Handles => handlesRaise,
            _ => 0f,
        };
        ik.ExtraHeight = height * Mathf.SmoothStep(0f, 1f, raised) * Mathf.SmoothStep(0f, 1f, carryWeight);
    }

    // The whole body plays the clip. The carry layer takes over the arms only while the chef stands upright with the item
    private void TickMove(float deltaTime)
    {
        moveTime += deltaTime;
        bool taking = move == Move.Take;
        float clip = taking ? moveTime : moveLength - moveTime;

        if (taking && !attached && clip >= grabTime)
            Attach();
        if (attached && taking)
        {
            float t = Mathf.SmoothStep(0f, 1f, (clip - grabTime) / closeTime);
            carried.localPosition = Vector3.Lerp(grabbedPlace, carriedPlace, t);
            carried.localRotation = Quaternion.Slerp(grabbedTurn, ik.PropToBody, t);
        }
        if (!taking && attached && clip <= grabTime)
            Leave();

        // The hands are on the item from the grab on, and find their way to it just before
        ik.CarryWeight = Mathf.SmoothStep(0f, 1f, 1f - (grabTime - clip) / closeTime);
        carryWeight = Mathf.Clamp01(1f - (moveLength - closeTime - clip) / closeTime);
        animator.SetLayerWeight(carryLayer, Mathf.SmoothStep(0f, 1f, carryWeight));

        if (moveTime < moveLength)
            return;
        move = Move.None;
        carryWeight = carried != null ? 1f : 0f;
    }

    private void Leave()
    {
        Transform item = carried;
        carried = null;
        attached = false;
        item.SetParent(null, true);
        OnPut?.Invoke(item);
    }

    private void Begin(Move next, Surface surface)
    {
        bool plate = carriedGrip == CarryGrip.Plate;
        (int length, int grab) = surface switch
        {
            Surface.Floor => (62, 22),
            Surface.Oven => (38, 18),
            _ => plate ? (30, 14) : (44, 16),
        };
        moveLength = length / FRAME_RATE;
        grabTime = grab / FRAME_RATE;
        move = next;
        moveTime = 0f;
        animator.SetTrigger($"{next}{carriedGrip}{surface}");
    }

    // A plate is never on the floor, and only plates go into the oven
    private static bool HasClip(CarryGrip grip, Surface surface) =>
        grip == CarryGrip.Plate ? surface != Surface.Floor : surface != Surface.Oven;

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

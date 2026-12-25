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

    private Animator animator;
    private ChefIk ik;
    private int carryLayer;
    private Transform carried;
    private float carryWeight;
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
        Vector2 made = SizeOf(grip);
        float push = Mathf.Max(0f, (depth - made.y) * 0.5f);
        carried = item;
        item.SetParent(ik.Prop, false);
        item.localPosition = ik.PropToBody * Vector3.forward * push;
        item.localRotation = ik.PropToBody;
        animator.SetFloat(CARRY_GRIP, (float)grip);
        ik.ExtraWidth = width - made.x;
        ik.ExtraReach = push;
    }

    /// <summary>Lets go with both hands and gives back what they held.</summary>
    public Transform PutDown()
    {
        Transform item = carried;
        carried = null;
        if (item != null)
            item.SetParent(null, true);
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

        carryWeight = Mathf.MoveTowards(carryWeight, carried != null ? 1f : 0f, deltaTime / closeTime);
        float weight = Mathf.SmoothStep(0f, 1f, carryWeight);
        animator.SetLayerWeight(carryLayer, weight);
        ik.CarryWeight = weight;
    }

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

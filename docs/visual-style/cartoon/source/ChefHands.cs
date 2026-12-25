using UnityEngine;

/// <summary>
/// Puts an item in a hand and closes the fingers around it. How far they close depends on how thick the item is.
/// An item is held along its own up axis.
/// </summary>
[RequireComponent(typeof(Animator))]
public class ChefHands : MonoBehaviour
{
    [Header("Grip")]
    [Tooltip("Handle radius of the HoldThin clip, in metres")]
    [SerializeField, Min(0.001f)] private float thinRadius = 0.018f;
    [Tooltip("Handle radius of the HoldThick clip, in metres")]
    [SerializeField, Min(0.001f)] private float thickRadius = 0.042f;
    [SerializeField, Min(0.01f)] private float closeTime = 0.12f;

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

    private Animator animator;
    private Hand left;
    private Hand right;

    private void Awake() => FindHands();

    private void Update() => Tick(Time.deltaTime);

    public void FindHands()
    {
        animator = GetComponent<Animator>();
        left = FindHand("Left");
        right = FindHand("Right");
    }

    /// <summary>Tilt turns the top of the item towards the finger tips, in degrees.</summary>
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
    }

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

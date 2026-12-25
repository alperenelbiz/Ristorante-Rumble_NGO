using UnityEngine;

/// <summary>
/// Corrects the pose after the animation has played: keeps carried things level, puts the hands on them,
/// sets the feet on uneven ground and turns the head to what the chef looks at.
/// </summary>
[DefaultExecutionOrder(100)]
public class ChefIk : MonoBehaviour
{
    [Header("Carrying")]
    [SerializeField, Range(0f, 1f)] private float carryWeight;
    [Tooltip("How much further apart the hands go than in the clip, in metres")]
    [SerializeField] private float extraWidth;
    [Tooltip("How much further from the body the hands go than in the clip, in metres")]
    [SerializeField, Min(0f)] private float extraReach;
    [Tooltip("How much higher the item and the hands are than in the clip, in metres")]
    [SerializeField] private float extraHeight;
    [Tooltip("How far a shoulder may turn after the hand when the arm is too short, in degrees")]
    [SerializeField, Range(0f, 60f)] private float maxShoulderTurn = 35f;

    [Header("Feet")]
    [SerializeField, Range(0f, 1f)] private float footWeight = 1f;
    [SerializeField] private LayerMask groundMask = ~0;
    [SerializeField, Min(0f)] private float maxStep = 0.18f;

    [Header("Head")]
    [SerializeField] private Transform lookTarget;
    [SerializeField, Range(0f, 1f)] private float lookWeight = 1f;
    [SerializeField, Range(0f, 90f)] private float maxLookAngle = 55f;

    private class Limb
    {
        public Transform Upper;
        public Transform Lower;
        public Transform End;
    }

    private Transform hips;
    private Transform head;
    private Transform prop;
    private Quaternion propToBody;
    private Quaternion propAnimated;
    private Quaternion propWritten;
    private Vector3 propPlaceAnimated;
    private Vector3 propPlaceWritten;
    private Limb leftArm;
    private Limb rightArm;
    private Limb leftLeg;
    private Limb rightLeg;

    public float CarryWeight { get => carryWeight; set => carryWeight = Mathf.Clamp01(value); }
    public float ExtraWidth { get => extraWidth; set => extraWidth = value; }
    public float ExtraReach { get => extraReach; set => extraReach = Mathf.Max(0f, value); }
    public float ExtraHeight { get => extraHeight; set => extraHeight = value; }
    public float FootWeight { get => footWeight; set => footWeight = Mathf.Clamp01(value); }
    public Transform LookTarget { get => lookTarget; set => lookTarget = value; }

    /// <summary>The bone a carried plate hangs on.</summary>
    public Transform Prop => prop;

    /// <summary>Turns an item on the Prop bone so that it faces the way the chef does.</summary>
    public Quaternion PropToBody => propToBody;

    private void Awake() => FindBones();

    private void LateUpdate() => Apply();

    public void FindBones()
    {
        hips = Bone("Hips");
        head = Bone("Head");
        prop = Bone("Prop");
        Quaternion upright = Quaternion.FromToRotation(prop.up, transform.up) * prop.rotation;
        propToBody = Quaternion.Inverse(upright) * transform.rotation;
        propAnimated = propWritten = prop.localRotation;
        propPlaceAnimated = propPlaceWritten = prop.localPosition;
        leftArm = FindLimb("LeftUpperArm", "LeftLowerArm", "LeftHand");
        rightArm = FindLimb("RightUpperArm", "RightLowerArm", "RightHand");
        leftLeg = FindLimb("LeftUpperLeg", "LeftLowerLeg", "LeftFoot");
        rightLeg = FindLimb("RightUpperLeg", "RightLowerLeg", "RightFoot");
    }

    public void Apply()
    {
        if (footWeight > 0f)
            PlaceFeet();
        if (lookTarget != null && lookWeight > 0f)
            TurnHead();
        if (carryWeight > 0f)
            HoldLevel();
    }

    // The lower foot decides how far the body sinks, then each leg reaches its own ground again
    private void PlaceFeet()
    {
        float left = GroundOffset(leftLeg.End.position);
        float right = GroundOffset(rightLeg.End.position);
        if (Mathf.Approximately(left, 0f) && Mathf.Approximately(right, 0f))
            return;

        Vector3 leftFoot = leftLeg.End.position + Vector3.up * (left * footWeight);
        Vector3 rightFoot = rightLeg.End.position + Vector3.up * (right * footWeight);
        hips.position += Vector3.up * (Mathf.Min(left, right) * footWeight);
        Reach(leftLeg, leftFoot, leftLeg.End.rotation);
        Reach(rightLeg, rightFoot, rightLeg.End.rotation);
    }

    private float GroundOffset(Vector3 foot)
    {
        float floor = transform.position.y;
        Vector3 from = new Vector3(foot.x, floor + maxStep, foot.z);
        if (!Physics.Raycast(from, Vector3.down, out RaycastHit hit, maxStep * 2f, groundMask, QueryTriggerInteraction.Ignore))
            return 0f;
        return hit.point.y - floor;
    }

    private void TurnHead()
    {
        Vector3 toTarget = lookTarget.position - head.position;
        Vector3 forward = transform.forward;
        Vector3 wanted = Vector3.RotateTowards(forward, toTarget.normalized, maxLookAngle * Mathf.Deg2Rad, 0f);
        Quaternion turn = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(forward, wanted), lookWeight);
        head.rotation = turn * head.rotation;
    }

    // The hands keep the grip the animation gave them, so a new carry pose needs no change here
    private void HoldLevel()
    {
        // A clip that never turns this bone does not write it either: then our own turn of the last frame is still on it
        if (prop.localRotation == propWritten)
            prop.localRotation = propAnimated;
        propAnimated = prop.localRotation;
        if (prop.localPosition == propPlaceWritten)
            prop.localPosition = propPlaceAnimated;
        propPlaceAnimated = prop.localPosition;

        Matrix4x4 toProp = Matrix4x4.TRS(prop.position, prop.rotation, Vector3.one).inverse;
        Vector3 leftGrip = toProp.MultiplyPoint3x4(leftArm.End.position);
        Vector3 rightGrip = toProp.MultiplyPoint3x4(rightArm.End.position);
        Quaternion leftTurn = Quaternion.Inverse(prop.rotation) * leftArm.End.rotation;
        Quaternion rightTurn = Quaternion.Inverse(prop.rotation) * rightArm.End.rotation;

        Quaternion level = Quaternion.FromToRotation(prop.up, Vector3.up) * prop.rotation;
        prop.rotation = Quaternion.Slerp(prop.rotation, level, carryWeight);
        propWritten = prop.localRotation;
        prop.position += Vector3.up * (extraHeight * carryWeight);
        propPlaceWritten = prop.localPosition;

        Quaternion facing = prop.rotation * propToBody;
        Vector3 apart = facing * Vector3.right * (extraWidth * 0.5f * carryWeight);
        Vector3 away = facing * Vector3.forward * (extraReach * carryWeight);
        Vector3 leftTarget = prop.position + prop.rotation * leftGrip - apart + away;
        Vector3 rightTarget = prop.position + prop.rotation * rightGrip + apart + away;
        TurnShoulder(leftArm, leftTarget);
        TurnShoulder(rightArm, rightTarget);
        Reach(leftArm, leftTarget, prop.rotation * leftTurn);
        Reach(rightArm, rightTarget, prop.rotation * rightTurn);
    }

    // Turns the shoulder towards the target, only as far as the arm needs to get there with a slight bend left
    private void TurnShoulder(Limb arm, Vector3 target)
    {
        const float USED = 0.98f;
        const int STEPS = 6;

        Transform shoulder = arm.Upper.parent;
        float length = Vector3.Distance(arm.Upper.position, arm.Lower.position) + Vector3.Distance(arm.Lower.position, arm.End.position);
        Vector3 bone = arm.Upper.position - shoulder.position;
        Vector3 toTarget = target - shoulder.position;
        if ((toTarget - bone).magnitude <= length * USED)
            return;

        float enough = maxShoulderTurn;
        float tooLittle = 0f;
        for (int i = 0; i < STEPS; i++)
        {
            float angle = (enough + tooLittle) * 0.5f;
            Vector3 turned = Vector3.RotateTowards(bone, toTarget, angle * Mathf.Deg2Rad, 0f);
            if ((toTarget - turned).magnitude <= length * USED)
                enough = angle;
            else
                tooLittle = angle;
        }
        Vector3 end = Vector3.RotateTowards(bone, toTarget, enough * Mathf.Deg2Rad, 0f);
        shoulder.rotation = Quaternion.FromToRotation(bone, end) * shoulder.rotation;
    }

    // Two bones and a target: the triangle gives the bend, the joint stays on the side the animation bent it to
    private static void Reach(Limb limb, Vector3 target, Quaternion endRotation)
    {
        Vector3 root = limb.Upper.position;
        float upper = Vector3.Distance(root, limb.Lower.position);
        float lower = Vector3.Distance(limb.Lower.position, limb.End.position);
        Vector3 toTarget = target - root;
        float distance = Mathf.Clamp(toTarget.magnitude, Mathf.Abs(upper - lower) + 0.001f, upper + lower - 0.001f);
        Vector3 direction = toTarget.normalized;

        Vector3 side = Vector3.ProjectOnPlane(limb.Lower.position - root, direction).normalized;
        float along = (upper * upper - lower * lower + distance * distance) / (2f * distance);
        float outward = Mathf.Sqrt(Mathf.Max(0f, upper * upper - along * along));
        Vector3 joint = root + direction * along + side * outward;

        limb.Upper.rotation = Quaternion.FromToRotation(limb.Lower.position - root, joint - root) * limb.Upper.rotation;
        Vector3 end = root + direction * distance;
        limb.Lower.rotation = Quaternion.FromToRotation(limb.End.position - limb.Lower.position, end - limb.Lower.position) * limb.Lower.rotation;
        limb.End.rotation = endRotation;
    }

    private Limb FindLimb(string upper, string lower, string end) =>
        new Limb { Upper = Bone(upper), Lower = Bone(lower), End = Bone(end) };

    private Transform Bone(string boneName)
    {
        foreach (Transform child in GetComponentsInChildren<Transform>(true))
        {
            if (child.name == boneName)
                return child;
        }
        Debug.LogError($"[ChefIk] Bone {boneName} is missing.", this);
        return null;
    }
}

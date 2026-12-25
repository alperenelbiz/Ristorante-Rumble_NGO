using UnityEngine;

/// <summary>
/// Sits the chef on a chair that stands back from its table, slides both in, and gets him up again.
/// The clips move the body between the chair and a spot in front of it, so the object jumps by the same distance
/// in the frame a clip starts or ends, and nobody sees it.
/// </summary>
[RequireComponent(typeof(Animator))]
public class ChefSeat : MonoBehaviour
{
    [Tooltip("How far in front of the chair the clips start and end, in metres")]
    [SerializeField, Min(0f)] private float standDistance = 0.4f;
    [Tooltip("How far the chair moves to the table, in metres")]
    [SerializeField, Min(0f)] private float slideDistance = 0.42f;
    [SerializeField, Min(0.01f)] private float slideTime = 0.3f;

    private static readonly int SITTING = Animator.StringToHash("Sitting");
    private static readonly int SIT_DOWN = Animator.StringToHash("SitDown");
    private static readonly int STAND_UP = Animator.StringToHash("StandUp");

    private Animator animator;
    private Animator Body => animator != null ? animator : animator = GetComponent<Animator>();
    private Transform seat;
    private Vector3 seatHome;
    private float slide;
    private bool wantsUp;
    private bool wasStandingUp;

    /// <summary>True from the first frame of sitting down to the last frame of standing up.</summary>
    public bool IsSeated { get; private set; }

    private void LateUpdate() => Apply(Time.deltaTime);

    /// <summary>Where to walk before sitting down, looking the same way as the seat.</summary>
    public Vector3 StandPoint(Transform chair) => chair.position + chair.forward * standDistance;

    public void Sit(Transform chair)
    {
        seat = chair;
        seatHome = chair.position;
        slide = 0f;
        wantsUp = false;
        Body.SetBool(SITTING, true);
    }

    /// <summary>Slides back from the table first, then stands up.</summary>
    public void Stand() => wantsUp = true;

    /// <summary>Runs after the animator, so the object moves in the same frame the clip changes.</summary>
    public void Apply(float deltaTime)
    {
        if (seat == null)
            return;
        int state = Body.GetCurrentAnimatorStateInfo(0).shortNameHash;

        if (!IsSeated && state == SIT_DOWN)
        {
            IsSeated = true;
            transform.SetPositionAndRotation(seat.position, seat.rotation);
        }
        if (!IsSeated)
            return;

        if (wasStandingUp && state != STAND_UP)
        {
            IsSeated = false;
            transform.position = StandPoint(seat);
            seat = null;
            wasStandingUp = false;
            return;
        }
        wasStandingUp = state == STAND_UP;

        bool settled = state != SIT_DOWN && state != STAND_UP;
        if (settled)
        {
            slide = Mathf.MoveTowards(slide, wantsUp ? 0f : 1f, deltaTime / slideTime);
            seat.position = seatHome + seat.forward * (slideDistance * Mathf.SmoothStep(0f, 1f, slide));
            transform.position = seat.position;
        }
        if (wantsUp && slide <= 0f)
            Body.SetBool(SITTING, false);
    }
}

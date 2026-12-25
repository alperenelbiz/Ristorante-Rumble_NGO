using System;
using UnityEngine;

/// <summary>
/// Draws the pistol from the holster, puts it back and changes the magazine. The clips move the hands;
/// this moves the pistol and the magazine between the holster, the hands and the belt at the right moment.
/// </summary>
[RequireComponent(typeof(ChefHands))]
public class ChefPistol : MonoBehaviour
{
    [SerializeField] private Transform pistol;
    [Tooltip("Child of the hips. The pistol hangs here while it is not in the hand")]
    [SerializeField] private Transform holster;
    [Tooltip("Child of the pistol")]
    [SerializeField] private Transform magazine;
    [Tooltip("Child of the pistol, moves back along its x axis. May stay empty")]
    [SerializeField] private Transform slide;
    [Tooltip("Half of the thickness of the handle, in metres")]
    [SerializeField, Min(0f)] private float handleRadius = 0.018f;
    [SerializeField, Min(0f)] private float slideTravel = 0.045f;
    [Tooltip("How long the pistol or the magazine takes to settle in its new place")]
    [SerializeField, Min(0.01f)] private float settleTime = 0.06f;

    private enum Step
    {
        None,
        Draw,
        Holster,
        Reload,
    }

    // Moments in the clips, which run at 60 frames a second
    private const float DRAW_LENGTH = 30f / 60f;
    private const float DRAW_GRAB = 10f / 60f;
    private const float RELOAD_LENGTH = 84f / 60f;
    private const float MAGAZINE_OUT = 10f / 60f;
    private const float MAGAZINE_FROM_BELT = 26f / 60f;
    private const float MAGAZINE_IN = 47f / 60f;
    private const float SLIDE_PULL = 62f / 60f;
    private const float SLIDE_BACK = 68f / 60f;
    private const float SLIDE_FREE = 70f / 60f;

    private static readonly int AIMING = Animator.StringToHash("Aiming");
    private static readonly int DRAW = Animator.StringToHash("Draw");
    private static readonly int HOLSTER = Animator.StringToHash("Holster");
    private static readonly int RELOAD = Animator.StringToHash("Reload");

    private Animator animator;
    private ChefHands hands;
    private Transform leftGrip;
    private Step step;
    private float time;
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

    /// <summary>The pistol is in the hand and up. Shooting is possible from here on.</summary>
    public event Action OnDrawn;

    public event Action OnHolstered;

    /// <summary>The empty magazine leaves the pistol here. Spawn one that falls, if it should be seen.</summary>
    public event Action<Vector3, Quaternion> OnMagazineOut;

    /// <summary>The new magazine is in and the slide is back. A reload that was cancelled does not call this.</summary>
    public event Action OnReloaded;

    public bool IsBusy => step != Step.None;
    public bool IsDrawn => inHand && step != Step.Draw && step != Step.Holster;

    private void Awake() => Find();

    private void Update() => Tick(Time.deltaTime);

    public void Setup(Transform newPistol, Transform newHolster, Transform newMagazine, Transform newSlide)
    {
        pistol = newPistol;
        holster = newHolster;
        magazine = newMagazine;
        slide = newSlide;
        Find();
    }

    public bool Draw()
    {
        if (IsBusy || inHand)
            return false;
        animator.SetBool(AIMING, true);
        Begin(Step.Draw, DRAW);
        return true;
    }

    public bool Holster()
    {
        if (IsBusy || !inHand)
            return false;
        animator.SetBool(AIMING, false);
        Begin(Step.Holster, HOLSTER);
        return true;
    }

    public bool Reload()
    {
        if (IsBusy || !inHand)
            return false;
        Begin(Step.Reload, RELOAD);
        return true;
    }

    /// <summary>Stops at once and leaves the pistol in the holster with its magazine in, for example when he is knocked out.</summary>
    public void Cancel()
    {
        settling = null;
        step = Step.None;
        animator.SetBool(AIMING, false);
        animator.ResetTrigger(DRAW);
        animator.ResetTrigger(HOLSTER);
        animator.ResetTrigger(RELOAD);
        PutMagazineIn();
        MoveSlide(0f);
        if (inHand)
            hands.Release();
        inHand = false;
        Hang();
    }

    public void Tick(float deltaTime)
    {
        Settle(deltaTime);
        if (!IsBusy)
            return;

        float before = time;
        time += deltaTime;
        bool Passed(float moment) => before < moment && time >= moment;

        switch (step)
        {
            case Step.Draw:
                if (Passed(DRAW_GRAB))
                    TakeInHand();
                if (time >= DRAW_LENGTH)
                    Finish(OnDrawn);
                break;
            case Step.Holster:
                if (Passed(DRAW_LENGTH - DRAW_GRAB))
                    LetGo();
                if (time >= DRAW_LENGTH)
                    Finish(OnHolstered);
                break;
            case Step.Reload:
                if (Passed(MAGAZINE_OUT))
                {
                    OnMagazineOut?.Invoke(magazine.position, magazine.rotation);
                    magazine.gameObject.SetActive(false);
                }
                if (Passed(MAGAZINE_FROM_BELT))
                    TakeMagazine();
                if (Passed(MAGAZINE_IN - settleTime))
                    StartSettling(magazine, pistol, magazineHome, magazineTurn);
                MoveSlide(time < SLIDE_BACK
                    ? Mathf.InverseLerp(SLIDE_PULL, SLIDE_BACK, time)
                    : Mathf.InverseLerp(SLIDE_FREE, SLIDE_BACK, time));
                if (time >= RELOAD_LENGTH)
                    Finish(OnReloaded);
                break;
        }
    }

    private void Find()
    {
        animator = GetComponent<Animator>();
        hands = GetComponent<ChefHands>();
        foreach (Transform child in GetComponentsInChildren<Transform>(true))
        {
            if (child.name == "LeftGrip")
                leftGrip = child;
        }
        if (pistol == null)
            return;
        magazineHome = magazine.localPosition;
        magazineTurn = magazine.localRotation;
        if (slide != null)
            slideHome = slide.localPosition;
        Hang();
    }

    private void Begin(Step next, int trigger)
    {
        step = next;
        time = 0f;
        animator.SetTrigger(trigger);
    }

    private void Finish(Action done)
    {
        step = Step.None;
        done?.Invoke();
    }

    private void Hang()
    {
        pistol.SetParent(holster, false);
        pistol.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
    }

    private void TakeInHand()
    {
        pistol.GetPositionAndRotation(out Vector3 place, out Quaternion turn);
        hands.Hold(pistol, handleRadius);
        inHand = true;
        Vector3 to = pistol.localPosition;
        Quaternion toTurn = pistol.localRotation;
        pistol.SetPositionAndRotation(place, turn);
        StartSettling(pistol, pistol.parent, to, toTurn);
    }

    private void LetGo()
    {
        hands.Release();
        inHand = false;
        StartSettling(pistol, holster, Vector3.zero, Quaternion.identity);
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
        magazine.SetParent(pistol, false);
        magazine.SetLocalPositionAndRotation(magazineHome, magazineTurn);
        magazine.gameObject.SetActive(true);
    }

    private void MoveSlide(float back)
    {
        if (slide != null)
            slide.localPosition = slideHome + Vector3.left * (slideTravel * back);
    }

    // Changes the parent without a jump: the item keeps its place in the world and glides to the new one
    private void StartSettling(Transform item, Transform parent, Vector3 to, Quaternion toTurn)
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
        if (settling == null)
            return;
        settled = Mathf.MoveTowards(settled, 1f, deltaTime / settleTime);
        float t = Mathf.SmoothStep(0f, 1f, settled);
        settling.SetLocalPositionAndRotation(Vector3.Lerp(settleFrom, settleTo, t), Quaternion.Slerp(settleFromTurn, settleToTurn, t));
        if (settled >= 1f)
            settling = null;
    }
}

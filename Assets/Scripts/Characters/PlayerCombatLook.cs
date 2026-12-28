using Unity.Netcode;
using UnityEngine;

namespace RistoranteRumble
{
    /// <summary>Shows aiming, shots, reloads, hits and death on every computer, from what the network already sends.</summary>
    public class PlayerCombatLook : NetworkBehaviour
    {
        [SerializeField] private PlayerHealth health;
        [SerializeField] private PlayerCombat combat;
        [SerializeField] private Animator animator;
        [SerializeField] private CharacterPistol pistol;

        [Header("Shot")]
        [Tooltip("The line a bullet draws. Uses world space.")]
        [SerializeField] private LineRenderer tracer;
        [SerializeField, Min(0.01f)] private float tracerTime = 0.09f;
        [Tooltip("The star where a bullet lands")]
        [SerializeField] private Transform impact;
        [SerializeField, Min(0.01f)] private float impactTime = 0.12f;
        [SerializeField, Min(0f)] private float impactSize = 1.5f;
        [Tooltip("The star is this much bigger on a rival")]
        [SerializeField, Min(1f)] private float playerImpactScale = 1.8f;

        [Header("Back from the dead")]
        [Tooltip("A player nobody can hurt yet blinks this many times a second")]
        [SerializeField, Min(0.1f)] private float blinksPerSecond = 4f;

        // The mesh is the long star of the muzzle, a landing bullet splashes flat
        private const float IMPACT_DEPTH = 0.3f;

        private static readonly int DEAD = Animator.StringToHash("Dead");
        private static readonly int HIT = Animator.StringToHash("Hit");

        private Renderer[] body;
        private bool isHidden;
        private bool isArmed;
        private bool wasReloading;
        private float tracerWidth;
        private float shotAge = float.MaxValue;
        private float shotSize;
        private Vector3 shotEnd;

        private void Awake()
        {
            body = animator.GetComponentsInChildren<Renderer>(true);
            tracerWidth = tracer.widthMultiplier;
            HideShot();
        }

        public override void OnNetworkSpawn()
        {
            combat.OnShot += OnShot;
            health.OnHurt += OnHurt;
        }

        public override void OnNetworkDespawn()
        {
            combat.OnShot -= OnShot;
            health.OnHurt -= OnHurt;
        }

        private static bool IsNight => GameManager.Instance != null && GameManager.Instance.CurrentState.Value == GameState.NightPhase;

        // Asks every frame instead of listening: a computer that joins late sees the same
        private void Update()
        {
            if (!IsSpawned) return;

            animator.SetBool(DEAD, health.IsDead);

            bool armed = IsNight && !health.IsDead;
            if (armed != isArmed)
            {
                isArmed = armed;
                if (armed) pistol.Draw();
                else if (health.IsDead) pistol.PutAwayAtOnce();
                else pistol.PutAway();
            }

            bool reloading = armed && combat.IsReloading;
            if (reloading && !wasReloading)
                pistol.Reload(combat.ReloadTime);
            wasReloading = reloading;

            pistol.Aim(combat.AimPitch);

            SetHidden(health.IsProtected && Mathf.Repeat(Time.time * blinksPerSecond, 1f) > 0.5f);
        }

        private void SetHidden(bool hidden)
        {
            if (hidden == isHidden) return;

            isHidden = hidden;
            foreach (var part in body)
                part.forceRenderingOff = hidden;
        }

        // After the clips: the muzzle is where this frame shows it
        private void LateUpdate()
        {
            if (shotAge >= Mathf.Max(tracerTime, impactTime)) return;

            float t = shotAge / tracerTime;
            tracer.enabled = t < 1f;
            tracer.SetPosition(0, Vector3.Lerp(pistol.Muzzle, shotEnd, t));
            tracer.SetPosition(1, shotEnd);
            tracer.widthMultiplier = tracerWidth * (1f - 0.7f * t);

            float s = shotAge / impactTime;
            impact.gameObject.SetActive(s < 1f);
            impact.position = shotEnd;
            impact.localScale = new Vector3(IMPACT_DEPTH, 1f, 1f) * (shotSize * Mathf.Sin(Mathf.PI * Mathf.Lerp(0.3f, 1f, s)));

            shotAge += Time.deltaTime;
            if (shotAge >= Mathf.Max(tracerTime, impactTime))
                HideShot();
        }

        private void HideShot()
        {
            shotAge = float.MaxValue;
            tracer.enabled = false;
            impact.gameObject.SetActive(false);
        }

        private void OnShot(Vector3 from, Vector3 to, bool hitPlayer)
        {
            pistol.Shoot();
            shotAge = 0f;
            shotEnd = to;
            shotSize = impactSize * (hitPlayer ? playerImpactScale : 1f);
            // The star opens towards the shooter
            if (from != to)
                impact.rotation = Quaternion.FromToRotation(Vector3.right, from - to);
        }

        private void OnHurt()
        {
            if (isArmed)
                animator.SetTrigger(HIT);
        }
    }
}

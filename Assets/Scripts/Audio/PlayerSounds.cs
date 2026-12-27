using UnityEngine;

namespace RistoranteRumble
{
    /// <summary>What one player does, heard on every computer. The public methods are for the night fight.</summary>
    [RequireComponent(typeof(PlayerInteraction), typeof(PlayerHeist), typeof(PlayerCombat))]
    public class PlayerSounds : MonoBehaviour
    {
        // Faster than any player: a spawn or a correction by the network, not running
        private const float TELEPORT_SPEED = 25f;
        private const float FALLING_SPEED = 1.5f;

        private PlayerInteraction interaction;
        private PlayerHeist heist;
        private PlayerHealth health;
        private PlayerCombat combat;

        private bool isListening;
        private CarriedItemData knownItem;
        private int knownMoney;
        private Vector3 lastPosition;
        private float walked;
        private bool putPending;
        private bool isReloading;

        private void Awake()
        {
            interaction = GetComponent<PlayerInteraction>();
            heist = GetComponent<PlayerHeist>();
            health = GetComponent<PlayerHealth>();
            combat = GetComponent<PlayerCombat>();
        }

        private void Update()
        {
            if (!interaction.IsSpawned || AudioManager.Instance == null) return;

            if (!isListening)
            {
                // Someone who joins late must not hear what this player took before
                isListening = true;
                knownItem = interaction.CarriedItem.Value;
                knownMoney = heist.CarriedMoney.Value;
                lastPosition = transform.position;
                health.Health.OnValueChanged += OnHealthChanged;
                combat.OnShot += OnShot;
                combat.OnHitConfirmed += OnHitConfirmed;
            }

            SetReloading(combat.IsReloading);
            ListenToHands();
            ListenToSteps();
        }

        private void ListenToHands()
        {
            // One frame late: the end of the day empties the hands just before the state changes
            if (putPending && GameManager.Instance != null && GameManager.Instance.CurrentState.Value == GameState.DayPhase)
                Play(SoundId.Put);
            putPending = false;

            var item = interaction.CarriedItem.Value;
            if (!item.Equals(knownItem))
            {
                if (item.IsEmpty) putPending = true;
                else Play(SoundId.Take);
                knownItem = item;
            }

            int money = heist.CarriedMoney.Value;
            if (money > knownMoney) Play(SoundId.MoneyGrab);
            knownMoney = money;
        }

        private void ListenToSteps()
        {
            if (Time.deltaTime <= 0f) return;

            Vector3 step = transform.position - lastPosition;
            lastPosition = transform.position;
            bool inTheAir = Mathf.Abs(step.y) > FALLING_SPEED * Time.deltaTime;
            step.y = 0f;
            if (inTheAir || step.magnitude > TELEPORT_SPEED * Time.deltaTime) return;

            var library = AudioManager.Instance.Library;
            walked += step.magnitude;
            if (walked < library.stepLength) return;

            walked = 0f;
            AudioManager.Instance.Play(SoundId.Footstep, transform.position, interaction.IsOwner ? library.ownStepVolume : 1f);
        }

        // --- For PlayerCombat and PlayerHealth ---

        public void OnShot(Vector3 from, Vector3 to, bool hitPlayer)
        {
            if (AudioManager.Instance != null) AudioManager.Instance.Play(SoundId.Shot, from);
        }

        public void OnHitConfirmed()
        {
            if (AudioManager.Instance != null) AudioManager.Instance.Play(SoundId.HitConfirmed);
        }

        public void OnHealthChanged(int before, int now)
        {
            if (now <= 0 && before > 0) Play(SoundId.Death);
            else if (now > 0 && before <= 0) Play(SoundId.Respawn);
            // By day only the health boost ends
            else if (now < before && GameManager.Instance != null && GameManager.Instance.CurrentState.Value == GameState.NightPhase) Play(SoundId.Hit);
        }

        /// <summary>May be called every frame.</summary>
        public void SetReloading(bool reloading)
        {
            if (reloading && !isReloading) Play(SoundId.Reload);
            isReloading = reloading;
        }

        private void Play(SoundId id)
        {
            if (AudioManager.Instance != null) AudioManager.Instance.Play(id, transform.position);
        }
    }
}

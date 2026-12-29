using UnityEngine;

namespace RistoranteRumble
{
    /// <summary>A customer is served or leaves angry, heard on every computer.</summary>
    [RequireComponent(typeof(CustomerAgent))]
    public class CustomerSounds : MonoBehaviour
    {
        // At the end of the day everybody stands up just before the state changes; that is not anger
        private const float ANGER_DELAY = 0.15f;

        private CustomerAgent customer;
        private CustomerState known;
        private float angryAt = float.PositiveInfinity;

        private void Awake()
        {
            customer = GetComponent<CustomerAgent>();
        }

        private void Update()
        {
            if (!customer.IsSpawned || AudioManager.Instance == null) return;

            var state = customer.State;
            if (known == CustomerState.Seated && state == CustomerState.Eating)
                AudioManager.Instance.Play(SoundId.Served, transform.position);
            if (known == CustomerState.Seated && state == CustomerState.Leaving)
                angryAt = Time.time + ANGER_DELAY;
            known = state;

            if (Time.time < angryAt) return;
            angryAt = float.PositiveInfinity;
            if (GameManager.Instance != null && GameManager.Instance.CurrentState.Value == GameState.DayPhase)
                AudioManager.Instance.Play(SoundId.CustomerAngry, transform.position);
        }
    }
}

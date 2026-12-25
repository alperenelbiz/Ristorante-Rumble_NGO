using Unity.Netcode;
using UnityEngine;

namespace RistoranteRumble
{
    /// <summary>Dresses a player in the team's colour and shows what they carry, on every computer.</summary>
    public class PlayerLook : NetworkBehaviour
    {
        [SerializeField] private CharacterBody body;
        [SerializeField] private CharacterHands hands;
        [SerializeField] private PlayerInteraction interaction;
        [Tooltip("In the order of the team numbers")]
        [SerializeField] private Material[] teamOutfits;

        [Header("In the air")]
        [SerializeField] private LayerMask groundLayer;
        [SerializeField, Min(0f)] private float groundDistance = 0.25f;

        private const float RAY_START = 0.1f;

        private int shownTeam = -1;

        private static bool IsDay => GameManager.Instance != null && GameManager.Instance.CurrentState.Value == GameState.DayPhase;

        public override void OnNetworkSpawn()
        {
            interaction.CarriedItem.OnValueChanged += OnCarriedItemChanged;
            if (interaction.IsCarrying)
                hands.Take(ModelOf(interaction.CarriedItem.Value));
        }

        public override void OnNetworkDespawn()
        {
            interaction.CarriedItem.OnValueChanged -= OnCarriedItemChanged;
            hands.Clear();
        }

        private void Update()
        {
            if (!IsSpawned) return;

            // Teams reach a computer that joins late before or after its players, so ask until there is an answer
            int team = TeamManager.Instance != null ? TeamManager.Instance.GetPlayerTeam(OwnerClientId) : -1;
            if (team != shownTeam && team >= 0 && team < teamOutfits.Length)
            {
                shownTeam = team;
                body.SetOutfit(teamOutfits[team]);
            }

            // The end of the day empties the hands just before the state changes, which looks like putting down
            if (!IsDay && hands.IsHolding && !interaction.IsCarrying)
                hands.Clear();

            body.SetGrounded(Physics.Raycast(transform.position + Vector3.up * RAY_START, Vector3.down,
                RAY_START + groundDistance, groundLayer));
        }

        private void OnCarriedItemChanged(CarriedItemData before, CarriedItemData now)
        {
            if (!now.IsEmpty)
                hands.Take(ModelOf(now));
            else if (IsDay)
                hands.Put();
            else
                hands.Clear();
        }

        private static GameObject ModelOf(CarriedItemData item)
        {
            if (RecipeDatabase.Instance == null) return null;

            if (item.ItemType == CarriedItemType.Dish)
            {
                var recipe = RecipeDatabase.Instance.GetRecipe(item.ItemIndex);
                return recipe != null ? recipe.model : null;
            }
            var ingredient = RecipeDatabase.Instance.GetIngredient(item.ItemIndex);
            return ingredient != null ? ingredient.model : null;
        }
    }
}

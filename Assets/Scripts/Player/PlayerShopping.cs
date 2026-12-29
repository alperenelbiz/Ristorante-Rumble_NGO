using Unity.Netcode;
using UnityEngine;

namespace RistoranteRumble
{
    /// <summary>Sends what a player buys to the server, shows the answer to that player and puts the team's fast shoes on.</summary>
    [RequireComponent(typeof(PlayerInteraction), typeof(PlayerMovement))]
    public class PlayerShopping : NetworkBehaviour
    {
        private PlayerInteraction interaction;
        private PlayerMovement movement;

        private void Awake()
        {
            interaction = GetComponent<PlayerInteraction>();
            movement = GetComponent<PlayerMovement>();
        }

        // Every frame: the phase, the boost and the team reach a client in no fixed order
        private void Update()
        {
            if (!IsOwner || ShopManager.Instance == null || TeamManager.Instance == null) return;

            int team = TeamManager.Instance.GetPlayerTeam(OwnerClientId);
            movement.SetSpeedMultiplier(this, ShopManager.Instance.GetSpeedMultiplier(team));
        }

        public void RequestBuy(int item) => BuyRpc(item);

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void BuyRpc(int item)
        {
            if (TeamManager.Instance == null || ShopManager.Instance == null) return;

            int team = TeamManager.Instance.GetPlayerTeam(OwnerClientId);
            if (team < 0) return;

            AnswerRpc(IsAtOwnShop(team) ? ShopManager.Instance.TryBuy(team, item) : ShopResult.TooFar, item);
        }

        private bool IsAtOwnShop(int team)
        {
            var restaurant = RestaurantRegistry.GetByTeamId(team);
            var shop = restaurant != null ? restaurant.GetComponentInChildren<ShopPoint>() : null;
            return shop != null && interaction.IsInReach(shop.transform.position);
        }

        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        private void AnswerRpc(ShopResult result, int item)
        {
            if (NoticeUI.Instance != null)
                NoticeUI.Instance.Show(Describe(result, item));
        }

        private static string Describe(ShopResult result, int item) => result switch
        {
            ShopResult.Bought => $"Bought {ShopManager.Instance.GetName(item)}",
            ShopResult.NotEnoughMoney => $"Not enough money for {ShopManager.Instance.GetName(item)} (${ShopManager.Instance.GetPrice(item)})",
            ShopResult.AlreadyBought => $"Your team already has {ShopManager.Instance.GetName(item)} for tonight",
            ShopResult.TooFar => "Too far from the shop",
            ShopResult.Closed => "The shop is only open by day",
            _ => "The shop does not sell that"
        };
    }
}

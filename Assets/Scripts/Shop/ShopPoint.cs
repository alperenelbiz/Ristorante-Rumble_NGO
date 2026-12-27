using UnityEngine;

namespace RistoranteRumble
{
    /// <summary>Where a team shops. Belongs to the restaurant it is placed in.</summary>
    public class ShopPoint : MonoBehaviour
    {
        public int TeamId => restaurant != null ? restaurant.TeamId : -1;

        private Restaurant restaurant;

        private void Awake()
        {
            restaurant = GetComponentInParent<Restaurant>();
        }
    }
}

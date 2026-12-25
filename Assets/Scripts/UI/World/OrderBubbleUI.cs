using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

namespace RistoranteRumble
{
    /// <summary>Shows above a customer what it ordered and how long it still waits.</summary>
    public class OrderBubbleUI : MonoBehaviour
    {
        [SerializeField] private NetworkObject customer;
        [SerializeField] private DayPhaseSettingsSO settings;
        [SerializeField] private GameObject panel;
        [SerializeField] private TMP_Text dishText;
        [SerializeField] private Image patienceFill;

        private Camera cachedCamera;
        private int shownSeconds = -1;

        private void Awake()
        {
            panel.SetActive(false);
        }

        private void LateUpdate()
        {
            bool hasOrder = TryGetOrder(out var order);
            if (panel.activeSelf != hasOrder)
                panel.SetActive(hasOrder);
            if (!hasOrder) return;

            float left = order.SecondsLeft(customer.NetworkManager.ServerTime.Time);
            patienceFill.fillAmount = left / settings.customerPatience;

            int seconds = Mathf.CeilToInt(left);
            if (seconds != shownSeconds)
            {
                shownSeconds = seconds;
                dishText.text = OrderText.Describe(order, seconds, settings, "\n");
            }

            // Billboard — face camera
            if (cachedCamera == null) cachedCamera = Camera.main;
            if (cachedCamera != null) transform.rotation = cachedCamera.transform.rotation;
        }

        private bool TryGetOrder(out OrderData order)
        {
            order = default;
            if (!customer.IsSpawned) return false;

            foreach (var restaurant in RestaurantRegistry.All)
                if (restaurant.TryGetOrder(customer.NetworkObjectId, out order)) return true;
            return false;
        }
    }
}

using Unity.Netcode;
using UnityEngine;
using TMPro;
using UnityEngine.UI;

namespace RistoranteRumble
{
    public class DayPhaseHUD : MonoBehaviour
    {
        [Header("Panel")]
        [SerializeField] private GameObject hudPanel;

        [Header("Money")]
        [SerializeField] private TMP_Text moneyText;

        [Header("Carried Item")]
        [SerializeField] private GameObject carriedItemPanel;
        [SerializeField] private Image carriedItemIcon;
        [SerializeField] private TMP_Text carriedItemName;

        [Header("Phase Timer")]
        [SerializeField] private TMP_Text timerText;

        private PlayerInteraction localPlayer;
        private int shownTeam = -1;
        private int shownSeconds = -1;

        // Hidden until GameManager reports the day phase
        private void Awake()
        {
            if (hudPanel != null) hudPanel.SetActive(false);
        }

        private void OnEnable()
        {
            GameEvents.OnMoneyChanged += OnMoneyChanged;
            GameEvents.OnPhaseTimerUpdated += OnTimerUpdated;
            GameEvents.OnGameStateChanged += OnGameStateChanged;
        }

        private void OnDisable()
        {
            GameEvents.OnMoneyChanged -= OnMoneyChanged;
            GameEvents.OnPhaseTimerUpdated -= OnTimerUpdated;
            GameEvents.OnGameStateChanged -= OnGameStateChanged;
        }

        private void Update()
        {
            // Find local player if not cached
            if (localPlayer == null)
            {
                var nm = NetworkManager.Singleton;
                if (nm != null && nm.LocalClient != null && nm.LocalClient.PlayerObject != null)
                    localPlayer = nm.LocalClient.PlayerObject.GetComponent<PlayerInteraction>();
            }

            UpdateTeam();
            UpdateCarriedItem();
        }

        // The team is assigned after the first money event, so show the balance once it is known
        private void UpdateTeam()
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsListening) return;
            if (TeamManager.Instance == null || EconomyManager.Instance == null || !EconomyManager.Instance.IsSpawned) return;

            int team = TeamManager.Instance.GetPlayerTeam(nm.LocalClientId);
            if (team == -1 || team == shownTeam) return;

            shownTeam = team;
            ShowMoney(EconomyManager.Instance.GetMoney(team));
        }

        private void UpdateCarriedItem()
        {
            if (localPlayer == null)
            {
                if (carriedItemPanel.activeSelf) carriedItemPanel.SetActive(false);
                return;
            }

            var carried = localPlayer.CarriedItem.Value;
            bool carrying = !carried.IsEmpty;

            if (carriedItemPanel.activeSelf != carrying)
                carriedItemPanel.SetActive(carrying);

            if (!carrying) return;

            var db = RecipeDatabase.Instance;
            if (carried.ItemType == CarriedItemType.Ingredient)
            {
                var ingredient = db.GetIngredient(carried.ItemIndex);
                if (ingredient != null)
                {
                    carriedItemIcon.sprite = ingredient.icon;
                    carriedItemName.text = ingredient.ingredientName;
                }
            }
            else if (carried.ItemType == CarriedItemType.Dish)
            {
                var recipe = db.GetRecipe(carried.ItemIndex);
                if (recipe != null)
                {
                    carriedItemIcon.sprite = recipe.icon;
                    carriedItemName.text = recipe.recipeName;
                }
            }
        }

        private void OnMoneyChanged(int teamId, int newAmount)
        {
            if (teamId == shownTeam)
                ShowMoney(newAmount);
        }

        private void ShowMoney(int amount)
        {
            if (moneyText != null)
                moneyText.text = $"${amount}";
        }

        private void OnTimerUpdated(float time)
        {
            if (timerText == null) return;
            int seconds = Mathf.CeilToInt(Mathf.Max(0f, time));
            if (seconds == shownSeconds) return;

            shownSeconds = seconds;
            timerText.text = $"{seconds / 60}:{seconds % 60:D2}";
        }

        // C4 — toggle child panel instead of gameObject so events stay subscribed
        private void OnGameStateChanged(GameState prev, GameState cur)
        {
            bool show = cur == GameState.DayPhase;
            if (hudPanel != null)
                hudPanel.SetActive(show);
        }
    }
}

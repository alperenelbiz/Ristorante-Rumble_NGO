using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace RistoranteRumble
{
    /// <summary>The shop panel of the local player. Every item has a button and a number key.</summary>
    public class ShopUI : MonoBehaviour
    {
        public static ShopUI Instance { get; private set; }

        [SerializeField] private GameObject panel;
        [SerializeField] private Transform buttonContainer;
        [SerializeField] private GameObject itemButtonPrefab;

        private readonly List<Button> buttons = new();
        private ShopPoint currentShop;
        private PlayerInteraction player;
        private InputAction cancelAction;

        public bool IsOpen => panel.activeSelf;

        private void Awake()
        {
            // W1 — singleton guard
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            panel.SetActive(false);
            cancelAction = InputSystem.actions.FindAction("Cancel");
        }

        private void OnEnable()
        {
            GameEvents.OnGameStateChanged += OnGameStateChanged;
            GameEvents.OnStockChanged += OnStockChanged;
        }

        private void OnDisable()
        {
            GameEvents.OnGameStateChanged -= OnGameStateChanged;
            GameEvents.OnStockChanged -= OnStockChanged;
        }

        private void OnGameStateChanged(GameState prev, GameState cur)
        {
            if (cur != GameState.DayPhase)
                Close();
        }

        private void OnStockChanged(int team, int ingredient, int amount)
        {
            if (IsOpen) Refresh();
        }

        public void Toggle(ShopPoint shop, PlayerInteraction customer)
        {
            if (IsOpen)
            {
                Close();
                return;
            }
            if (ShopManager.Instance == null || StockManager.Instance == null) return;
            if (RecipeSelectUI.Instance != null) RecipeSelectUI.Instance.Close();

            currentShop = shop;
            player = customer;
            if (buttons.Count == 0)
                CreateButtons();

            ShopManager.Instance.OnBoostsChanged += Refresh;
            panel.SetActive(true);
            Refresh();
        }

        public void Close()
        {
            if (ShopManager.Instance != null) ShopManager.Instance.OnBoostsChanged -= Refresh;
            panel.SetActive(false);
            currentShop = null;
        }

        private void CreateButtons()
        {
            for (int i = 0; i < ShopManager.Instance.ItemCount; i++)
            {
                int item = i;
                var button = Instantiate(itemButtonPrefab, buttonContainer).GetComponent<Button>();
                // The panel stays open: a selected button would buy again on Space or Enter
                button.navigation = new Navigation { mode = Navigation.Mode.None };
                button.onClick.AddListener(() => Buy(item));
                buttons.Add(button);
            }
        }

        private void Refresh()
        {
            int team = currentShop.TeamId;
            for (int i = 0; i < buttons.Count; i++)
            {
                bool isBoost = ShopManager.IsBoost(i, out var boost);
                bool isBought = isBoost && ShopManager.Instance.IsBought(team, boost);
                string state = isBought ? "ready for tonight"
                    : isBoost ? "whole team, one night"
                    : $"have {StockManager.Instance.GetStock(team, i)}";

                buttons[i].interactable = !isBought;
                buttons[i].GetComponentInChildren<TMP_Text>().text =
                    $"[{i + 1}] {ShopManager.Instance.GetName(i)} - ${ShopManager.Instance.GetPrice(i)}  ({state})";
            }
        }

        private void Buy(int item)
        {
            if (player != null && player.TryGetComponent(out PlayerShopping shopping))
                shopping.RequestBuy(item);
        }

        private void Update()
        {
            if (!IsOpen) return;

            // Close on Escape, or when the player is gone or left the shop
            bool cancelled = cancelAction != null && cancelAction.WasPressedThisFrame();
            if (cancelled || currentShop == null || player == null || !player.IsInReach(currentShop.transform.position))
            {
                Close();
                return;
            }

            if (Keyboard.current == null) return;
            for (int i = 0; i < buttons.Count && i < 9; i++)
                if (buttons[i].interactable && Keyboard.current[Key.Digit1 + i].wasPressedThisFrame) Buy(i);
        }
    }
}

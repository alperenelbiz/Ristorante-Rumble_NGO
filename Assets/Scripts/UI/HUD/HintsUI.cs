using TMPro;
using Unity.Netcode;
using UnityEngine;

namespace RistoranteRumble
{
    /// <summary>
    /// First game hints: one short line at the place it is about. A hint is gone for good once this player,
    /// not a team mate, has done what it says. The settings screen can bring them back.
    /// </summary>
    public class HintsUI : MonoBehaviour
    {
        [SerializeField] private HintSettingsSO settings;
        [SerializeField] private RectTransform panel;
        [SerializeField] private TMP_Text text;

        // Two values that changed together on the server can reach a client a moment apart
        private const float TOGETHER = 0.25f;

        private PlayerInteraction player;
        private PlayerHeist heist;
        private PlayerHealth health;
        private Restaurant own;
        private Restaurant rival;

        private CookingStation chosenStation;
        private bool hadDish;
        private bool hadLoot;
        private int knownMoney;
        private float earnedAt = float.NegativeInfinity;
        private float dishGoneAt = float.NegativeInfinity;
        private float lootGoneAt = float.NegativeInfinity;

        /// <summary>The hint on the screen, or null.</summary>
        public HintId? Shown { get; private set; }

        private void Start()
        {
            panel.gameObject.SetActive(false);
            if (RecipeSelectUI.Instance != null)
                RecipeSelectUI.Instance.OnRecipeChosen += OnRecipeChosen;
        }

        private void OnDestroy()
        {
            if (RecipeSelectUI.Instance != null)
                RecipeSelectUI.Instance.OnRecipeChosen -= OnRecipeChosen;
        }

        private void OnRecipeChosen(CookingStation station) => chosenStation = station;

        // Late, so the camera already stands where this frame shows it
        private void LateUpdate()
        {
            Shown = null;
            Vector3 target = default;
            if (FindPlayer())
            {
                MarkDone();
                if (!health.IsDead && !PauseMenuUI.IsOpen && (RecipeSelectUI.Instance == null || !RecipeSelectUI.Instance.IsOpen))
                    Shown = FindHint(out target);
            }

            // At a vault the night HUD says what to press
            bool atVault = Shown is HintId.Steal or HintId.BringHome && player.IsInReach(target);
            bool covered = BannerView.IsShowing || (ShopUI.Instance != null && ShopUI.Instance.IsOpen);
            bool show = Shown.HasValue && !atVault && !covered && Camera.main != null;
            if (panel.gameObject.activeSelf != show) panel.gameObject.SetActive(show);
            if (!show) return;

            text.text = settings.TextOf(Shown.Value);
            panel.position = OnScreen(Camera.main, target + Vector3.up * settings.height);
        }

        private bool FindPlayer()
        {
            var nm = NetworkManager.Singleton;
            var body = nm != null && nm.LocalClient != null ? nm.LocalClient.PlayerObject : null;
            if (body == null || GameManager.Instance == null || EconomyManager.Instance == null || TeamManager.Instance == null) return false;

            if (player == null || player.gameObject != body.gameObject)
            {
                player = body.GetComponent<PlayerInteraction>();
                heist = body.GetComponent<PlayerHeist>();
                health = body.GetComponent<PlayerHealth>();
            }

            int team = TeamManager.Instance.GetPlayerTeam(nm.LocalClientId);
            if (own == null || own.TeamId != team)
            {
                own = RestaurantRegistry.GetByTeamId(team);
                rival = RestaurantRegistry.GetByTeamId(team == TeamManager.TEAM_A ? TeamManager.TEAM_B : TeamManager.TEAM_A);
                knownMoney = own != null ? EconomyManager.Instance.GetMoney(team) : 0;
            }
            return player != null && heist != null && health != null && own != null && rival != null;
        }

        private static bool Is(GameState state) => GameManager.Instance.CurrentState.Value == state;

        private void MarkDone()
        {
            float now = Time.unscaledTime;
            bool hasDish = player.CarriedItem.Value.ItemType == CarriedItemType.Dish;
            bool hasLoot = heist.CarriedMoney.Value > 0;
            int money = EconomyManager.Instance.GetMoney(own.TeamId);

            if (money > knownMoney) earnedAt = now;
            if (hadDish && !hasDish) dishGoneAt = now;
            if (hadLoot && !hasLoot) lootGoneAt = now;

            if (chosenStation != null && chosenStation.IsCooking) Done(HintId.Cook);
            if (hasDish) Done(HintId.TakeDish);
            if (hasLoot) Done(HintId.Steal);
            // Without the money the dish went to the counter, or the loot was lost
            if (Mathf.Abs(earnedAt - dishGoneAt) <= TOGETHER && Is(GameState.DayPhase)) Done(HintId.Serve);
            if (Mathf.Abs(earnedAt - lootGoneAt) <= TOGETHER && Is(GameState.NightPhase)) Done(HintId.BringHome);

            if (chosenStation != null && !chosenStation.IsIdle) chosenStation = null;
            hadDish = hasDish;
            hadLoot = hasLoot;
            knownMoney = money;
        }

        private static void Done(HintId hint)
        {
            if (!GameSettings.IsHintDone(hint)) GameSettings.SetHintDone(hint);
        }

        private HintId? FindHint(out Vector3 target)
        {
            target = default;
            if (Is(GameState.NightPhase))
            {
                bool hasLoot = heist.CarriedMoney.Value > 0;
                var vault = hasLoot ? own.Vault : rival.Vault;
                if (vault == null || (!hasLoot && EconomyManager.Instance.GetStealable(rival.TeamId) <= 0)) return null;
                target = vault.position;
                return Open(hasLoot ? HintId.BringHome : HintId.Steal);
            }
            if (!Is(GameState.DayPhase)) return null;

            var item = player.CarriedItem.Value;
            if (item.ItemType == CarriedItemType.Dish)
                return FindCustomerFor(item.ItemIndex, ref target) ? Open(HintId.Serve) : null;
            if (!item.IsEmpty) return null;

            if (FindStation(CookingStatus.Done, ref target)) return Open(HintId.TakeDish);
            return own.OrderCount > 0 && FindStation(CookingStatus.Idle, ref target) ? Open(HintId.Cook) : null;
        }

        private static HintId? Open(HintId hint) => GameSettings.IsHintDone(hint) ? null : hint;

        private bool FindStation(CookingStatus status, ref Vector3 target)
        {
            float nearest = float.MaxValue;
            foreach (var station in own.CookingStations)
            {
                if (station.StationState.Value.Status != status) continue;

                float distance = Vector3.Distance(station.transform.position, player.transform.position);
                if (distance >= nearest) continue;
                nearest = distance;
                target = station.transform.position;
            }
            return nearest < float.MaxValue;
        }

        private bool FindCustomerFor(int recipe, ref Vector3 target)
        {
            double soonest = double.MaxValue;
            for (int i = 0; i < own.OrderCount; i++)
            {
                var order = own.GetOrder(i);
                if (order.RecipeIndex != recipe || order.ExpiresAtServerTime >= soonest) continue;
                if (!NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(order.CustomerId, out var customer)) continue;

                soonest = order.ExpiresAtServerTime;
                target = customer.transform.position;
            }
            return soonest < double.MaxValue;
        }

        // A target out of view puts the hint on the edge it lies behind, so it still shows the way
        private Vector3 OnScreen(Camera view, Vector3 target)
        {
            Vector3 point = view.WorldToViewportPoint(target);
            if (point.z < 0f)
            {
                point.x = point.x < 0.5f ? 1f : 0f;
                point.y = 0.5f;
            }
            Rect area = Is(GameState.NightPhase) ? settings.nightArea : settings.dayArea;
            point.x = Mathf.Clamp(point.x, area.xMin, area.xMax);
            point.y = Mathf.Clamp(point.y, area.yMin, area.yMax);
            return new Vector3(point.x * Screen.width, point.y * Screen.height, 0f);
        }
    }
}

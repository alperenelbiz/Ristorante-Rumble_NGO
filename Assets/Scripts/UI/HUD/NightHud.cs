using UnityEngine;

namespace RistoranteRumble
{
    /// <summary>
    /// Shows the night screen and feeds it with the money. Health and weapon call the public methods for
    /// the player of this computer.
    /// </summary>
    public class NightHud : MonoBehaviour
    {
        [SerializeField] private HudStyleSO style;
        [SerializeField] private GameObject panel;
        [Tooltip("Hidden while the player is out.")]
        [SerializeField] private GameObject alivePanel;

        [Header("Views")]
        [SerializeField] private HealthView health;
        [SerializeField] private AmmoView ammo;
        [SerializeField] private FadingView hitMarker;
        [SerializeField] private FadingView damageFlash;
        [SerializeField] private HoldProgressView hold;
        [SerializeField] private LootView loot;
        [SerializeField] private DeathView death;

        private int shownHealth = -1;

        private void Awake()
        {
            health.gameObject.SetActive(false);
            ammo.gameObject.SetActive(false);
            hold.Hide();
            death.Hide();
            panel.SetActive(false);
        }

        private void OnEnable()
        {
            GameEvents.OnGameStateChanged += OnGameStateChanged;
        }

        private void OnDisable()
        {
            GameEvents.OnGameStateChanged -= OnGameStateChanged;
        }

        private void OnGameStateChanged(GameState prev, GameState current)
        {
            panel.SetActive(current == GameState.NightPhase);
            if (current == GameState.NightPhase) return;

            // Nothing of this night may be left over in the next one
            hitMarker.Hide();
            damageFlash.Hide();
            hold.Hide();
            SetAlive();
            shownHealth = -1;
        }

        private void Update()
        {
            if (!panel.activeSelf || EconomyManager.Instance == null || !EconomyManager.Instance.IsSpawned) return;

            int team = LocalPlayer.Team;
            var player = LocalPlayer.Object;
            if (team < 0 || player == null || !player.TryGetComponent(out PlayerHeist heist)) return;

            loot.ShowBag(heist.CarriedMoney.Value);
            loot.ShowOwnMoney(EconomyManager.Instance.GetMoney(team));
            loot.ShowStealable(EconomyManager.Instance.GetStealable(team),
                EconomyManager.Instance.GetStealable(TeamManager.OtherTeam(team)));

            int onGround = 0;
            foreach (var bag in DroppedMoney.All) onGround += bag.Amount.Value;
            loot.ShowOnGround(onGround);

            ShowVaultHint(heist, team);
        }

        private void ShowVaultHint(PlayerHeist heist, int team)
        {
            if (heist.IsStealing)
            {
                hold.ShowProgress("Keep holding E", heist.StealProgress);
                return;
            }

            string hint = VaultHint(heist, team);
            if (hint != null) hold.ShowHint(hint);
            else hold.Hide();
        }

        private static string VaultHint(PlayerHeist heist, int team)
        {
            var interaction = heist.GetComponent<PlayerInteraction>();
            bool carrying = heist.CarriedMoney.Value > 0;
            foreach (var restaurant in RestaurantRegistry.All)
            {
                if (restaurant.Vault == null || !interaction.IsInReach(restaurant.Vault.position)) continue;

                if (restaurant.TeamId == team)
                    return carrying ? "Press E to put the money in" : null;
                if (carrying)
                    return "Bring this money home first";
                return EconomyManager.Instance.GetStealable(restaurant.TeamId) > 0
                    ? "Hold E to take the money"
                    : "Nothing left to take tonight";
            }
            return null;
        }

        /// <summary>Also flashes the edges of the screen when there is less health than before.</summary>
        public void SetHealth(int current, int max)
        {
            if (current == shownHealth) return;

            if (current < shownHealth)
                damageFlash.Show(style.damageFlashDuration);
            shownHealth = current;
            health.gameObject.SetActive(true);
            health.Show(current, max);
        }

        public void SetAmmo(int current, int magazineSize, bool reloading)
        {
            ammo.gameObject.SetActive(true);
            ammo.Show(current, magazineSize, reloading);
        }

        public void ShowHitMarker() => hitMarker.Show(style.hitMarkerDuration);

        /// <param name="killer">See HudText.Player. Null when nobody shot.</param>
        public void SetDead(string killer, float secondsLeft)
        {
            alivePanel.SetActive(false);
            death.Show(killer, secondsLeft);
        }

        public void SetAlive()
        {
            alivePanel.SetActive(true);
            death.Hide();
        }
    }
}

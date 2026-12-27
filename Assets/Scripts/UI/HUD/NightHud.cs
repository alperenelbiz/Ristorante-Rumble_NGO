using UnityEngine;

namespace RistoranteRumble
{
    /// <summary>
    /// Shows the night screen and feeds it from the systems. The money comes from the vaults; health, weapon
    /// and heist call the public methods for the player of this computer.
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
        private int shownCarried = -1;
        private int shownMoney = -1;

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
            if (!panel.activeSelf) return;

            var player = LocalPlayer.Object;
            int carried = player != null && player.TryGetComponent(out PlayerHeist heist) ? heist.CarriedMoney.Value : 0;
            if (carried != shownCarried)
            {
                shownCarried = carried;
                loot.ShowBag(carried);
            }

            int team = LocalPlayer.Team;
            if (team < 0 || EconomyManager.Instance == null) return;

            int money = EconomyManager.Instance.GetMoney(team);
            if (money == shownMoney) return;

            shownMoney = money;
            loot.ShowOwnMoney(money);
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

        public void SetHold(string what, float progress) => hold.Show(what, progress);

        public void HideHold() => hold.Hide();

        public void SetStealable(int fromOwn, int fromRival) => loot.ShowStealable(fromOwn, fromRival);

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

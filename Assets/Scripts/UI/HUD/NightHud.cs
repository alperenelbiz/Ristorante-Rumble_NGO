using System;
using System.Collections.Generic;
using UnityEngine;

namespace RistoranteRumble
{
    /// <summary>
    /// Shows the night screen and feeds it with the money, the health and the weapon of the player of
    /// this computer.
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
        [SerializeField] private BoostsView boosts;

        private static readonly NightBoost[] AllBoosts = (NightBoost[])Enum.GetValues(typeof(NightBoost));

        private readonly List<string> activeBoosts = new();
        private int shownHealth = -1;
        private int shownBoosts = -1;
        private PlayerCombat combat;
        private PlayerHealth life;
        private Shown<(ulong, int)> shownKiller;
        private string killerName;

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
            Follow(null, null);
        }

        private void Follow(PlayerHealth newLife, PlayerCombat newCombat)
        {
            if (combat != null) combat.OnHitConfirmed -= ShowHitMarker;
            if (life != null) life.OnHurt -= ShowDamage;
            combat = newCombat;
            life = newLife;
            if (combat != null) combat.OnHitConfirmed += ShowHitMarker;
            if (life != null) life.OnHurt += ShowDamage;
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
            ShowBoosts(team);
            ShowFight(player.GetComponent<PlayerHealth>(), player.GetComponent<PlayerCombat>());
        }

        private void ShowBoosts(int team)
        {
            activeBoosts.Clear();
            int found = 0;
            foreach (var boost in AllBoosts)
            {
                if (ShopManager.Instance == null || !ShopManager.Instance.HasBoost(team, boost)) continue;
                activeBoosts.Add(ShopManager.GetName(boost));
                found |= 1 << (int)boost;
            }
            if (found == shownBoosts) return;

            shownBoosts = found;
            boosts.Show(activeBoosts);
        }

        private void ShowFight(PlayerHealth playerLife, PlayerCombat weapon)
        {
            if (weapon != combat) Follow(playerLife, weapon);
            SetHealth(life.Health.Value, life.MaxHealth);
            SetAmmo(weapon.Ammo, weapon.MagazineSize, weapon.IsReloading);

            if (life.IsDead)
                SetDead(NameOf(life.KilledBy), life.RespawnsIn);
            else
                SetAlive();
        }

        private string NameOf(ulong killer)
        {
            if (killer == ulong.MaxValue) return null;

            int team = TeamManager.Instance.GetPlayerTeam(killer);
            if (shownKiller.Changes((killer, team))) killerName = HudText.Player(killer, team);
            return killerName;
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

        public void SetHealth(int current, int max)
        {
            if (current == shownHealth) return;

            shownHealth = current;
            health.gameObject.SetActive(true);
            health.Show(current, max);
        }

        public void SetAmmo(int current, int magazineSize, bool reloading)
        {
            ammo.gameObject.SetActive(true);
            ammo.Show(current, magazineSize, reloading);
        }

        private void ShowDamage() => damageFlash.Show(style.damageFlashDuration);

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

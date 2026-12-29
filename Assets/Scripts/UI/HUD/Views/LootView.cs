using TMPro;
using UnityEngine;

namespace RistoranteRumble
{
    /// <summary>The money of the night: in the bag, in the own vault, and what the night can still take.</summary>
    public class LootView : MonoBehaviour
    {
        [SerializeField] private GameObject bagPanel;
        [SerializeField] private TMP_Text bagMoney;
        [SerializeField] private TMP_Text ownMoney;
        [SerializeField] private TMP_Text atRisk;
        [SerializeField] private TMP_Text toSteal;
        [SerializeField] private GameObject onGroundRow;
        [SerializeField] private TMP_Text onGround;

        private Shown<int> shownBag;
        private Shown<int> shownOwnMoney;
        private Shown<int> shownAtRisk;
        private Shown<int> shownToSteal;
        private Shown<int> shownOnGround;

        public void ShowBag(int carried)
        {
            if (!shownBag.Changes(carried)) return;

            bagPanel.SetActive(carried > 0);
            bagMoney.text = HudText.Money(carried);
        }

        public void ShowOwnMoney(int money)
        {
            if (shownOwnMoney.Changes(money)) ownMoney.text = HudText.Money(money);
        }

        /// <summary>What the rivals can still take from the own vault, and the own team from theirs.</summary>
        public void ShowStealable(int fromOwn, int fromRival)
        {
            if (shownAtRisk.Changes(fromOwn)) atRisk.text = HudText.Money(fromOwn);
            if (shownToSteal.Changes(fromRival)) toSteal.text = HudText.Money(fromRival);
        }

        /// <summary>Money in dropped bags, which anyone can pick up.</summary>
        public void ShowOnGround(int money)
        {
            if (!shownOnGround.Changes(money)) return;

            onGroundRow.SetActive(money > 0);
            onGround.text = HudText.Money(money);
        }
    }
}

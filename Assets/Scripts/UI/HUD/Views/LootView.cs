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
        [SerializeField] private GameObject atRiskRow;
        [SerializeField] private TMP_Text atRisk;
        [SerializeField] private GameObject toStealRow;
        [SerializeField] private TMP_Text toSteal;

        public void ShowBag(int carried)
        {
            bagPanel.SetActive(carried > 0);
            bagMoney.text = HudText.Money(carried);
        }

        public void ShowOwnMoney(int money) => ownMoney.text = HudText.Money(money);

        /// <summary>What the rivals can still take from the own vault, and the own team from theirs.</summary>
        public void ShowStealable(int fromOwn, int fromRival)
        {
            atRiskRow.SetActive(true);
            toStealRow.SetActive(true);
            atRisk.text = HudText.Money(fromOwn);
            toSteal.text = HudText.Money(fromRival);
        }
    }
}

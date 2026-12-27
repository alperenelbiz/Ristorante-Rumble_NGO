using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace RistoranteRumble
{
    public class BoostsView : MonoBehaviour
    {
        [SerializeField] private GameObject panel;
        [SerializeField] private TMP_Text names;

        /// <summary>The bought boosts that work tonight. Hidden when there are none.</summary>
        public void Show(IReadOnlyCollection<string> active)
        {
            panel.SetActive(active.Count > 0);
            names.text = string.Join(" + ", active);
        }
    }
}

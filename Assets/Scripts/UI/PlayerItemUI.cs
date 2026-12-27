using TMPro;
using UnityEngine;

namespace RistoranteRumble
{
    /// <summary>One player in the lobby room.</summary>
    public class PlayerItemUI : MonoBehaviour
    {
        [SerializeField] private TMP_Text playerNameText;
        [SerializeField] private GameObject hostIcon;
        [SerializeField] private TMP_Text readyText;

        /// <param name="number">Place in the lobby, from 1. The game has no player names yet.</param>
        public void Setup(int number, bool isYou, bool isHost, bool isInRoom, bool isReady)
        {
            playerNameText.text = $"Player {number}{(isYou ? " (you)" : "")}{(isHost ? ", host" : "")}";
            hostIcon.SetActive(isHost);
            readyText.text = !isInRoom ? "Coming back" : isReady ? "Ready" : "Not ready";
        }
    }
}

using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Unity.Services.Lobbies.Models;

namespace RistoranteRumble
{
    public class LobbyItemUI : MonoBehaviour
    {
        [SerializeField] private TMP_Text lobbyNameText;
        [SerializeField] private TMP_Text playerCountText;
        [SerializeField] private Button joinButton;
    
        public void Setup(Lobby lobby, Action<string> onJoin)
        {
            lobbyNameText.text = lobby.Name;
            playerCountText.text = $"{lobby.Players.Count}/{lobby.MaxPlayers}";
        
            joinButton.onClick.AddListener(() => onJoin(lobby.Id));
        }
    }
}


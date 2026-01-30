using System;
using Network;
using Structs;
using TMPro;
using Unity.Netcode;
using UnityEngine;

namespace UI
{
    public class LobbyController : MonoBehaviour
    {
        private NetworkList<PlayerEntry>.OnListChangedDelegate _playersList;
        [SerializeField] private LobbyState lobbyState = null!;
        [SerializeField] private Transform listRoot = null!;
        [SerializeField] private TMP_Text rowPrefab = null!;

        private void Awake()
        {
            _playersList = _ => Rebuild();
        }

        private void OnEnable()
        {
            lobbyState.Players.OnListChanged -= _playersList;
            lobbyState.Players.OnListChanged += _playersList;
            Rebuild();
        }

        private void OnDisable()
        {
            if (lobbyState != null)
                lobbyState.Players.OnListChanged -= _playersList;
        }

        private void Rebuild()
        {
            for (var i = listRoot.childCount - 1; i >= 0; i--)
                Destroy(listRoot.GetChild(i).gameObject);

            foreach (var p in lobbyState.Players)
            {
                var row = Instantiate(rowPrefab, listRoot);
                row.text = $"{p.Name.ToString()} (#{p.ClientId})";
            }
        }

        public void StartButton()
        {
            if (NetworkManager.Singleton == null) return;
            if (!NetworkManager.Singleton.IsServer) return;

            lobbyState.StartGameServerRpc();
        }
    }
}
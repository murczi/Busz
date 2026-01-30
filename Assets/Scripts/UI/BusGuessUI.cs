#nullable enable
using Enums;
using Network;
using Structs;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

namespace UI
{
    public sealed class BusGuessUI : MonoBehaviour
    {
        private NetworkPlayer? _player;

        [SerializeField] private Button redButton = null!,
            blackButton = null!,
            higherButton = null!,
            sameButton = null!,
            lowerButton = null!;

        [SerializeField] private GameObject uiContainer = null!;

        private bool? IsLoser()
        {
            var lobby = FindAnyObjectByType<LobbyState>();
            if (!lobby) return null;
            if (!NetworkManager.Singleton) return null;
            return NetworkManager.Singleton.LocalClientId == lobby.LoserId.Value;
        }

        private void Awake()
        {
            if (_player) return;
            if (!NetworkManager.Singleton) return;
            if (!IsLoser().HasValue) return;

            var localObj = NetworkManager.Singleton.SpawnManager.GetLocalPlayerObject();
            if (!localObj) return;

            _player = localObj.GetComponent<NetworkPlayer>();
            if (!IsLoser()!.Value) uiContainer.SetActive(false);
        }

        private bool _first = true;

        public void Submit(int type)
        {
            if (_player == null) return;
            _player.SubmitBusGuess((BusGuessTypes)type);

            if (!_first) return;
            ChangeToRank();
            _first = false;
        }

        public void Disable()
        {
            redButton.interactable = false;
            blackButton.interactable = false;
            higherButton.interactable = false;
            sameButton.interactable = false;
            lowerButton.interactable = false;
        }

        public void Enable()
        {
            redButton.interactable = true;
            blackButton.interactable = true;
            higherButton.interactable = true;
            sameButton.interactable = true;
            lowerButton.interactable = true;
        }

        private void ChangeToRank()
        {
            redButton.gameObject.SetActive(false);
            blackButton.gameObject.SetActive(false);
            higherButton.gameObject.SetActive(true);
            sameButton.gameObject.SetActive(true);
            lowerButton.gameObject.SetActive(true);
        }
    }
}
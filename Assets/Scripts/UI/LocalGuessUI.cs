#nullable enable
using Network;
using Unity.Netcode;
using UnityEngine;

namespace UI
{
    public sealed class LocalGuessUI : MonoBehaviour
    {
        [SerializeField] private string selectedRank = "K";
        private NetworkPlayer? _player;

        private void Update()
        {
            if (_player != null) return;
            if (NetworkManager.Singleton == null) return;

            var localObj = NetworkManager.Singleton.SpawnManager.GetLocalPlayerObject();
            if (localObj == null) return;

            _player = localObj.GetComponent<NetworkPlayer>();
        }

        public void PickRank(string rank) => selectedRank = rank;

        public void Submit()
        {
            if (_player == null) return;
            _player.SubmitGuess(selectedRank);
        }
    }
}
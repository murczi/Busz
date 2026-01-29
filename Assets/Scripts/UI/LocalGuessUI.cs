#nullable enable
using Network;
using Unity.Netcode;
using UnityEngine;

namespace UI
{
    public sealed class LocalGuessUI : MonoBehaviour
    {
        private string _selectedRank = null!;
        public string PrevRank { get; private set; } = null!;

        private NetworkPlayer? _player;

        private void Awake()
        {
            if (_player) return;
            if (!NetworkManager.Singleton) return;

            var localObj = NetworkManager.Singleton.SpawnManager.GetLocalPlayerObject();
            if (!localObj) return;

            _player = localObj.GetComponent<NetworkPlayer>();
        }

        public void PickRank(string rank) => _selectedRank = rank;

        public void Submit()
        {
            if (_selectedRank == PrevRank | string.IsNullOrEmpty(_selectedRank)) return;
            if (!_player) return;

            _player.SubmitGuess(_selectedRank);
            PrevRank = _selectedRank;
        }
    }
}
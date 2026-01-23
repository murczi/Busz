#nullable enable
using System.Collections.Generic;
using System.Linq;
using Network;
using Registries;
using Structs;
using TMPro;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace UI
{
    public sealed class GiveDrinksUI : MonoBehaviour
    {
        private NetworkList<PlayerEntry>.OnListChangedDelegate _playersChanged = null!;

        [SerializeField] private GameObject uiContainer = null!;
        [SerializeField] private GameObject playerPrefab = null!;
        [SerializeField] private Transform gridRoot = null!;
        [SerializeField] private TextMeshProUGUI drinksToGiveText = null!;

        private int DrinksToGive { get; set; }
        public int DrinksToGiveFromSrv { private get; set; }
        private GameState _gs = null!;
        private LobbyState _lobby = null!;
        private readonly Dictionary<ulong, int> _givenDrinks = new();

        public void Awake()
        {
            _gs = FindAnyObjectByType<GameState>();
            _lobby = FindAnyObjectByType<LobbyState>();
            _playersChanged = _ => Rebuild();
        }

        public void Enable()
        {
            if (!_lobby) return;
            if (!_gs) return;

            _givenDrinks.Clear();
            DrinksToGive = DrinksToGiveFromSrv;

            _lobby.Players.OnListChanged -= _playersChanged;
            _lobby.Players.OnListChanged += _playersChanged;

            Rebuild();
            uiContainer.SetActive(true);
        }

        public void Disable()
        {
            if (_lobby)
                _lobby.Players.OnListChanged -= _playersChanged;

            uiContainer.SetActive(false);
        }


        public void _Reset()
        {
            Disable();
            Enable();
        }

        public void GiveDrink(ulong id)
        {
            if (DrinksToGive <= 0)
            {
                return;
            }

            if (!_givenDrinks.TryAdd(id, 1))
            {
                _givenDrinks[id]++;
            }

            DrinksToGive--;
            drinksToGiveText.text = DrinksToGive.ToString();
        }

        public void SubmitDrinksGiven()
        {
            if (!_gs) return;
            if (DrinksToGive > 0) return;

            _gs.SubmitDrinksGivenRpc(GivenDrinksPacket());
        }

        private void Rebuild()
        {
            if (!_lobby) return;
            drinksToGiveText.text = DrinksToGive.ToString();

            for (var i = gridRoot.childCount - 1; i >= 0; i--)
                Destroy(gridRoot.GetChild(i).gameObject);

            foreach (var p in _lobby.Players)
            {
                if (p.ClientId == NetworkManager.Singleton.LocalClientId) continue;

                var button = Instantiate(playerPrefab, gridRoot);
                var giveDrinkElement = button.GetComponent<GiveDrinkElement>();
                giveDrinkElement.nameText.text = NameRegistry.Get(p.ClientId);
                giveDrinkElement.clientId = p.ClientId;
            }
        }

        private FixedString64Bytes GivenDrinksPacket()
        {
            return string.Join('|', _givenDrinks.Select(givenDrink => $"{givenDrink.Key}:{givenDrink.Value}").ToList());
        }
    }
}
#nullable enable
using System;
using System.Collections.Generic;
using Network;
using TMPro;
using UnityEngine;

namespace UI
{
    public sealed class DrinksUI : MonoBehaviour
    {
        [SerializeField] private GameObject uiContainer = null!;
        [SerializeField] private GameObject waitingUi = null!;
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
        }

        public void Enable()
        {
            if (!_lobby) return;
            if (!_gs) return;
            DrinksToGive = DrinksToGiveFromSrv;
            
            waitingUi.SetActive(false);
            
            if (DrinksToGive <= 0)
            {
                WaitForOthers();
                return;
            }
            
            _lobby.Players.OnListChanged += _ => Rebuild();
            Rebuild();
            uiContainer.SetActive(true);
        }

        private void WaitForOthers()
        {
            uiContainer.SetActive(false);
            waitingUi.SetActive(true);
            
            _gs.SubmitDrinksGivenServerRpc();
        }

        public void Disable()
        {
            _lobby.Players.OnListChanged -= _ => Rebuild();
            uiContainer.SetActive(false);
            waitingUi.SetActive(false);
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
            
            foreach (var givenDrink in _givenDrinks)
            {
                _gs.SubmitDrinksGivenServerRpc(givenDrink.Value, id: givenDrink.Key);
            }
            
            _givenDrinks.Clear();
        }

        private void Rebuild()
        {
            if (!_lobby) return;
            drinksToGiveText.text = DrinksToGive.ToString();

            for (var i = gridRoot.childCount - 1; i >= 0; i--)
                Destroy(gridRoot.GetChild(i).gameObject);

            foreach (var p in _lobby.Players)
            {
                var button = Instantiate(playerPrefab, gridRoot);
                button.GetComponent<GiveDrinkElement>().clientId = p.ClientId;
            }
        }
    }
}
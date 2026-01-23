#nullable enable
using System;
using System.Linq;
using Registries;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

namespace UI
{
    public sealed class GuessingUI : MonoBehaviour
    {
        [Header("Wiring")] [SerializeField] private Transform container = null!;
        [SerializeField] private Button cardButtonPrefab = null!;
        [SerializeField] private Button submitButton = null!;
        [SerializeField] private LocalGuessUI guessUI = null!;

        [Header("Sprites")] [SerializeField] private Sprite[] spritesInDeckOrder = new Sprite[52];

        private Button[] _spawned = Array.Empty<Button>();
        private int _selectedIndex = -1;

        public void RebuildFromLocalHand()
        {
            Clear();

            if (NetworkManager.Singleton == null) return;
            var id = NetworkManager.Singleton.LocalClientId;

            var hand = HandRegistry.Get(id);
            if (hand == null || hand.Count == 0) return;

            _spawned = new Button[hand.Count];

            for (var i = 0; i < hand.Count; i++)
            {
                var index = i;
                var cardName = hand[i].Name;
                var rank = RankOf(cardName);

                var btn = Instantiate(cardButtonPrefab, container);
                _spawned[i] = btn;

                var img = btn.GetComponent<Image>();
                if (img != null)
                {
                    img.sprite = ResolveSprite(cardName);
                    img.preserveAspect = true;
                }

                btn.onClick.AddListener(() => Select(index, rank));
            }

            Select(0, RankOf(hand[0].Name));
        }

        private void Select(int index, string rank)
        {
            _selectedIndex = index;
            guessUI.PickRank(rank);

            for (var i = 0; i < _spawned.Length; i++)
            {
                if (_spawned[i] == null) continue;
                _spawned[i].interactable = i != _selectedIndex;
            }
        }

        private Sprite? ResolveSprite(string cardName)
        {
            if (spritesInDeckOrder == null || spritesInDeckOrder.Length == 0) return null;

            var idx = DeckOrderIndex(cardName);
            if (idx < 0) return null;

            var safe = idx % spritesInDeckOrder.Length;
            return spritesInDeckOrder[safe];
        }

        private static int DeckOrderIndex(string cardName)
        {
            if (string.IsNullOrWhiteSpace(cardName)) return -1;

            var suitChar = cardName[^1];
            var suitIndex = suitChar switch
            {
                'H' => 0,
                'D' => 1,
                'C' => 2,
                'S' => 3,
                _ => -1
            };
            if (suitIndex < 0) return -1;

            var rank = RankOf(cardName);
            var rankIndex = rank switch
            {
                "A" => 0,
                "2" => 1,
                "3" => 2,
                "4" => 3,
                "5" => 4,
                "6" => 5,
                "7" => 6,
                "8" => 7,
                "9" => 8,
                "10" => 9,
                "J" => 10,
                "Q" => 11,
                "K" => 12,
                _ => -1
            };
            if (rankIndex < 0) return -1;

            return suitIndex * 13 + rankIndex;
        }

        private static string RankOf(string cardName)
        {
            if (string.IsNullOrEmpty(cardName)) return "";
            return cardName.Length >= 3 ? cardName[..^1] : cardName[..1];
        }

        private void Clear()
        {
            _selectedIndex = -1;

            if (_spawned != null)
            {
                foreach (var b in _spawned)
                {
                    if (b != null) Destroy(b.gameObject);
                }
            }

            _spawned = new Button[0];
        }

        public void Enable()
        {
            foreach (var button in _spawned)
            {
                button.interactable = true;
                submitButton.interactable = true;
            }
        }

        public void Disable()
        {
            foreach (var button in _spawned)
            {
                button.interactable = false;
                submitButton.interactable = false;
            }
        }
    }
}
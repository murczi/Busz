#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Registries;
using Structs;
using UI;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using Random = System.Random;

namespace Network
{
    public sealed class GameState : NetworkBehaviour
    {
        [Header("Rules")] public int layerCount = 5;

        #region Ui Variables

        private GuessingUI _guessingUI = null!;
        private GiveDrinksUI _giveDrinksUI = null!;
        private DoDrinkUI _doDrinkUI = null!;
        private WaitingUI _waitingUI = null!;
        private PyramidUI _pyramidUI = null!;

        #endregion

        private readonly Dictionary<ulong, List<string>> _hands = new();
        private readonly Dictionary<ulong, string> _currentGuesses = new();
        private readonly HashSet<ulong> _revealDone = new();
        private readonly HashSet<ulong> _drinksGivenDone = new();
        private readonly HashSet<ulong> _doDrinksDone = new();

        private string _revealedRank = null!;
        private int _currentLayer;

        private Stack<string> _pyramid = new();
        private LobbyState _lobby = null!;

        private static readonly string[] Suits = { "H", "D", "C", "S" };
        private static readonly string[] Ranks = { "A", "2", "3", "4", "5", "6", "7", "8", "9", "10", "J", "Q", "K" };

        private ulong GetLoser()
        {
            var playersLeft = _hands.Where(x => x.Value.Any()).ToList();
            if (playersLeft.Count == 0) return default;

            var totals = playersLeft
                .Select(x => new { x.Key, Total = x.Value.Sum(RankToValue) })
                .ToList();

            var lowestTotal = totals.Min(x => x.Total);
            var playerWithLowestTotal = totals.Where(x => x.Total == lowestTotal).ToList();

            return playerWithLowestTotal.Count == 1
                ? playerWithLowestTotal[0].Key
                : playerWithLowestTotal[UnityEngine.Random.Range(0, playerWithLowestTotal.Count)].Key;
        }

        public void WinState()
        {
            _lobby.LoserId.Value = GetLoser();
            StartBusSceneRpc();
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void StartBusSceneRpc()
        {
            if (!IsServer) return;

            if (!ValidateLobby()) return;

            NetworkManager.SceneManager.LoadScene("BusScene", LoadSceneMode.Single);
        }

        public override void OnNetworkSpawn()
        {
            _guessingUI = FindAnyObjectByType<GuessingUI>();
            _giveDrinksUI = FindAnyObjectByType<GiveDrinksUI>();
            _doDrinkUI = FindAnyObjectByType<DoDrinkUI>();
            _waitingUI = FindAnyObjectByType<WaitingUI>();
            _pyramidUI = FindAnyObjectByType<PyramidUI>();
            _lobby = FindAnyObjectByType<LobbyState>();

            layerCount = _lobby.LayerCount.Value;
            if (!IsServer) return;

            DealCards();
        }

        private bool _dealt;

        private void DealCards()
        {
            if (_dealt) return;
            _dealt = true;
            if (!ValidateLobby()) return;


            var deck = BuildShuffledDeck(new Random(Environment.TickCount));

            DealPyramid(deck);
            DealHands(deck);

            _currentGuesses.Clear();
            _revealDone.Clear();
            _drinksGivenDone.Clear();
            _doDrinksDone.Clear();


            //Start GameLoop
            GoToGuessingRpc();
        }

        private void DealPyramid(Stack<string> deck)
        {
            var totalPyramid = TotalCardCount(layerCount);
            _pyramid = new Stack<string>(totalPyramid);
            for (var i = 0; i < totalPyramid; i++)
                _pyramid.Push(deck.Pop());
        }

        private void DealHands(Stack<string> deck)
        {
            _hands.Clear();
            foreach (var player in _lobby.Players)
            {
                var hand = new List<string>(layerCount);
                for (var i = 0; i < layerCount; i++)
                    hand.Add(deck.Pop());

                _hands[player.ClientId] = hand;

                DealHandRpc(Pack(hand), new RpcParams
                {
                    Send = new RpcSendParams
                    {
                        Target = NetworkManager.RpcTarget.Single(player.ClientId, RpcTargetUse.Temp)
                    }
                });
            }
        }

        private void RevealNext()
        {
            var poppedSoFar = TotalCardCount(layerCount) - _pyramid.Count;

            _currentLayer = LayerFromBottomByPoppedIndex(layerCount, poppedSoFar);

            var revealedName = _pyramid.Pop();

            DoRevealRpc(new FixedString32Bytes(revealedName), poppedSoFar);

            _revealedRank = RankOf(revealedName);
        }

        private void ResolveDrinks()
        {
            var anyMatches = false;
            foreach (var player in _lobby.Players)
            {
                var id = player.ClientId;

                var drinksToGive = CalculateDrinksToGive(DismissMatching(id), id);

                var sendParams = new RpcParams
                {
                    Send = new RpcSendParams
                    {
                        Target = NetworkManager.RpcTarget.Single(id, RpcTargetUse.Temp)
                    }
                };

                if (drinksToGive > 0)
                {
                    anyMatches = true;
                    GoToGiveDrinksRpc(drinksToGive, sendParams);
                }
                else
                {
                    _drinksGivenDone.Add(id);
                    SendToWait(id);
                }
            }

            _currentGuesses.Clear();

            if (_pyramid.Count == 0)
            {
                WinState();
                return;
            }

            if (anyMatches) return;
            _drinksGivenDone.Clear();

            GoToGuessingRpc();
        }

        private List<string> DismissMatching(ulong id)
        {
            if (!_hands.TryGetValue(id, out var hand))
                hand = new List<string>();

            var matching = hand.Where(c => RankOf(c) == _revealedRank).ToList();

            if (!matching.Any()) return matching;
            foreach (var m in matching) hand.Remove(m);
            _hands[id] = hand;

            DealHandRpc(Pack(hand), new RpcParams
            {
                Send = new RpcSendParams
                {
                    Target = NetworkManager.RpcTarget.Single(id, RpcTargetUse.Temp)
                }
            });

            return matching;
        }

        private int CalculateDrinksToGive(List<string> matching, ulong id)
        {
            var guessRank = _currentGuesses.GetValueOrDefault(id, "");
            var multiplier = string.Equals(guessRank, _revealedRank, StringComparison.OrdinalIgnoreCase) ? 2 : 1;

            var drinksToGive = matching.Count * multiplier * _currentLayer;
            return drinksToGive;
        }

        private void SendToWait(ulong id)
        {
            GoToWaitingRpc(new RpcParams
            {
                Send = new RpcSendParams
                {
                    Target = NetworkManager.RpcTarget.Single(id, RpcTargetUse.Temp)
                }
            });
        }

        private static Dictionary<ulong, int> GivenDrinksPacketParse(string? packet)
        {
            var dict = new Dictionary<ulong, int>();

            if (string.IsNullOrWhiteSpace(packet))
                return dict;

            var pairs = packet.Split('|', StringSplitOptions.RemoveEmptyEntries);

            foreach (var pair in pairs)
            {
                var parts = pair.Split(':', 2, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length != 2) continue;

                if (!ulong.TryParse(parts[0], out var key)) continue;
                if (!int.TryParse(parts[1], out var value)) continue;

                if (dict.TryGetValue(key, out var cur))
                    dict[key] = cur + value;
                else
                    dict[key] = value;
            }

            return dict;
        }

        [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
        private void DealHandRpc(FixedString512Bytes packedHand, RpcParams rpcParams = default)
        {
            var parts = packedHand.ToString().Split('|', StringSplitOptions.RemoveEmptyEntries);

            var list = new List<Card>(parts.Length);

            list.AddRange(parts.Select(cardName => new Card { Name = cardName, Value = RankToValue(cardName) }));

            var localId = NetworkManager.Singleton.LocalClientId;
            HandRegistry.Set(localId, list);

            _guessingUI.RebuildFromLocalHand();
        }

        [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
        private void GiveDrinksToPlayerRpc(int drinks, RpcParams rpcParams = default)
        {
            _doDrinkUI.AddDrink(drinks);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void SubmitGuessRpc(string rank, RpcParams rpcParams = default)
        {
            if (!IsServer) return;
            if (!ValidateLobby()) return;

            var id = rpcParams.Receive.SenderClientId;
            _currentGuesses[id] = rank;

            SendToWait(id);

            if (_currentGuesses.Count + _hands.Count(x => x.Value.Count == 0) < _lobby.Players.Count) return;

            _revealDone.Clear();
            RevealNext();
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void SubmitRevealDoneRpc(RpcParams rpcParams = default)
        {
            if (!IsServer) return;
            if (!ValidateLobby()) return;

            var senderId = rpcParams.Receive.SenderClientId;
            if (!_revealDone.Add(senderId)) return;

            if (_revealDone.Count < _lobby.Players.Count) return;

            _revealDone.Clear();
            ResolveDrinks();
        }

        private readonly Dictionary<ulong, int> _givenDrinksTotals = new();

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void SubmitDrinksGivenRpc(FixedString512Bytes packet = default, RpcParams rpcParams = default)
        {
            if (!IsServer) return;
            if (!ValidateLobby()) return;

            var senderId = rpcParams.Receive.SenderClientId;

            if (packet.Length > 0)
            {
                var givenDrinks = GivenDrinksPacketParse(packet.ToString());
                foreach (var (targetId, amount) in givenDrinks)
                {
                    if (_givenDrinksTotals.TryGetValue(targetId, out var cur))
                        _givenDrinksTotals[targetId] = cur + amount;
                    else
                        _givenDrinksTotals[targetId] = amount;
                }
            }

            if (!_drinksGivenDone.Add(senderId)) return;

            if (_drinksGivenDone.Count < _lobby.Players.Count)
            {
                SendToWait(senderId);
                return;
            }

            foreach (var p in _lobby.Players)
            {
                var targetId = p.ClientId;
                _givenDrinksTotals.TryGetValue(targetId, out var total);

                GiveDrinksToPlayerRpc(total, new RpcParams
                {
                    Send = new RpcSendParams
                    {
                        Target = NetworkManager.RpcTarget.Single(targetId, RpcTargetUse.Temp)
                    }
                });
            }

            _givenDrinksTotals.Clear();
            _drinksGivenDone.Clear();
            GoToDoDrinksRpc();
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void SubmitDoDrinksDoneRpc(RpcParams rpcParams = default)
        {
            if (!IsServer) return;
            if (!ValidateLobby()) return;

            var senderId = rpcParams.Receive.SenderClientId;

            SendToWait(senderId);

            if (!_doDrinksDone.Add(senderId) || _doDrinksDone.Count < _lobby.Players.Count) return;

            if (_hands.All(x => x.Value.Count == 0))
            {
                WinState();
                return;
            }

            _doDrinksDone.Clear();
            GoToGuessingRpc();
        }

        [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
        private void GoToWaitingRpc(RpcParams rpcParams = default)
        {
            //Disable
            _guessingUI.Disable();
            _doDrinkUI.Disable();
            _giveDrinksUI.Disable();

            //Enable
            _waitingUI.Enable();
        }

        [Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server)]
        private void GoToGuessingRpc()
        {
            //Disable
            _waitingUI.Disable();
            _doDrinkUI.Disable();
            _giveDrinksUI.Disable();

            //Enable
            _guessingUI.Enable();
        }

        [Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server)]
        private void DoRevealRpc(FixedString32Bytes cardName, int revealIndex)
        {
            //Disable
            _guessingUI.Disable();
            _waitingUI.Disable();

            //Enable
            _pyramidUI.Reveal(cardName.ToString(), revealIndex);
        }

        [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
        private void GoToGiveDrinksRpc(int drinksToGive, RpcParams rpcParams = default)
        {
            //Disable
            _waitingUI.Disable();

            //Enable
            _giveDrinksUI.DrinksToGiveFromSrv = drinksToGive;
            _giveDrinksUI.Enable();
        }

        [Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server)]
        private void GoToDoDrinksRpc()
        {
            //Disable
            _waitingUI.Disable();
            _giveDrinksUI.Disable();
            _guessingUI.Disable();

            //Enable
            _doDrinkUI.Enable();
        }

        private static Stack<string> BuildShuffledDeck(Random rng)
        {
            var list = new List<string>(104);

            for (var d = 0; d < 2; d++)
            {
                foreach (var suit in Suits)
                    foreach (var rank in Ranks)
                        list.Add($"{rank}{suit}");
            }

            for (var i = list.Count - 1; i > 0; i--)
            {
                var j = rng.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }

            return new Stack<string>(list);
        }

        private static FixedString512Bytes Pack(IEnumerable<string> names) =>
            new(string.Join("|", names));

        private static int TotalCardCount(int layers) => layers * (layers + 1) / 2;

        private static int LayerFromBottomByPoppedIndex(int layers, int poppedIndex)
        {
            var layer = 1;
            var cardsInLayer = layers;

            while (poppedIndex >= cardsInLayer)
            {
                poppedIndex -= cardsInLayer;
                layer++;
                cardsInLayer--;
            }

            return layer;
        }

        private static string RankOf(string cardName)
        {
            if (string.IsNullOrEmpty(cardName)) return "";
            return cardName.Length >= 3 ? cardName[..^1] : cardName[..1];
        }

        private static int RankToValue(string cardName)
        {
            var rank = RankOf(cardName);
            return rank switch
            {
                "A" => 14,
                "K" => 13,
                "Q" => 12,
                "J" => 11,
                _ => int.TryParse(rank, out var v) ? v : 0
            };
        }

        private bool ValidateLobby()
        {
            if (!_lobby)
            {
                Debug.LogError("GameState: LobbyState not found. Ensure LobbyState persists into the Game scene.");
                return false;
            }

            if (_lobby.Players.Count != 0) return true;

            Debug.LogError("GameState: No players in LobbyState.Players.");
            return false;
        }
    }
}
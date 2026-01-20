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
using Random = System.Random;

namespace Network
{
    public sealed class GameState : NetworkBehaviour
    {
        [Header("Rules")]
        [SerializeField] private int layerCount = 5;

        public NetworkVariable<int> LayerCount { get; } =
            new(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public NetworkVariable<int> PyramidRemaining { get; } =
            new(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public NetworkVariable<int> ShuffleSeed { get; } =
            new(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private readonly Dictionary<ulong, List<string>> _hands = new();
        private readonly Dictionary<ulong, string> _currentGuesses = new();
        private readonly Dictionary<ulong, int> _drinksToGive = new();
        private readonly Dictionary<ulong, int> _givenDrinksTotal = new();
        private string _revealedRank = null!;
        private int _currentLayer;
        
        private Stack<string> _pyramid = new();
        private bool _dealt; 
        private bool _isGuessing;
        private int _submittedDone;
        private LobbyState _lobby = null!;

        private static readonly string[] Suits = { "H", "D", "C", "S" };
        private static readonly string[] Ranks = { "A", "2", "3", "4", "5", "6", "7", "8", "9", "10", "J", "Q", "K" };

        public override void OnNetworkSpawn()
        {
            if (!IsServer) return;            
            
            _lobby = FindAnyObjectByType<LobbyState>();

            DealOnce();
        }

        private bool AllReady()
        {
            _submittedDone++;
            
            if (_submittedDone < _lobby.Players.Count) return false;

            _submittedDone = 0;
            
            return true;
        }
        private void DealOnce()
        {
            
            #region only once
            if (_dealt) return;
            _dealt = true;
            #endregion
            
            #region get _lobby
            if (_lobby == null)
            {
                Debug.LogError("GameState: LobbyState not found. Ensure LobbyState persists into the Game scene.");
                return;
            }

            if (_lobby.Players.Count == 0)
            {
                Debug.LogError("GameState: No players in LobbyState.Players.");
                return;
            }
            #endregion
            
            #region setup vars
            var totalPyramid = TotalCardCount(layerCount);
            var totalHandCards = _lobby.Players.Count * layerCount;
            var totalNeeded = totalPyramid + totalHandCards;
            #endregion
            
            #region Validate cards needed

            if (totalNeeded > 104)
            {
                Debug.LogError($"GameState: Not enough cards. Needed={totalNeeded}, deck=104.");
                return;
            }

            #endregion

            //set layer count
            LayerCount.Value = layerCount;

            #region set seed

            ShuffleSeed.Value = Environment.TickCount;
            var rng = new Random(ShuffleSeed.Value);

            #endregion

            //build deck
            var deck = BuildShuffledDeck(rng);

            #region build pyramid from deck

            _pyramid = new Stack<string>(totalPyramid);
            for (var i = 0; i < totalPyramid; i++)
                _pyramid.Push(deck.Pop());
            

            #endregion
            
            //set network var
            PyramidRemaining.Value = _pyramid.Count;
            
            #region deal hands

            _hands.Clear();
            foreach (var player in _lobby.Players)
            {
                var hand = new List<string>(layerCount);
                for (var i = 0; i < layerCount; i++)
                    hand.Add(deck.Pop());

                _hands[player.ClientId] = hand;
                SendHandToClient(player.ClientId, hand);
            }

            #endregion

            GoToGuessingClientRpc();
        }

        [Rpc(SendTo.Server,InvokePermission = RpcInvokePermission.Everyone)]
        public void SubmitGuessRpc(string rank, RpcParams rpcParams = default)
        {
            if (!IsServer) return;

            if (!_isGuessing) return;

            if (!_lobby) return;

            var sender = rpcParams.Receive.SenderClientId;
            _currentGuesses[sender] = rank;

            if (_currentGuesses.Count < _lobby.Players.Count) return;
            
            RevealNext();
        }

        [Rpc(SendTo.Server,InvokePermission = RpcInvokePermission.Everyone)]
        public void SubmitRevealDoneServerRpc(RpcParams rpcParams = default)
        {
            if (!IsServer) return;
            
            if (!_lobby) return;

            if (!AllReady()) return;
            
            ResolveDrinks();
        }
        
        [Rpc(SendTo.Server,InvokePermission = RpcInvokePermission.Everyone)]
        public void SubmitDrinksGivenServerRpc(int drinks = -1, ulong id = ulong.MaxValue, RpcParams rpcParams = default)
        {
            if (!IsServer) return;
            
            if (!_lobby) return;

            var sender = rpcParams.Receive.SenderClientId;
            
            if (!_drinksToGive.TryGetValue(sender, out var value)) return;

            if (value != 0 && value > drinks) return;
            
            if (id != ulong.MaxValue && drinks != -1)
            {
                _givenDrinksTotal[id] = drinks;
            }
            
            GoToDoDrinksClientRpc();
        }

        [Rpc(SendTo.Server,InvokePermission = RpcInvokePermission.Everyone)]
        public void SubmitDoDrinksDoneServerRpc(RpcParams rpcParams = default)
        {
            if (!IsServer) return;
            
            if (!_lobby) return;
            
            if (!AllReady()) return;

            _givenDrinksTotal.Clear();
            
            GoToGuessingClientRpc();
        }
      
        [ClientRpc]
        private void GoToGuessingClientRpc()
        {
            var dUi = FindAnyObjectByType<DoDrinkUI>();
            dUi?.Disable();
            
            var ui = FindAnyObjectByType<HandButtonsUI>();
            _isGuessing = true;
            ui?.Enable();
        }
        
        private void RevealNext()
        {
            if (_pyramid.Count == 0) return;

            var total = TotalCardCount(LayerCount.Value);

            var poppedSoFar = total - _pyramid.Count;

            _currentLayer = LayerFromBottomByPoppedIndex(LayerCount.Value, poppedSoFar);

            var revealIndex = poppedSoFar;

            var revealedName = _pyramid.Pop();
            PyramidRemaining.Value = _pyramid.Count;

            RevealClientRpc(new FixedString32Bytes(revealedName), revealIndex);

            _revealedRank = RankOf(revealedName);
        }

        [ClientRpc]
        private void RevealClientRpc(FixedString32Bytes cardName, int revealIndex)
        {
            var hUi = FindAnyObjectByType<HandButtonsUI>();
            _isGuessing = false;
            hUi?.Disable();
            
            var pUi = FindAnyObjectByType<PyramidUI>();
            pUi?.Reveal(cardName.ToString(), revealIndex);
        }
        
        private void ResolveDrinks()
        {
            foreach (var p in _lobby.Players)
            {
                var id = p.ClientId;

                if (!_hands.TryGetValue(id, out var hand))
                    hand = new List<string>();

                var matching = hand.Where(c => RankOf(c) == _revealedRank).ToList();

                #region Discard mathcing
                if (matching.Count > 0)
                {
                    foreach (var m in matching) hand.Remove(m);

                    _hands[id] = hand;

                    SendHandToClient(id, hand);
                }
                #endregion

                var guessRank = _currentGuesses.GetValueOrDefault(id, "");

                var multiplier = string.Equals(guessRank, _revealedRank, StringComparison.OrdinalIgnoreCase) ? 2 : 1;

                var drinksToGive = matching.Count * multiplier * _currentLayer;

                _drinksToGive[id] = drinksToGive;
                DrinksClientRpc(id, drinksToGive);
            }

            _currentGuesses.Clear();
        }
        
        [ClientRpc]
        private void DrinksClientRpc(ulong playerId, int drinksToGive)
        {
            if (!NetworkManager.Singleton) return;
            if (NetworkManager.Singleton.LocalClientId != playerId) return;

            var ui = FindAnyObjectByType<DrinksUI>();
            ui.DrinksToGiveFromSrv = drinksToGive;
            ui?.Enable();
        }
        
        [ClientRpc]
        private void GoToDoDrinksClientRpc()
        {
            var dUi = FindAnyObjectByType<DrinksUI>();
            dUi?.Disable();
            
            var ui = FindAnyObjectByType<DoDrinkUI>();
            ui?.Enable(_givenDrinksTotal);
        }
    
        private void SendHandToClient(ulong clientId, List<string> hand)
        {
            var packed = Pack(hand);
            var rpcParams = new ClientRpcParams
            {
                Send = new ClientRpcSendParams { TargetClientIds = new[] { clientId } }
            };
            ReceiveHandClientRpc(packed, rpcParams);
        }

        [ClientRpc]
        private void ReceiveHandClientRpc(FixedString512Bytes packedHand, ClientRpcParams rpcParams = default)
        {
            var parts = packedHand.ToString().Split('|', StringSplitOptions.RemoveEmptyEntries);

            var list = new List<Card>(parts.Length);
            
            list.AddRange(parts.Select(_name => new Card { Name = _name, Value = RankToValue(_name) }));

            var localId = NetworkManager.Singleton.LocalClientId;
            HandRegistry.Set(localId, list);

            var ui = FindAnyObjectByType<HandButtonsUI>();
            ui?.RebuildFromLocalHand();
        }

        Dictionary<ulong, int> SumDictionaries(IReadOnlyDictionary<ulong, int> a, IReadOnlyDictionary<ulong, int> b)
        {
            var result = new Dictionary<ulong, int>(a.Count + b.Count);

            foreach (var (k, v) in a)
                result[k] = v;

            foreach (var (k, v) in b)
                result[k] = result.TryGetValue(k, out var existing) ? existing + v : v;

            return result;
        }
        
        //build decks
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

        //packet generation
        private static FixedString512Bytes Pack(IEnumerable<string> names) =>
            new(string.Join("|", names));

        //calc total pyramid cards
        private static int TotalCardCount(int layers) => layers * (layers + 1) / 2;

        //calc current layer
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

        //get rank of card
        private static string RankOf(string cardName)
        {
            if (string.IsNullOrEmpty(cardName)) return "";
            return cardName.Length >= 3 ? cardName[..^1] : cardName[..1];
        }

        //convert rank to value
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
    }
}

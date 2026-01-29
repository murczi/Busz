using System;
using System.Collections.Generic;
using Enums;
using Structs;
using UI;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Network
{
    public sealed class BusGameState : NetworkBehaviour
    {
        private BusUI _busUI = null!;
        private BusGuessUI _busGuessUI = null!;

        private Stack<string> _stops = new();
        private LobbyState _lobby = null!;
        private BusGuessTypes _guess;
        private int _layerCount;
        private ulong _loserId;
        private string _revealedRank = null!;
        private int _prevRank;
        private string _revealedSuit = null!;
        private readonly HashSet<ulong> _revealDone = new();

        public override void OnNetworkSpawn()
        {
            _busUI = FindAnyObjectByType<BusUI>();
            _busGuessUI = FindAnyObjectByType<BusGuessUI>();
            _lobby = FindAnyObjectByType<LobbyState>();

            if (!ValidateLobby()) return;

            _layerCount = _lobby.LayerCount.Value;
            _loserId = _lobby.LoserId.Value;

            DealCards();
        }

        private bool _dealt;

        private void DealCards()
        {
            if (_dealt) return;
            _dealt = true;
            if (!ValidateLobby()) return;

            var deck = BuildShuffledDeck(new System.Random(Environment.TickCount));

            DealStops(deck);
        }

        private void DealStops(Stack<string> deck)
        {
            _stops = new Stack<string>(_layerCount);
            for (var i = 0; i < _layerCount; i++)
                _stops.Push(deck.Pop());
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void SubmitGuessRpc(int busGuessType)
        {
            if (!IsServer) return;
            if (!ValidateLobby()) return;

            _guess = (BusGuessTypes)busGuessType;
            Debug.Log(_guess.ToString());

            RevealNext();
        }

        private void RevealNext()
        {
            if (_stops.Count == 0)
            {
                //WinState();
                return;
            }

            var poppedSoFar = _layerCount - _stops.Count;

            var revealedName = _stops.Pop();

            DoRevealRpc(new FixedString32Bytes(revealedName), poppedSoFar);

            _revealedRank = RankOf(revealedName);
            _revealedSuit = SuitOf(revealedName);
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
            ResolveRound(senderId);
        }

        private bool _first = true;

        private void ResolveRound(ulong id)
        {
            BusGuessTypes revealedToGuessType = BusGuessTypes.None;

            if (_first)
            {
                revealedToGuessType = _revealedSuit switch
                {
                    "H" or "D" => BusGuessTypes.Red,
                    "C" or "S" => BusGuessTypes.Black,
                    _ => revealedToGuessType
                };
                _first = false;
            }
            else
            {
                var revealedValue = RankToValue(_revealedRank);

                revealedToGuessType =
                    _prevRank > revealedValue ? BusGuessTypes.Lower :
                    _prevRank < revealedValue ? BusGuessTypes.Higher :
                    BusGuessTypes.Same;
            }


            if (revealedToGuessType == BusGuessTypes.None)
            {
                Debug.LogError("BusGameState: revealedToGuessType = BusGuessTypes.None.");
                return;
            }

            if (revealedToGuessType == _guess)
            {
                _prevRank = RankToValue(_revealedRank);
                Debug.Log("CorrectGuess");

                DoGuessUIRpc(new RpcParams
                {
                    Send = new RpcSendParams
                    {
                        Target = NetworkManager.RpcTarget.Single(id, RpcTargetUse.Temp)
                    }
                });

                return;
            }

            RestartRpc();
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void RestartRpc()
        {
            if (!IsServer) return;
            if (!ValidateLobby()) return;

            NetworkManager.SceneManager.LoadScene("BusScene", LoadSceneMode.Single);
        }

        [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
        private void DoGuessUIRpc(RpcParams rpcParams)
        {
            _busGuessUI.Enable();
        }

        [Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server)]
        private void DoRevealRpc(FixedString32Bytes cardName, int revealIndex)
        {
            //Disable
            _busGuessUI.Disable();

            //Enable
            _busUI.Reveal(cardName.ToString(), revealIndex);
        }

        private static readonly string[] Suits = { "H", "D", "C", "S" };
        private static readonly string[] Ranks = { "A", "2", "3", "4", "5", "6", "7", "8", "9", "10", "J", "Q", "K" };

        private static Stack<string> BuildShuffledDeck(System.Random rng)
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

        private static string RankOf(string cardName)
        {
            if (string.IsNullOrEmpty(cardName)) return "";
            return cardName.Length >= 3 ? cardName[..^1] : cardName[..1];
        }

        private static int RankToValue(string rank)
        {
            var rankIndex = rank switch
            {
                "2" => 2,
                "3" => 3,
                "4" => 4,
                "5" => 5,
                "6" => 6,
                "7" => 7,
                "8" => 8,
                "9" => 9,
                "10" => 10,
                "J" => 11,
                "Q" => 12,
                "K" => 13,
                "A" => 14,
                _ => -1
            };
            return rankIndex;
        }

        private static string SuitOf(string cardName)
        {
            return string.IsNullOrEmpty(cardName) ? "" : cardName[1..];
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
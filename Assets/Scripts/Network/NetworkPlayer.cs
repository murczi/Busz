#nullable enable
using Enums;
using Structs;
using Unity.Netcode;

namespace Network
{
    public sealed class NetworkPlayer : NetworkBehaviour
    {
        public void SubmitGuess(string rank)
        {
            var gs = FindAnyObjectByType<GameState>();
            if (gs == null) return;
            gs.SubmitGuessRpc(new string(rank));
        }

        public void SubmitBusGuess(BusGuessTypes type)
        {
            var gs = FindAnyObjectByType<BusGameState>();
            if (gs == null) return;
            gs.SubmitGuessRpc((int)type);
        }
    }
}
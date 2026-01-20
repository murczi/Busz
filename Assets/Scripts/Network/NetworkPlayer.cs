#nullable enable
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

    }
}
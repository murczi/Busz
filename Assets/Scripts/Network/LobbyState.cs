#nullable enable
using Registries;
using Structs;
using Unity.Netcode;
using UnityEngine.SceneManagement;

namespace Network
{
    public sealed class LobbyState : NetworkBehaviour
    {
        public NetworkList<PlayerEntry> Players { get; } = new();

        public NetworkVariable<int> LayerCount =
            new(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public NetworkVariable<ulong> LoserId =
            new(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void SetLayerCountRpc(int layerCount)
        {
            if (!IsServer) return;
            LayerCount.Value = layerCount;
        }

        private void Awake()
        {
            DontDestroyOnLoad(gameObject);
        }

        public override void OnNetworkSpawn()
        {
            if (!IsServer) return;

            NetworkManager.OnClientConnectedCallback += OnClientConnected;
            NetworkManager.OnClientDisconnectCallback += OnClientDisconnected;
        }

        public override void OnNetworkDespawn()
        {
            if (!IsServer) return;

            NetworkManager.OnClientConnectedCallback -= OnClientConnected;
            NetworkManager.OnClientDisconnectCallback -= OnClientDisconnected;
        }

        [ServerRpc(InvokePermission = RpcInvokePermission.Everyone)]
        public void StartGameServerRpc()
        {
            if (!IsServer) return;
            NetworkManager.SceneManager.LoadScene("GameScene", LoadSceneMode.Single);
        }

        private void OnClientConnected(ulong clientId)
        {
            var name = NameRegistry.Get(clientId);
            Players.Add(new PlayerEntry(clientId, name));
        }

        private void OnClientDisconnected(ulong clientId)
        {
            NameRegistry.Remove(clientId);

            for (var i = Players.Count - 1; i >= 0; i--)
            {
                if (Players[i].ClientId == clientId)
                    Players.RemoveAt(i);
            }
        }
    }
}
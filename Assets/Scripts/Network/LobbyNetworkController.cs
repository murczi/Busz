#nullable enable
using System.Text;
using Enums;
using Structs;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace Network
{
    public sealed class LobbyNetworkController : MonoBehaviour
    {
        private void Start()
        {
            var nm = NetworkManager.Singleton;
            if (nm == null) return;

            var transport = nm.GetComponent<UnityTransport>();
            if (transport == null) return;

            var payload = new ConnectionPayload { PlayerName = SessionType.PlayerName };
            nm.NetworkConfig.ConnectionData = Encoding.UTF8.GetBytes(JsonUtility.ToJson(payload));

            switch (SessionType.StartMode)
            {
                case ConnectionMode.Host:
                    transport.SetConnectionData("0.0.0.0", SessionType.Port);
                    nm.StartHost();
                    break;
                case ConnectionMode.Client:
                    transport.SetConnectionData(SessionType.HostIp, SessionType.Port);
                    nm.StartClient();
                    break;
            }

            SessionType.StartMode = ConnectionMode.None;
        }
    
    
    }
}
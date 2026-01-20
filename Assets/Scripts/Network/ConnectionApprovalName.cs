#nullable enable
using System.Text;
using Registries;
using Structs;
using Unity.Netcode;
using UnityEngine;

namespace Network
{
    public sealed class ConnectionApprovalName : MonoBehaviour
    {
        private void Awake()
        {
            var nm = NetworkManager.Singleton;
            if (nm == null) return;

            nm.ConnectionApprovalCallback += Approval;
        }

        private void OnDestroy()
        {
            var nm = NetworkManager.Singleton;
            if (nm == null) return;

            nm.ConnectionApprovalCallback -= Approval;
        }

        private void Approval(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            response.Approved = true;
            response.CreatePlayerObject = true;
            response.Pending = false;

            var json = Encoding.UTF8.GetString(request.Payload);
            var payload = JsonUtility.FromJson<ConnectionPayload>(json);

            response.PlayerPrefabHash = null;

            NameRegistry.Set(request.ClientNetworkId, payload.PlayerName);
        }

    }
}

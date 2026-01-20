using System;
using Unity.Collections;
using Unity.Netcode;

namespace Structs
{
    public struct PlayerEntry : INetworkSerializable, IEquatable<PlayerEntry>
    {
        public ulong ClientId;
        public FixedString32Bytes Name;

        public PlayerEntry(ulong clientId, FixedString32Bytes name)
        {
            ClientId = clientId;
            Name = name;
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref ClientId);
            serializer.SerializeValue(ref Name);
        }

        public bool Equals(PlayerEntry other) => ClientId == other.ClientId;
    }
}
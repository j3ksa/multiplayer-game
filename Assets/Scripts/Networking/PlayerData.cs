using System;
using Unity.Collections;
using Unity.Netcode;

namespace MultiplayerGame.Networking
{
    /// <summary>
    /// Network-serializable struct representing a connected player's session information.
    /// </summary>
    public struct PlayerData : INetworkSerializable, IEquatable<PlayerData>
    {
        public ulong ClientId;
        public FixedString64Bytes PlayerName;
        public bool IsReady;
        public bool IsHost;
        public byte TeamSlot;

        public PlayerData(ulong clientId, string playerName, bool isReady = false, bool isHost = false, byte teamSlot = 0)
        {
            ClientId = clientId;
            PlayerName = new FixedString64Bytes(playerName);
            IsReady = isReady;
            IsHost = isHost;
            TeamSlot = teamSlot;
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref ClientId);
            serializer.SerializeValue(ref PlayerName);
            serializer.SerializeValue(ref IsReady);
            serializer.SerializeValue(ref IsHost);
            serializer.SerializeValue(ref TeamSlot);
        }

        public bool Equals(PlayerData other)
        {
            return ClientId == other.ClientId &&
                   PlayerName.Equals(other.PlayerName) &&
                   IsReady == other.IsReady &&
                   IsHost == other.IsHost &&
                   TeamSlot == other.TeamSlot;
        }

        public override bool Equals(object obj)
        {
            return obj is PlayerData other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(ClientId, PlayerName, IsReady, IsHost, TeamSlot);
        }

        public override string ToString()
        {
            return $"Player [{ClientId}] '{PlayerName}' (Ready: {IsReady}, Host: {IsHost}, Team: {TeamSlot})";
        }
    }
}

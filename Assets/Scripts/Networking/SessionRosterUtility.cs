using Unity.Netcode;

namespace MultiplayerGame.Networking
{
    /// <summary>
    /// Maps connected clients to roster spawn slots (0 = blue / host, 1 = red / client).
    /// </summary>
    public static class SessionRosterUtility
    {
        public static int GetTeamSlotForClient(ulong clientId)
        {
            if (SessionManager.Instance == null)
            {
                return -1;
            }

            for (int i = 0; i < SessionManager.Instance.Players.Count; i++)
            {
                PlayerData player = SessionManager.Instance.Players[i];
                if (player.ClientId != clientId)
                {
                    continue;
                }

                return player.IsHost ? 0 : 1;
            }

            return -1;
        }

        public static int GetLocalTeamSlot()
        {
            if (NetworkManager.Singleton == null)
            {
                return 0;
            }

            int slot = GetTeamSlotForClient(NetworkManager.Singleton.LocalClientId);
            return slot < 0 ? 0 : slot;
        }

        public static string GetLocalDisplayName()
        {
            if (SessionManager.Instance == null || NetworkManager.Singleton == null)
            {
                return "Player";
            }

            ulong localId = NetworkManager.Singleton.LocalClientId;
            for (int i = 0; i < SessionManager.Instance.Players.Count; i++)
            {
                PlayerData player = SessionManager.Instance.Players[i];
                if (player.ClientId == localId)
                {
                    return player.PlayerName.ToString();
                }
            }

            return "Player";
        }
    }
}
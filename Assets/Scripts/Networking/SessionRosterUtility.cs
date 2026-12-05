using Unity.Netcode;

namespace MultiplayerGame.Networking
{
    /// <summary>
    /// Maps connected clients to team spawn slots (0 = blue castle roof, 1 = red castle roof).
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

                return player.TeamSlot > 0 ? 1 : 0;
            }

            return -1;
        }

        public static string GetTeamLabel(int teamSlot)
        {
            return teamSlot == 0 ? "Blue" : "Red";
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
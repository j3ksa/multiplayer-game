using MultiplayerGame.Gameplay;
using MultiplayerGame.Networking;
using Unity.Netcode;
using UnityEngine;

namespace MultiplayerGame.UI
{
    /// <summary>
    /// Post-match summary with host-controlled rematch and return-to-lobby actions.
    /// </summary>
    public class MatchResultsUI : MonoBehaviour
    {
        [SerializeField] private int windowWidth = 480;
        [SerializeField] private int windowHeight = 420;

        private void OnGUI()
        {
            if (MatchEndController.Instance == null || !MatchEndController.Instance.IsMatchEnded)
            {
                return;
            }

            if (NetworkManager.Singleton == null)
            {
                return;
            }

            float x = (Screen.width - windowWidth) * 0.5f;
            float y = (Screen.height - windowHeight) * 0.5f;
            GUILayout.BeginArea(new Rect(x, y, windowWidth, windowHeight), "Match Results", GUI.skin.window);
            GUILayout.BeginVertical();

            DrawOutcomeHeader();
            GUILayout.Space(8);
            DrawStats();
            GUILayout.Space(12);
            DrawActions();

            GUILayout.EndVertical();
            GUILayout.EndArea();
        }

        private void DrawOutcomeHeader()
        {
            MatchEndController end = MatchEndController.Instance;
            int localSlot = ResolveLocalTeamSlot();
            byte winner = end.WinningTeamSlot;

            if (winner == MatchEndController.DrawTeamSlot)
            {
                ImGuiUi.LabelBold("Draw — equal castle HP after all waves.");
            }
            else if (winner == localSlot)
            {
                ImGuiUi.LabelColored("Victory!", NetworkPlayerPresentation.GetTeamColor(localSlot));
            }
            else
            {
                ImGuiUi.LabelColored("Defeat", Color.gray);
                string winnerLabel = winner == 0 ? "Blue team wins." : "Red team wins.";
                GUILayout.Label(winnerLabel);
            }

            string reason = end.EndReason == MatchEndReason.CastleDestroyed
                ? "A castle was destroyed."
                : "All waves completed — higher castle HP wins.";
            ImGuiUi.LabelMuted(reason);
        }

        private void DrawStats()
        {
            MatchEndController end = MatchEndController.Instance;
            ImGuiUi.LabelBold("Summary");
            GUILayout.Label($"Blue castle HP: {end.FinalBlueCastleHealth}");
            GUILayout.Label($"Red castle HP: {end.FinalRedCastleHealth}");
            GUILayout.Label($"Waves reached: {end.FinalWaveReached}");

            PlayerWeapon weapon = ResolveLocalPlayerWeapon();
            if (weapon != null)
            {
                GUILayout.Space(4);
                GUILayout.Label($"Your coins: {weapon.Coins} | Bow level: {weapon.BowLevel}");
            }
        }

        private void DrawActions()
        {
            bool isHost = NetworkManager.Singleton.IsHost;

            if (isHost)
            {
                ImGuiUi.LabelBold("Host actions");
                if (GUILayout.Button("Restart Match (same arena)", GUILayout.Height(36)))
                {
                    MatchEndController.Instance?.RequestRematchFromHost();
                }

                if (GUILayout.Button("Return to Lobby", GUILayout.Height(32)))
                {
                    MatchEndController.Instance?.RequestReturnToLobbyFromHost();
                }

                ImGuiUi.LabelMuted("Next level: not available in this build (single arena).");
            }
            else
            {
                ImGuiUi.LabelMuted("Waiting for the host to restart or return to lobby...");
            }

            GUILayout.Space(8);
            if (GUILayout.Button("Leave Session", GUILayout.Height(28)))
            {
                if (LobbyUI.Instance != null)
                {
                    LobbyUI.Instance.LeaveLobby();
                }
            }
        }

        private static int ResolveLocalTeamSlot()
        {
            if (SessionManager.Instance == null || NetworkManager.Singleton == null)
            {
                return 0;
            }

            ulong localId = NetworkManager.Singleton.LocalClientId;
            for (int i = 0; i < SessionManager.Instance.Players.Count; i++)
            {
                if (SessionManager.Instance.Players[i].ClientId == localId)
                {
                    return Mathf.Clamp(i, 0, 1);
                }
            }

            return 0;
        }

        private static PlayerWeapon ResolveLocalPlayerWeapon()
        {
            if (NetworkManager.Singleton == null || NetworkManager.Singleton.LocalClient == null)
            {
                return null;
            }

            NetworkObject playerObj = NetworkManager.Singleton.LocalClient.PlayerObject;
            return playerObj != null ? playerObj.GetComponent<PlayerWeapon>() : null;
        }
    }
}
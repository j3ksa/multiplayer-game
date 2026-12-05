using MultiplayerGame.Gameplay;
using MultiplayerGame.Networking;
using Unity.Netcode;
using UnityEngine;

namespace MultiplayerGame.UI
{
    /// <summary>
    /// ESC pause overlay during active gameplay (local input lock only).
    /// </summary>
    public class GameplayPauseMenu : MonoBehaviour
    {
        [SerializeField] private int windowWidth = 320;
        [SerializeField] private int windowHeight = 200;

        private void Update()
        {
            if (!CanPause())
            {
                if (GameplayPauseState.IsPaused)
                {
                    SetPaused(false);
                }

                return;
            }

            if (UnityEngine.Input.GetKeyDown(KeyCode.Escape))
            {
                SetPaused(!GameplayPauseState.IsPaused);
            }
        }

        private void OnGUI()
        {
            if (!GameplayPauseState.IsPaused)
            {
                return;
            }

            ImGuiUi.DrawScreenDim(0.55f);

            float x = (Screen.width - windowWidth) * 0.5f;
            float y = (Screen.height - windowHeight) * 0.5f;
            ImGuiUi.BeginOpaqueWindowArea(new Rect(x, y, windowWidth, windowHeight), "Paused");
            GUILayout.BeginVertical();

            ImGuiUi.LabelBold("Game Paused");
            GUILayout.Space(10);

            if (GUILayout.Button("Resume", GUILayout.Height(36)))
            {
                SetPaused(false);
            }

            if (GUILayout.Button("Quit Game", GUILayout.Height(32)))
            {
                SetPaused(false);
                if (LobbyUI.Instance != null)
                {
                    LobbyUI.Instance.LeaveLobby();
                }
                else if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
                {
                    NetworkManager.Singleton.Shutdown();
                }
            }

            GUILayout.EndVertical();
            ImGuiUi.EndOpaqueWindowArea();
        }

        private static bool CanPause()
        {
            if (SessionManager.Instance == null || !SessionManager.Instance.IsMatchStarted)
            {
                return false;
            }

            if (MatchEndController.Instance != null && MatchEndController.Instance.IsMatchEnded)
            {
                return false;
            }

            if (NetworkManager.Singleton == null)
            {
                return false;
            }

            return NetworkManager.Singleton.IsClient || NetworkManager.Singleton.IsServer;
        }

        private static void SetPaused(bool paused)
        {
            GameplayPauseState.SetPaused(paused);
            if (paused)
            {
                NetworkPlayerPresentation.EnableLocalGameplayView(false);
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            else if (SessionManager.Instance != null && SessionManager.Instance.IsMatchStarted)
            {
                NetworkPlayerPresentation.EnableLocalGameplayView(true);
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }
    }
}
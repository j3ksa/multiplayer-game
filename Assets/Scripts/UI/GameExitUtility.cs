using MultiplayerGame.Gameplay;
using MultiplayerGame.Networking;
using Unity.Netcode;
using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
#endif

namespace MultiplayerGame.UI
{
    /// <summary>
    /// Leaves multiplayer session and exits the player build or Unity Play Mode.
    /// </summary>
    public static class GameExitUtility
    {
        public static void QuitToDesktop()
        {
            DisconnectActiveSession();
            GameplayPauseState.SetPaused(false);

#if UNITY_EDITOR
            EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        public static void DisconnectActiveSession()
        {
            GameplayPauseState.SetPaused(false);

            if (LANDiscoveryManager.Instance != null)
            {
                LANDiscoveryManager.Instance.StopAll();
            }

            if (NetworkBootstrap.Instance != null)
            {
                NetworkBootstrap.Instance.Shutdown();
                return;
            }

            if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
            {
                NetworkManager.Singleton.Shutdown();
            }
        }
    }
}
using MultiplayerGame.Gameplay;
using MultiplayerGame.Networking;
using Unity.Netcode;
using UnityEngine;

namespace MultiplayerGame.UI
{
    /// <summary>
    /// Minimal in-match HUD (wave info + crosshair) with IMGUI fallback.
    /// </summary>
    public class GameplayHUD : MonoBehaviour
    {
        [SerializeField] private WaveSpawner waveSpawner;
        [SerializeField] private bool showCrosshair = true;

        private void Update()
        {
            if (waveSpawner == null && SessionManager.Instance != null)
            {
                waveSpawner = SessionManager.Instance.GetComponent<WaveSpawner>();
            }
        }

        private void OnGUI()
        {
            if (SessionManager.Instance == null || !SessionManager.Instance.IsMatchStarted)
            {
                return;
            }

            if (NetworkManager.Singleton == null)
            {
                return;
            }

            GUILayout.BeginArea(new Rect(12, 12, 280, 80), GUI.skin.box);
            GUILayout.Label("<b>In match</b>");

            if (waveSpawner != null)
            {
                int wave = waveSpawner.CurrentWaveDisplay;
                int alive = waveSpawner.EnemiesAlive;
                if (wave > 0)
                {
                    GUILayout.Label($"Wave: {wave} | Enemies: {alive}");
                }
                else
                {
                    GUILayout.Label("Starting waves...");
                }
            }

            GUILayout.EndArea();

            if (showCrosshair && IsLocalPlayerSpawned())
            {
                float size = 8f;
                float cx = Screen.width * 0.5f;
                float cy = Screen.height * 0.5f;
                GUI.DrawTexture(new Rect(cx - size * 0.5f, cy - 1, size, 2), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(cx - 1, cy - size * 0.5f, 2, size), Texture2D.whiteTexture);
            }
        }

        private static bool IsLocalPlayerSpawned()
        {
            if (NetworkManager.Singleton == null)
            {
                return false;
            }

            return NetworkManager.Singleton.LocalClient != null
                   && NetworkManager.Singleton.LocalClient.PlayerObject != null;
        }
    }
}
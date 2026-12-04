using MultiplayerGame.Gameplay;
using MultiplayerGame.Networking;
using Unity.Netcode;
using UnityEngine;

namespace MultiplayerGame.UI
{
    /// <summary>
    /// In-match HUD: castle health, wave info, crosshair (IMGUI).
    /// </summary>
    public class GameplayHUD : MonoBehaviour
    {
        private const float PanelWidth = 290f;

        [SerializeField] private WaveSpawner waveSpawner;
        [SerializeField] private bool showCrosshair = true;

        private bool externalUi;

        /// <summary>
        /// Switches off the IMGUI HUD because another UI (Age of Chess UI Toolkit) draws it.
        /// </summary>
        public void UseExternalUI()
        {
            externalUi = true;
        }

        public WaveSpawner WaveSpawner => waveSpawner;

        private void Update()
        {
            if (waveSpawner == null && SessionManager.Instance != null)
            {
                waveSpawner = SessionManager.Instance.GetComponent<WaveSpawner>();
            }
        }

        private void OnGUI()
        {
            if (externalUi)
            {
                return;
            }

            if (SessionManager.Instance == null || !SessionManager.Instance.IsMatchStarted)
            {
                return;
            }

            if (NetworkManager.Singleton == null)
            {
                return;
            }

            GUILayout.BeginArea(new Rect(12, 12, PanelWidth, Screen.height - 24f));
            GUILayout.BeginVertical(GUI.skin.box, GUILayout.Width(PanelWidth));

            DrawCastleHealthPanel();
            GUILayout.Space(8);
            DrawWavePanel();
            GUILayout.Space(8);
            DrawBowEconomyPanel();

            GUILayout.EndVertical();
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

        private void DrawCastleHealthPanel()
        {
            int castleIndex = ResolveLocalCastleIndex();
            Color teamColor = NetworkPlayerPresentation.GetTeamColor(castleIndex);
            string teamLabel = castleIndex == 0 ? "Blue Castle" : "Red Castle";

            ImGuiUi.LabelBold($"{teamLabel} HP");

            float fill = 0f;
            int current = 0;
            int max = 100;
            if (CastleHealthManager.Instance != null)
            {
                fill = CastleHealthManager.Instance.GetCastleHealthNormalized(castleIndex);
                current = CastleHealthManager.Instance.GetCastleHealth(castleIndex);
                max = CastleHealthManager.Instance.MaxCastleHealth;
            }

            GUILayout.Label($"{current} / {max}");
            Rect barRect = GUILayoutUtility.GetRect(PanelWidth - 24f, 22f);
            ImGuiUi.DrawFilledBar(barRect, fill, teamColor);
        }

        private void DrawWavePanel()
        {
            if (waveSpawner == null)
            {
                GUILayout.Label("Starting waves...");
                return;
            }

            int wave = waveSpawner.CurrentWaveDisplay;
            int total = waveSpawner.TotalWaves;

            if (wave <= 0)
            {
                GUILayout.Label("Starting waves...");
                return;
            }

            int localCastle = ResolveLocalCastleIndex();
            int attackerSlot = MinionWaveUtility.GetAttackerTeamSlot(localCastle);
            int threats = MinionWaveUtility.CountLivingMinions(attackerSlot);
            int perTeam = waveSpawner.GetEnemiesPerTeamForWave(wave - 1);

            ImGuiUi.LabelBold($"Wave {wave} / {total}");
            GUILayout.Label($"Minions attacking you: {threats}");
            GUILayout.Label($"Spawned per team this wave: {perTeam}");
        }

        private static void DrawBowEconomyPanel()
        {
            PlayerWeapon weapon = ResolveLocalPlayerWeapon();
            if (weapon == null)
            {
                return;
            }

            Color prevColor = GUI.color;
            GUI.color = new Color(1f, 0.86f, 0.25f);
            ImGuiUi.LabelBold($"Coins: {weapon.Coins}");
            GUI.color = prevColor;

            string levelSuffix = weapon.IsMaxBowLevel ? " (MAX)" : string.Empty;
            GUILayout.Label($"Bow Lv.{weapon.BowLevel}{levelSuffix} | DMG: {weapon.CurrentMinDamage}-{weapon.CurrentMaxDamage}");

            if (!weapon.IsMaxBowLevel)
            {
                GUI.color = weapon.CanAffordUpgrade
                    ? new Color(0.45f, 1f, 0.45f)
                    : new Color(0.75f, 0.75f, 0.75f);
                GUILayout.Label($"[E] Upgrade Bow ({weapon.NextUpgradeCost} coins)");
                GUI.color = prevColor;
            }
        }

        internal static PlayerWeapon ResolveLocalPlayerWeapon()
        {
            if (NetworkManager.Singleton == null || NetworkManager.Singleton.LocalClient == null)
            {
                return null;
            }

            NetworkObject playerObj = NetworkManager.Singleton.LocalClient.PlayerObject;
            return playerObj != null ? playerObj.GetComponent<PlayerWeapon>() : null;
        }

        internal static int ResolveLocalCastleIndex()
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

        internal static bool IsLocalPlayerSpawned()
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
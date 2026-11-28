// Scene setup (Inspector):
// 1. Create "GameplaySystems" with NetworkObject + SessionManager + GameplayMatchController + WaveSpawner.
// 2. Do NOT parent GameplaySystems under NetworkManager.
// 3. Add SpawnPoints with TowerSpawnRegistry (player + enemy spawn transforms).
// 4. Assign WaveSpawner enemy prefab reference.

using MultiplayerGame.Networking;
using MultiplayerGame.UI;
using Unity.Netcode;
using UnityEngine;

namespace MultiplayerGame.Gameplay
{
    /// <summary>
    /// Bridges session match start to player spawn and wave systems.
    /// </summary>
    [RequireComponent(typeof(SessionManager))]
    public class GameplayMatchController : NetworkBehaviour
    {
        [SerializeField] private WaveSpawner waveSpawner;
        [SerializeField] private GameObject[] disableOnMatchStart;

        private SessionManager sessionManager;
        private bool gameplayStartedLocally;

        private void Awake()
        {
            sessionManager = GetComponent<SessionManager>();
            if (waveSpawner == null)
            {
                waveSpawner = GetComponent<WaveSpawner>();
            }
        }

        public override void OnNetworkSpawn()
        {
            sessionManager.OnMatchStarted += HandleMatchStarted;
            sessionManager.OnGameplayBegan += HandleGameplayBegan;

            if (sessionManager.IsMatchStarted)
            {
                HandleGameplayBegan();
            }
        }

        public override void OnNetworkDespawn()
        {
            if (sessionManager != null)
            {
                sessionManager.OnMatchStarted -= HandleMatchStarted;
                sessionManager.OnGameplayBegan -= HandleGameplayBegan;
            }
        }

        private void HandleMatchStarted()
        {
            if (IsServer)
            {
                PlayerSpawnService.Reset();
                PlayerSpawnService.SpawnAllConnectedPlayers();
                if (waveSpawner != null)
                {
                    waveSpawner.StartMatchWaves();
                }
            }
        }

        private void HandleGameplayBegan()
        {
            if (gameplayStartedLocally)
            {
                return;
            }

            gameplayStartedLocally = true;
            HideLobbyAndMenu();

            if (disableOnMatchStart != null)
            {
                for (int i = 0; i < disableOnMatchStart.Length; i++)
                {
                    if (disableOnMatchStart[i] != null)
                    {
                        disableOnMatchStart[i].SetActive(false);
                    }
                }
            }
        }

        private static void HideLobbyAndMenu()
        {
            if (ConnectionHUD.Instance != null)
            {
                ConnectionHUD.Instance.SetMenuVisible(false);
            }

            if (LobbyUI.Instance != null)
            {
                LobbyUI.Instance.ForceHideLobby();
            }
        }
    }
}
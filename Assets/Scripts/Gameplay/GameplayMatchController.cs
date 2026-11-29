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
        private bool hostGameplayStarted;

        private void Awake()
        {
            sessionManager = GetComponent<SessionManager>();
            if (waveSpawner == null)
            {
                waveSpawner = GetComponent<WaveSpawner>();
            }

            if (sessionManager != null)
            {
                sessionManager.OnMatchStarted += HandleMatchStarted;
                sessionManager.OnGameplayBegan += HandleGameplayBegan;
            }
        }

        public override void OnNetworkSpawn()
        {
            if (sessionManager != null && sessionManager.IsMatchStarted)
            {
                HandleGameplayBegan();
            }
        }

        private void OnDestroy()
        {
            if (sessionManager != null)
            {
                sessionManager.OnMatchStarted -= HandleMatchStarted;
                sessionManager.OnGameplayBegan -= HandleGameplayBegan;
            }
        }

        private void HandleMatchStarted()
        {
            StartHostGameplay();
        }

        private void HandleGameplayBegan()
        {
            StartHostGameplay();

            if (gameplayStartedLocally)
            {
                return;
            }

            gameplayStartedLocally = true;
            TeamBaseVisuals.ApplyMatchBaseColors();
            DisableSceneMainCamera();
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

        private void StartHostGameplay()
        {
            if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer || hostGameplayStarted)
            {
                return;
            }

            hostGameplayStarted = true;
            var castleHealth = GetComponent<CastleHealthManager>();
            if (castleHealth != null)
            {
                castleHealth.ResetForMatch();
            }

            PlayerSpawnService.Reset();
            PlayerSpawnService.SpawnAllConnectedPlayers();
            if (waveSpawner != null)
            {
                waveSpawner.StartMatchWaves();
            }
            else
            {
                Debug.LogError("[GameplayMatchController] WaveSpawner is not assigned.");
            }
        }

        private static void DisableSceneMainCamera()
        {
            Camera main = Camera.main;
            if (main == null)
            {
                return;
            }

            if (main.GetComponentInParent<NetworkObject>() != null)
            {
                return;
            }

            main.enabled = false;
            AudioListener listener = main.GetComponent<AudioListener>();
            if (listener != null)
            {
                listener.enabled = false;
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
using System;
using MultiplayerGame.Networking;
using Unity.Netcode;
using UnityEngine;

namespace MultiplayerGame.Gameplay
{
    public enum MatchEndReason : byte
    {
        None = 0,
        CastleDestroyed = 1,
        AllWavesSurvived = 2,
    }

    /// <summary>
    /// Host-authoritative match end: castle defeat, wave survival tie-break, rematch and return-to-lobby.
    /// </summary>
    public class MatchEndController : NetworkBehaviour
    {
        public const byte NoWinnerTeamSlot = byte.MaxValue;
        public const byte DrawTeamSlot = 254;

        public static MatchEndController Instance { get; private set; }

        private readonly NetworkVariable<bool> matchEnded = new NetworkVariable<bool>(
            false,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        private readonly NetworkVariable<byte> winningTeamSlot = new NetworkVariable<byte>(
            NoWinnerTeamSlot,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        private readonly NetworkVariable<byte> endReasonValue = new NetworkVariable<byte>(
            (byte)MatchEndReason.None,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        private readonly NetworkVariable<int> finalBlueCastleHealth = new NetworkVariable<int>(
            0,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        private readonly NetworkVariable<int> finalRedCastleHealth = new NetworkVariable<int>(
            0,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        private readonly NetworkVariable<int> finalWaveReached = new NetworkVariable<int>(
            0,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        public event Action OnMatchEnded;

        public bool IsMatchEnded => matchEnded.Value;
        public byte WinningTeamSlot => winningTeamSlot.Value;
        public MatchEndReason EndReason => (MatchEndReason)endReasonValue.Value;
        public int FinalBlueCastleHealth => finalBlueCastleHealth.Value;
        public int FinalRedCastleHealth => finalRedCastleHealth.Value;
        public int FinalWaveReached => finalWaveReached.Value;

        private WaveSpawner waveSpawner;
        private CastleHealthManager castleHealth;
        private GameplayMatchController matchController;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                return;
            }

            Instance = this;
        }

        public override void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public override void OnNetworkSpawn()
        {
            waveSpawner = GetComponent<WaveSpawner>();
            castleHealth = GetComponent<CastleHealthManager>();
            matchController = GetComponent<GameplayMatchController>();

            if (castleHealth != null)
            {
                castleHealth.OnCastleDefeated += HandleCastleDefeated;
            }

            matchEnded.OnValueChanged += HandleMatchEndedChanged;
        }

        public override void OnNetworkDespawn()
        {
            if (castleHealth != null)
            {
                castleHealth.OnCastleDefeated -= HandleCastleDefeated;
            }

            matchEnded.OnValueChanged -= HandleMatchEndedChanged;
        }

        private void HandleMatchEndedChanged(bool previous, bool current)
        {
            if (current)
            {
                OnMatchEnded?.Invoke();
                ApplyMatchEndPresentationClientSide();
            }
        }

        private void HandleCastleDefeated(int defeatedCastleIndex)
        {
            if (!IsServer || matchEnded.Value)
            {
                return;
            }

            byte winner = defeatedCastleIndex == 0 ? (byte)1 : (byte)0;
            FinalizeMatchServer(winner, MatchEndReason.CastleDestroyed);
        }

        public void TryFinalizeAfterAllWavesServer()
        {
            if (!IsServer || matchEnded.Value)
            {
                return;
            }

            if (castleHealth == null)
            {
                return;
            }

            int blueHp = castleHealth.GetCastleHealth(0);
            int redHp = castleHealth.GetCastleHealth(1);
            byte winner;
            if (blueHp > redHp)
            {
                winner = 0;
            }
            else if (redHp > blueHp)
            {
                winner = 1;
            }
            else
            {
                winner = DrawTeamSlot;
            }

            FinalizeMatchServer(winner, MatchEndReason.AllWavesSurvived);
        }

        private void FinalizeMatchServer(byte winnerTeam, MatchEndReason reason)
        {
            if (!IsServer || matchEnded.Value)
            {
                return;
            }

            if (waveSpawner != null)
            {
                waveSpawner.StopWaves();
            }

            MatchFlowCleanup.DespawnAllNetworkEnemies();

            if (castleHealth != null)
            {
                finalBlueCastleHealth.Value = castleHealth.GetCastleHealth(0);
                finalRedCastleHealth.Value = castleHealth.GetCastleHealth(1);
            }

            if (waveSpawner != null)
            {
                finalWaveReached.Value = waveSpawner.CurrentWaveDisplay;
            }

            winningTeamSlot.Value = winnerTeam;
            endReasonValue.Value = (byte)reason;
            matchEnded.Value = true;

            ReleaseGameplayControlsClientRpc();
            Debug.Log($"[MatchEndController] Match ended. Winner slot={winnerTeam}, reason={reason}");
        }

        public void RequestRematchFromHost()
        {
            if (!IsServer)
            {
                return;
            }

            if (!matchEnded.Value)
            {
                return;
            }

            matchEnded.Value = false;
            winningTeamSlot.Value = NoWinnerTeamSlot;
            endReasonValue.Value = (byte)MatchEndReason.None;

            MatchFlowCleanup.DespawnAllNetworkEnemies();
            if (waveSpawner != null)
            {
                waveSpawner.ResetForRematch();
            }

            if (castleHealth != null)
            {
                castleHealth.ResetForMatch();
            }

            MatchFlowCleanup.ResetAllPlayerEconomy();
            PlayerSpawnService.Reset();

            if (matchController != null)
            {
                matchController.RunRematchFromHost();
            }
            else
            {
                PlayerSpawnService.SpawnAllConnectedPlayers();
                PlayerSpawnService.TeleportAllConnectedPlayersToTeamRooftops();
                waveSpawner?.StartMatchWaves();
            }

            RestoreGameplayControlsClientRpc();
            Debug.Log("[MatchEndController] Rematch started.");
        }

        public void RequestReturnToLobbyFromHost()
        {
            if (!IsServer)
            {
                return;
            }

            matchEnded.Value = false;
            winningTeamSlot.Value = NoWinnerTeamSlot;
            endReasonValue.Value = (byte)MatchEndReason.None;

            MatchFlowCleanup.DespawnAllNetworkEnemies();
            waveSpawner?.StopWaves();
            waveSpawner?.ResetForRematch();

            if (matchController != null)
            {
                matchController.PrepareReturnToLobby();
            }

            SessionManager session = SessionManager.Instance;
            if (session != null)
            {
                session.ReturnToLobbyFromHost();
            }
        }

        [ClientRpc]
        private void ReleaseGameplayControlsClientRpc()
        {
            ApplyMatchEndPresentationClientSide();
        }

        [ClientRpc]
        private void RestoreGameplayControlsClientRpc()
        {
            NetworkPlayerPresentation.EnableLocalGameplayView(true);
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        private static void ApplyMatchEndPresentationClientSide()
        {
            NetworkPlayerPresentation.EnableLocalGameplayView(false);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        public void ResetMatchEndStateServer()
        {
            if (!IsServer)
            {
                return;
            }

            matchEnded.Value = false;
            winningTeamSlot.Value = NoWinnerTeamSlot;
            endReasonValue.Value = (byte)MatchEndReason.None;
            finalBlueCastleHealth.Value = 0;
            finalRedCastleHealth.Value = 0;
            finalWaveReached.Value = 0;
        }
    }

    internal static class MatchFlowCleanup
    {
        public static void DespawnAllNetworkEnemies()
        {
            if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer)
            {
                return;
            }

            var enemies = UnityEngine.Object.FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None);
            for (int i = 0; i < enemies.Length; i++)
            {
                EnemyHealth health = enemies[i];
                if (health == null || health.NetworkObject == null || !health.NetworkObject.IsSpawned)
                {
                    continue;
                }

                health.NetworkObject.Despawn(true);
            }
        }

        public static void ResetAllPlayerEconomy()
        {
            if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer)
            {
                return;
            }

            var weapons = UnityEngine.Object.FindObjectsByType<PlayerWeapon>(FindObjectsSortMode.None);
            for (int i = 0; i < weapons.Length; i++)
            {
                if (weapons[i] != null)
                {
                    weapons[i].ResetEconomyForMatch();
                }
            }
        }
    }
}
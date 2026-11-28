using System.Collections.Generic;
using MultiplayerGame.Networking;
using Unity.Netcode;
using UnityEngine;

namespace MultiplayerGame.Gameplay
{
    /// <summary>
    /// Host-side spawning of player objects on tower rooftops after match start.
    /// </summary>
    public static class PlayerSpawnService
    {
        private static readonly HashSet<ulong> spawnedClientIds = new HashSet<ulong>();

        public static void Reset()
        {
            spawnedClientIds.Clear();
        }

        public static void SpawnAllConnectedPlayers()
        {
            if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer)
            {
                return;
            }

            var registry = TowerSpawnRegistry.Instance;
            if (registry == null)
            {
                Debug.LogError("[PlayerSpawnService] TowerSpawnRegistry not found in scene.");
                return;
            }

            GameObject playerPrefab = NetworkManager.Singleton.NetworkConfig.PlayerPrefab;
            if (playerPrefab == null)
            {
                Debug.LogError("[PlayerSpawnService] NetworkConfig.PlayerPrefab is not assigned.");
                return;
            }

            foreach (ulong clientId in NetworkManager.Singleton.ConnectedClientsIds)
            {
                if (spawnedClientIds.Contains(clientId))
                {
                    continue;
                }

                if (NetworkManager.Singleton.ConnectedClients.TryGetValue(clientId, out var client)
                    && client.PlayerObject != null)
                {
                    spawnedClientIds.Add(clientId);
                    continue;
                }

                Transform spawn = registry.GetPlayerSpawnPoint(clientId);
                Vector3 position = spawn.position;
                Quaternion rotation = spawn.rotation;

                NetworkObject playerNetObj = NetworkManager.Singleton.SpawnManager.SpawnAsPlayerObject(
                    clientId,
                    playerPrefab,
                    position,
                    rotation);

                if (playerNetObj != null)
                {
                    var motor = playerNetObj.GetComponent<TowerTopPlayerMotor>();
                    if (motor != null)
                    {
                        motor.SetSpawnAnchor(position);
                    }

                    spawnedClientIds.Add(clientId);
                    Debug.Log($"[PlayerSpawnService] Spawned player for client {clientId} at {position}");
                }
            }
        }
    }
}
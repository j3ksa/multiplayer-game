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

        public static void TeleportAllConnectedPlayersToTeamRooftops()
        {
            if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer)
            {
                return;
            }

            foreach (ulong clientId in NetworkManager.Singleton.ConnectedClientsIds)
            {
                if (!NetworkManager.Singleton.ConnectedClients.TryGetValue(clientId, out var client)
                    || client.PlayerObject == null)
                {
                    continue;
                }

                int teamSlot = SessionRosterUtility.GetTeamSlotForClient(clientId);
                if (teamSlot < 0)
                {
                    teamSlot = 0;
                }

                if (!TeamVisualUtility.TryGetTeamRooftopSpawnPose(teamSlot, out Vector3 position, out Quaternion rotation))
                {
                    continue;
                }

                PlaceExistingPlayer(client.PlayerObject, position, rotation);
            }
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

            registry.RefreshPlayerSpawnPositions();

            foreach (ulong clientId in NetworkManager.Singleton.ConnectedClientsIds)
            {
                if (spawnedClientIds.Contains(clientId))
                {
                    continue;
                }

                int teamSlot = SessionRosterUtility.GetTeamSlotForClient(clientId);
                if (teamSlot < 0)
                {
                    teamSlot = 0;
                }

                Vector3 position;
                Quaternion rotation;
                if (!TeamVisualUtility.TryGetTeamRooftopSpawnPose(teamSlot, out position, out rotation))
                {
                    Transform spawn = registry.GetPlayerSpawnPoint(clientId);
                    position = spawn.position;
                    rotation = spawn.rotation;
                }

                Debug.Log($"[PlayerSpawnService] Spawn pose for client {clientId} team={teamSlot} at {position}");

                if (NetworkManager.Singleton.ConnectedClients.TryGetValue(clientId, out var client)
                    && client.PlayerObject != null)
                {
                    PlaceExistingPlayer(client.PlayerObject, position, rotation);
                    spawnedClientIds.Add(clientId);
                    Debug.Log($"[PlayerSpawnService] Moved existing player for client {clientId} to {position}");
                    continue;
                }

                GameObject instance = Object.Instantiate(playerPrefab, position, rotation);
                NetworkObject playerNetObj = instance.GetComponent<NetworkObject>();
                if (playerNetObj == null)
                {
                    Object.Destroy(instance);
                    Debug.LogError("[PlayerSpawnService] PlayerPrefab is missing a NetworkObject.");
                    continue;
                }

                playerNetObj.SpawnAsPlayerObject(clientId, true);
                if (playerNetObj.OwnerClientId != clientId)
                {
                    playerNetObj.ChangeOwnership(clientId);
                }

                ApplySpawnAnchor(playerNetObj, position);
                RefreshPresentation(playerNetObj);
                spawnedClientIds.Add(clientId);
                Debug.Log($"[PlayerSpawnService] Spawned player for client {clientId} at {position}");
            }
        }

        private static void PlaceExistingPlayer(NetworkObject playerObject, Vector3 position, Quaternion rotation)
        {
            var characterController = playerObject.GetComponent<CharacterController>();
            if (characterController != null)
            {
                characterController.enabled = false;
            }

            playerObject.transform.SetPositionAndRotation(position, rotation);

            if (characterController != null)
            {
                characterController.enabled = true;
            }

            ApplySpawnAnchor(playerObject, position);
            RefreshPresentation(playerObject);
        }

        private static void RefreshPresentation(NetworkObject playerNetObj)
        {
            var presentation = playerNetObj.GetComponent<NetworkPlayerPresentation>();
            if (presentation != null)
            {
                presentation.RefreshLocalView();
            }
        }

        private static void ApplySpawnAnchor(NetworkObject playerNetObj, Vector3 position)
        {
            var motor = playerNetObj.GetComponent<TowerTopPlayerMotor>();
            if (motor != null)
            {
                motor.SetSpawnAnchor(position);
            }
        }
    }
}

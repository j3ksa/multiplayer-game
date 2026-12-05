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

                int teamSlot = ResolveTeamSlotForSpawn(clientId);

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
            SessionManager.Instance?.EnsureDistinctTeamSlotsBeforeMatch();

            var clientIds = new List<ulong>(NetworkManager.Singleton.ConnectedClientsIds);
            clientIds.Sort();

            foreach (ulong clientId in clientIds)
            {
                if (spawnedClientIds.Contains(clientId))
                {
                    continue;
                }

                int teamSlot = ResolveTeamSlotForSpawn(clientId);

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

                NetworkPlayerPresentation spawnedPresentation = playerNetObj.GetComponent<NetworkPlayerPresentation>();
                if (spawnedPresentation != null)
                {
                    spawnedPresentation.ServerApplySpawnPose(position, rotation);
                }
                else
                {
                    ApplySpawnPoseFallback(playerNetObj, position, rotation);
                }

                RefreshPresentation(playerNetObj);
                spawnedClientIds.Add(clientId);
                Debug.Log($"[PlayerSpawnService] Spawned player for client {clientId} at {position}");
            }
        }

        private static void PlaceExistingPlayer(NetworkObject playerObject, Vector3 position, Quaternion rotation)
        {
            NetworkPlayerPresentation presentation = playerObject.GetComponent<NetworkPlayerPresentation>();
            if (presentation != null && NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer)
            {
                presentation.ServerApplySpawnPose(position, rotation);
            }
            else
            {
                ApplySpawnPoseFallback(playerObject, position, rotation);
            }

            RefreshPresentation(playerObject);
        }

        private static void ApplySpawnPoseFallback(NetworkObject playerObject, Vector3 position, Quaternion rotation)
        {
            CharacterController characterController = playerObject.GetComponent<CharacterController>();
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
        }

        private static int ResolveTeamSlotForSpawn(ulong clientId)
        {
            int teamSlot = SessionRosterUtility.GetTeamSlotForClient(clientId);
            if (teamSlot >= 0)
            {
                return teamSlot;
            }

            if (NetworkManager.Singleton != null && clientId == NetworkManager.ServerClientId)
            {
                return 0;
            }

            return 1;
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

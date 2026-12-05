using System;
using System.Collections;
using System.Collections.Generic;
using FMODUnity;
using MultiplayerGame.Networking;
using Unity.Netcode;
using UnityEngine;

namespace MultiplayerGame.Gameplay
{
    [Serializable]
    public class EnemyWaveEntry
    {
        public string enemyName;
        public NetworkObject prefab;
        [Tooltip("0-based wave index from which this enemy can spawn (0 = Wave 1).")]
        public int minWave;
        [Min(0.1f)]
        public float spawnWeight = 1f;
    }

    public class WaveSpawner : NetworkBehaviour
    {
        [SerializeField] private NetworkObject enemyPrefab;
        [SerializeField] private List<EnemyWaveEntry> enemyTypes = new List<EnemyWaveEntry>();
        [SerializeField] private int totalWaves = 8;
        [SerializeField] private int baseEnemiesPerTeam = 2;
        [SerializeField] private int extraEnemiesPerWave = 2;
        [SerializeField] private float spawnInterval = 1.2f;
        [SerializeField] private float delayBetweenWaves = 5f;
        [SerializeField] private float minionBaseMoveSpeed = 3.5f;
        [SerializeField] private float minionMoveSpeedPerWave = 0.25f;

        [Header("Dźwięki FMOD")]
        [SerializeField] private EventReference waveStartSound;

        private readonly NetworkVariable<int> currentWaveIndex = new NetworkVariable<int>(
            -1,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        private readonly NetworkVariable<int> enemiesAliveInWave = new NetworkVariable<int>(
            0,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        private bool wavesStarted;
        private Coroutine waveRoutine;

        public int CurrentWaveDisplay => currentWaveIndex.Value + 1;
        public int TotalWaves => Mathf.Max(1, totalWaves);
        public int EnemiesAlive => enemiesAliveInWave.Value;

        public void ConfigureEnemyPrefab(NetworkObject prefab)
        {
            if (prefab != null)
            {
                enemyPrefab = prefab;
            }
        }

        public void ConfigureEnemyTypes(List<EnemyWaveEntry> entries)
        {
            if (entries == null || entries.Count == 0)
            {
                return;
            }

            enemyTypes = new List<EnemyWaveEntry>(entries);
            if (enemyPrefab == null && enemyTypes[0] != null)
            {
                enemyPrefab = enemyTypes[0].prefab;
            }
        }

        public override void OnNetworkSpawn()
        {
            currentWaveIndex.OnValueChanged += HandleWaveIndexChanged;
        }

        public override void OnNetworkDespawn()
        {
            currentWaveIndex.OnValueChanged -= HandleWaveIndexChanged;
        }

        private void HandleWaveIndexChanged(int previous, int current)
        {
            if (current >= 0 && !waveStartSound.IsNull)
            {
                RuntimeManager.PlayOneShot(waveStartSound);
            }
        }

        public int GetEnemiesPerTeamForWave(int waveIndex)
        {
            return baseEnemiesPerTeam + waveIndex * extraEnemiesPerWave;
        }

        public void StartMatchWaves()
        {
            if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer || wavesStarted)
            {
                return;
            }

            if (!TryResolveEnemyPrefab())
            {
                Debug.LogError("[WaveSpawner] Enemy prefab is not assigned.");
                return;
            }

            wavesStarted = true;
            waveRoutine = StartCoroutine(WaveLoop());
        }

        public void StopWaves()
        {
            if (waveRoutine != null)
            {
                StopCoroutine(waveRoutine);
                waveRoutine = null;
            }

            wavesStarted = false;
        }

        public void ResetForRematch()
        {
            StopWaves();
            if (IsServer)
            {
                currentWaveIndex.Value = -1;
                enemiesAliveInWave.Value = 0;
            }
        }

        private bool IsMatchEnded()
        {
            return MatchEndController.Instance != null && MatchEndController.Instance.IsMatchEnded;
        }

        private IEnumerator WaveLoop()
        {
            var registry = TowerSpawnRegistry.Instance;
            if (registry == null)
            {
                Debug.LogError("[WaveSpawner] TowerSpawnRegistry not found.");
                yield break;
            }

            for (int w = 0; w < totalWaves; w++)
            {
                if (IsMatchEnded())
                {
                    yield break;
                }

                currentWaveIndex.Value = w;
                int enemiesPerTeam = GetEnemiesPerTeamForWave(w);
                int spawned = 0;

                while (spawned < enemiesPerTeam)
                {
                    if (IsMatchEnded())
                    {
                        yield break;
                    }
                    NetworkObject wavePrefab = SelectPrefabForWave(w);
                    SpawnEnemy(wavePrefab, registry, teamSlot: 0, localSpawnIndex: spawned);
                    SpawnEnemy(wavePrefab, registry, teamSlot: 1, localSpawnIndex: spawned);
                    spawned++;
                    enemiesAliveInWave.Value = CountAliveEnemies();
                    yield return new WaitForSeconds(spawnInterval);
                }

                while (CountAliveEnemies() > 0)
                {
                    if (IsMatchEnded())
                    {
                        yield break;
                    }

                    enemiesAliveInWave.Value = CountAliveEnemies();
                    yield return new WaitForSeconds(0.5f);
                }

                enemiesAliveInWave.Value = 0;
                if (w < totalWaves - 1)
                {
                    yield return new WaitForSeconds(delayBetweenWaves);
                }
            }

            Debug.Log("[WaveSpawner] All waves completed.");
            if (MatchEndController.Instance != null)
            {
                MatchEndController.Instance.TryFinalizeAfterAllWavesServer();
            }
        }

        private bool TryResolveEnemyPrefab()
        {
            if (HasAnyConfiguredEnemyType())
            {
                return true;
            }

            if (NetworkManager.Singleton == null)
            {
                return enemyPrefab != null;
            }

            var prefabLists = NetworkManager.Singleton.NetworkConfig.Prefabs.NetworkPrefabsLists;
            if (prefabLists == null)
            {
                return enemyPrefab != null;
            }

            TryPopulateChessEnemiesFromNetworkPrefabs(prefabLists);
            if (HasAnyConfiguredEnemyType())
            {
                return true;
            }

            if (enemyPrefab != null)
            {
                return true;
            }

            for (int listIndex = 0; listIndex < prefabLists.Count; listIndex++)
            {
                var list = prefabLists[listIndex];
                if (list == null)
                {
                    continue;
                }

                foreach (var networkPrefab in list.PrefabList)
                {
                    if (networkPrefab.Prefab == null || networkPrefab.Prefab.name != "Enemy")
                    {
                        continue;
                    }

                    enemyPrefab = networkPrefab.Prefab.GetComponent<NetworkObject>();
                    if (enemyPrefab != null)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private bool HasAnyConfiguredEnemyType()
        {
            if (enemyTypes == null)
            {
                return false;
            }

            for (int i = 0; i < enemyTypes.Count; i++)
            {
                if (enemyTypes[i] != null && enemyTypes[i].prefab != null)
                {
                    return true;
                }
            }

            return false;
        }

        private void TryPopulateChessEnemiesFromNetworkPrefabs(IReadOnlyList<NetworkPrefabsList> prefabLists)
        {
            var known = new (string prefabName, int minWave, float weight)[]
            {
                ("Enemy_Pawn", 0, 5f),
                ("Enemy_Horse", 1, 3f),
                ("Enemy_Goniec", 2, 2.5f),
                ("Enemy_Tower", 3, 1.8f),
                ("Enemy_Hetman", 5, 1.2f),
                ("Enemy_King", 6, 0.8f),
            };

            var found = new List<EnemyWaveEntry>();
            for (int k = 0; k < known.Length; k++)
            {
                NetworkObject netObj = FindRegisteredPrefab(prefabLists, known[k].prefabName);
                if (netObj != null)
                {
                    found.Add(new EnemyWaveEntry
                    {
                        enemyName = known[k].prefabName,
                        prefab = netObj,
                        minWave = known[k].minWave,
                        spawnWeight = known[k].weight,
                    });
                }
            }

            if (found.Count > 0)
            {
                enemyTypes = found;
                if (enemyPrefab == null)
                {
                    enemyPrefab = found[0].prefab;
                }
            }
        }

        private static NetworkObject FindRegisteredPrefab(IReadOnlyList<NetworkPrefabsList> prefabLists, string prefabName)
        {
            for (int listIndex = 0; listIndex < prefabLists.Count; listIndex++)
            {
                var list = prefabLists[listIndex];
                if (list == null)
                {
                    continue;
                }

                foreach (var networkPrefab in list.PrefabList)
                {
                    if (networkPrefab.Prefab != null && networkPrefab.Prefab.name == prefabName)
                    {
                        var netObj = networkPrefab.Prefab.GetComponent<NetworkObject>();
                        if (netObj != null)
                        {
                            return netObj;
                        }
                    }
                }
            }

            return null;
        }

        private NetworkObject SelectPrefabForWave(int waveIndex)
        {
            if (enemyTypes == null || enemyTypes.Count == 0)
            {
                return enemyPrefab;
            }

            float totalWeight = 0f;
            for (int i = 0; i < enemyTypes.Count; i++)
            {
                EnemyWaveEntry entry = enemyTypes[i];
                if (entry == null || entry.prefab == null || waveIndex < entry.minWave)
                {
                    continue;
                }

                totalWeight += Mathf.Max(0.1f, entry.spawnWeight);
            }

            if (totalWeight <= 0f)
            {
                return enemyPrefab;
            }

            float roll = UnityEngine.Random.Range(0f, totalWeight);
            float cumulative = 0f;
            NetworkObject fallback = enemyPrefab;

            for (int i = 0; i < enemyTypes.Count; i++)
            {
                EnemyWaveEntry entry = enemyTypes[i];
                if (entry == null || entry.prefab == null || waveIndex < entry.minWave)
                {
                    continue;
                }

                fallback = entry.prefab;
                cumulative += Mathf.Max(0.1f, entry.spawnWeight);
                if (roll <= cumulative)
                {
                    return entry.prefab;
                }
            }

            return fallback;
        }

        private void SpawnEnemy(NetworkObject prefabToSpawn, TowerSpawnRegistry registry, int teamSlot, int localSpawnIndex)
        {
            if (prefabToSpawn == null)
            {
                prefabToSpawn = enemyPrefab;
            }

            Transform spawnPoint = registry.GetEnemySpawnPoint(teamSlot, localSpawnIndex);
            NetworkObject instance = Instantiate(prefabToSpawn, spawnPoint.position, spawnPoint.rotation);

            var presentation = instance.GetComponent<EnemyPresentation>();
            if (presentation == null)
            {
                presentation = instance.gameObject.AddComponent<EnemyPresentation>();
            }

            presentation.SetPendingTeamSlot(teamSlot);

            if (instance.GetComponent<EnemyHealthBar>() == null)
            {
                instance.gameObject.AddComponent<EnemyHealthBar>();
            }

            var movement = instance.GetComponent<EnemyMovement>();
            if (movement != null)
            {
                movement.ConfigureForWave(currentWaveIndex.Value, minionBaseMoveSpeed, minionMoveSpeedPerWave);
            }

            instance.Spawn(true);
        }

        private int CountAliveEnemies()
        {
            var enemies = FindObjectsByType<EnemyHealth>();
            int count = 0;
            for (int i = 0; i < enemies.Length; i++)
            {
                if (enemies[i].NetworkObject != null && enemies[i].NetworkObject.IsSpawned
                    && enemies[i].CurrentHealth > 0)
                {
                    count++;
                }
            }

            return count;
        }
    }
}
using System.Collections;
using Unity.Netcode;
using UnityEngine;

namespace MultiplayerGame.Gameplay
{
    [System.Serializable]
    public struct WaveDefinition
    {
        public int enemyCount;
        public float spawnInterval;
    }

    /// <summary>
    /// Host-authoritative enemy wave spawner.
    /// Place on GameplaySystems alongside SessionManager.
    /// </summary>
    public class WaveSpawner : NetworkBehaviour
    {
        [SerializeField] private NetworkObject enemyPrefab;
        [SerializeField] private WaveDefinition[] waves;
        [SerializeField] private float delayBetweenWaves = 5f;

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
        public int EnemiesAlive => enemiesAliveInWave.Value;

        public void ConfigureEnemyPrefab(NetworkObject prefab)
        {
            if (prefab != null)
            {
                enemyPrefab = prefab;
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
            // Reserved for UI hooks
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

            if (waves == null || waves.Length == 0)
            {
                waves = new[]
                {
                    new WaveDefinition { enemyCount = 3, spawnInterval = 1.5f },
                    new WaveDefinition { enemyCount = 5, spawnInterval = 1.2f },
                    new WaveDefinition { enemyCount = 8, spawnInterval = 1f },
                };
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

        private IEnumerator WaveLoop()
        {
            var registry = TowerSpawnRegistry.Instance;
            if (registry == null)
            {
                Debug.LogError("[WaveSpawner] TowerSpawnRegistry not found.");
                yield break;
            }

            for (int w = 0; w < waves.Length; w++)
            {
                currentWaveIndex.Value = w;
                WaveDefinition wave = waves[w];
                int spawned = 0;

                while (spawned < wave.enemyCount)
                {
                    SpawnEnemy(registry, spawned);
                    spawned++;
                    enemiesAliveInWave.Value = CountAliveEnemies();
                    yield return new WaitForSeconds(wave.spawnInterval);
                }

                while (CountAliveEnemies() > 0)
                {
                    enemiesAliveInWave.Value = CountAliveEnemies();
                    yield return new WaitForSeconds(0.5f);
                }

                enemiesAliveInWave.Value = 0;
                if (w < waves.Length - 1)
                {
                    yield return new WaitForSeconds(delayBetweenWaves);
                }
            }

            Debug.Log("[WaveSpawner] All waves completed.");
        }

        private bool TryResolveEnemyPrefab()
        {
            if (enemyPrefab != null)
            {
                return true;
            }

            if (NetworkManager.Singleton == null)
            {
                return false;
            }

            var prefabLists = NetworkManager.Singleton.NetworkConfig.Prefabs.NetworkPrefabsLists;
            if (prefabLists == null)
            {
                return false;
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

        private void SpawnEnemy(TowerSpawnRegistry registry, int spawnIndex)
        {
            Transform spawnPoint = registry.GetEnemySpawnPoint(spawnIndex);
            NetworkObject instance = Instantiate(enemyPrefab, spawnPoint.position, spawnPoint.rotation);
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
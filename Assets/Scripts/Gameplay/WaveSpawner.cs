using System.Collections;
using FMODUnity;
using MultiplayerGame.Networking;
using Unity.Netcode;
using UnityEngine;

namespace MultiplayerGame.Gameplay
{
    /// <summary>
    /// Host-authoritative enemy wave spawner with escalating minion counts per wave.
    /// </summary>
    public class WaveSpawner : NetworkBehaviour
    {
        [SerializeField] private NetworkObject enemyPrefab;
        [SerializeField] private int totalWaves = 8;
        [SerializeField] private int baseEnemiesPerTeam = 2;
        [SerializeField] private int extraEnemiesPerWave = 2;
        [SerializeField] private float spawnInterval = 1.2f;
        [SerializeField] private float delayBetweenWaves = 5f;
        [SerializeField] private float minionBaseMoveSpeed = 3.5f;
        [SerializeField] private float minionMoveSpeedPerWave = 0.45f;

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
                currentWaveIndex.Value = w;
                int enemiesPerTeam = GetEnemiesPerTeamForWave(w);
                int spawned = 0;

                while (spawned < enemiesPerTeam)
                {
                    SpawnEnemy(registry, teamSlot: 0, localSpawnIndex: spawned);
                    SpawnEnemy(registry, teamSlot: 1, localSpawnIndex: spawned);
                    spawned++;
                    enemiesAliveInWave.Value = CountAliveEnemies();
                    yield return new WaitForSeconds(spawnInterval);
                }

                while (CountAliveEnemies() > 0)
                {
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

        private void SpawnEnemy(TowerSpawnRegistry registry, int teamSlot, int localSpawnIndex)
        {
            Transform spawnPoint = registry.GetEnemySpawnPoint(teamSlot, localSpawnIndex);
            NetworkObject instance = Instantiate(enemyPrefab, spawnPoint.position, spawnPoint.rotation);

            var presentation = instance.GetComponent<EnemyPresentation>();
            if (presentation == null)
            {
                presentation = instance.gameObject.AddComponent<EnemyPresentation>();
            }

            presentation.SetPendingTeamSlot(teamSlot);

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
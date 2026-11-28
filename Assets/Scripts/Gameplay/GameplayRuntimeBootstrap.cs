using MultiplayerGame.Networking;
using MultiplayerGame.UI;
using Unity.Netcode;
using UnityEngine;

namespace MultiplayerGame.Gameplay
{
    /// <summary>
    /// Ensures gameplay systems exist when the scene was not processed through the Editor setup menu.
    /// </summary>
    [DefaultExecutionOrder(-500)]
    public class GameplayRuntimeBootstrap : MonoBehaviour
    {
        [SerializeField] private NetworkObject enemyPrefab;

        private void Awake()
        {
            EnsureLayer();
            EnsureScenePlayerDisabled();
            EnsureNetworkBootstrap();
            EnsureGameplaySystems();
        }

        private static void EnsureScenePlayerDisabled()
        {
            var scenePlayer = GameObject.Find("Player");
            if (scenePlayer != null && scenePlayer.GetComponent<NetworkObject>() != null
                && scenePlayer.GetComponent<NetworkObject>().IsSceneObject)
            {
                scenePlayer.SetActive(false);
            }
        }

        private static void EnsureNetworkBootstrap()
        {
            if (NetworkBootstrap.Instance != null)
            {
                return;
            }

            var nm = NetworkManager.Singleton ?? FindFirstObjectByType<NetworkManager>();
            if (nm != null && nm.GetComponent<NetworkBootstrap>() == null)
            {
                nm.gameObject.AddComponent<NetworkBootstrap>();
            }
        }

        private void EnsureGameplaySystems()
        {
            if (SessionManager.Instance != null)
            {
                return;
            }

            var existing = GameObject.Find("GameplaySystems");
            if (existing != null && existing.GetComponent<SessionManager>() != null)
            {
                existing.GetComponent<WaveSpawner>()?.ConfigureEnemyPrefab(enemyPrefab);
                EnsureSpawnRegistry();
                return;
            }

            var systems = existing ?? new GameObject("GameplaySystems");
            systems.GetComponent<NetworkObject>() ?? systems.AddComponent<NetworkObject>();
            systems.GetComponent<SessionManager>() ?? systems.AddComponent<SessionManager>();
            systems.GetComponent<GameplayMatchController>() ?? systems.AddComponent<GameplayMatchController>();
            var waveSpawner = systems.GetComponent<WaveSpawner>() ?? systems.AddComponent<WaveSpawner>();
            systems.GetComponent<GameplayHUD>() ?? systems.AddComponent<GameplayHUD>();

            waveSpawner.ConfigureEnemyPrefab(enemyPrefab);
            EnsureSpawnRegistry();
        }

        private static void EnsureSpawnRegistry()
        {
            if (TowerSpawnRegistry.Instance != null)
            {
                return;
            }

            var registryRoot = GameObject.Find("SpawnPoints") ?? new GameObject("SpawnPoints");
            var registry = registryRoot.GetComponent<TowerSpawnRegistry>()
                           ?? registryRoot.AddComponent<TowerSpawnRegistry>();

            if (registry.PlayerSpawnPoints != null && registry.PlayerSpawnPoints.Length > 0)
            {
                return;
            }

            Vector3 towerTop = new Vector3(40.847f, 19.848f, -37.447f);
            var playerParent = new GameObject("PlayerSpawns").transform;
            playerParent.SetParent(registryRoot.transform);
            var points = new Transform[4];
            for (int i = 0; i < 4; i++)
            {
                var sp = new GameObject($"PlayerSpawn_{i + 1}").transform;
                sp.SetParent(playerParent);
                float angle = (Mathf.PI * 2f * i) / 4f;
                sp.position = towerTop + new Vector3(Mathf.Cos(angle) * 2f, 0f, Mathf.Sin(angle) * 2f);
                sp.rotation = Quaternion.Euler(0f, angle * Mathf.Rad2Deg, 0f);
                points[i] = sp;
            }

            var enemyParent = new GameObject("EnemySpawns").transform;
            enemyParent.SetParent(registryRoot.transform);
            Vector3 castle = new Vector3(7.6f, 0.5f, -176.8f);
            var enemyPoints = new Transform[4];
            for (int i = 0; i < 4; i++)
            {
                var sp = new GameObject($"EnemySpawn_{i + 1}").transform;
                sp.SetParent(enemyParent);
                float angle = (Mathf.PI * 2f * i) / 4f;
                sp.position = castle + new Vector3(Mathf.Cos(angle) * 30f, 0f, Mathf.Sin(angle) * 30f);
                enemyPoints[i] = sp;
            }

            var target = new GameObject("EnemyTarget").transform;
            target.SetParent(registryRoot.transform);
            target.position = castle;

            registry.Configure(points, enemyPoints, target);
        }

        private static void EnsureLayer()
        {
            int layer = LayerMask.NameToLayer("Enemy");
            if (layer < 0)
            {
                Debug.LogWarning("[GameplayRuntimeBootstrap] 'Enemy' layer not found. Add it via Tools/Multiplayer/Setup or Project Settings.");
            }
        }
    }
}
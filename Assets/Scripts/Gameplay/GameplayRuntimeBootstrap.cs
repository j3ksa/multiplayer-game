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
            EnvironmentRuntimeSetup.Apply();
            EnsureNetworkBootstrap();
            EnsureGameplaySystems();
        }

        private static void EnsureScenePlayerDisabled()
        {
            var scenePlayer = GameObject.Find("Player");
            if (scenePlayer == null)
            {
                return;
            }

            var networkObject = scenePlayer.GetComponent<NetworkObject>();
            if (networkObject != null && networkObject.InScenePlaced)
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

            var nm = NetworkManager.Singleton ?? FindAnyObjectByType<NetworkManager>();
            if (nm != null && nm.GetComponent<NetworkBootstrap>() == null)
            {
                nm.gameObject.AddComponent<NetworkBootstrap>();
            }
        }

        private void EnsureGameplaySystems()
        {
            GameObject systems;
            if (SessionManager.Instance != null)
            {
                systems = SessionManager.Instance.gameObject;
            }
            else
            {
                systems = GameObject.Find("GameplaySystems") ?? new GameObject("GameplaySystems");
            }

            GetOrAdd<NetworkObject>(systems);
            GetOrAdd<SessionManager>(systems);
            GetOrAdd<GameplayMatchController>(systems);
            var waveSpawner = GetOrAdd<WaveSpawner>(systems);
            GetOrAdd<GameplayHUD>(systems);

            waveSpawner.ConfigureEnemyPrefab(enemyPrefab);
            EnsureSpawnRegistry();
        }

        private static T GetOrAdd<T>(GameObject go) where T : Component
        {
            T component = go.GetComponent<T>();
            return component != null ? component : go.AddComponent<T>();
        }

        private static void EnsureSpawnRegistry()
        {
            Vector3 towerTop = new Vector3(40.847f, 19.848f, -37.447f);
            Transform playerCastleRoot = FindNamed("Castle 1");
            Transform enemyCastleRoot = FindNamed("Castle 1 (1)");
            Transform playerGate = FindChildByName(playerCastleRoot, "Tower (1)");
            Transform enemyGate = FindChildByName(enemyCastleRoot, "Tower (1)");

            Vector3 playerCastle = playerGate != null
                ? playerGate.position
                : FindNamedPosition("Castle 1", new Vector3(26.35f, 0f, 60.16f));
            Vector3 enemyCastle = enemyGate != null
                ? enemyGate.position
                : FindNamedPosition("Castle 1 (1)", new Vector3(7.6f, 0f, -176.8f));

            var registryRoot = GameObject.Find("SpawnPoints") ?? new GameObject("SpawnPoints");
            var registry = registryRoot.GetComponent<TowerSpawnRegistry>()
                           ?? registryRoot.AddComponent<TowerSpawnRegistry>();

            Transform[] playerPoints = registry.PlayerSpawnPoints;
            if (playerPoints == null || playerPoints.Length == 0)
            {
                var playerParent = new GameObject("PlayerSpawns").transform;
                playerParent.SetParent(registryRoot.transform);
                playerPoints = new Transform[4];
                for (int i = 0; i < 4; i++)
                {
                    var sp = new GameObject($"PlayerSpawn_{i + 1}").transform;
                    sp.SetParent(playerParent);
                    float angle = (Mathf.PI * 2f * i) / 4f;
                    sp.position = towerTop + new Vector3(Mathf.Cos(angle) * 2f, 0f, Mathf.Sin(angle) * 2f);
                    sp.rotation = Quaternion.Euler(0f, angle * Mathf.Rad2Deg, 0f);
                    playerPoints[i] = sp;
                }
            }

            var enemyParent = registryRoot.transform.Find("EnemySpawns");
            if (enemyParent == null)
            {
                enemyParent = new GameObject("EnemySpawns").transform;
                enemyParent.SetParent(registryRoot.transform);
            }

            Vector3 toPlayerCastle = playerCastle - enemyCastle;
            toPlayerCastle.y = 0f;
            if (toPlayerCastle.sqrMagnitude < 1f)
            {
                toPlayerCastle = Vector3.forward;
            }

            Vector3 forward = toPlayerCastle.normalized;
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            Vector3 spawnCenter = enemyCastle + forward * 4f;
            spawnCenter.y = 1f;

            Transform[] enemyPoints = new Transform[4];
            Vector3[] offsets =
            {
                right * -3f,
                right * -1f,
                right * 1f,
                right * 3f,
            };
            for (int i = 0; i < 4; i++)
            {
                Transform sp = i < enemyParent.childCount
                    ? enemyParent.GetChild(i)
                    : new GameObject($"EnemySpawn_{i + 1}").transform;
                sp.SetParent(enemyParent);
                sp.position = spawnCenter + offsets[i];
                sp.rotation = Quaternion.LookRotation(forward, Vector3.up);
                enemyPoints[i] = sp;
            }

            Transform target = registryRoot.transform.Find("EnemyTarget");
            if (target == null)
            {
                var targetGo = new GameObject("EnemyTarget");
                targetGo.transform.SetParent(registryRoot.transform);
                target = targetGo.transform;
            }

            target.position = new Vector3(playerCastle.x, 1f, playerCastle.z);
            registry.Configure(playerPoints, enemyPoints, target);
        }

        private static Vector3 FindNamedPosition(string objectName, Vector3 fallback)
        {
            Transform found = FindNamed(objectName);
            return found != null ? found.position : fallback;
        }

        private static Transform FindNamed(string objectName)
        {
            var found = GameObject.Find(objectName);
            return found != null ? found.transform : null;
        }

        private static Transform FindChildByName(Transform root, string childName)
        {
            if (root == null)
            {
                return null;
            }

            if (root.name == childName)
            {
                return root;
            }

            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindChildByName(root.GetChild(i), childName);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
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
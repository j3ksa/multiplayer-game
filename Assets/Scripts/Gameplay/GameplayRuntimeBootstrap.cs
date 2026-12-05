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
            GetOrAdd<CastleHealthManager>(systems);
            GetOrAdd<MatchEndController>(systems);
            GetOrAdd<MatchResultsUI>(systems);
            GetOrAdd<GameplayPauseMenu>(systems);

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
            Transform playerCastleRoot = FindNamed(TeamVisualUtility.BlueTeamCastleName);
            Transform enemyCastleRoot = FindNamed(TeamVisualUtility.RedTeamCastleName);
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

            Transform playerParent = registryRoot.transform.Find("PlayerSpawns");
            if (playerParent == null)
            {
                var playerParentGo = new GameObject("PlayerSpawns");
                playerParentGo.transform.SetParent(registryRoot.transform);
                playerParent = playerParentGo.transform;
            }

            TeamVisualUtility.PlaceCastleRooftopPlayerSpawns(playerParent, playerCastleRoot, enemyCastleRoot);
            var playerPoints = new Transform[LobbyLimits.MaxPlayers];
            for (int i = 0; i < playerPoints.Length; i++)
            {
                playerPoints[i] = playerParent.GetChild(i);
            }

            var enemyParent = registryRoot.transform.Find("EnemySpawns");
            if (enemyParent == null)
            {
                enemyParent = new GameObject("EnemySpawns").transform;
                enemyParent.SetParent(registryRoot.transform);
            }

            Transform blueEnemyParent = enemyParent.Find("BlueTeamSpawns");
            if (blueEnemyParent == null)
            {
                var blueGo = new GameObject("BlueTeamSpawns");
                blueGo.transform.SetParent(enemyParent);
                blueEnemyParent = blueGo.transform;
            }

            Transform redEnemyParent = enemyParent.Find("RedTeamSpawns");
            if (redEnemyParent == null)
            {
                var redGo = new GameObject("RedTeamSpawns");
                redGo.transform.SetParent(enemyParent);
                redEnemyParent = redGo.transform;
            }

            Vector3 blueToRed = enemyCastle - playerCastle;
            blueToRed.y = 0f;
            if (blueToRed.sqrMagnitude < 1f)
            {
                blueToRed = Vector3.forward;
            }

            Vector3 redToBlue = -blueToRed;
            Transform[] blueEnemyPoints = CreateLaneSpawnPoints(
                blueEnemyParent,
                playerCastle + blueToRed.normalized * 4f,
                blueToRed.normalized,
                4,
                "BlueEnemySpawn");
            Transform[] redEnemyPoints = CreateLaneSpawnPoints(
                redEnemyParent,
                enemyCastle + redToBlue.normalized * 4f,
                redToBlue.normalized,
                4,
                "RedEnemySpawn");

            Transform blueMarchTarget = registryRoot.transform.Find("BlueMinionMarchTarget");
            if (blueMarchTarget == null)
            {
                var targetGo = new GameObject("BlueMinionMarchTarget");
                targetGo.transform.SetParent(registryRoot.transform);
                blueMarchTarget = targetGo.transform;
            }

            blueMarchTarget.position = new Vector3(enemyCastle.x, 1f, enemyCastle.z);

            Transform redMarchTarget = registryRoot.transform.Find("RedMinionMarchTarget");
            if (redMarchTarget == null)
            {
                var targetGo = new GameObject("RedMinionMarchTarget");
                targetGo.transform.SetParent(registryRoot.transform);
                redMarchTarget = targetGo.transform;
            }

            redMarchTarget.position = new Vector3(playerCastle.x, 1f, playerCastle.z);

            registry.ConfigureTeamLanes(
                playerPoints,
                blueEnemyPoints,
                redEnemyPoints,
                blueMarchTarget,
                redMarchTarget);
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

        private static Transform[] CreateLaneSpawnPoints(
            Transform parent,
            Vector3 spawnCenter,
            Vector3 marchForward,
            int count,
            string prefix)
        {
            spawnCenter.y = 1f;
            Vector3 right = Vector3.Cross(Vector3.up, marchForward);
            var points = new Transform[count];
            Vector3[] offsets =
            {
                right * -3f,
                right * -1f,
                right * 1f,
                right * 3f,
            };

            for (int i = 0; i < count; i++)
            {
                Transform sp = i < parent.childCount
                    ? parent.GetChild(i)
                    : new GameObject($"{prefix}_{i + 1}").transform;
                sp.SetParent(parent);
                sp.position = spawnCenter + offsets[i % offsets.Length];
                sp.rotation = Quaternion.LookRotation(marchForward, Vector3.up);
                points[i] = sp;
            }

            return points;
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
#if UNITY_EDITOR
using MultiplayerGame.Gameplay;
using MultiplayerGame.Networking;
using MultiplayerGame.UI;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEditor;
using UnityEngine;

namespace MultiplayerGame.Editor
{
    /// <summary>
    /// Editor utilities to wire gameplay prefabs and scene objects.
    /// </summary>
    public static class GameplayAuthoringMenu
    {
        private const string PlayerPrefabPath = "Assets/Prefabs/Player.prefab";
        private const string EnemyPrefabPath = "Assets/Prefabs/Enemy.prefab";

        [MenuItem("Tools/Multiplayer/Setup Gameplay Prefabs And Scene")]
        public static void SetupGameplayPrefabsAndScene()
        {
            EnsurePlayerPrefab();
            var enemyPrefab = EnsureEnemyPrefab();
            EnsureSceneSystems(enemyPrefab);
            AssetDatabase.SaveAssets();
            Debug.Log("[GameplayAuthoring] Player/Enemy prefabs and scene GameplaySystems updated.");
        }

        private static void EnsurePlayerPrefab()
        {
            GameObject prefabRoot = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            if (prefabRoot == null)
            {
                Debug.LogError($"Missing prefab at {PlayerPrefabPath}");
                return;
            }

            var root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);

            if (root.GetComponent<CharacterController>() == null)
            {
                var cc = root.AddComponent<CharacterController>();
                cc.height = 2f;
                cc.radius = 0.5f;
                cc.center = new Vector3(0f, 0f, 0f);
            }

            if (root.GetComponent<TowerTopPlayerMotor>() == null) root.AddComponent<TowerTopPlayerMotor>();
            if (root.GetComponent<TowerTopPlayerLook>() == null) root.AddComponent<TowerTopPlayerLook>();
            if (root.GetComponent<NetworkPlayerPresentation>() == null) root.AddComponent<NetworkPlayerPresentation>();
            if (root.GetComponent<PlayerWeapon>() == null) root.AddComponent<PlayerWeapon>();

            Transform camTf = root.transform.Find("PlayerCamera");
            if (camTf == null)
            {
                var camGo = new GameObject("PlayerCamera");
                camGo.transform.SetParent(root.transform);
                camGo.transform.localPosition = new Vector3(0f, 1.65f, 0f);
                camGo.transform.localRotation = Quaternion.identity;
                var cam = camGo.AddComponent<Camera>();
                cam.nearClipPlane = 0.1f;
                cam.depth = 10;
                camGo.tag = "MainCamera";
                camGo.AddComponent<AudioListener>();
                var urpCameraType = System.Type.GetType(
                    "UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, Unity.RenderPipelines.Universal.Runtime");
                if (urpCameraType != null && camGo.GetComponent(urpCameraType) == null)
                {
                    camGo.AddComponent(urpCameraType);
                }
                camTf = camGo.transform;
            }

            var look = root.GetComponent<TowerTopPlayerLook>();
            var presentation = root.GetComponent<NetworkPlayerPresentation>();
            var weapon = root.GetComponent<PlayerWeapon>();

            var lookSo = new SerializedObject(look);
            lookSo.FindProperty("cameraHolder").objectReferenceValue = camTf;
            lookSo.ApplyModifiedPropertiesWithoutUndo();

            var presSo = new SerializedObject(presentation);
            presSo.FindProperty("playerCamera").objectReferenceValue = camTf.GetComponent<Camera>();
            presSo.FindProperty("audioListener").objectReferenceValue = camTf.GetComponent<AudioListener>();
            presSo.ApplyModifiedPropertiesWithoutUndo();

            var weaponSo = new SerializedObject(weapon);
            weaponSo.FindProperty("look").objectReferenceValue = look;
            weaponSo.FindProperty("hitMask").intValue = 1 << LayerMask.NameToLayer("Enemy");
            weaponSo.ApplyModifiedPropertiesWithoutUndo();

            var nt = root.GetComponent<NetworkTransform>();
            if (nt != null)
            {
                var ntSo = new SerializedObject(nt);
                ntSo.FindProperty("AuthorityMode").enumValueIndex = 1;
                ntSo.ApplyModifiedPropertiesWithoutUndo();
            }

            PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
            PrefabUtility.UnloadPrefabContents(root);
        }

        private static NetworkObject EnsureEnemyPrefab()
        {
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyPrefabPath);
            if (existing != null)
            {
                return existing.GetComponent<NetworkObject>();
            }

            var enemy = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            enemy.name = "Enemy";
            enemy.transform.localScale = new Vector3(1f, 1f, 1f);
            int enemyLayer = LayerMask.NameToLayer("Enemy");
            if (enemyLayer >= 0) enemy.layer = enemyLayer;

            var renderer = enemy.GetComponent<Renderer>();
            if (renderer != null)
            {
                Material enemyMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/EnemyLit.mat");
                if (enemyMat != null)
                {
                    renderer.sharedMaterial = enemyMat;
                }
                else
                {
                    renderer.sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit"))
                    {
                        color = Color.white
                    };
                }
            }

            enemy.AddComponent<NetworkObject>();
            enemy.AddComponent<NetworkTransform>();
            enemy.AddComponent<EnemyHealth>();
            enemy.AddComponent<EnemyMovement>();
            enemy.AddComponent<EnemyPresentation>();

            string dir = System.IO.Path.GetDirectoryName(EnemyPrefabPath);
            if (!AssetDatabase.IsValidFolder(dir))
            {
                AssetDatabase.CreateFolder("Assets", "Prefabs");
            }

            var prefab = PrefabUtility.SaveAsPrefabAsset(enemy, EnemyPrefabPath);
            Object.DestroyImmediate(enemy);
            return prefab.GetComponent<NetworkObject>();
        }

        private static void EnsureSceneSystems(NetworkObject enemyPrefab)
        {
            EnsureLayer("Enemy");

            var systems = GameObject.Find("GameplaySystems");
            if (systems == null)
            {
                systems = new GameObject("GameplaySystems");
            }

            GetOrAdd<NetworkObject>(systems);
            GetOrAdd<SessionManager>(systems);
            GetOrAdd<GameplayMatchController>(systems);
            var waveSpawner = GetOrAdd<WaveSpawner>(systems);
            GetOrAdd<GameplayHUD>(systems);
            GetOrAdd<CastleHealthManager>(systems);
            GetOrAdd<MatchEndController>(systems);
            GetOrAdd<MatchResultsUI>(systems);

            var waveSo = new SerializedObject(waveSpawner);
            waveSo.FindProperty("enemyPrefab").objectReferenceValue = enemyPrefab;
            waveSo.ApplyModifiedPropertiesWithoutUndo();

            var registryRoot = GameObject.Find("SpawnPoints");
            if (registryRoot == null)
            {
                registryRoot = new GameObject("SpawnPoints");
            }

            var registry = GetOrAdd<TowerSpawnRegistry>(registryRoot);

            Transform playerParent = registryRoot.transform.Find("PlayerSpawns");
            if (playerParent == null)
            {
                playerParent = new GameObject("PlayerSpawns").transform;
                playerParent.SetParent(registryRoot.transform);
            }

            Transform enemyParent = registryRoot.transform.Find("EnemySpawns");
            if (enemyParent == null)
            {
                enemyParent = new GameObject("EnemySpawns").transform;
                enemyParent.SetParent(registryRoot.transform);
            }

            Transform blueCastle = GameObject.Find(TeamVisualUtility.BlueTeamCastleName)?.transform;
            Transform redCastle = GameObject.Find(TeamVisualUtility.RedTeamCastleName)?.transform;
            Vector3 redCastleCenter = redCastle != null ? redCastle.position : new Vector3(7.6f, 0f, -176.8f);
            Vector3 blueCastleCenter = blueCastle != null ? blueCastle.position : new Vector3(26.35f, 0f, 60.16f);
            EnsureCastleRooftopPlayerSpawns(playerParent, blueCastle, redCastle);
            EnsureTeamEnemyLanes(enemyParent, blueCastleCenter, redCastleCenter);

            var blueMarchTarget = registryRoot.transform.Find("BlueMinionMarchTarget");
            if (blueMarchTarget == null)
            {
                var targetGo = new GameObject("BlueMinionMarchTarget");
                targetGo.transform.SetParent(registryRoot.transform);
                targetGo.transform.position = redCastleCenter;
                blueMarchTarget = targetGo.transform;
            }
            else
            {
                blueMarchTarget.position = redCastleCenter;
            }

            var redMarchTarget = registryRoot.transform.Find("RedMinionMarchTarget");
            if (redMarchTarget == null)
            {
                var targetGo = new GameObject("RedMinionMarchTarget");
                targetGo.transform.SetParent(registryRoot.transform);
                targetGo.transform.position = blueCastleCenter;
                redMarchTarget = targetGo.transform;
            }
            else
            {
                redMarchTarget.position = blueCastleCenter;
            }

            Transform blueEnemyParent = enemyParent.Find("BlueTeamSpawns");
            Transform redEnemyParent = enemyParent.Find("RedTeamSpawns");

            var regSo = new SerializedObject(registry);
            regSo.FindProperty("playerSpawnPoints").arraySize = playerParent.childCount;
            for (int i = 0; i < playerParent.childCount; i++)
            {
                regSo.FindProperty("playerSpawnPoints").GetArrayElementAtIndex(i).objectReferenceValue =
                    playerParent.GetChild(i);
            }

            WriteSpawnArray(regSo, "blueTeamEnemySpawnPoints", blueEnemyParent);
            WriteSpawnArray(regSo, "redTeamEnemySpawnPoints", redEnemyParent);
            regSo.FindProperty("blueMinionMarchTarget").objectReferenceValue = blueMarchTarget;
            regSo.FindProperty("redMinionMarchTarget").objectReferenceValue = redMarchTarget;
            regSo.ApplyModifiedPropertiesWithoutUndo();

            var nm = Object.FindAnyObjectByType<NetworkManager>();
            if (nm != null)
            {
                GetOrAdd<NetworkBootstrap>(nm.gameObject);
            }

            var scenePlayer = GameObject.Find("Player");
            if (scenePlayer != null)
            {
                scenePlayer.SetActive(false);
            }

            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(
                UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene());
        }

        private static void WriteSpawnArray(SerializedObject regSo, string propertyName, Transform parent)
        {
            if (parent == null)
            {
                regSo.FindProperty(propertyName).arraySize = 0;
                return;
            }

            regSo.FindProperty(propertyName).arraySize = parent.childCount;
            for (int i = 0; i < parent.childCount; i++)
            {
                regSo.FindProperty(propertyName).GetArrayElementAtIndex(i).objectReferenceValue = parent.GetChild(i);
            }
        }

        private static void EnsureTeamEnemyLanes(Transform enemyParent, Vector3 blueCastleCenter, Vector3 redCastleCenter)
        {
            Transform blueParent = enemyParent.Find("BlueTeamSpawns");
            if (blueParent == null)
            {
                var go = new GameObject("BlueTeamSpawns");
                go.transform.SetParent(enemyParent);
                blueParent = go.transform;
            }

            Transform redParent = enemyParent.Find("RedTeamSpawns");
            if (redParent == null)
            {
                var go = new GameObject("RedTeamSpawns");
                go.transform.SetParent(enemyParent);
                redParent = go.transform;
            }

            Vector3 blueToRed = redCastleCenter - blueCastleCenter;
            blueToRed.y = 0f;
            if (blueToRed.sqrMagnitude < 1f)
            {
                blueToRed = Vector3.forward;
            }

            Vector3 spawnBlue = blueCastleCenter + blueToRed.normalized * 4f;
            Vector3 spawnRed = redCastleCenter - blueToRed.normalized * 4f;
            EnsureSpawnPoints(blueParent, spawnBlue, 4, "BlueEnemySpawn", y: 1f, radius: 4f);
            EnsureSpawnPoints(redParent, spawnRed, 4, "RedEnemySpawn", y: 1f, radius: 4f);
        }

        private static void EnsureCastleRooftopPlayerSpawns(Transform parent, Transform blueCastle, Transform redCastle)
        {
            TeamVisualUtility.PlaceCastleRooftopPlayerSpawns(parent, blueCastle, redCastle);
        }

        private static void EnsureSpawnPoints(Transform parent, Vector3 center, int count, string prefix, float y = 0f,
            float radius = 3f)
        {
            if (parent.childCount >= count)
            {
                return;
            }

            for (int i = parent.childCount; i < count; i++)
            {
                var go = new GameObject($"{prefix}_{i + 1}");
                go.transform.SetParent(parent);
                float angle = (Mathf.PI * 2f * i) / count;
                Vector3 offset = new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                if (prefix.StartsWith("Player"))
                {
                    go.transform.position = center + offset;
                }
                else
                {
                    go.transform.position = new Vector3(center.x + offset.x, y, center.z + offset.z);
                }

                if (prefix.StartsWith("Player"))
                {
                    go.transform.rotation = Quaternion.LookRotation((center - go.transform.position).normalized, Vector3.up);
                }
            }
        }

        private static T GetOrAdd<T>(GameObject go) where T : Component
        {
            T component = go.GetComponent<T>();
            return component != null ? component : go.AddComponent<T>();
        }

        private static void EnsureLayer(string layerName)
        {
            var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tagManager.FindProperty("layers");
            for (int i = 8; i < 32; i++)
            {
                var prop = layers.GetArrayElementAtIndex(i);
                if (prop.stringValue == layerName)
                {
                    return;
                }
            }

            for (int i = 8; i < 32; i++)
            {
                var prop = layers.GetArrayElementAtIndex(i);
                if (string.IsNullOrEmpty(prop.stringValue))
                {
                    prop.stringValue = layerName;
                    tagManager.ApplyModifiedProperties();
                    return;
                }
            }
        }
    }
}
#endif
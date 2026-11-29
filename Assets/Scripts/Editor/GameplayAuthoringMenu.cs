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
                renderer.sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit"))
                {
                    color = new Color(0.85f, 0.2f, 0.2f)
                };
            }

            enemy.AddComponent<NetworkObject>();
            enemy.AddComponent<NetworkTransform>();
            enemy.AddComponent<EnemyHealth>();
            enemy.AddComponent<EnemyMovement>();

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

            Vector3 castleCenter = new Vector3(7.6f, 0f, -176.8f);
            EnsureSpawnPoints(playerParent, castleCenter + new Vector3(33f, 19.85f, 139f), 4, "PlayerSpawn");
            EnsureSpawnPoints(enemyParent, castleCenter, 6, "EnemySpawn", y: 0.5f, radius: 35f);

            var target = registryRoot.transform.Find("EnemyTarget");
            if (target == null)
            {
                var targetGo = new GameObject("EnemyTarget");
                targetGo.transform.SetParent(registryRoot.transform);
                targetGo.transform.position = castleCenter;
                target = targetGo.transform;
            }

            var regSo = new SerializedObject(registry);
            regSo.FindProperty("playerSpawnPoints").arraySize = playerParent.childCount;
            for (int i = 0; i < playerParent.childCount; i++)
            {
                regSo.FindProperty("playerSpawnPoints").GetArrayElementAtIndex(i).objectReferenceValue =
                    playerParent.GetChild(i);
            }

            regSo.FindProperty("enemySpawnPoints").arraySize = enemyParent.childCount;
            for (int i = 0; i < enemyParent.childCount; i++)
            {
                regSo.FindProperty("enemySpawnPoints").GetArrayElementAtIndex(i).objectReferenceValue =
                    enemyParent.GetChild(i);
            }

            regSo.FindProperty("enemyMoveTarget").objectReferenceValue = target;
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
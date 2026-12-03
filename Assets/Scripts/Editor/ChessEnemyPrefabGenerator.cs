#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using MultiplayerGame.Gameplay;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEditor;
using UnityEngine;

namespace MultiplayerGame.Editor
{
    [InitializeOnLoad]
    public static class ChessEnemyPrefabGenerator
    {
        private const string OutputFolder = "Assets/Prefabs/Enemies";
        private const string BaseEnemyPrefabPath = "Assets/Prefabs/Enemy.prefab";
        private const string NetworkPrefabsAssetPath = "Assets/DefaultNetworkPrefabs.asset";
        private const string GeneratorVersionPrefKey = "MultiplayerGame.ChessEnemyPrefabGenerator.Version";
        private const int CurrentGeneratorVersion = 5;
        private const float TargetPawnHeight = 3.2f;

        private struct ChessEnemySpec
        {
            public string PrefabName;
            public string FbxPath;
            public int MaxHealth;
            public float MoveSpeed;
            public int CastleDamage;
            public int CoinReward;
            public int MinWave;
            public float Weight;
        }

        private static readonly ChessEnemySpec[] Specs =
        {
            new ChessEnemySpec
            {
                PrefabName = "Enemy_Pawn",
                FbxPath = "Assets/EnemyModels/Figures  x8/Pawn/Pion 8x.fbx",
                MaxHealth = 30,
                MoveSpeed = 3.5f,
                CastleDamage = 6,
                CoinReward = 6,
                MinWave = 0,
                Weight = 5.0f,
            },
            new ChessEnemySpec
            {
                PrefabName = "Enemy_Horse",
                FbxPath = "Assets/EnemyModels/Figures  x8/Horse/Kon 8x.fbx",
                MaxHealth = 50,
                MoveSpeed = 5.2f,
                CastleDamage = 8,
                CoinReward = 10,
                MinWave = 1,
                Weight = 3.0f,
            },
            new ChessEnemySpec
            {
                PrefabName = "Enemy_Goniec",
                FbxPath = "Assets/EnemyModels/Figures  x8/Goniec/Goniec 8x.fbx",
                MaxHealth = 65,
                MoveSpeed = 4.2f,
                CastleDamage = 10,
                CoinReward = 14,
                MinWave = 2,
                Weight = 2.5f,
            },
            new ChessEnemySpec
            {
                PrefabName = "Enemy_Tower",
                FbxPath = "Assets/EnemyModels/Figures  x8/Tower/Wieza 8x.fbx",
                MaxHealth = 105,
                MoveSpeed = 2.4f,
                CastleDamage = 14,
                CoinReward = 20,
                MinWave = 3,
                Weight = 1.8f,
            },
            new ChessEnemySpec
            {
                PrefabName = "Enemy_Hetman",
                FbxPath = "Assets/EnemyModels/Figures  x8/Hetman/Hetman 8x.fbx",
                MaxHealth = 140,
                MoveSpeed = 3.8f,
                CastleDamage = 18,
                CoinReward = 30,
                MinWave = 5,
                Weight = 1.2f,
            },
            new ChessEnemySpec
            {
                PrefabName = "Enemy_King",
                FbxPath = "Assets/EnemyModels/Figures  x8/King/Krol 8x.fbx",
                MaxHealth = 210,
                MoveSpeed = 2.0f,
                CastleDamage = 25,
                CoinReward = 45,
                MinWave = 6,
                Weight = 0.8f,
            },
        };

        static ChessEnemyPrefabGenerator()
        {
            EditorApplication.delayCall += AutoGenerateIfMissing;
        }

        private static void AutoGenerateIfMissing()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            bool missingPawn = AssetDatabase.LoadAssetAtPath<GameObject>($"{OutputFolder}/Enemy_Pawn.prefab") == null;
            int savedVersion = EditorPrefs.GetInt(GeneratorVersionPrefKey, 0);
            if (!missingPawn && savedVersion >= CurrentGeneratorVersion)
            {
                return;
            }

            GenerateAllChessEnemies();
        }

        [MenuItem("Tools/Multiplayer/Generate Chess Enemy Prefabs")]
        public static void GenerateAllChessEnemies()
        {
            EnsureFolder(OutputFolder);
            int enemyLayer = LayerMask.NameToLayer("Enemy");
            Material enemyMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/EnemyLit.mat");
            GameObject baseEnemy = AssetDatabase.LoadAssetAtPath<GameObject>(BaseEnemyPrefabPath);
            EnemyHealth baseHealth = baseEnemy != null ? baseEnemy.GetComponent<EnemyHealth>() : null;

            float sharedScale = ComputeSharedScaleFromPawn();
            var generatedEntries = new List<EnemyWaveEntry>();
            var netPrefabsToRegister = new List<GameObject>();

            for (int i = 0; i < Specs.Length; i++)
            {
                ChessEnemySpec spec = Specs[i];
                GameObject prefabAsset = CreateOrUpdateEnemyPrefab(spec, sharedScale, enemyLayer, enemyMat, baseHealth);
                if (prefabAsset == null)
                {
                    continue;
                }

                netPrefabsToRegister.Add(prefabAsset);
                var netObj = prefabAsset.GetComponent<NetworkObject>();
                if (netObj != null)
                {
                    generatedEntries.Add(new EnemyWaveEntry
                    {
                        enemyName = spec.PrefabName,
                        prefab = netObj,
                        minWave = spec.MinWave,
                        spawnWeight = spec.Weight,
                    });
                }
            }

            RegisterInDefaultNetworkPrefabs(netPrefabsToRegister);
            WireSceneWaveSpawner(generatedEntries);
            EditorPrefs.SetInt(GeneratorVersionPrefKey, CurrentGeneratorVersion);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[ChessEnemyPrefabGenerator] Generated {generatedEntries.Count} chess enemy prefabs in {OutputFolder}.");
        }

        private static float ComputeSharedScaleFromPawn()
        {
            GameObject pawnFbx = AssetDatabase.LoadAssetAtPath<GameObject>(Specs[0].FbxPath);
            if (pawnFbx == null)
            {
                return 1f;
            }

            GameObject temp = Object.Instantiate(pawnFbx);
            Bounds bounds = CalculateHierarchyBounds(temp);
            Object.DestroyImmediate(temp);

            if (bounds.size.y <= 0.001f)
            {
                return 1f;
            }

            return TargetPawnHeight / bounds.size.y;
        }

        private static GameObject CreateOrUpdateEnemyPrefab(
            ChessEnemySpec spec,
            float sharedScale,
            int enemyLayer,
            Material enemyMat,
            EnemyHealth baseHealth)
        {
            GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(spec.FbxPath);
            if (fbx == null)
            {
                Debug.LogWarning($"[ChessEnemyPrefabGenerator] Missing FBX at {spec.FbxPath}");
                return null;
            }

            var root = new GameObject(spec.PrefabName);
            if (enemyLayer >= 0)
            {
                root.layer = enemyLayer;
            }

            GameObject visual = Object.Instantiate(fbx);
            visual.name = "Visual";
            visual.transform.SetParent(root.transform, false);
            visual.transform.localScale = visual.transform.localScale * sharedScale;

            Bounds visualBounds = CalculateHierarchyBounds(visual);
            float bottomOffset = -1f - visualBounds.min.y;
            visual.transform.localPosition = new Vector3(-visualBounds.center.x, bottomOffset, -visualBounds.center.z);

            Bounds alignedBounds = CalculateHierarchyBounds(visual);

            Material resolvedMat = ResolveEnemyMaterial(enemyMat);
            if (resolvedMat != null)
            {
                Renderer[] renderers = visual.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < renderers.Length; i++)
                {
                    renderers[i].sharedMaterial = resolvedMat;
                }
            }

            if (enemyLayer >= 0)
            {
                SetLayerRecursive(root, enemyLayer);
            }

            var collider = root.AddComponent<CapsuleCollider>();
            collider.direction = 1;
            collider.height = Mathf.Max(2.0f, alignedBounds.size.y);
            collider.radius = Mathf.Clamp(Mathf.Max(alignedBounds.extents.x, alignedBounds.extents.z), 0.6f, 3.0f);
            collider.center = new Vector3(0f, alignedBounds.center.y, 0f);

            root.AddComponent<NetworkObject>();
            var nt = root.AddComponent<NetworkTransform>();
            nt.enabled = false;

            var health = root.AddComponent<EnemyHealth>();
            var healthSo = new SerializedObject(health);
            healthSo.FindProperty("maxHealth").intValue = spec.MaxHealth;
            healthSo.FindProperty("castleDamage").intValue = spec.CastleDamage;
            healthSo.FindProperty("coinReward").intValue = spec.CoinReward;
            if (baseHealth != null)
            {
                var baseSo = new SerializedObject(baseHealth);
                healthSo.CopyFromSerializedProperty(baseSo.FindProperty("hitSound"));
                healthSo.CopyFromSerializedProperty(baseSo.FindProperty("rareExtraSound"));
                healthSo.FindProperty("rareSoundChance").floatValue = baseSo.FindProperty("rareSoundChance").floatValue;
            }
            healthSo.ApplyModifiedPropertiesWithoutUndo();

            var movement = root.AddComponent<EnemyMovement>();
            var moveSo = new SerializedObject(movement);
            moveSo.FindProperty("baseMoveSpeed").floatValue = spec.MoveSpeed;
            moveSo.ApplyModifiedPropertiesWithoutUndo();

            root.AddComponent<EnemyPresentation>();
            root.AddComponent<EnemyHealthBar>();

            string prefabPath = $"{OutputFolder}/{spec.PrefabName}.prefab";
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            Object.DestroyImmediate(root);
            return saved;
        }

        private static Bounds CalculateHierarchyBounds(GameObject go)
        {
            Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
            {
                return new Bounds(go.transform.position, Vector3.one);
            }

            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                bounds.Encapsulate(renderers[i].bounds);
            }

            return bounds;
        }

        private static Material ResolveEnemyMaterial(Material enemyMat)
        {
            if (enemyMat != null && enemyMat.shader != null && enemyMat.shader.name.StartsWith("Universal Render Pipeline"))
            {
                return enemyMat;
            }

            Shader urp = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Simple Lit");
            if (enemyMat != null && urp != null)
            {
                enemyMat.shader = urp;
                EditorUtility.SetDirty(enemyMat);
                return enemyMat;
            }

            return enemyMat;
        }

        private static void SetLayerRecursive(GameObject go, int layer)
        {
            go.layer = layer;
            for (int i = 0; i < go.transform.childCount; i++)
            {
                SetLayerRecursive(go.transform.GetChild(i).gameObject, layer);
            }
        }

        private static void RegisterInDefaultNetworkPrefabs(List<GameObject> prefabs)
        {
            var listAsset = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(NetworkPrefabsAssetPath);
            if (listAsset == null)
            {
                Debug.LogWarning($"[ChessEnemyPrefabGenerator] Could not find {NetworkPrefabsAssetPath}");
                return;
            }

            bool changed = false;
            for (int i = 0; i < prefabs.Count; i++)
            {
                GameObject prefab = prefabs[i];
                if (prefab == null || listAsset.Contains(prefab))
                {
                    continue;
                }

                listAsset.Add(new NetworkPrefab { Prefab = prefab });
                changed = true;
            }

            if (changed)
            {
                EditorUtility.SetDirty(listAsset);
            }
        }

        private static void WireSceneWaveSpawner(List<EnemyWaveEntry> entries)
        {
            if (entries == null || entries.Count == 0)
            {
                return;
            }

            WaveSpawner spawner = Object.FindAnyObjectByType<WaveSpawner>();
            if (spawner == null)
            {
                return;
            }

            spawner.ConfigureEnemyTypes(entries);
            EditorUtility.SetDirty(spawner);
        }

        private static void EnsureFolder(string assetPath)
        {
            string[] parts = assetPath.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = $"{current}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }

                current = next;
            }
        }
    }
}
#endif

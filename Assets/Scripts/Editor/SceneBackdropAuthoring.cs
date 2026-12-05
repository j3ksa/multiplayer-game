#if UNITY_EDITOR
using MultiplayerGame.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MultiplayerGame.Editor
{
    /// <summary>
    /// Recreates or repairs the static diorama backdrop in the active scene.
    /// </summary>
    public static class SceneBackdropAuthoring
    {
        private const string BackdropRootName = "SceneBackdrop";
        private const string BackdropMaterialPath = "Assets/Environment/BackdropHills.mat";
        private const string SkyboxMaterialPath = "Assets/Environment/DioramaSkybox.mat";

        [MenuItem("Tools/Multiplayer/Setup Scene Backdrop")]
        public static void SetupSceneBackdrop()
        {
            Material hillsMat = AssetDatabase.LoadAssetAtPath<Material>(BackdropMaterialPath);
            Material skyMat = AssetDatabase.LoadAssetAtPath<Material>(SkyboxMaterialPath);
            if (hillsMat == null || skyMat == null)
            {
                Debug.LogError("[SceneBackdropAuthoring] Missing Environment materials. Ensure Assets/Environment is imported.");
                return;
            }

            RenderSettings.skybox = skyMat;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.62f, 0.74f, 0.86f);
            RenderSettings.fogStartDistance = 100f;
            RenderSettings.fogEndDistance = 260f;

            Transform root = EnsureRoot();
            EnsureQuad(root, "BackdropLeft", new Vector3(-50f, 12f, -58f), Quaternion.Euler(0f, 90f, 0f), hillsMat);
            EnsureQuad(root, "BackdropRight", new Vector3(50f, 12f, -58f), Quaternion.Euler(0f, -90f, 0f), hillsMat);

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            Debug.Log("[SceneBackdropAuthoring] Scene backdrop and render settings updated.");
        }

        private static Transform EnsureRoot()
        {
            GameObject existing = GameObject.Find(BackdropRootName);
            GameObject rootGo = existing != null ? existing : new GameObject(BackdropRootName);
            rootGo.layer = LayerMask.NameToLayer("Ignore Raycast");
            if (rootGo.GetComponent<SceneBackdropMarker>() == null)
            {
                rootGo.AddComponent<SceneBackdropMarker>();
            }

            return rootGo.transform;
        }

        private static void EnsureQuad(Transform parent, string name, Vector3 localPosition, Quaternion localRotation, Material material)
        {
            Transform child = parent.Find(name);
            GameObject quadGo = child != null ? child.gameObject : GameObject.CreatePrimitive(PrimitiveType.Quad);
            quadGo.name = name;
            quadGo.transform.SetParent(parent, false);
            quadGo.transform.localPosition = localPosition;
            quadGo.transform.localRotation = localRotation;
            quadGo.transform.localScale = new Vector3(100f, 40f, 1f);
            quadGo.layer = LayerMask.NameToLayer("Ignore Raycast");

            Collider collider = quadGo.GetComponent<Collider>();
            if (collider != null)
            {
                Object.DestroyImmediate(collider);
            }

            MeshRenderer renderer = quadGo.GetComponent<MeshRenderer>();
            if (renderer != null)
            {
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            }
        }
    }
}
#endif
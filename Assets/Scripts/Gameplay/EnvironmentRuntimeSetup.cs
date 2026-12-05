using UnityEngine;

namespace MultiplayerGame.Gameplay
{
    /// <summary>
    /// Play-mode fixes for URP materials and environment collision on imported castle meshes.
    /// </summary>
    public static class EnvironmentRuntimeSetup
    {
        public static void Apply()
        {
            UpgradeMaterialsToUrp();
            EnsureEnvironmentColliders();
        }

        private static void UpgradeMaterialsToUrp()
        {
            Shader urp = Shader.Find("Universal Render Pipeline/Lit");
            if (urp == null)
            {
                urp = Shader.Find("Universal Render Pipeline/Simple Lit");
            }

            if (urp == null)
            {
                urp = Shader.Find("Universal Render Pipeline/Unlit");
            }

            if (urp == null)
            {
                Debug.LogWarning("[EnvironmentRuntimeSetup] No URP shader found. Ground may stay pink.");
                return;
            }

            var renderers = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include);
            for (int i = 0; i < renderers.Length; i++)
            {
                Material[] shared = renderers[i].sharedMaterials;
                bool changed = false;
                for (int m = 0; m < shared.Length; m++)
                {
                    Material mat = shared[m];
                    if (mat == null)
                    {
                        continue;
                    }

                    if (IsUrpShader(mat.shader))
                    {
                        continue;
                    }

                    Color color = Color.gray;
                    if (mat.HasProperty("_BaseColor"))
                    {
                        color = mat.GetColor("_BaseColor");
                    }
                    else if (mat.HasProperty("_Color"))
                    {
                        color = mat.GetColor("_Color");
                    }

                    mat.shader = urp;
                    if (mat.HasProperty("_BaseColor"))
                    {
                        mat.SetColor("_BaseColor", color);
                    }

                    if (mat.HasProperty("_Color"))
                    {
                        mat.SetColor("_Color", color);
                    }

                    changed = true;
                }

                if (changed)
                {
                    renderers[i].sharedMaterials = shared;
                }
            }
        }

        private static bool IsUrpShader(Shader shader)
        {
            if (shader == null)
            {
                return false;
            }

            string name = shader.name;
            if (string.IsNullOrEmpty(name) || name.Contains("InternalErrorShader") || name.Contains("Hidden/InternalError"))
            {
                return false;
            }

            return name.StartsWith("Universal Render Pipeline");
        }

        private static void EnsureEnvironmentColliders()
        {
            var filters = Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include);
            for (int i = 0; i < filters.Length; i++)
            {
                MeshFilter filter = filters[i];
                if (filter == null || filter.sharedMesh == null)
                {
                    continue;
                }

                if (filter.GetComponent<Collider>() != null)
                {
                    continue;
                }

                if (filter.GetComponent<CharacterController>() != null)
                {
                    continue;
                }

                if (filter.GetComponentInParent<Unity.Netcode.NetworkObject>() != null)
                {
                    continue;
                }

                if (filter.GetComponentInParent<SceneBackdropMarker>() != null)
                {
                    continue;
                }

                var collider = filter.gameObject.AddComponent<MeshCollider>();
                collider.sharedMesh = filter.sharedMesh;
            }
        }
    }
}

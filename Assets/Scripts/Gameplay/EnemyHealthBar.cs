using UnityEngine;

namespace MultiplayerGame.Gameplay
{
    [RequireComponent(typeof(EnemyHealth))]
    public class EnemyHealthBar : MonoBehaviour
    {
        [SerializeField] private float barWidth = 2.0f;
        [SerializeField] private float barHeight = 0.25f;
        [SerializeField] private float verticalMargin = 0.5f;
        [SerializeField] private float fallbackHeight = 3.5f;

        private static readonly int BaseColorShaderId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorShaderId = Shader.PropertyToID("_Color");
        private static Material sharedUnlitMaterial;

        private EnemyHealth enemyHealth;
        private Transform barRoot;
        private Transform fillTransform;
        private MeshRenderer bgRenderer;
        private MeshRenderer fillRenderer;
        private MaterialPropertyBlock bgBlock;
        private MaterialPropertyBlock fillBlock;

        private float currentNormalized = 1f;
        private int lastKnownHealth = -1;
        private float hitFlashTimer;
        private Camera cachedCamera;

        private void Awake()
        {
            enemyHealth = GetComponent<EnemyHealth>();
            bgBlock = new MaterialPropertyBlock();
            fillBlock = new MaterialPropertyBlock();
            BuildVisuals();
        }

        private void OnEnable()
        {
            if (enemyHealth != null)
            {
                enemyHealth.OnHealthChanged += HandleHealthChanged;
                RefreshFromHealth(enemyHealth.CurrentHealth, enemyHealth.MaxHealth, false);
            }
        }

        private void OnDisable()
        {
            if (enemyHealth != null)
            {
                enemyHealth.OnHealthChanged -= HandleHealthChanged;
            }
        }

        private void LateUpdate()
        {
            if (barRoot == null)
            {
                return;
            }

            if (hitFlashTimer > 0f)
            {
                hitFlashTimer = Mathf.Max(0f, hitFlashTimer - Time.deltaTime);
                ApplyFillColor();
            }

            Camera cam = ResolveCamera();
            if (cam != null)
            {
                barRoot.rotation = Quaternion.LookRotation(cam.transform.forward, cam.transform.up);
            }
        }

        private void HandleHealthChanged(int current, int max)
        {
            bool damaged = lastKnownHealth > 0 && current < lastKnownHealth;
            RefreshFromHealth(current, max, damaged);
        }

        private void RefreshFromHealth(int current, int max, bool damaged)
        {
            lastKnownHealth = current;
            currentNormalized = max > 0 ? Mathf.Clamp01((float)current / max) : 0f;

            if (damaged)
            {
                hitFlashTimer = 0.12f;
            }

            if (barRoot != null)
            {
                barRoot.gameObject.SetActive(current > 0);
            }

            if (fillTransform != null)
            {
                fillTransform.localScale = new Vector3(Mathf.Max(0.001f, barWidth * currentNormalized), barHeight * 0.78f, 1f);
                fillTransform.localPosition = new Vector3(-barWidth * (1f - currentNormalized) * 0.5f, 0f, -0.005f);
            }

            ApplyFillColor();
        }

        private void ApplyFillColor()
        {
            if (fillRenderer == null)
            {
                return;
            }

            Color color;
            if (hitFlashTimer > 0f)
            {
                color = Color.white;
            }
            else if (currentNormalized > 0.5f)
            {
                color = Color.Lerp(new Color(0.95f, 0.8f, 0.15f), new Color(0.2f, 0.88f, 0.28f), (currentNormalized - 0.5f) * 2f);
            }
            else
            {
                color = Color.Lerp(new Color(0.92f, 0.18f, 0.18f), new Color(0.95f, 0.8f, 0.15f), currentNormalized * 2f);
            }

            fillRenderer.GetPropertyBlock(fillBlock);
            fillBlock.SetColor(BaseColorShaderId, color);
            fillBlock.SetColor(ColorShaderId, color);
            fillRenderer.SetPropertyBlock(fillBlock);
        }

        private void BuildVisuals()
        {
            if (barRoot != null)
            {
                return;
            }

            var rootGo = new GameObject("HealthBar");
            barRoot = rootGo.transform;
            barRoot.SetParent(transform, false);
            barRoot.localPosition = new Vector3(0f, ComputeLocalBarHeight(), 0f);

            Material mat = GetSharedUnlitMaterial();

            bgRenderer = CreateBarQuad("Background", barRoot, new Vector3(0f, 0f, 0f), new Vector3(barWidth + 0.08f, barHeight + 0.06f, 1f), mat);
            bgRenderer.GetPropertyBlock(bgBlock);
            Color bgColor = new Color(0.08f, 0.08f, 0.1f, 0.88f);
            bgBlock.SetColor(BaseColorShaderId, bgColor);
            bgBlock.SetColor(ColorShaderId, bgColor);
            bgRenderer.SetPropertyBlock(bgBlock);

            fillRenderer = CreateBarQuad("Fill", barRoot, new Vector3(0f, 0f, -0.005f), new Vector3(barWidth, barHeight * 0.78f, 1f), mat);
            fillTransform = fillRenderer.transform;
        }

        private float ComputeLocalBarHeight()
        {
            Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
            bool hasBounds = false;
            Bounds combined = default;

            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null || (barRoot != null && r.transform.IsChildOf(barRoot)))
                {
                    continue;
                }

                if (!hasBounds)
                {
                    combined = r.bounds;
                    hasBounds = true;
                }
                else
                {
                    combined.Encapsulate(r.bounds);
                }
            }

            if (!hasBounds)
            {
                return fallbackHeight;
            }

            float worldTop = combined.max.y + verticalMargin;
            float scaleY = Mathf.Max(0.01f, transform.lossyScale.y);
            return (worldTop - transform.position.y) / scaleY;
        }

        private static MeshRenderer CreateBarQuad(string name, Transform parent, Vector3 localPos, Vector3 localScale, Material mat)
        {
            GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = name;
            Collider col = quad.GetComponent<Collider>();
            if (col != null)
            {
                Destroy(col);
            }

            quad.transform.SetParent(parent, false);
            quad.transform.localPosition = localPos;
            quad.transform.localScale = localScale;

            var mr = quad.GetComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            if (mat != null)
            {
                mr.sharedMaterial = mat;
            }

            return mr;
        }

        private Camera ResolveCamera()
        {
            if (cachedCamera != null && cachedCamera.isActiveAndEnabled)
            {
                return cachedCamera;
            }

            cachedCamera = Camera.main;
            if (cachedCamera != null && cachedCamera.isActiveAndEnabled)
            {
                return cachedCamera;
            }

            Camera[] cameras = FindObjectsByType<Camera>(FindObjectsSortMode.None);
            for (int i = 0; i < cameras.Length; i++)
            {
                if (cameras[i] != null && cameras[i].isActiveAndEnabled)
                {
                    cachedCamera = cameras[i];
                    return cachedCamera;
                }
            }

            return null;
        }

        private static Material GetSharedUnlitMaterial()
        {
            if (sharedUnlitMaterial != null)
            {
                return sharedUnlitMaterial;
            }

            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null)
            {
                shader = Shader.Find("Unlit/Color");
            }

            if (shader == null)
            {
                shader = Shader.Find("Sprites/Default");
            }

            if (shader == null)
            {
                return null;
            }

            sharedUnlitMaterial = new Material(shader);
            if (sharedUnlitMaterial.HasProperty(BaseColorShaderId))
            {
                sharedUnlitMaterial.SetColor(BaseColorShaderId, Color.white);
            }

            return sharedUnlitMaterial;
        }
    }
}

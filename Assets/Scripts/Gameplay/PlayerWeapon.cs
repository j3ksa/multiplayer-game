using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;

namespace MultiplayerGame.Gameplay
{
    /// <summary>
    /// Owner sends fire requests; host validates with a hitscan raycast.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public class PlayerWeapon : NetworkBehaviour
    {
        [SerializeField] private float fireCooldown = 0.18f;
        [SerializeField] private float maxRayDistance = 250f;
        [SerializeField] private int damagePerShot = 10;
        [SerializeField] private TowerTopPlayerLook look;

        private static Material tracerMaterial;
        private float nextFireTime;

        private void Awake()
        {
            if (look == null)
            {
                look = GetComponent<TowerTopPlayerLook>();
            }
        }

        private void Update()
        {
            if (!IsSpawned || (!IsOwner && !IsLocalPlayer))
            {
                return;
            }

            if (GameplayInput.FireHeld && Time.time >= nextFireTime)
            {
                nextFireTime = Time.time + fireCooldown;
                FireFromOwnerView();
            }
        }

        private void FireFromOwnerView()
        {
            Transform camTransform = ResolveCamera();
            Vector3 direction = camTransform.forward;
            Vector3 origin = camTransform.position + direction * 0.5f;
            Vector3 tracerStart = camTransform.position + direction * 3.5f;
            Vector3 tracerEnd = camTransform.position + direction * 90f;

            DrawTracer(tracerStart, tracerEnd, Color.yellow);
            FireServerRpc(origin, direction);
        }

        private Transform ResolveCamera()
        {
            if (look != null && look.CameraHolder != null)
            {
                return look.CameraHolder;
            }

            Camera cam = GetComponentInChildren<Camera>(true);
            return cam != null ? cam.transform : transform;
        }

        [Rpc(SendTo.Server)]
        private void FireServerRpc(Vector3 origin, Vector3 direction, RpcParams rpcParams = default)
        {
            direction.Normalize();
            if (direction.sqrMagnitude < 0.01f)
            {
                return;
            }

            ulong senderId = rpcParams.Receive.SenderClientId;
            Vector3 end = origin + direction * maxRayDistance;
            Color tracerColor = Color.yellow;

            RaycastHit[] hits = Physics.RaycastAll(
                origin,
                direction,
                maxRayDistance,
                ~0,
                QueryTriggerInteraction.Ignore);

            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            for (int i = 0; i < hits.Length; i++)
            {
                Collider hitCollider = hits[i].collider;
                if (hitCollider == null)
                {
                    continue;
                }

                if (hitCollider.transform == transform || hitCollider.transform.IsChildOf(transform))
                {
                    continue;
                }

                EnemyHealth enemy = hitCollider.GetComponentInParent<EnemyHealth>();
                if (enemy == null)
                {
                    continue;
                }

                enemy.ApplyDamage(damagePerShot, senderId);
                end = hits[i].point;
                tracerColor = Color.red;
                break;
            }

            PlayFireEffectsClientRpc(origin, end, tracerColor);
        }

        [ClientRpc]
        private void PlayFireEffectsClientRpc(Vector3 start, Vector3 end, Color color)
        {
            if (IsOwner || IsLocalPlayer)
            {
                return;
            }

            DrawTracer(start, end, color);
        }

        private static void DrawTracer(Vector3 start, Vector3 end, Color color)
        {
            GameObject tracer = new GameObject("ShotTracer");
            LineRenderer line = tracer.AddComponent<LineRenderer>();
            line.positionCount = 2;
            line.SetPosition(0, start);
            line.SetPosition(1, end);
            line.startWidth = 0.08f;
            line.endWidth = 0.03f;
            line.useWorldSpace = true;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.allowOcclusionWhenDynamic = false;
            line.numCapVertices = 4;
            line.material = GetTracerMaterial();
            line.startColor = color;
            line.endColor = new Color(color.r, color.g, color.b, 0.35f);
            Object.Destroy(tracer, 0.22f);
        }

        private static Material GetTracerMaterial()
        {
            if (tracerMaterial != null)
            {
                return tracerMaterial;
            }

            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null)
            {
                shader = Shader.Find("Universal Render Pipeline/Unlit");
            }

            if (shader == null)
            {
                shader = Shader.Find("Hidden/Internal-Colored");
            }

            tracerMaterial = new Material(shader);
            if (tracerMaterial.HasProperty("_Color"))
            {
                tracerMaterial.SetColor("_Color", Color.white);
            }

            if (tracerMaterial.HasProperty("_BaseColor"))
            {
                tracerMaterial.SetColor("_BaseColor", Color.white);
            }

            return tracerMaterial;
        }
    }
}

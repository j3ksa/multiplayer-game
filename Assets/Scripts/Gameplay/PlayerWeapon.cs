using Unity.Netcode;
using UnityEngine;

namespace MultiplayerGame.Gameplay
{
    /// <summary>
    /// Owner sends fire requests; host validates with a hitscan raycast.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public class PlayerWeapon : NetworkBehaviour
    {
        [SerializeField] private float fireCooldown = 0.2f;
        [SerializeField] private float maxRayDistance = 120f;
        [SerializeField] private int damagePerShot = 10;
        [SerializeField] private LayerMask hitMask = ~0;
        [SerializeField] private TowerTopPlayerLook look;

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
            if (!IsOwner)
            {
                return;
            }

            if (Input.GetButton("Fire1") && Time.time >= nextFireTime)
            {
                nextFireTime = Time.time + fireCooldown;
                FireFromOwnerView();
            }
        }

        private void FireFromOwnerView()
        {
            Transform camTransform = look != null && look.CameraHolder != null
                ? look.CameraHolder
                : transform;

            Vector3 origin = camTransform.position;
            Vector3 direction = camTransform.forward;
            FireServerRpc(origin, direction);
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
            if (Physics.Raycast(origin, direction, out RaycastHit hit, maxRayDistance, hitMask, QueryTriggerInteraction.Ignore))
            {
                var damageable = hit.collider.GetComponentInParent<EnemyHealth>();
                if (damageable != null)
                {
                    damageable.ApplyDamage(damagePerShot, senderId);
                }
            }

            PlayFireEffectsClientRpc(origin, origin + direction * maxRayDistance);
        }

        [ClientRpc]
        private void PlayFireEffectsClientRpc(Vector3 start, Vector3 end)
        {
            Debug.DrawLine(start, end, Color.yellow, 0.1f);
        }
    }
}
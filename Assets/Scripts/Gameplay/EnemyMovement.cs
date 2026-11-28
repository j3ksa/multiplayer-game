using Unity.Netcode;
using UnityEngine;

namespace MultiplayerGame.Gameplay
{
    /// <summary>
    /// Server-side simple movement toward the castle objective.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public class EnemyMovement : NetworkBehaviour
    {
        [SerializeField] private float moveSpeed = 3.5f;
        [SerializeField] private Transform moveTargetOverride;

        private Transform MoveTarget
        {
            get
            {
                if (moveTargetOverride != null)
                {
                    return moveTargetOverride;
                }

                if (TowerSpawnRegistry.Instance != null && TowerSpawnRegistry.Instance.EnemyMoveTarget != null)
                {
                    return TowerSpawnRegistry.Instance.EnemyMoveTarget;
                }

                return null;
            }
        }

        private void Update()
        {
            if (!IsServer)
            {
                return;
            }

            Transform target = MoveTarget;
            if (target == null)
            {
                return;
            }

            Vector3 pos = transform.position;
            Vector3 targetPos = target.position;
            targetPos.y = pos.y;

            Vector3 next = Vector3.MoveTowards(pos, targetPos, moveSpeed * Time.deltaTime);
            transform.position = next;

            Vector3 lookDir = targetPos - pos;
            lookDir.y = 0f;
            if (lookDir.sqrMagnitude > 0.001f)
            {
                transform.rotation = Quaternion.LookRotation(lookDir.normalized);
            }
        }
    }
}
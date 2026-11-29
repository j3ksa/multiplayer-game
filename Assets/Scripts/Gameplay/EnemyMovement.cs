using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

namespace MultiplayerGame.Gameplay
{
    /// <summary>
    /// Host-authoritative enemy walk from the enemy castle toward the player's castle.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public class EnemyMovement : NetworkBehaviour
    {
        [SerializeField] private float moveSpeed = 5f;
        [SerializeField] private Transform moveTargetOverride;

        private readonly NetworkVariable<Vector3> syncedPosition = new NetworkVariable<Vector3>(
            default,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        private readonly NetworkVariable<float> syncedYaw = new NetworkVariable<float>(
            0f,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        private Vector3 cachedTarget;

        public override void OnNetworkSpawn()
        {
            var networkTransform = GetComponent<NetworkTransform>();
            if (networkTransform != null)
            {
                networkTransform.enabled = false;
            }

            cachedTarget = ResolveTargetPosition();
            if (IsServer)
            {
                syncedPosition.Value = transform.position;
                syncedYaw.Value = transform.eulerAngles.y;
            }
            else
            {
                ApplySyncedPose();
            }
        }

        private void Update()
        {
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer)
            {
                TickServerMove();
            }

            ApplySyncedPose();
        }

        private void TickServerMove()
        {
            Vector3 targetPos = ResolveTargetPosition();
            Vector3 pos = transform.position;
            targetPos.y = pos.y;

            Vector3 next = Vector3.MoveTowards(pos, targetPos, moveSpeed * Time.deltaTime);
            Quaternion rot = LookFlat(pos, targetPos, transform.rotation);

            transform.SetPositionAndRotation(next, rot);
            syncedPosition.Value = next;
            syncedYaw.Value = rot.eulerAngles.y;
        }

        private void ApplySyncedPose()
        {
            Vector3 pos = syncedPosition.Value;
            if (pos == default)
            {
                return;
            }

            transform.position = pos;
            transform.rotation = Quaternion.Euler(0f, syncedYaw.Value, 0f);
        }

        private Vector3 ResolveTargetPosition()
        {
            if (moveTargetOverride != null)
            {
                return moveTargetOverride.position;
            }

            if (TowerSpawnRegistry.Instance != null && TowerSpawnRegistry.Instance.EnemyMoveTarget != null)
            {
                return TowerSpawnRegistry.Instance.EnemyMoveTarget.position;
            }

            if (cachedTarget != default)
            {
                return cachedTarget;
            }

            var playerCastle = GameObject.Find("Castle 1");
            if (playerCastle != null)
            {
                Transform gate = FindChildByName(playerCastle.transform, "Tower (1)");
                Vector3 castle = gate != null ? gate.position : playerCastle.transform.position;
                castle.y = 1f;
                return castle;
            }

            return new Vector3(26.35f, 1f, 60.16f);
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

        private static Quaternion LookFlat(Vector3 from, Vector3 to, Quaternion current)
        {
            Vector3 lookDir = to - from;
            lookDir.y = 0f;
            if (lookDir.sqrMagnitude < 0.001f)
            {
                return current;
            }

            return Quaternion.LookRotation(lookDir.normalized);
        }
    }
}

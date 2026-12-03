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
        [SerializeField] private float baseMoveSpeed = 3.5f;
        [SerializeField] private float reachCastleDistance = 3f;
        [SerializeField] private Transform moveTargetOverride;

        private float moveSpeed;
        private int pendingWaveIndex = -1;

        private readonly NetworkVariable<Vector3> syncedPosition = new NetworkVariable<Vector3>(
            default,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        private readonly NetworkVariable<float> syncedYaw = new NetworkVariable<float>(
            0f,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        private Vector3 cachedTarget;

        public void ConfigureForWave(int waveIndex, float speedIncreasePerWave)
        {
            pendingWaveIndex = Mathf.Max(0, waveIndex);
            float baseSpeed = baseMoveSpeed > 0f ? baseMoveSpeed : 3.5f;
            moveSpeed = baseSpeed + pendingWaveIndex * speedIncreasePerWave;
        }

        public void ConfigureForWave(int waveIndex, float speed, float speedIncreasePerWave)
        {
            pendingWaveIndex = Mathf.Max(0, waveIndex);
            float effectiveBase = baseMoveSpeed > 0f ? baseMoveSpeed : speed;
            moveSpeed = effectiveBase + pendingWaveIndex * speedIncreasePerWave;
        }

        public override void OnNetworkSpawn()
        {
            var networkTransform = GetComponent<NetworkTransform>();
            if (networkTransform != null)
            {
                networkTransform.enabled = false;
            }

            if (moveSpeed <= 0f)
            {
                moveSpeed = baseMoveSpeed;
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

            float reachSqr = reachCastleDistance * reachCastleDistance;
            if ((targetPos - pos).sqrMagnitude <= reachSqr)
            {
                TryDamageCastleAndDespawn();
                return;
            }

            Vector3 next = Vector3.MoveTowards(pos, targetPos, moveSpeed * Time.deltaTime);
            if ((targetPos - next).sqrMagnitude <= reachSqr)
            {
                TryDamageCastleAndDespawn();
                return;
            }

            Quaternion rot = LookFlat(pos, targetPos, transform.rotation);

            transform.SetPositionAndRotation(next, rot);
            syncedPosition.Value = next;
            syncedYaw.Value = rot.eulerAngles.y;
        }

        private void TryDamageCastleAndDespawn()
        {
            int teamSlot = 0;
            var presentation = GetComponent<EnemyPresentation>();
            if (presentation != null)
            {
                teamSlot = presentation.TeamSlot;
            }

            int castleDamage = -1;
            var enemyHealth = GetComponent<EnemyHealth>();
            if (enemyHealth != null)
            {
                castleDamage = enemyHealth.CastleDamage;
            }

            if (CastleHealthManager.Instance != null)
            {
                CastleHealthManager.Instance.RegisterMinionReachedCastle(teamSlot, castleDamage);
            }

            if (NetworkObject != null && NetworkObject.IsSpawned)
            {
                NetworkObject.Despawn(true);
            }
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

            int teamSlot = 0;
            var presentation = GetComponent<EnemyPresentation>();
            if (presentation != null)
            {
                teamSlot = presentation.TeamSlot;
            }

            if (TowerSpawnRegistry.Instance != null)
            {
                return TowerSpawnRegistry.Instance.GetEnemyMarchTargetPosition(teamSlot);
            }

            if (cachedTarget != default)
            {
                return cachedTarget;
            }

            return teamSlot == 0
                ? new Vector3(7.6f, 1f, -176.8f)
                : new Vector3(26.35f, 1f, 60.16f);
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

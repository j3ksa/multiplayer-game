using Unity.Netcode;
using UnityEngine;

namespace MultiplayerGame.Gameplay
{
    /// <summary>
    /// Host-authoritative enemy health; despawns at zero HP.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public class EnemyHealth : NetworkBehaviour, IDamageable
    {
        [SerializeField] private int maxHealth = 30;

        private readonly NetworkVariable<int> health = new NetworkVariable<int>(
            30,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        public int CurrentHealth => health.Value;

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                health.Value = maxHealth;
            }
        }

        public void ApplyDamage(int amount, ulong attackerClientId)
        {
            if (!IsServer || amount <= 0)
            {
                return;
            }

            health.Value = Mathf.Max(0, health.Value - amount);
            if (health.Value <= 0)
            {
                Debug.Log($"[EnemyHealth] Enemy defeated by client {attackerClientId}");
                if (NetworkObject.IsSpawned)
                {
                    NetworkObject.Despawn(true);
                }
            }
        }
    }
}
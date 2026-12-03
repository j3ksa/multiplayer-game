using FMODUnity;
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

        [Header("Dźwięki FMOD")]
        [SerializeField] private EventReference hitSound;
        [SerializeField] private EventReference rareExtraSound;
        [Tooltip("Szansa na odpalenie drugiego dźwięku (np. 0.02 = 2%, 0.005 = 0.5%)")]
        [Range(0f, 1f)]
        [SerializeField] private float rareSoundChance = 0.02f;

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
            if (!IsServer || amount <= 0 || health.Value <= 0)
            {
                return;
            }

            health.Value = Mathf.Max(0, health.Value - amount);

            bool playRare = !rareExtraSound.IsNull && Random.value < rareSoundChance;
            PlayHitSoundRpc(transform.position, playRare);

            if (health.Value <= 0)
            {
                Debug.Log($"[EnemyHealth] Enemy defeated by client {attackerClientId}");
                if (NetworkObject.IsSpawned)
                {
                    NetworkObject.Despawn(true);
                }
            }
        }

        [Rpc(SendTo.Everyone)]
        private void PlayHitSoundRpc(Vector3 position, bool playRare)
        {
            if (!hitSound.IsNull)
            {
                RuntimeManager.PlayOneShot(hitSound, position);
            }

            if (playRare && !rareExtraSound.IsNull)
            {
                RuntimeManager.PlayOneShot(rareExtraSound, position);
            }
        }
    }
}
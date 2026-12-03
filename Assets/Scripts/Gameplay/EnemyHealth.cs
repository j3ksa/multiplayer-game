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
        [SerializeField] private int castleDamage = 10;
        [SerializeField] private int coinReward = 10;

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

        public int MaxHealth => Mathf.Max(1, maxHealth);
        public int CurrentHealth => health.Value;
        public int CastleDamage => Mathf.Max(1, castleDamage);
        public int CoinReward => Mathf.Max(0, coinReward);
        public float HealthNormalized => Mathf.Clamp01((float)health.Value / MaxHealth);

        public event System.Action<int, int> OnHealthChanged;

        public override void OnNetworkSpawn()
        {
            health.OnValueChanged += HandleHealthChanged;

            if (IsServer)
            {
                health.Value = maxHealth;
            }

            OnHealthChanged?.Invoke(health.Value, MaxHealth);
        }

        public override void OnNetworkDespawn()
        {
            health.OnValueChanged -= HandleHealthChanged;
        }

        private void HandleHealthChanged(int previous, int current)
        {
            OnHealthChanged?.Invoke(current, MaxHealth);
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
                AwardKillCoins(attackerClientId);
                if (NetworkObject.IsSpawned)
                {
                    NetworkObject.Despawn(true);
                }
            }
        }

        private void AwardKillCoins(ulong attackerClientId)
        {
            if (CoinReward <= 0 || NetworkManager.Singleton == null)
            {
                return;
            }

            if (NetworkManager.Singleton.ConnectedClients.TryGetValue(attackerClientId, out var client)
                && client != null
                && client.PlayerObject != null)
            {
                var weapon = client.PlayerObject.GetComponent<PlayerWeapon>();
                if (weapon != null)
                {
                    weapon.AddCoinsServer(CoinReward);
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
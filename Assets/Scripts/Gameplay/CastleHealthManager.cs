using System;
using Unity.Netcode;
using UnityEngine;

namespace MultiplayerGame.Gameplay
{
    /// <summary>
    /// Synced health for both team castles. Server applies damage when enemy minions reach the gates.
    /// </summary>
    public class CastleHealthManager : NetworkBehaviour
    {
        public static CastleHealthManager Instance { get; private set; }

        [SerializeField] private int maxCastleHealth = 250;
        [SerializeField] private int damagePerMinionReach = 10;

        private readonly NetworkVariable<int> blueCastleHealth = new NetworkVariable<int>(
            250,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        private readonly NetworkVariable<int> redCastleHealth = new NetworkVariable<int>(
            250,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        public int MaxCastleHealth => maxCastleHealth;
        public int DamagePerMinionReach => damagePerMinionReach;

        public event Action<int> OnCastleDefeated;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                return;
            }

            Instance = this;
        }

        public override void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        /// <summary>
        /// Blue minions (slot 0) damage the red castle; red minions (slot 1) damage the blue castle.
        /// </summary>
        public void RegisterMinionReachedCastle(int minionTeamSlot, int damageOverride = -1)
        {
            if (!IsServer)
            {
                return;
            }

            if (MatchEndController.Instance != null && MatchEndController.Instance.IsMatchEnded)
            {
                return;
            }

            int defendedCastleIndex = minionTeamSlot == 0 ? 1 : 0;
            int damage = damageOverride > 0 ? damageOverride : damagePerMinionReach;
            ApplyDamageToCastle(defendedCastleIndex, damage);
        }

        public void ResetForMatch()
        {
            if (!IsServer)
            {
                return;
            }

            blueCastleHealth.Value = maxCastleHealth;
            redCastleHealth.Value = maxCastleHealth;
        }

        public int GetCastleHealth(int castleIndex)
        {
            return castleIndex == 0 ? blueCastleHealth.Value : redCastleHealth.Value;
        }

        public float GetCastleHealthNormalized(int castleIndex)
        {
            if (maxCastleHealth <= 0)
            {
                return 0f;
            }

            return Mathf.Clamp01((float)GetCastleHealth(castleIndex) / maxCastleHealth);
        }

        private void ApplyDamageToCastle(int castleIndex, int amount)
        {
            if (amount <= 0)
            {
                return;
            }

            if (castleIndex == 0)
            {
                int before = blueCastleHealth.Value;
                blueCastleHealth.Value = Mathf.Max(0, before - amount);
                if (before > 0 && blueCastleHealth.Value <= 0)
                {
                    OnCastleDefeated?.Invoke(0);
                }
            }
            else
            {
                int before = redCastleHealth.Value;
                redCastleHealth.Value = Mathf.Max(0, before - amount);
                if (before > 0 && redCastleHealth.Value <= 0)
                {
                    OnCastleDefeated?.Invoke(1);
                }
            }
        }
    }
}
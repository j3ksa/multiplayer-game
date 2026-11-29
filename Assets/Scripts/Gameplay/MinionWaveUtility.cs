using UnityEngine;

namespace MultiplayerGame.Gameplay
{
    public static class MinionWaveUtility
    {
        /// <summary>
        /// Minions that attack castle 0 are team slot 1; attackers of castle 1 are slot 0.
        /// </summary>
        public static int GetAttackerTeamSlot(int defendedCastleIndex)
        {
            return defendedCastleIndex == 0 ? 1 : 0;
        }

        public static int CountLivingMinions(int teamSlot)
        {
            var minions = Object.FindObjectsByType<EnemyHealth>();
            int count = 0;
            for (int i = 0; i < minions.Length; i++)
            {
                EnemyHealth health = minions[i];
                if (health == null || health.CurrentHealth <= 0)
                {
                    continue;
                }

                if (health.NetworkObject == null || !health.NetworkObject.IsSpawned)
                {
                    continue;
                }

                var presentation = health.GetComponent<EnemyPresentation>();
                if (presentation == null || presentation.TeamSlot != teamSlot)
                {
                    continue;
                }

                count++;
            }

            return count;
        }
    }
}
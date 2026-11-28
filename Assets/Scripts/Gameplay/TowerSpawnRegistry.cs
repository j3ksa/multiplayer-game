using UnityEngine;

namespace MultiplayerGame.Gameplay
{
    /// <summary>
    /// Scene singleton holding tower-top player spawn points and ground enemy spawn markers.
    /// Assign transforms in the Inspector on the SpawnPoints hierarchy.
    /// </summary>
    public class TowerSpawnRegistry : MonoBehaviour
    {
        public static TowerSpawnRegistry Instance { get; private set; }

        [SerializeField] private Transform[] playerSpawnPoints;
        [SerializeField] private Transform[] enemySpawnPoints;
        [SerializeField] private Transform enemyMoveTarget;

        public Transform[] PlayerSpawnPoints => playerSpawnPoints;
        public Transform[] EnemySpawnPoints => enemySpawnPoints;
        public Transform EnemyMoveTarget => enemyMoveTarget;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
        }

        public Transform GetPlayerSpawnPoint(ulong clientId)
        {
            if (playerSpawnPoints == null || playerSpawnPoints.Length == 0)
            {
                return transform;
            }

            int index = (int)(clientId % (ulong)playerSpawnPoints.Length);
            return playerSpawnPoints[index];
        }

        public Transform GetEnemySpawnPoint(int index)
        {
            if (enemySpawnPoints == null || enemySpawnPoints.Length == 0)
            {
                return transform;
            }

            return enemySpawnPoints[index % enemySpawnPoints.Length];
        }

        public void Configure(Transform[] players, Transform[] enemies, Transform moveTarget)
        {
            playerSpawnPoints = players;
            enemySpawnPoints = enemies;
            enemyMoveTarget = moveTarget;
        }
    }
}
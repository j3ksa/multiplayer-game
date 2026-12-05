using MultiplayerGame.Networking;
using UnityEngine;

namespace MultiplayerGame.Gameplay
{
    /// <summary>
    /// Scene singleton holding tower-top player spawn points and per-team enemy lanes.
    /// </summary>
    public class TowerSpawnRegistry : MonoBehaviour
    {
        public static TowerSpawnRegistry Instance { get; private set; }

        [SerializeField] private Transform[] playerSpawnPoints;
        [SerializeField] private Transform[] blueTeamEnemySpawnPoints;
        [SerializeField] private Transform[] redTeamEnemySpawnPoints;
        [SerializeField] private Transform blueMinionMarchTarget;
        [SerializeField] private Transform redMinionMarchTarget;

        [Header("Legacy (migrated at runtime if team arrays are empty)")]
        [SerializeField] private Transform[] enemySpawnPoints;
        [SerializeField] private Transform enemyMoveTarget;

        public Transform[] PlayerSpawnPoints => playerSpawnPoints;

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
            RefreshPlayerSpawnPositions();

            if (playerSpawnPoints == null || playerSpawnPoints.Length == 0)
            {
                return transform;
            }

            int index = SessionRosterUtility.GetTeamSlotForClient(clientId);
            if (index < 0)
            {
                index = (int)(clientId % (ulong)playerSpawnPoints.Length);
            }

            index = Mathf.Clamp(index, 0, playerSpawnPoints.Length - 1);
            return playerSpawnPoints[index];
        }

        public void RefreshPlayerSpawnPositions()
        {
            Transform blueCastle = TeamVisualUtility.FindCastleRoot(TeamVisualUtility.BlueTeamCastleName);
            Transform redCastle = TeamVisualUtility.FindCastleRoot(TeamVisualUtility.RedTeamCastleName);
            if (blueCastle == null || redCastle == null)
            {
                return;
            }

            Transform spawnParent = transform.Find("PlayerSpawns");
            if (spawnParent == null && playerSpawnPoints != null && playerSpawnPoints.Length > 0
                && playerSpawnPoints[0] != null)
            {
                spawnParent = playerSpawnPoints[0].parent;
            }

            if (spawnParent == null)
            {
                return;
            }

            TeamVisualUtility.PlaceCastleRooftopPlayerSpawns(spawnParent, blueCastle, redCastle);

            if (playerSpawnPoints == null || playerSpawnPoints.Length != LobbyLimits.MaxPlayers)
            {
                playerSpawnPoints = new Transform[LobbyLimits.MaxPlayers];
            }

            for (int i = 0; i < LobbyLimits.MaxPlayers && i < spawnParent.childCount; i++)
            {
                playerSpawnPoints[i] = spawnParent.GetChild(i);
            }
        }

        public Transform GetEnemySpawnPoint(int teamSlot, int localSpawnIndex)
        {
            Transform[] points = GetTeamEnemySpawnPoints(teamSlot);
            if (points == null || points.Length == 0)
            {
                return transform;
            }

            return points[localSpawnIndex % points.Length];
        }

        public Vector3 GetEnemyMarchTargetPosition(int teamSlot)
        {
            Transform target = teamSlot == 0 ? blueMinionMarchTarget : redMinionMarchTarget;
            if (target != null)
            {
                return target.position;
            }

            if (teamSlot == 0 && enemyMoveTarget != null)
            {
                return enemyMoveTarget.position;
            }

            Transform castleRoot = teamSlot == 0
                ? TeamVisualUtility.FindCastleRoot(TeamVisualUtility.RedTeamCastleName)
                : TeamVisualUtility.FindCastleRoot(TeamVisualUtility.BlueTeamCastleName);
            if (castleRoot != null)
            {
                Transform gate = FindChildByName(castleRoot, "Tower (1)");
                Vector3 pos = gate != null ? gate.position : castleRoot.position;
                pos.y = 1f;
                return pos;
            }

            return teamSlot == 0
                ? new Vector3(7.6f, 1f, -176.8f)
                : new Vector3(26.35f, 1f, 60.16f);
        }

        public void ConfigureTeamLanes(
            Transform[] players,
            Transform[] blueEnemySpawns,
            Transform[] redEnemySpawns,
            Transform blueMarchTarget,
            Transform redMarchTarget)
        {
            playerSpawnPoints = players;
            blueTeamEnemySpawnPoints = blueEnemySpawns;
            redTeamEnemySpawnPoints = redEnemySpawns;
            blueMinionMarchTarget = blueMarchTarget;
            redMinionMarchTarget = redMarchTarget;
        }

        public void Configure(Transform[] players, Transform[] enemies, Transform moveTarget)
        {
            playerSpawnPoints = players;
            enemySpawnPoints = enemies;
            enemyMoveTarget = moveTarget;
        }

        private Transform[] GetTeamEnemySpawnPoints(int teamSlot)
        {
            if (teamSlot == 0 && blueTeamEnemySpawnPoints != null && blueTeamEnemySpawnPoints.Length > 0)
            {
                return blueTeamEnemySpawnPoints;
            }

            if (teamSlot == 1 && redTeamEnemySpawnPoints != null && redTeamEnemySpawnPoints.Length > 0)
            {
                return redTeamEnemySpawnPoints;
            }

            return enemySpawnPoints;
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
    }
}
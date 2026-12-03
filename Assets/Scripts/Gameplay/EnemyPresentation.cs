using Unity.Netcode;
using UnityEngine;

namespace MultiplayerGame.Gameplay
{
    /// <summary>
    /// URP material fix and blue/red team tint for spawned enemies.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public class EnemyPresentation : NetworkBehaviour
    {
        private readonly NetworkVariable<byte> teamSlot = new NetworkVariable<byte>(
            0,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        private int pendingTeamSlot = -1;
        private Renderer[] bodyRenderers;

        /// <summary>
        /// Call on the server before <see cref="NetworkObject.Spawn"/> to pick blue (0) or red (1).
        /// </summary>
        public int TeamSlot => IsSpawned
            ? teamSlot.Value
            : (pendingTeamSlot >= 0 ? pendingTeamSlot : 0);

        public void SetPendingTeamSlot(int slotIndex)
        {
            pendingTeamSlot = Mathf.Clamp(slotIndex, 0, 1);
        }

        public override void OnNetworkSpawn()
        {
            CacheBodyRenderers();
            EnsureUrpMaterials();

            if (IsServer && pendingTeamSlot >= 0)
            {
                teamSlot.Value = (byte)pendingTeamSlot;
            }

            teamSlot.OnValueChanged += HandleTeamSlotChanged;
            ApplyTeamColor();
        }

        public override void OnNetworkDespawn()
        {
            teamSlot.OnValueChanged -= HandleTeamSlotChanged;
        }

        private void HandleTeamSlotChanged(byte previous, byte current)
        {
            ApplyTeamColor();
        }

        private void CacheBodyRenderers()
        {
            Renderer[] allRenderers = GetComponentsInChildren<Renderer>(true);
            int validCount = 0;
            for (int i = 0; i < allRenderers.Length; i++)
            {
                if (IsBodyRenderer(allRenderers[i]))
                {
                    validCount++;
                }
            }

            bodyRenderers = new Renderer[validCount];
            int index = 0;
            for (int i = 0; i < allRenderers.Length; i++)
            {
                if (IsBodyRenderer(allRenderers[i]))
                {
                    bodyRenderers[index++] = allRenderers[i];
                }
            }
        }

        private static bool IsBodyRenderer(Renderer r)
        {
            if (r == null)
            {
                return false;
            }

            Transform current = r.transform;
            while (current != null)
            {
                if (current.name == "HealthBar")
                {
                    return false;
                }

                current = current.parent;
            }

            return true;
        }

        private void EnsureUrpMaterials()
        {
            if (bodyRenderers == null)
            {
                return;
            }

            for (int i = 0; i < bodyRenderers.Length; i++)
            {
                TeamVisualUtility.EnsureUrpLitRenderer(bodyRenderers[i]);
            }
        }

        private void ApplyTeamColor()
        {
            if (bodyRenderers == null || bodyRenderers.Length == 0)
            {
                CacheBodyRenderers();
            }

            if (bodyRenderers == null || bodyRenderers.Length == 0)
            {
                return;
            }

            Color teamColor = NetworkPlayerPresentation.GetTeamColor(teamSlot.Value);
            for (int i = 0; i < bodyRenderers.Length; i++)
            {
                Renderer renderer = bodyRenderers[i];
                if (renderer == null)
                {
                    continue;
                }

                TeamVisualUtility.EnsureUrpLitRenderer(renderer);
                TeamVisualUtility.ApplySolidTeamColor(renderer, teamColor);
            }
        }
    }
}
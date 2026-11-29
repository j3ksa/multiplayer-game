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
        private MeshRenderer bodyRenderer;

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
            bodyRenderer = GetComponent<MeshRenderer>();
            TeamVisualUtility.EnsureUrpLitRenderer(bodyRenderer);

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

        private void ApplyTeamColor()
        {
            if (bodyRenderer == null)
            {
                bodyRenderer = GetComponent<MeshRenderer>();
            }

            if (bodyRenderer == null)
            {
                return;
            }

            TeamVisualUtility.EnsureUrpLitRenderer(bodyRenderer);
            TeamVisualUtility.ApplySolidTeamColor(bodyRenderer, NetworkPlayerPresentation.GetTeamColor(teamSlot.Value));
        }
    }
}
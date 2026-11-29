using Unity.Netcode;
using UnityEngine;

namespace MultiplayerGame.Gameplay
{
    [RequireComponent(typeof(CharacterController))]
    public class TowerTopPlayerMotor : NetworkBehaviour
    {
        [SerializeField] private float moveSpeed = 4f;
        [SerializeField] private float maxWalkRadius = 12f;
        [SerializeField] private float gravity = -20f;

        private CharacterController characterController;
        private Vector3 spawnAnchor;
        private bool hasAnchor;
        private float verticalVelocity;

        private void Awake()
        {
            characterController = GetComponent<CharacterController>();
            if (characterController != null)
            {
                characterController.center = new Vector3(0f, 1f, 0f);
                characterController.height = 2f;
            }
        }

        public void SetSpawnAnchor(Vector3 worldPosition)
        {
            spawnAnchor = worldPosition;
            hasAnchor = true;
        }

        public override void OnNetworkSpawn()
        {
            if (!hasAnchor)
            {
                spawnAnchor = transform.position;
                hasAnchor = true;
            }
        }

        private void Update()
        {
            if (!IsSpawned || (!IsOwner && !IsLocalPlayer))
            {
                return;
            }

            if (characterController == null)
            {
                characterController = GetComponent<CharacterController>();
            }

            if (characterController == null || !characterController.enabled)
            {
                return;
            }

            Vector2 axes = GameplayInput.MoveAxes;
            Vector3 move = transform.right * axes.x + transform.forward * axes.y;
            if (move.sqrMagnitude > 1f)
            {
                move.Normalize();
            }

            if (characterController.isGrounded && verticalVelocity < 0f)
            {
                verticalVelocity = -0.5f;
            }
            else
            {
                verticalVelocity += gravity * Time.deltaTime;
            }

            Vector3 motion = (move * moveSpeed) + (Vector3.up * verticalVelocity);
            characterController.Move(motion * Time.deltaTime);

            if (!hasAnchor)
            {
                return;
            }

            Vector3 pos = transform.position;
            Vector3 flat = pos - spawnAnchor;
            flat.y = 0f;
            if (flat.magnitude > maxWalkRadius)
            {
                flat = flat.normalized * maxWalkRadius;
                Vector3 clamped = spawnAnchor + flat;
                clamped.y = pos.y;
                characterController.enabled = false;
                transform.position = clamped;
                characterController.enabled = true;
            }
        }
    }
}

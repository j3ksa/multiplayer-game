using Unity.Netcode;
using UnityEngine;

namespace MultiplayerGame.Gameplay
{
    [RequireComponent(typeof(CharacterController))]
    public class TowerTopPlayerMotor : NetworkBehaviour
    {
        [SerializeField] private float moveSpeed = 4f;
        [SerializeField] private float maxWalkRadius = 4f;

        private CharacterController characterController;
        private Vector3 spawnAnchor;
        private bool hasAnchor;

        private void Awake()
        {
            characterController = GetComponent<CharacterController>();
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
            if (!IsOwner)
            {
                return;
            }

            float h = Input.GetAxisRaw("Horizontal");
            float v = Input.GetAxisRaw("Vertical");
            Vector3 move = transform.right * h + transform.forward * v;
            if (move.sqrMagnitude > 1f)
            {
                move.Normalize();
            }

            characterController.Move(move * moveSpeed * Time.deltaTime);

            if (hasAnchor)
            {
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
}
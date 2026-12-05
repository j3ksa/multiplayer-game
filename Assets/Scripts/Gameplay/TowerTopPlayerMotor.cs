using FMODUnity;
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

        [Header("Dźwięki FMOD")]
        [SerializeField] private EventReference footstepSound;
        [Tooltip("Odstęp w sekundach między kolejnymi krokami podczas chodu")]
        [SerializeField] private float stepInterval = 0.45f;

        private CharacterController characterController;
        private Vector3 spawnAnchor;
        private bool hasAnchor;
        private float verticalVelocity;
        private float stepTimer;
        private bool wasMoving;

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

            if (MatchEndController.Instance != null && MatchEndController.Instance.IsMatchEnded)
            {
                return;
            }

            if (GameplayPauseState.IsPaused)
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

            Vector3 posBeforeMove = transform.position;
            Vector3 motion = (move * moveSpeed) + (Vector3.up * verticalVelocity);
            characterController.Move(motion * Time.deltaTime);
            bool isGrounded = characterController.isGrounded;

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

            UpdateFootsteps(isGrounded, move, posBeforeMove);
        }

        private void UpdateFootsteps(bool isGrounded, Vector3 moveInput, Vector3 posBeforeMove)
        {
            Vector3 delta = transform.position - posBeforeMove;
            delta.y = 0f;
            float actualHorizontalSpeed = delta.magnitude / Mathf.Max(0.0001f, Time.deltaTime);

            bool isMovingOnGround = isGrounded && moveInput.sqrMagnitude > 0.01f && actualHorizontalSpeed > 0.5f;

            if (isMovingOnGround)
            {
                if (!wasMoving)
                {
                    stepTimer = stepInterval * 0.75f;
                }

                stepTimer += Time.deltaTime;
                if (stepTimer >= stepInterval)
                {
                    stepTimer = 0f;
                    TriggerFootstep();
                }
            }
            else
            {
                stepTimer = 0f;
            }

            wasMoving = isMovingOnGround;
        }

        private void TriggerFootstep()
        {
            if (footstepSound.IsNull)
            {
                return;
            }

            Vector3 footPos = transform.position;
            RuntimeManager.PlayOneShot(footstepSound, footPos);

            if (IsSpawned)
            {
                if (IsServer)
                {
                    PlayFootstepClientRpc(footPos);
                }
                else
                {
                    PlayFootstepServerRpc(footPos);
                }
            }
        }

        [Rpc(SendTo.Server)]
        private void PlayFootstepServerRpc(Vector3 position)
        {
            if (!footstepSound.IsNull)
            {
                RuntimeManager.PlayOneShot(footstepSound, position);
            }

            PlayFootstepClientRpc(position);
        }

        [Rpc(SendTo.NotServer)]
        private void PlayFootstepClientRpc(Vector3 position)
        {
            if (IsOwner || footstepSound.IsNull)
            {
                return;
            }

            RuntimeManager.PlayOneShot(footstepSound, position);
        }
    }
}
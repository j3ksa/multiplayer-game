using Unity.Netcode;
using UnityEngine;

namespace MultiplayerGame.Gameplay
{
    public class TowerTopPlayerLook : NetworkBehaviour
    {
        [SerializeField] private Transform cameraHolder;
        [SerializeField] private float mouseSensitivity = 2f;
        [SerializeField] private float minPitch = -80f;
        [SerializeField] private float maxPitch = 80f;

        private readonly NetworkVariable<float> syncedPitch = new NetworkVariable<float>(
            0f,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Owner);

        private float localPitch;

        public Transform CameraHolder => cameraHolder;

        private void Start()
        {
            if (cameraHolder == null)
            {
                var cam = GetComponentInChildren<Camera>(true);
                if (cam != null)
                {
                    cameraHolder = cam.transform;
                }
            }
        }

        public override void OnNetworkSpawn()
        {
            syncedPitch.OnValueChanged += OnPitchChanged;
            if (!IsOwner && cameraHolder != null)
            {
                ApplyPitch(syncedPitch.Value);
            }
        }

        public override void OnNetworkDespawn()
        {
            syncedPitch.OnValueChanged -= OnPitchChanged;
        }

        private void Update()
        {
            if (!IsOwner)
            {
                return;
            }

            float mouseX = Input.GetAxis("Mouse X") * mouseSensitivity;
            float mouseY = Input.GetAxis("Mouse Y") * mouseSensitivity;

            transform.Rotate(Vector3.up, mouseX);

            localPitch -= mouseY;
            localPitch = Mathf.Clamp(localPitch, minPitch, maxPitch);
            syncedPitch.Value = localPitch;
            ApplyPitch(localPitch);
        }

        private void OnPitchChanged(float previous, float current)
        {
            if (!IsOwner)
            {
                ApplyPitch(current);
            }
        }

        private void ApplyPitch(float pitch)
        {
            if (cameraHolder != null)
            {
                cameraHolder.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            }
        }
    }
}
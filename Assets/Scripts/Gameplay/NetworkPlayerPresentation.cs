using System;
using Unity.Netcode;
using UnityEngine;

namespace MultiplayerGame.Gameplay
{
    /// <summary>
    /// Enables local camera and cursor lock for the owning client only.
    /// </summary>
    public class NetworkPlayerPresentation : NetworkBehaviour
    {
        [SerializeField] private Camera playerCamera;
        [SerializeField] private AudioListener audioListener;

        public override void OnNetworkSpawn()
        {
            ResolveCamera();
            bool localView = IsOwner || IsLocalPlayer;
            ApplyLocalView(localView);
        }

        public override void OnGainedOwnership()
        {
            if (IsSpawned)
            {
                ApplyLocalView(true);
            }
        }

        public override void OnLostOwnership()
        {
            if (IsSpawned && !IsLocalPlayer)
            {
                ApplyLocalView(false);
            }
        }

        public override void OnNetworkDespawn()
        {
            if (IsOwner || IsLocalPlayer)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }

        private void ResolveCamera()
        {
            if (playerCamera == null)
            {
                playerCamera = GetComponentInChildren<Camera>(true);
            }

            if (playerCamera == null)
            {
                Transform existing = transform.Find("PlayerCamera");
                GameObject camGo = existing != null ? existing.gameObject : new GameObject("PlayerCamera");
                camGo.transform.SetParent(transform, false);
                camGo.transform.localPosition = new Vector3(0f, 1.65f, 0f);
                camGo.transform.localRotation = Quaternion.identity;
                camGo.SetActive(true);

                playerCamera = camGo.GetComponent<Camera>();
                if (playerCamera == null)
                {
                    playerCamera = camGo.AddComponent<Camera>();
                }

                playerCamera.nearClipPlane = 0.1f;
                playerCamera.fieldOfView = 60f;
                playerCamera.depth = 10;
                playerCamera.targetDisplay = 0;
            }

            if (audioListener == null && playerCamera != null)
            {
                audioListener = playerCamera.GetComponent<AudioListener>();
                if (audioListener == null)
                {
                    audioListener = playerCamera.gameObject.AddComponent<AudioListener>();
                }
            }
        }

        private void ApplyLocalView(bool localView)
        {
            ResolveCamera();
            if (playerCamera == null)
            {
                Debug.LogError("[NetworkPlayerPresentation] Player camera is missing.");
                return;
            }

            EnsureUrpCameraData(playerCamera);

            playerCamera.transform.localPosition = new Vector3(0f, 1.65f, 0f);
            playerCamera.nearClipPlane = 0.08f;
            playerCamera.gameObject.SetActive(true);
            playerCamera.enabled = localView;
            playerCamera.depth = 10;
            playerCamera.targetDisplay = 0;

            MeshRenderer bodyRenderer = GetComponent<MeshRenderer>();
            if (bodyRenderer != null)
            {
                bodyRenderer.enabled = !localView;
            }

            if (audioListener != null)
            {
                audioListener.enabled = localView;
            }

            if (!localView)
            {
                return;
            }

            playerCamera.tag = "MainCamera";
            DisableOtherCameras(playerCamera);
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        private static void EnsureUrpCameraData(Camera camera)
        {
            Type urpCameraType = Type.GetType(
                "UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, Unity.RenderPipelines.Universal.Runtime");
            if (urpCameraType == null || camera.GetComponent(urpCameraType) != null)
            {
                return;
            }

            camera.gameObject.AddComponent(urpCameraType);
        }

        private static void DisableOtherCameras(Camera keepEnabled)
        {
            var cameras = FindObjectsByType<Camera>(FindObjectsInactive.Include);
            for (int i = 0; i < cameras.Length; i++)
            {
                Camera other = cameras[i];
                if (other == null || other == keepEnabled)
                {
                    continue;
                }

                other.enabled = false;
                AudioListener listener = other.GetComponent<AudioListener>();
                if (listener != null)
                {
                    listener.enabled = false;
                }
            }
        }
    }
}

using System;
using System.Collections.Generic;
using MultiplayerGame.Networking;
using Unity.Netcode;
using UnityEngine;

namespace MultiplayerGame.Gameplay
{
    /// <summary>
    /// Enables local camera and cursor lock for the owning client only.
    /// </summary>
    public class NetworkPlayerPresentation : NetworkBehaviour
    {
        public static readonly Color TeamBlue = new Color(0.25f, 0.55f, 1f);
        public static readonly Color TeamRed = new Color(1f, 0.3f, 0.25f);


        [SerializeField] private Camera playerCamera;
        [SerializeField] private AudioListener audioListener;

        private readonly NetworkVariable<byte> teamSlot = new NetworkVariable<byte>(
            0,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        public static Color GetTeamColor(int slotIndex)
        {
            return slotIndex == 0 ? TeamBlue : TeamRed;
        }

        public void RefreshLocalView()
        {
            if (!IsSpawned)
            {
                return;
            }

            ApplyLocalView(IsOwner || IsLocalPlayer);
        }

        public override void OnNetworkSpawn()
        {
            ResolveCamera();
            bool localView = IsOwner || IsLocalPlayer;
            ApplyLocalView(localView);

            if (IsServer)
            {
                AssignTeamSlot();
            }

            teamSlot.OnValueChanged += HandleTeamSlotChanged;
            ApplyTeamColor();
            DisableNetworkTransformForOwnerMotor();
        }

        public void ServerApplySpawnPose(Vector3 position, Quaternion rotation)
        {
            if (!IsServer)
            {
                return;
            }

            ApplySpawnPoseInternal(position, rotation);
            AssignTeamSlot();
            SnapSpawnPoseClientRpc(position, rotation);
        }

        [ClientRpc]
        private void SnapSpawnPoseClientRpc(Vector3 position, Quaternion rotation)
        {
            if (!IsOwner && !IsLocalPlayer)
            {
                return;
            }

            ApplySpawnPoseInternal(position, rotation);
            RefreshLocalView();
        }

        private void ApplySpawnPoseInternal(Vector3 position, Quaternion rotation)
        {
            CharacterController characterController = GetComponent<CharacterController>();
            if (characterController != null)
            {
                characterController.enabled = false;
            }

            transform.SetPositionAndRotation(position, rotation);

            if (characterController != null)
            {
                characterController.enabled = true;
            }

            TowerTopPlayerMotor motor = GetComponent<TowerTopPlayerMotor>();
            if (motor != null)
            {
                motor.SetSpawnAnchor(position);
            }
        }

        private void DisableNetworkTransformForOwnerMotor()
        {
            var behaviours = GetComponents<MonoBehaviour>();
            for (int i = 0; i < behaviours.Length; i++)
            {
                MonoBehaviour behaviour = behaviours[i];
                if (behaviour == null || behaviour == this)
                {
                    continue;
                }

                string typeName = behaviour.GetType().Name;
                if (typeName == "NetworkTransform")
                {
                    behaviour.enabled = false;
                }
            }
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
            teamSlot.OnValueChanged -= HandleTeamSlotChanged;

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

        private void AssignTeamSlot()
        {
            int slot = SessionRosterUtility.GetTeamSlotForClient(OwnerClientId);
            if (slot < 0)
            {
                slot = 0;
            }

            teamSlot.Value = (byte)Mathf.Clamp(slot, 0, 1);
        }

        private void HandleTeamSlotChanged(byte previous, byte current)
        {
            ApplyTeamColor();
        }

        private void ApplyTeamColor()
        {
            MeshRenderer bodyRenderer = GetComponent<MeshRenderer>();
            if (bodyRenderer == null)
            {
                return;
            }

            TeamVisualUtility.ApplySolidTeamColor(bodyRenderer, GetTeamColor(teamSlot.Value));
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

        public static void EnableLocalGameplayView(bool enabled)
        {
            if (NetworkManager.Singleton == null || NetworkManager.Singleton.LocalClient == null)
            {
                return;
            }

            NetworkObject playerObject = NetworkManager.Singleton.LocalClient.PlayerObject;
            if (playerObject == null)
            {
                return;
            }

            var presentation = playerObject.GetComponent<NetworkPlayerPresentation>();
            if (presentation == null)
            {
                return;
            }

            presentation.SetGameplayViewActive(enabled);
        }

        public void SetGameplayViewActive(bool active)
        {
            if (active)
            {
                ApplyLocalView(IsOwner || IsLocalPlayer);
            }
            else
            {
                DisableLocalGameplayView();
            }
        }

        private void DisableLocalGameplayView()
        {
            if (playerCamera != null)
            {
                playerCamera.enabled = false;
            }

            if (audioListener != null)
            {
                audioListener.enabled = false;
            }

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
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

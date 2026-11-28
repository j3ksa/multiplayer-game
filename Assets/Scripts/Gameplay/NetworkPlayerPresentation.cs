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
            if (playerCamera == null)
            {
                playerCamera = GetComponentInChildren<Camera>(true);
            }

            if (audioListener == null && playerCamera != null)
            {
                audioListener = playerCamera.GetComponent<AudioListener>();
            }

            bool isOwner = IsOwner;
            if (playerCamera != null)
            {
                playerCamera.enabled = isOwner;
            }

            if (audioListener != null)
            {
                audioListener.enabled = isOwner;
            }

            if (isOwner)
            {
                DisableSceneViewCamera();
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        public override void OnNetworkDespawn()
        {
            if (IsOwner)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }

        private static void DisableSceneViewCamera()
        {
            Camera main = Camera.main;
            if (main != null && main.GetComponentInParent<NetworkObject>() == null)
            {
                main.enabled = false;
                AudioListener listener = main.GetComponent<AudioListener>();
                if (listener != null)
                {
                    listener.enabled = false;
                }
            }

            var sceneObjects = FindObjectsByType<NetworkObject>(FindObjectsSortMode.None);
            for (int i = 0; i < sceneObjects.Length; i++)
            {
                if (sceneObjects[i].IsSceneObject && sceneObjects[i].name == "Player")
                {
                    sceneObjects[i].gameObject.SetActive(false);
                }
            }
        }
    }
}
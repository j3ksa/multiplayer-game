using FMOD.Studio;
using FMODUnity;
using Unity.Netcode;
using UnityEngine;

namespace MultiplayerGame.Gameplay
{
    [RequireComponent(typeof(NetworkObject))]
    public class PlayerWeapon : NetworkBehaviour
    {
        [Header("Referencje łuku i kamery")]
        [SerializeField] private TowerTopPlayerLook look;
        [SerializeField] private Animator bowAnimator;
        [SerializeField] private Transform bowStringPoint;
        [SerializeField] private GameObject loadedArrowVisual;
        [SerializeField] private Transform arrowTailPoint;

        [Header("Strzała i obrażenia")]
        [SerializeField] private ArrowProjectile arrowPrefab;
        [SerializeField] private float minArrowSpeed = 20f;
        [SerializeField] private float maxArrowSpeed = 60f;
        [SerializeField] private int minDamage = 10;
        [SerializeField] private int maxDamage = 35;

        [Header("Naciąg i czas odnowienia")]
        [SerializeField] private float drawDuration = 0.75f;
        [SerializeField] private float minChargeToShoot = 0.1f;
        [SerializeField] private float fireCooldown = 0.25f;

        [Header("Dźwięki FMOD")]
        [SerializeField] private EventReference bowDrawSound;
        [SerializeField] private EventReference bowReleaseSound;

        [Header("Nazwy stanów i parametrów w Animatorze")]
        [SerializeField] private string idleStateName = "Idle";
        [SerializeField] private string drawStateName = "Bow_Draw";
        [SerializeField] private string releaseTriggerName = "Release";
        [SerializeField] private string isDrawingBoolName = "IsDrawing";

        private Quaternion initialLoadedArrowLocalRotation = Quaternion.identity;
        private EventInstance drawSoundInstance;
        private bool wasFireHeld;
        private bool isDrawing;
        private float drawTimer;
        private float nextFireTime;

        private static readonly int IsDrawingHash = Animator.StringToHash("IsDrawing");
        private static readonly int ReleaseHash = Animator.StringToHash("Release");

        private void Awake()
        {
            if (look == null)
            {
                look = GetComponent<TowerTopPlayerLook>();
            }

            if (bowAnimator == null)
            {
                bowAnimator = GetComponentInChildren<Animator>();
            }

            if (loadedArrowVisual != null)
            {
                initialLoadedArrowLocalRotation = loadedArrowVisual.transform.localRotation;
            }

            SetLoadedArrowVisible(false);
            ResetBowToIdle();
        }

        private void OnEnable()
        {
            isDrawing = false;
            wasFireHeld = false;
            drawTimer = 0f;
            SetLoadedArrowVisible(false);
        }

        private void OnDisable()
        {
            StopDrawSound(true);
        }

        public override void OnDestroy()
        {
            StopDrawSound(true);
            base.OnDestroy();
        }

        private void Update()
        {
            if (!IsSpawned || (!IsOwner && !IsLocalPlayer))
            {
                return;
            }

            bool fireHeld = GameplayInput.FireHeld;

            if (fireHeld && !wasFireHeld && !isDrawing && Time.time >= nextFireTime)
            {
                StartDrawing();
            }

            if (isDrawing && fireHeld)
            {
                drawTimer += Time.deltaTime;
                float charge = Mathf.Clamp01(drawTimer / Mathf.Max(0.01f, drawDuration));

                if (bowAnimator != null && !string.IsNullOrEmpty(drawStateName))
                {
                    bowAnimator.speed = 0f;
                    bowAnimator.Play(drawStateName, 0, charge);
                }
            }

            if (isDrawing && !fireHeld)
            {
                float charge = Mathf.Clamp01(drawTimer / Mathf.Max(0.01f, drawDuration));
                ReleaseShot(charge);
            }

            wasFireHeld = fireHeld;
        }

        private void LateUpdate()
        {
            if (isDrawing)
            {
                UpdateLoadedArrowTransform();
            }
        }

        private void StartDrawing()
        {
            isDrawing = true;
            drawTimer = 0f;
            SetLoadedArrowVisible(true);
            StartDrawSound();

            if (IsSpawned)
            {
                if (IsServer)
                {
                    SetDrawSoundClientRpc(true);
                }
                else
                {
                    SetDrawSoundServerRpc(true);
                }
            }

            if (bowAnimator != null)
            {
                bowAnimator.speed = 0f;

                if (!string.IsNullOrEmpty(isDrawingBoolName))
                {
                    bowAnimator.SetBool(IsDrawingHash, true);
                }

                if (!string.IsNullOrEmpty(drawStateName))
                {
                    bowAnimator.Play(drawStateName, 0, 0f);
                }
            }

            UpdateLoadedArrowTransform();
        }

        private void ReleaseShot(float charge)
        {
            UpdateLoadedArrowTransform();

            Vector3 spawnPos = GetArrowLaunchPosition();
            Vector3 launchDirection = GetAimDirection(spawnPos);

            isDrawing = false;
            drawTimer = 0f;
            nextFireTime = Time.time + fireCooldown;
            SetLoadedArrowVisible(false);
            StopDrawSound(false);

            if (IsSpawned)
            {
                if (IsServer)
                {
                    SetDrawSoundClientRpc(false);
                }
                else
                {
                    SetDrawSoundServerRpc(false);
                }
            }

            if (bowAnimator != null)
            {
                bowAnimator.speed = 1f;

                if (!string.IsNullOrEmpty(isDrawingBoolName))
                {
                    bowAnimator.SetBool(IsDrawingHash, false);
                }

                if (!string.IsNullOrEmpty(releaseTriggerName))
                {
                    bowAnimator.SetTrigger(ReleaseHash);
                }
            }

            if (charge < minChargeToShoot)
            {
                return;
            }

            float speed = Mathf.Lerp(minArrowSpeed, maxArrowSpeed, charge);
            int damage = Mathf.RoundToInt(Mathf.Lerp(minDamage, maxDamage, charge));
            Vector3 velocity = launchDirection * speed;

            PlayReleaseSound(spawnPos);

            if (IsServer)
            {
                SpawnArrowInstance(spawnPos, velocity, damage, OwnerClientId);
                SpawnArrowVisualClientRpc(spawnPos, velocity, damage, OwnerClientId);
            }
            else
            {
                SpawnArrowInstance(spawnPos, velocity, damage, OwnerClientId);
                ShootArrowServerRpc(spawnPos, velocity, damage);
            }
        }

        private void StartDrawSound()
        {
            if (bowDrawSound.IsNull)
            {
                return;
            }

            StopDrawSound(true);
            drawSoundInstance = RuntimeManager.CreateInstance(bowDrawSound);
            RuntimeManager.AttachInstanceToGameObject(drawSoundInstance, gameObject);
            drawSoundInstance.start();
        }

        private void StopDrawSound(bool immediate)
        {
            if (!drawSoundInstance.isValid())
            {
                return;
            }

            drawSoundInstance.stop(immediate
                ? FMOD.Studio.STOP_MODE.IMMEDIATE
                : FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
            drawSoundInstance.release();
        }

        private void PlayReleaseSound(Vector3 position)
        {
            if (bowReleaseSound.IsNull)
            {
                return;
            }

            RuntimeManager.PlayOneShot(bowReleaseSound, position);
        }

        private void UpdateLoadedArrowTransform()
        {
            if (loadedArrowVisual == null || bowStringPoint == null)
            {
                return;
            }

            loadedArrowVisual.transform.localRotation = initialLoadedArrowLocalRotation;

            if (arrowTailPoint != null && arrowTailPoint.IsChildOf(loadedArrowVisual.transform))
            {
                loadedArrowVisual.transform.position += bowStringPoint.position - arrowTailPoint.position;
            }
            else
            {
                loadedArrowVisual.transform.position = bowStringPoint.position;
            }
        }

        private Vector3 GetArrowLaunchPosition()
        {
            if (loadedArrowVisual != null && bowStringPoint != null)
            {
                return loadedArrowVisual.transform.position;
            }

            if (bowStringPoint != null)
            {
                return bowStringPoint.position;
            }

            Transform camTransform = ResolveCamera();
            return camTransform.position + camTransform.forward * 0.8f;
        }

        private Vector3 GetAimDirection(Vector3 fromPosition)
        {
            Ray aimRay = GetCenterScreenRay();
            Vector3 targetPoint = aimRay.GetPoint(200f);
            float closestDistance = float.MaxValue;

            RaycastHit[] hits = Physics.RaycastAll(aimRay, 200f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                Transform hitTransform = hits[i].transform;
                if (hitTransform == transform || hitTransform.IsChildOf(transform))
                {
                    continue;
                }

                if (hitTransform.GetComponentInParent<EnemyHealth>() == null)
                {
                    continue;
                }

                if (hits[i].distance >= 1.5f && hits[i].distance < closestDistance)
                {
                    closestDistance = hits[i].distance;
                    targetPoint = hits[i].point;
                }
            }

            Vector3 dir = targetPoint - fromPosition;
            return dir.sqrMagnitude > 0.0001f ? dir.normalized : aimRay.direction;
        }

        private Ray GetCenterScreenRay()
        {
            Camera cam = GetComponentInChildren<Camera>(false);
            if (cam == null)
            {
                cam = GetComponentInChildren<Camera>(true);
            }

            if (cam != null)
            {
                return cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            }

            Transform camTransform = ResolveCamera();
            return new Ray(camTransform.position, camTransform.forward);
        }

        private void ResetBowToIdle()
        {
            SetLoadedArrowVisible(false);
            if (bowAnimator != null)
            {
                bowAnimator.speed = 1f;
                if (!string.IsNullOrEmpty(isDrawingBoolName))
                {
                    bowAnimator.SetBool(IsDrawingHash, false);
                }
                if (!string.IsNullOrEmpty(idleStateName))
                {
                    bowAnimator.Play(idleStateName, 0, 0f);
                }
            }
        }

        private void SpawnArrowInstance(Vector3 spawnPos, Vector3 initialVelocity, int damage, ulong shooterId)
        {
            if (arrowPrefab == null || initialVelocity.sqrMagnitude < 0.01f)
            {
                return;
            }

            ArrowProjectile arrow = Instantiate(arrowPrefab, spawnPos, Quaternion.LookRotation(initialVelocity.normalized));
            arrow.Initialize(initialVelocity, damage, shooterId, transform);
        }

        [Rpc(SendTo.Server)]
        private void SetDrawSoundServerRpc(bool active)
        {
            SetDrawSoundClientRpc(active);
        }

        [Rpc(SendTo.NotServer)]
        private void SetDrawSoundClientRpc(bool active)
        {
            if (IsOwner)
            {
                return;
            }

            if (active)
            {
                StartDrawSound();
            }
            else
            {
                StopDrawSound(false);
            }
        }

        [Rpc(SendTo.Server)]
        private void ShootArrowServerRpc(Vector3 spawnPos, Vector3 initialVelocity, int damage, RpcParams rpcParams = default)
        {
            ulong senderId = rpcParams.Receive.SenderClientId;
            SpawnArrowInstance(spawnPos, initialVelocity, damage, senderId);
            SpawnArrowVisualClientRpc(spawnPos, initialVelocity, damage, senderId);
        }

        [Rpc(SendTo.NotServer)]
        private void SpawnArrowVisualClientRpc(Vector3 spawnPos, Vector3 initialVelocity, int damage, ulong shooterId)
        {
            if (IsOwner)
            {
                return;
            }

            PlayReleaseSound(spawnPos);
            SpawnArrowInstance(spawnPos, initialVelocity, damage, shooterId);
        }

        private void SetLoadedArrowVisible(bool visible)
        {
            if (loadedArrowVisual != null)
            {
                loadedArrowVisual.SetActive(visible);
            }
        }

        private Transform ResolveCamera()
        {
            if (look != null && look.CameraHolder != null)
            {
                return look.CameraHolder;
            }

            Camera cam = GetComponentInChildren<Camera>(true);
            return cam != null ? cam.transform : transform;
        }
    }
}
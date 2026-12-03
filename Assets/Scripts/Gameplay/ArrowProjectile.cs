using Unity.Netcode;
using UnityEngine;

namespace MultiplayerGame.Gameplay
{
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(Collider))]
    public class ArrowProjectile : MonoBehaviour
    {
        [Header("Ustawienia lotu")]
        [SerializeField] private float lifeTime = 5f;
        [SerializeField] private bool alignWithVelocity = true;

        private Rigidbody rb;
        private Collider arrowCollider;
        private int damage;
        private ulong shooterClientId;
        private Transform shooterRoot;
        private bool hasHit;

        private void Awake()
        {
            rb = GetComponent<Rigidbody>();
            arrowCollider = GetComponent<Collider>();

            // Wymuś tryb Trigger, aby strzała przelatywała przez ściany i przeszkody
            if (arrowCollider != null)
            {
                arrowCollider.isTrigger = true;
            }

            if (rb != null)
            {
                rb.isKinematic = false;
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            }
        }

        public void Initialize(Vector3 initialVelocity, int damageAmount, ulong senderClientId, Transform shooter)
        {
            damage = damageAmount;
            shooterClientId = senderClientId;
            shooterRoot = shooter;

            if (initialVelocity.sqrMagnitude > 0.001f)
            {
                transform.rotation = Quaternion.LookRotation(initialVelocity.normalized);
            }

            if (rb != null)
            {
                rb.linearVelocity = initialVelocity;
            }

            Destroy(gameObject, lifeTime);
        }

        private void FixedUpdate()
        {
            if (!hasHit && alignWithVelocity && rb != null && rb.linearVelocity.sqrMagnitude > 0.01f)
            {
                transform.rotation = Quaternion.LookRotation(rb.linearVelocity.normalized);
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (hasHit)
            {
                return;
            }

            // Ignoruj gracza, który wystrzelił strzałę
            if (shooterRoot != null && (other.transform == shooterRoot || other.transform.IsChildOf(shooterRoot)))
            {
                return;
            }

            // Reaguj wyłącznie na przeciwników — przez resztę obiektów strzała przelatuje
            EnemyHealth enemy = other.GetComponentInParent<EnemyHealth>();
            if (enemy == null)
            {
                return;
            }

            hasHit = true;

            bool isServerOrOffline = NetworkManager.Singleton == null
                                     || !NetworkManager.Singleton.IsListening
                                     || NetworkManager.Singleton.IsServer;

            if (isServerOrOffline)
            {
                enemy.ApplyDamage(damage, shooterClientId);
            }

            Destroy(gameObject);
        }
    }
}
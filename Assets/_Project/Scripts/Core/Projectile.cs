using UnityEngine;

namespace NemesisProtocol.Core
{
    public class Projectile : MonoBehaviour
    {
        [SerializeField] private float damage = 10f;
        [SerializeField] private float lifetime = 5f;
        [SerializeField] private GameObject owner;

        private Rigidbody rb;
        private float spawnTime;
        private bool hasHit;

        public GameObject Owner => owner;
        public float Damage => damage;
        public Vector3 Velocity => rb != null ? rb.linearVelocity : Vector3.zero;

        private void Awake()
        {
            rb = GetComponent<Rigidbody>();
            if (rb == null)
            {
                rb = gameObject.AddComponent<Rigidbody>();
            }
            rb.useGravity = false;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            Collider col = GetComponent<Collider>();
            if (col == null)
            {
                col = gameObject.AddComponent<SphereCollider>();
            }
            col.isTrigger = true;

            spawnTime = Time.time;
        }

        private void Update()
        {
            if (Time.time - spawnTime >= lifetime)
            {
                Destroy(gameObject);
            }
        }

        public void Launch(Vector3 dir, float speed, float damage, GameObject owner)
        {
            this.damage = damage;
            this.owner = owner;
            this.spawnTime = Time.time;
            this.hasHit = false;

            if (rb == null)
            {
                rb = GetComponent<Rigidbody>();
            }

            Vector3 normalizedDir = dir.sqrMagnitude > 0.0001f ? dir.normalized : transform.forward;
            transform.forward = normalizedDir;
            rb.linearVelocity = normalizedDir * speed;
        }

        public void Reflect(Vector3 newDir, GameObject newOwner)
        {
            if (rb == null)
            {
                rb = GetComponent<Rigidbody>();
            }

            float currentSpeed = rb.linearVelocity.magnitude;
            float newSpeed = Mathf.Max(currentSpeed, 1f) * 1.35f;
            Vector3 normalizedDir = newDir.sqrMagnitude > 0.0001f ? newDir.normalized : -transform.forward;

            transform.forward = normalizedDir;
            rb.linearVelocity = normalizedDir * newSpeed;
            owner = newOwner;
            spawnTime = Time.time;
            hasHit = false;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (hasHit)
                return;

            if (owner != null && (other.gameObject == owner || other.transform.IsChildOf(owner.transform)))
                return;

            // Ignore other triggers (e.g., weapon hitboxes) so projectiles don't vanish mid-air.
            if (other.isTrigger)
            {
                IDamageable triggerDamageable = other.GetComponentInParent<IDamageable>();
                if (triggerDamageable == null)
                    return;
            }

            IDamageable damageable = other.GetComponentInParent<IDamageable>();
            if (damageable != null)
            {
                hasHit = true;
                Vector3 hitPoint = other.ClosestPoint(transform.position);
                damageable.TakeDamage(damage, hitPoint, true);
                Destroy(gameObject);
            }
            else if (!other.isTrigger)
            {
                hasHit = true;
                Destroy(gameObject);
            }
        }
    }
}

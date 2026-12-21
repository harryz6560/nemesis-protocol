using System;
using System.Collections.Generic;
using UnityEngine;

namespace NemesisProtocol.Core
{
    public class HealthComponent : MonoBehaviour, IDamageable
    {
        [SerializeField] private float maxHp = 100f;
        [SerializeField] private bool isBoss = false;
        [SerializeField, Range(0.1f, 1f)] private float rangedDamageMultiplier = 1f;

        private float currentHp;
        private bool isInvulnerable;

        public float CurrentHp => currentHp;
        public float MaxHp => maxHp;
        public float NormalizedHp => maxHp > 0f ? currentHp / maxHp : 0f;
        public bool IsDead => currentHp <= 0f;
        public bool IsInvulnerable => isInvulnerable;
        public bool IsBoss => isBoss;

        /// <summary>Per-instance damage event (amount, isRanged) for isolated multi-arena training.</summary>
        public event Action<float, bool> OnDamaged;

        private void Awake()
        {
            maxHp = Mathf.Max(1f, maxHp);
            currentHp = maxHp;
            rangedDamageMultiplier = Mathf.Clamp(rangedDamageMultiplier, 0.1f, 1f);
        }

        public void TakeDamage(float amount, Vector3 hitPoint, bool isRanged)
        {
            if (isInvulnerable || IsDead || amount <= 0f)
                return;

            float damage = isRanged ? amount * rangedDamageMultiplier : amount;
            currentHp = Mathf.Max(0f, currentHp - damage);

            OnDamaged?.Invoke(damage, isRanged);

            if (isBoss)
            {
                CombatEvents.RaiseBossDamaged(damage, isRanged);
            }
            else
            {
                CombatEvents.RaisePlayerDamaged(damage);
            }
        }

        public void Heal(float amount)
        {
            if (IsDead || amount <= 0f)
                return;

            currentHp = Mathf.Min(maxHp, currentHp + amount);
        }

        public void SetInvulnerable(bool invulnerable)
        {
            isInvulnerable = invulnerable;
        }

        public void SetRangedDamageMultiplier(float multiplier)
        {
            rangedDamageMultiplier = Mathf.Clamp(multiplier, 0.1f, 1f);
        }

        public void ResetHealth()
        {
            currentHp = maxHp;
            isInvulnerable = false;
        }
    }

    public class Hitbox : MonoBehaviour
    {
        [SerializeField] private float damage = 10f;
        [SerializeField] private bool isRanged = false;
        [SerializeField] private GameObject owner;

        private readonly HashSet<IDamageable> targetsHit = new HashSet<IDamageable>();
        private Collider hitboxCollider;

        public bool LandedHit => targetsHit.Count > 0;

        private void Awake()
        {
            hitboxCollider = GetComponent<Collider>();
            if (hitboxCollider == null)
            {
                hitboxCollider = gameObject.AddComponent<BoxCollider>();
            }
            hitboxCollider.isTrigger = true;
            hitboxCollider.enabled = false;
        }

        public void Activate(float damage, bool isRanged, GameObject owner)
        {
            this.damage = damage;
            this.isRanged = isRanged;
            this.owner = owner;
            targetsHit.Clear();

            if (hitboxCollider != null)
            {
                hitboxCollider.enabled = true;
            }
        }

        public void Deactivate()
        {
            if (hitboxCollider != null)
            {
                hitboxCollider.enabled = false;
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (owner != null && (other.gameObject == owner || other.transform.IsChildOf(owner.transform)))
                return;

            IDamageable damageable = other.GetComponentInParent<IDamageable>();
            if (damageable != null && !targetsHit.Contains(damageable))
            {
                targetsHit.Add(damageable);
                Vector3 hitPoint = other.ClosestPoint(transform.position);
                damageable.TakeDamage(damage, hitPoint, isRanged);
            }
        }
    }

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

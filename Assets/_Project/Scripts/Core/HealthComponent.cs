using System.Collections.Generic;
using UnityEngine;

namespace NemesisProtocol.Core
{
    public class HealthComponent : MonoBehaviour, IDamageable
    {
        [SerializeField] private float maxHp = 100f;
        [SerializeField] private bool isBoss = false;
        [SerializeField] private float rangedDamageMultiplier = 1f;

        private float currentHp;
        private bool isInvulnerable = false;

        public float CurrentHp => currentHp;
        public float MaxHp => maxHp;
        public float NormalizedHp => currentHp / maxHp;
        public bool IsDead => currentHp <= 0f;

        private void Awake()
        {
            currentHp = maxHp;
            rangedDamageMultiplier = Mathf.Clamp(rangedDamageMultiplier, 0.1f, 1f);
        }

        public void TakeDamage(float amount, Vector3 hitPoint, bool isRanged)
        {
            if (isInvulnerable || IsDead)
                return;

            float damage = amount;
            if (isRanged)
            {
                damage *= rangedDamageMultiplier;
            }

            currentHp -= damage;
            if (currentHp < 0f)
                currentHp = 0f;

            if (isBoss)
            {
                CombatEvents.RaiseBossDamaged(damage, isRanged);
            }
            else
            {
                CombatEvents.RaisePlayerDamaged(damage);
            }

            if (IsDead)
            {
                // Handle death logic here if needed
            }
        }

        public void Heal(float amount)
        {
            if (IsDead)
                return;

            currentHp += amount;
            if (currentHp > maxHp)
                currentHp = maxHp;

            CombatEvents.RaisePlayerHealed(NormalizedHp);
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

        private HashSet<IDamageable> targetsHit = new HashSet<IDamageable>();
        private Collider hitboxCollider;

        private void Awake()
        {
            hitboxCollider = GetComponent<Collider>();
            if (hitboxCollider == null)
            {
                hitboxCollider = gameObject.AddComponent<BoxCollider>();
            }
            hitboxCollider.isTrigger = true;
        }

        public void Activate(float damage, bool isRanged, GameObject owner)
        {
            this.damage = damage;
            this.isRanged = isRanged;
            this.owner = owner;
            targetsHit.Clear();
            hitboxCollider.enabled = true;
        }

        public void Deactivate()
        {
            hitboxCollider.enabled = false;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (other.gameObject == owner)
                return;

            IDamageable damageable = other.GetComponent<IDamageable>();
            if (damageable != null && !targetsHit.Contains(damageable))
            {
                targetsHit.Add(damageable);
                damageable.TakeDamage(damage, other.ClosestPoint(transform.position), isRanged);
            }
        }
    }

    public class Projectile : MonoBehaviour
    {
        [SerializeField] private float damage = 10f;
        [SerializeField] private GameObject owner;

        private Rigidbody rb;

        private void Awake()
        {
            rb = GetComponent<Rigidbody>();
            if (rb == null)
            {
                rb = gameObject.AddComponent<Rigidbody>();
            }
        }

        public void Launch(Vector3 dir, float speed, float damage, GameObject owner)
        {
            this.damage = damage;
            this.owner = owner;
            rb.velocity = dir.normalized * speed;
        }

        public void Reflect(Vector3 newDir, GameObject newOwner)
        {
            // Boost speed by 1.35x
            float currentSpeed = rb.velocity.magnitude;
            float newSpeed = currentSpeed * 1.35f;
            rb.velocity = newDir.normalized * newSpeed;
            owner = newOwner;
        }
    }
}
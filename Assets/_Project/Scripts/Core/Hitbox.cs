using System.Collections.Generic;
using UnityEngine;

namespace NemesisProtocol.Core
{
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
}

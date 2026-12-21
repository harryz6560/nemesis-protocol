using System;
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
}

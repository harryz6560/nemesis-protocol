using System;
using System.Collections;
using UnityEngine;
using NemesisProtocol.Core;

namespace NemesisProtocol.Boss
{
    public class BossCombatController : MonoBehaviour
    {
        [Header("Combat References")]
        [SerializeField] private HealthComponent healthComponent;
        [SerializeField] private CharacterController characterController;
        [SerializeField] private Transform playerTransform;
        [SerializeField] private float moveSpeed = 5f;
        [SerializeField] private float rotationSpeed = 10f;
        [SerializeField] private float attackRange = 3f;
        [SerializeField] private LayerMask hitboxLayerMask = Physics.DefaultRaycastLayers;

        [Header("Hitbox References")]
        [SerializeField] private Hitbox clawSwipeHitbox;
        [SerializeField] private Hitbox crushingBiteHitbox;
        [SerializeField] private Hitbox wingedPounceHitbox;
        [SerializeField] private Hitbox tailWhipSweepHitbox;

        [Header("Projectile References")]
        [SerializeField] private Projectile projectilePrefab;
        [SerializeField] private Transform projectileSpawnPoint;

        [Header("Mutation States")]
        [SerializeField] private bool kineticFissureAuraActive = false;

        private Coroutine currentActionCoroutine;
        private bool isBusy = false;
        private bool isAlive = true;

        public bool IsBusy => isBusy;
        public event Action<BossAction, bool> OnActionCompleted;

        private void Awake()
        {
            if (healthComponent == null)
                healthComponent = GetComponent<HealthComponent>();
            if (characterController == null)
                characterController = GetComponent<CharacterController>();
            if (playerTransform == null)
                playerTransform = GameObject.FindGameObjectWithTag("Player")?.transform;
        }

        private void Start()
        {
            // Subscribe to mutation events if needed
            CombatEvents.OnMutationLevelChanged += OnMutationLevelChanged;
        }

        private void OnDestroy()
        {
            // Unsubscribe from events
            CombatEvents.OnMutationLevelChanged -= OnMutationLevelChanged;
        }

        public void ExecuteAction(BossAction action, float feintDelay = 0f)
        {
            if (isBusy || !isAlive)
                return;

            if (currentActionCoroutine != null)
            {
                StopCoroutine(currentActionCoroutine);
            }

            isBusy = true;
            currentActionCoroutine = StartCoroutine(ExecuteActionCoroutine(action, feintDelay));
        }

        private IEnumerator ExecuteActionCoroutine(BossAction action, float feintDelay)
        {
            // Wait for feint delay if specified
            if (feintDelay > 0f)
            {
                yield return new WaitForSeconds(feintDelay);
            }

            bool hitLanded = false;

            switch (action)
            {
                case BossAction.IdleOrStrafe:
                    hitLanded = yield return StartCoroutine(IdleOrStrafe());
                    break;
                case BossAction.ClawSwipe:
                    hitLanded = yield return StartCoroutine(ClawSwipe());
                    break;
                case BossAction.CrushingBite:
                    hitLanded = yield return StartCoroutine(CrushingBite());
                    break;
                case BossAction.WingedPounce:
                    hitLanded = yield return StartCoroutine(WingedPounce());
                    break;
                case BossAction.TailWhipSweep:
                    hitLanded = yield return StartCoroutine(TailWhipSweep());
                    break;
                case BossAction.ObsidianAegis:
                    hitLanded = yield return StartCoroutine(ObsidianAegis());
                    break;
            }

            isBusy = false;
            OnActionCompleted?.Invoke(action, hitLanded);
        }

        private IEnumerator IdleOrStrafe()
        {
            // Repositioning/circling behavior - simple movement around player
            Vector3 targetPosition = playerTransform.position + Random.insideUnitSphere * 5f;
            targetPosition.y = transform.position.y; // Keep same height

            while (Vector3.Distance(transform.position, targetPosition) > 0.5f)
            {
                Vector3 direction = (targetPosition - transform.position).normalized;
                characterController.SimpleMove(direction * moveSpeed);
                transform.LookAt(targetPosition);
                yield return null;
            }
        }

        private IEnumerator ClawSwipe()
        {
            // Fast melee sweep - 14f damage
            if (clawSwipeHitbox != null)
            {
                Vector3 hitDirection = playerTransform.position - transform.position;
                hitDirection.y = 0f; // Keep horizontal
                hitDirection.Normalize();

                clawSwipeHitbox.Activate(14f, false, gameObject);
                yield return new WaitForSeconds(0.2f); // Duration of attack
                clawSwipeHitbox.Deactivate();
            }
        }

        private IEnumerator CrushingBite()
        {
            // Heavy slam/bite - 28f damage with shockwave if KineticFissureAura is active
            if (crushingBiteHitbox != null)
            {
                Vector3 hitDirection = playerTransform.position - transform.position;
                hitDirection.y = 0f; // Keep horizontal
                hitDirection.Normalize();

                crushingBiteHitbox.Activate(28f, false, gameObject);
                yield return new WaitForSeconds(0.3f); // Duration of attack
                crushingBiteHitbox.Deactivate();

                // Trigger radial shockwave if KineticFissureAura is active
                if (kineticFissureAuraActive)
                {
                    yield return StartCoroutine(TriggerRadialShockwave(5.0f));
                }
            }
        }

        private IEnumerator WingedPounce()
        {
            // Gap-closing lunge - 20f damage
            if (wingedPounceHitbox != null)
            {
                Vector3 targetPosition = playerTransform.position;
                targetPosition.y = transform.position.y; // Keep same height

                // Move towards player with a lunge motion
                float startTime = Time.time;
                float duration = 0.5f;
                Vector3 startPosition = transform.position;

                while (Time.time - startTime < duration)
                {
                    float t = (Time.time - startTime) / duration;
                    transform.position = Vector3.Lerp(startPosition, targetPosition, t);
                    transform.LookAt(targetPosition);
                    yield return null;
                }

                // Execute attack at end position
                wingedPounceHitbox.Activate(20f, false, gameObject);
                yield return new WaitForSeconds(0.1f); // Duration of attack
                wingedPounceHitbox.Deactivate();
            }
        }

        private IEnumerator TailWhipSweep()
        {
            // Wide anti-dodge flank sweep - 22f damage
            if (tailWhipSweepHitbox != null)
            {
                Vector3 hitDirection = playerTransform.position - transform.position;
                hitDirection.y = 0f; // Keep horizontal
                hitDirection.Normalize();

                tailWhipSweepHitbox.Activate(22f, false, gameObject);
                yield return new WaitForSeconds(0.4f); // Duration of attack
                tailWhipSweepHitbox.Deactivate();
            }
        }

        private IEnumerator ObsidianAegis()
        {
            // Raises armored wings for 1.0f seconds; deflects incoming Projectile via Reflect(...)
            float duration = 1.0f;
            float startTime = Time.time;

            while (Time.time - startTime < duration)
            {
                // In a real implementation, this would involve visual effects and possibly
                // projectile deflection logic here, but for now we just wait
                yield return null;
            }
        }

        private IEnumerator TriggerRadialShockwave(float radius)
        {
            // Create radial shockwave effect at boss position
            Collider[] hitColliders = Physics.OverlapSphere(transform.position, radius, hitboxLayerMask);
            foreach (Collider hit in hitColliders)
            {
                IDamageable damageable = hit.GetComponent<IDamageable>();
                if (damageable != null)
                {
                    Vector3 direction = hit.transform.position - transform.position;
                    direction.y = 0f; // Keep horizontal
                    float distance = direction.magnitude;
                    direction.Normalize();
                    float damage = Mathf.Max(0, 15f - distance); // Damage decreases with distance
                    damageable.TakeDamage(damage, hit.transform.position, false);
                }
            }

            yield return null; // Just a frame for effect
        }

        private void OnMutationLevelChanged(MutationType type, float level)
        {
            if (type == MutationType.KineticFissureAura)
            {
                kineticFissureAuraActive = level > 0f;
            }
        }

        public void SetAlive(bool alive)
        {
            isAlive = alive;
        }
    }
}

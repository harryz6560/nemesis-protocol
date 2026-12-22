using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using NemesisProtocol.Core;
using NemesisProtocol.AI;

namespace NemesisProtocol.Boss
{
    public class BossCombatController : MonoBehaviour
    {
        [Header("Combat References")]
        [SerializeField] private HealthComponent healthComponent;
        [SerializeField] private HealthComponent playerHealth;
        [SerializeField] private HabitTracker habitTracker;
        [SerializeField] private CharacterController characterController;
        [SerializeField] private DragonProceduralAnimator proceduralAnimator;
        [SerializeField] private Transform playerTransform;
        [SerializeField] private Transform arenaCenter;
        [SerializeField] private float arenaRadius = 42.5f;
        [SerializeField] private float moveSpeed = 8.5f;
        [SerializeField] private float rotationSpeed = 10f;
        [SerializeField] private float attackRange = 5.5f;
        [SerializeField] private float aegisReflectRadius = 6.0f;
        [SerializeField] private LayerMask hitboxLayerMask = Physics.DefaultRaycastLayers;

        [Header("Hitbox References")]
        [SerializeField] private Hitbox clawSwipeHitbox;
        [SerializeField] private Hitbox crushingBiteHitbox;
        [SerializeField] private Hitbox wingedPounceHitbox;
        [SerializeField] private Hitbox tailWhipSweepHitbox;

        [Header("Mutation States")]
        [SerializeField] private bool kineticFissureAuraActive = false;

        [Header("Attack Pacing & Cooldowns")]
        [SerializeField] private float baseAttackCooldown = 1.6f;
        [SerializeField] private float clawSwipeCooldown = 1.35f;
        [SerializeField] private float crushingBiteCooldown = 2.35f;
        [SerializeField] private float wingedPounceCooldown = 2.6f;
        [SerializeField] private float tailWhipCooldown = 2.0f;
        [SerializeField] private float aegisCooldown = 3.2f;

        private readonly HashSet<IDamageable> shockwaveTargetsHit = new HashSet<IDamageable>();
        private Coroutine currentActionCoroutine;
        private bool isBusy;
        private bool isAlive = true;
        private bool isAegisActive;
        private bool currentActionLandedHit;
        private bool currentActionReflectedProjectile;
        private float nextAttackAllowedTime;

        public bool IsBusy => isBusy;
        public bool IsOnCooldown => Time.time < nextAttackAllowedTime;
        public bool CanAttack => !isBusy && isAlive && !IsOnCooldown;
        public bool IsAegisActive => isAegisActive;
        public float AttackRange => attackRange;
        public event Action<BossAction, bool> OnActionCompleted;

        private void Awake()
        {
            if (healthComponent == null)
                healthComponent = GetComponent<HealthComponent>();
            if (characterController == null)
                characterController = GetComponent<CharacterController>();
            if (proceduralAnimator == null)
                proceduralAnimator = GetComponent<DragonProceduralAnimator>();
            if (playerTransform == null)
            {
                GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
                if (playerObj != null)
                    playerTransform = playerObj.transform;
            }
        }

        private bool subscribedToPlayerHealth;
        private bool subscribedToHabitTracker;

        private void OnEnable()
        {
            if (playerHealth == null && playerTransform != null)
                playerHealth = playerTransform.GetComponent<HealthComponent>();
            if (habitTracker == null)
                habitTracker = GetComponent<HabitTracker>();

            if (habitTracker != null)
            {
                habitTracker.OnMutationChanged += OnMutationLevelChanged;
                subscribedToHabitTracker = true;
            }
            else
            {
                CombatEvents.OnMutationLevelChanged += OnMutationLevelChanged;
                subscribedToHabitTracker = false;
            }

            if (playerHealth != null)
            {
                playerHealth.OnDamaged += HandlePlayerDamagedWithRange;
                subscribedToPlayerHealth = true;
            }
            else
            {
                CombatEvents.OnPlayerDamaged += HandlePlayerDamaged;
                subscribedToPlayerHealth = false;
            }
        }

        private void OnDisable()
        {
            if (subscribedToHabitTracker && habitTracker != null)
                habitTracker.OnMutationChanged -= OnMutationLevelChanged;
            else
                CombatEvents.OnMutationLevelChanged -= OnMutationLevelChanged;

            if (subscribedToPlayerHealth && playerHealth != null)
                playerHealth.OnDamaged -= HandlePlayerDamagedWithRange;
            else
                CombatEvents.OnPlayerDamaged -= HandlePlayerDamaged;

            subscribedToHabitTracker = false;
            subscribedToPlayerHealth = false;
        }

        private void HandlePlayerDamagedWithRange(float amount, bool isRanged)
        {
            HandlePlayerDamaged(amount);
        }

        public void Move(Vector2 moveInput)
        {
            if (isBusy || !isAlive || characterController == null || !characterController.enabled)
                return;

            Vector3 moveDir = new Vector3(moveInput.x, 0f, moveInput.y);
            if (moveDir.sqrMagnitude > 1f)
                moveDir.Normalize();

            characterController.SimpleMove(moveDir * moveSpeed);

            if (playerTransform != null)
            {
                FaceTarget(playerTransform.position, Time.deltaTime);
            }
            ClampInsideArena();
        }

        public void ExecuteAction(BossAction action, float feintDelay = 0f)
        {
            if (isBusy || !isAlive)
                return;

            // Enforce fair Souls-like recovery cooldown between offensive moves
            if (action != BossAction.IdleOrStrafe && IsOnCooldown)
                return;

            if (currentActionCoroutine != null)
            {
                StopCoroutine(currentActionCoroutine);
            }

            isBusy = true;
            currentActionLandedHit = false;
            currentActionReflectedProjectile = false;
            currentActionCoroutine = StartCoroutine(ExecuteActionCoroutine(action, Mathf.Clamp(feintDelay, 0f, 0.25f)));
        }

        private IEnumerator ExecuteActionCoroutine(BossAction action, float feintDelay)
        {
            if (feintDelay > 0f)
            {
                float elapsed = 0f;
                while (elapsed < feintDelay)
                {
                    if (playerTransform != null)
                        FaceTarget(playerTransform.position, Time.deltaTime);
                    elapsed += Time.deltaTime;
                    yield return null;
                }
            }

            switch (action)
            {
                case BossAction.IdleOrStrafe:
                    yield return StartCoroutine(IdleOrStrafe());
                    break;
                case BossAction.ClawSwipe:
                    yield return StartCoroutine(ClawSwipe());
                    break;
                case BossAction.CrushingBite:
                    yield return StartCoroutine(CrushingBite());
                    break;
                case BossAction.WingedPounce:
                    yield return StartCoroutine(WingedPounce());
                    break;
                case BossAction.TailWhipSweep:
                    yield return StartCoroutine(TailWhipSweep());
                    break;
                case BossAction.ObsidianAegis:
                    yield return StartCoroutine(ObsidianAegis());
                    break;
            }

            bool landed = currentActionLandedHit || currentActionReflectedProjectile;
            if (action != BossAction.IdleOrStrafe)
            {
                nextAttackAllowedTime = Time.time + GetCooldownForAction(action);
            }
            isBusy = false;
            currentActionCoroutine = null;
            if (proceduralAnimator != null)
                proceduralAnimator.EndAction();
            ClampInsideArena();
            OnActionCompleted?.Invoke(action, landed);
        }

        private float GetCooldownForAction(BossAction action)
        {
            switch (action)
            {
                case BossAction.ClawSwipe: return clawSwipeCooldown;
                case BossAction.CrushingBite: return crushingBiteCooldown;
                case BossAction.WingedPounce: return wingedPounceCooldown;
                case BossAction.TailWhipSweep: return tailWhipCooldown;
                case BossAction.ObsidianAegis: return aegisCooldown;
                default: return baseAttackCooldown;
            }
        }

        private void ClampInsideArena()
        {
            Vector3 center = arenaCenter != null ? arenaCenter.position : Vector3.zero;
            Vector3 pos = transform.position;
            bool snapped = false;

            if (pos.y < center.y - 4f)
            {
                pos.y = center.y + 0.1f;
                snapped = true;
            }

            Vector3 flat = new Vector3(pos.x - center.x, 0f, pos.z - center.z);
            float maxR = Mathf.Max(5f, arenaRadius);
            if (flat.magnitude > maxR)
            {
                flat = flat.normalized * maxR;
                pos.x = center.x + flat.x;
                pos.z = center.z + flat.z;
                snapped = true;
            }

            if (snapped && characterController != null)
            {
                bool wasEnabled = characterController.enabled;
                characterController.enabled = false;
                transform.position = pos;
                characterController.enabled = wasEnabled;
            }
            else if (snapped)
            {
                transform.position = pos;
            }
        }

        private void FaceTarget(Vector3 worldPos, float dt)
        {
            Vector3 direction = worldPos - transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f)
                return;

            Quaternion targetRot = Quaternion.LookRotation(direction.normalized);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, dt * rotationSpeed);
        }

        private IEnumerator IdleOrStrafe()
        {
            if (playerTransform == null)
            {
                yield return new WaitForSeconds(0.4f);
                yield break;
            }

            float strafeSign = UnityEngine.Random.value < 0.5f ? -1f : 1f;
            float duration = 0.65f;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                Vector3 toPlayer = playerTransform.position - transform.position;
                toPlayer.y = 0f;
                float dist = toPlayer.magnitude;
                Vector3 forward = dist > 0.01f ? toPlayer / dist : transform.forward;
                Vector3 right = Vector3.Cross(Vector3.up, forward);

                Vector3 moveDir = right * strafeSign;
                if (dist > attackRange * 2.2f)
                    moveDir += forward * 0.7f;
                else if (dist < attackRange * 0.8f)
                    moveDir -= forward * 0.5f;

                moveDir.Normalize();
                if (characterController != null && characterController.enabled)
                {
                    characterController.SimpleMove(moveDir * moveSpeed * 0.85f);
                }

                FaceTarget(playerTransform.position, Time.deltaTime);
                elapsed += Time.deltaTime;
                yield return null;
            }
        }

        private IEnumerator ClawSwipe()
        {
            if (proceduralAnimator != null)
                proceduralAnimator.TriggerAction(BossAction.ClawSwipe, 0.55f);

            if (playerTransform != null)
                FaceTarget(playerTransform.position, 0.15f);

            yield return new WaitForSeconds(0.16f);

            if (CombatVFXManager.Instance != null)
            {
                CombatVFXManager.Instance.PlaySlashArc(transform.position + Vector3.up * 2.2f, transform.rotation * Quaternion.Euler(0f, 0f, 18f), 6.8f, new Color(1f, 0.52f, 0.18f), 0.28f);
                CombatVFXManager.Instance.PlaySlashArc(transform.position + Vector3.up * 1.8f, transform.rotation * Quaternion.Euler(0f, 12f, -14f), 6.2f, new Color(0.15f, 0.92f, 1f), 0.24f);
            }

            if (clawSwipeHitbox != null)
            {
                clawSwipeHitbox.Activate(14f, false, gameObject);
                yield return new WaitForSeconds(0.22f);
                if (clawSwipeHitbox.LandedHit)
                    currentActionLandedHit = true;
                clawSwipeHitbox.Deactivate();
            }
            else
            {
                yield return new WaitForSeconds(0.22f);
            }

            yield return new WaitForSeconds(0.18f);
        }

        private IEnumerator CrushingBite()
        {
            if (proceduralAnimator != null)
                proceduralAnimator.TriggerAction(BossAction.CrushingBite, 0.95f);

            if (CombatAudioManager.Instance != null)
                CombatAudioManager.Instance.PlayDragonRoar();

            if (playerTransform != null)
                FaceTarget(playerTransform.position, 0.25f);

            yield return new WaitForSeconds(0.38f);

            if (crushingBiteHitbox != null)
            {
                crushingBiteHitbox.Activate(28f, false, gameObject);
                yield return new WaitForSeconds(0.28f);
                if (crushingBiteHitbox.LandedHit)
                    currentActionLandedHit = true;
                crushingBiteHitbox.Deactivate();
            }
            else
            {
                yield return new WaitForSeconds(0.28f);
            }

            float shockRadius = kineticFissureAuraActive ? 9.5f : 5.5f;
            Color shockColor = kineticFissureAuraActive ? new Color(0.69f, 0.15f, 1f) : new Color(0f, 0.94f, 1f);
            if (CombatVFXManager.Instance != null)
                CombatVFXManager.Instance.PlayShockwave(transform.position + transform.forward * 2.5f, shockRadius, shockColor);
            if (CombatAudioManager.Instance != null)
                CombatAudioManager.Instance.PlayShockwave();

            if (kineticFissureAuraActive)
            {
                TriggerRadialShockwave(shockRadius);
            }

            yield return new WaitForSeconds(0.25f);
        }

        private IEnumerator WingedPounce()
        {
            if (proceduralAnimator != null)
                proceduralAnimator.TriggerAction(BossAction.WingedPounce, 0.65f);

            Vector3 targetPos = playerTransform != null
                ? playerTransform.position
                : transform.position + transform.forward * 10f;
            targetPos.y = transform.position.y;

            Vector3 startPos = transform.position;
            Vector3 lungeDir = targetPos - startPos;
            float totalDistance = Mathf.Min(lungeDir.magnitude, 20f);
            Vector3 normalizedDir = totalDistance > 0.01f ? lungeDir.normalized : transform.forward;
            float duration = 0.5f;
            float lungeSpeed = totalDistance / duration;

            if (wingedPounceHitbox != null)
                wingedPounceHitbox.Activate(20f, false, gameObject);

            float elapsed = 0f;
            while (elapsed < duration)
            {
                FaceTarget(transform.position + normalizedDir, Time.deltaTime);

                if (characterController != null && characterController.enabled)
                {
                    characterController.Move(normalizedDir * lungeSpeed * Time.deltaTime);
                }
                else
                {
                    transform.position += normalizedDir * lungeSpeed * Time.deltaTime;
                }

                elapsed += Time.deltaTime;
                yield return null;
            }

            if (CombatVFXManager.Instance != null)
                CombatVFXManager.Instance.PlayPounceLanding(transform.position);
            if (CombatAudioManager.Instance != null)
                CombatAudioManager.Instance.PlayShockwave();

            if (wingedPounceHitbox != null)
            {
                yield return new WaitForSeconds(0.12f);
                if (wingedPounceHitbox.LandedHit)
                    currentActionLandedHit = true;
                wingedPounceHitbox.Deactivate();
            }
            else
            {
                yield return new WaitForSeconds(0.12f);
            }
        }

        private IEnumerator TailWhipSweep()
        {
            if (proceduralAnimator != null)
                proceduralAnimator.TriggerAction(BossAction.TailWhipSweep, 0.65f);

            yield return new WaitForSeconds(0.18f);

            if (CombatVFXManager.Instance != null)
            {
                CombatVFXManager.Instance.PlayTailSweepVFX(transform.position, 9.5f);
                CombatVFXManager.Instance.PlaySlashArc(transform.position + Vector3.up * 1.6f, transform.rotation * Quaternion.Euler(0f, 90f, 0f), 9.6f, new Color(1f, 0.2f, 0.18f), 0.36f);
            }

            float elapsed = 0f;
            if (tailWhipSweepHitbox != null)
                tailWhipSweepHitbox.Activate(22f, false, gameObject);

            while (elapsed < 0.35f)
            {
                if (playerTransform != null)
                    FaceTarget(playerTransform.position, Time.deltaTime * 0.6f);
                elapsed += Time.deltaTime;
                yield return null;
            }

            if (tailWhipSweepHitbox != null)
            {
                if (tailWhipSweepHitbox.LandedHit)
                    currentActionLandedHit = true;
                tailWhipSweepHitbox.Deactivate();
            }

            yield return new WaitForSeconds(0.15f);
        }

        private IEnumerator ObsidianAegis()
        {
            if (proceduralAnimator != null)
                proceduralAnimator.TriggerAction(BossAction.ObsidianAegis, 1.0f);

            isAegisActive = true;
            if (healthComponent != null)
                healthComponent.SetInvulnerable(true);

            float duration = 1.0f;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                if (playerTransform != null)
                    FaceTarget(playerTransform.position, Time.deltaTime);

                DeflectNearbyProjectiles();
                elapsed += Time.deltaTime;
                yield return null;
            }

            isAegisActive = false;
            if (healthComponent != null)
                healthComponent.SetInvulnerable(false);
        }

        private void DeflectNearbyProjectiles()
        {
            Collider[] colliders = Physics.OverlapSphere(transform.position + Vector3.up * 2.0f, aegisReflectRadius);
            for (int i = 0; i < colliders.Length; i++)
            {
                Projectile projectile = colliders[i].GetComponent<Projectile>();
                if (projectile == null || projectile.Owner == gameObject)
                    continue;

                Vector3 reflectDir = -projectile.Velocity;
                if (playerTransform != null)
                {
                    Vector3 aimPoint = playerTransform.position + Vector3.up * 1.0f;
                    reflectDir = (aimPoint - projectile.transform.position).normalized;
                }

                projectile.Reflect(reflectDir, gameObject);
                currentActionReflectedProjectile = true;

                if (CombatVFXManager.Instance != null)
                    CombatVFXManager.Instance.PlayAegisReflect(projectile.transform.position);
                if (CombatAudioManager.Instance != null)
                    CombatAudioManager.Instance.PlayDeflect();
            }
        }

        private void TriggerRadialShockwave(float radius)
        {
            shockwaveTargetsHit.Clear();
            Collider[] hitColliders = Physics.OverlapSphere(transform.position, radius, hitboxLayerMask);

            for (int i = 0; i < hitColliders.Length; i++)
            {
                Collider hit = hitColliders[i];
                if (hit.gameObject == gameObject || hit.transform.IsChildOf(transform))
                    continue;

                IDamageable damageable = hit.GetComponentInParent<IDamageable>();
                if (damageable == null || damageable == (IDamageable)healthComponent || shockwaveTargetsHit.Contains(damageable))
                    continue;

                shockwaveTargetsHit.Add(damageable);
                float distance = Vector3.Distance(transform.position, hit.transform.position);
                float falloff = Mathf.Clamp01(1f - distance / radius);
                float damage = Mathf.Lerp(8f, 18f, falloff);
                damageable.TakeDamage(damage, hit.ClosestPoint(transform.position), false);
                currentActionLandedHit = true;
            }
        }

        private void HandlePlayerDamaged(float amount)
        {
            if (isBusy)
                currentActionLandedHit = true;
        }

        private void OnMutationLevelChanged(MutationType type, float level)
        {
            if (type == MutationType.KineticFissureAura)
            {
                kineticFissureAuraActive = level >= 0.35f;
            }
        }

        public void SetAlive(bool alive)
        {
            isAlive = alive;
        }

        public void ResetBoss(Vector3 spawnPos)
        {
            if (currentActionCoroutine != null)
            {
                StopCoroutine(currentActionCoroutine);
                currentActionCoroutine = null;
            }

            if (clawSwipeHitbox != null) clawSwipeHitbox.Deactivate();
            if (crushingBiteHitbox != null) crushingBiteHitbox.Deactivate();
            if (wingedPounceHitbox != null) wingedPounceHitbox.Deactivate();
            if (tailWhipSweepHitbox != null) tailWhipSweepHitbox.Deactivate();

            if (characterController != null)
            {
                bool wasEnabled = characterController.enabled;
                characterController.enabled = false;
                transform.position = spawnPos;
                characterController.enabled = wasEnabled;
            }
            else
            {
                transform.position = spawnPos;
            }

            if (healthComponent != null)
                healthComponent.ResetHealth();

            isBusy = false;
            isAlive = true;
            isAegisActive = false;
            kineticFissureAuraActive = false;
            currentActionLandedHit = false;
            currentActionReflectedProjectile = false;
            nextAttackAllowedTime = Time.time + 1.0f;
        }
    }
}

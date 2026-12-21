using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using NemesisProtocol.Core;

namespace NemesisProtocol.Player
{
    public class PlayerController : MonoBehaviour
    {
        [Header("Arena Bounds")]
        [SerializeField] private Transform arenaCenter;
        [SerializeField] private float arenaRadius = 43.5f;

        [Header("Movement Settings")]
        [SerializeField] private float moveSpeed = 7.5f;
        [SerializeField] private float dodgeSpeed = 14.5f;
        [SerializeField] private float dodgeDuration = 0.35f;
        [SerializeField] private float iFrameDuration = 0.22f;
        [SerializeField] private float gravity = -9.81f;

        [Header("Combat Settings")]
        [SerializeField] private float meleeDamage = 20f;
        [SerializeField] private float meleeStartupTime = 0.12f;
        [SerializeField] private float meleeActiveTime = 0.18f;
        [SerializeField] private float meleeRecoveryTime = 0.15f;
        [SerializeField] private float rangedDamage = 13f;
        [SerializeField] private float rangedSpeed = 20f;
        [SerializeField] private float rangedCooldown = 0.5f;
        [SerializeField] private float rangedLockTime = 0.15f;
        [SerializeField] private float healDuration = 0.6f;
        [SerializeField] private float healAmount = 40f;
        [SerializeField] private int maxFlasks = 3;

        [Header("Stamina Settings")]
        [SerializeField] private float maxStamina = 100f;
        [SerializeField] private float staminaRegenRate = 32f;
        [SerializeField] private float staminaRegenDelay = 0.55f;
        [SerializeField] private float dodgeStaminaCost = 24f;
        [SerializeField] private float meleeStaminaCost = 18f;

        [Header("Control Mode")]
        public bool useExternalBotInput = false;

        [Header("References")]
        [SerializeField] private CharacterController characterController;
        [SerializeField] private HealthComponent health;
        [SerializeField] private Hitbox meleeHitbox;
        [SerializeField] private GameObject projectilePrefab;
        [SerializeField] private Transform projectileSpawnPoint;
        [SerializeField] private Transform lockOnTarget;

        private InputActionMap inputActionMap;
        private InputAction moveAction;
        private InputAction dodgeAction;
        private InputAction meleeAction;
        private InputAction rangedAction;
        private InputAction healAction;

        private PlayerCombatState currentState = PlayerCombatState.Idle;
        private Vector2 currentMoveInput;
        private Vector3 activeDodgeDirection = Vector3.forward;
        private float verticalVelocity;

        private bool isDodging;
        private bool isMeleeAttacking;
        private bool isRangedAttacking;
        private bool isHealing;

        private float rangedCooldownTimer;
        private float rangedLockTimer;
        private float healTimer;
        private float dodgeTimer;
        private float iFrameTimer;
        private float currentStamina;
        private float staminaRegenTimer;
        private int flasksRemaining;

        private Coroutine meleeCoroutine;

        // Pending bot action triggers (consumed in Update so state timers stay unified)
        private bool botDodgeRequested;
        private bool botMeleeRequested;
        private bool botRangedRequested;
        private bool botHealRequested;

        public PlayerCombatState CurrentState => currentState;
        public float RangedCooldownNormalized => rangedCooldown > 0f ? Mathf.Clamp01(rangedCooldownTimer / rangedCooldown) : 0f;
        public float StaminaNormalized => maxStamina > 0f ? Mathf.Clamp01(currentStamina / maxStamina) : 0f;
        public int FlasksRemaining => flasksRemaining;
        public int MaxFlasks => maxFlasks;
        public bool IsDodging => isDodging;
        public bool IsHealing => isHealing;

        /// <summary>Per-instance events for isolated multi-arena training.</summary>
        public event Action<DodgeDirection> OnDodged;
        public event Action<bool> OnAttacked;
        public event Action<float> OnHealed;

        private void Awake()
        {
            if (characterController == null)
                characterController = GetComponent<CharacterController>();

            if (health == null)
                health = GetComponent<HealthComponent>();

            if (meleeHitbox == null)
                meleeHitbox = GetComponentInChildren<Hitbox>();

            inputActionMap = new InputActionMap("Player");

            moveAction = inputActionMap.AddAction("Move", InputActionType.Value);
            moveAction.AddBinding("<Gamepad>/leftStick");
            moveAction.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w")
                .With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a")
                .With("Right", "<Keyboard>/d");

            dodgeAction = inputActionMap.AddAction("Dodge", InputActionType.Button);
            dodgeAction.AddBinding("<Gamepad>/buttonSouth");
            dodgeAction.AddBinding("<Keyboard>/space");

            meleeAction = inputActionMap.AddAction("Melee", InputActionType.Button);
            meleeAction.AddBinding("<Gamepad>/buttonWest");
            meleeAction.AddBinding("<Mouse>/leftButton");
            meleeAction.AddBinding("<Keyboard>/j");

            rangedAction = inputActionMap.AddAction("Ranged", InputActionType.Button);
            rangedAction.AddBinding("<Gamepad>/buttonEast");
            rangedAction.AddBinding("<Mouse>/rightButton");
            rangedAction.AddBinding("<Keyboard>/k");

            healAction = inputActionMap.AddAction("Heal", InputActionType.Button);
            healAction.AddBinding("<Gamepad>/buttonNorth");
            healAction.AddBinding("<Keyboard>/r");
            healAction.AddBinding("<Keyboard>/q");

            inputActionMap.Enable();
            currentStamina = maxStamina;
            flasksRemaining = maxFlasks;
        }

        private void OnDestroy()
        {
            if (inputActionMap != null)
            {
                inputActionMap.Disable();
                inputActionMap.Dispose();
            }
        }

        private void Update()
        {
            if (health != null && health.IsDead)
                return;

            float dt = Time.deltaTime;

            if (rangedCooldownTimer > 0f)
                rangedCooldownTimer -= dt;

            if (staminaRegenTimer > 0f)
                staminaRegenTimer -= dt;
            else if (!isDodging && !isMeleeAttacking)
                currentStamina = Mathf.Min(maxStamina, currentStamina + staminaRegenRate * dt);

            if (isRangedAttacking)
            {
                rangedLockTimer -= dt;
                if (rangedLockTimer <= 0f)
                {
                    isRangedAttacking = false;
                    UpdateIdleOrMovingState();
                }
            }

            bool dodgePressed;
            bool meleePressed;
            bool rangedPressed;
            bool healPressed;

            if (useExternalBotInput)
            {
                dodgePressed = botDodgeRequested;
                meleePressed = botMeleeRequested;
                rangedPressed = botRangedRequested;
                healPressed = botHealRequested;

                botDodgeRequested = false;
                botMeleeRequested = false;
                botRangedRequested = false;
                botHealRequested = false;
            }
            else
            {
                currentMoveInput = moveAction != null ? moveAction.ReadValue<Vector2>() : Vector2.zero;
                dodgePressed = dodgeAction != null && dodgeAction.WasPressedThisFrame();
                meleePressed = meleeAction != null && meleeAction.WasPressedThisFrame();
                rangedPressed = rangedAction != null && rangedAction.WasPressedThisFrame();
                healPressed = healAction != null && healAction.WasPressedThisFrame();
            }

            HandleDodge(dt, dodgePressed);
            HandleHeal(dt, healPressed);
            HandleMeleeAttack(meleePressed);
            HandleRangedAttack(rangedPressed);
            HandleMovement(dt);
        }

        private void HandleMovement(float dt)
        {
            if (characterController == null || !characterController.enabled)
                return;

            // Keep vertical grounding consistent
            if (characterController.isGrounded && verticalVelocity < 0f)
                verticalVelocity = -2f;
            else
                verticalVelocity += gravity * dt;

            Vector3 horizontalMotion = Vector3.zero;

            if (isDodging)
            {
                horizontalMotion = activeDodgeDirection * dodgeSpeed;
            }
            else if (!isMeleeAttacking && !isRangedAttacking && !isHealing)
            {
                if (currentMoveInput.sqrMagnitude > 0.01f)
                {
                    Vector2 clamped = Vector2.ClampMagnitude(currentMoveInput, 1f);
                    Vector3 moveDir = GetWorldMoveDirection(clamped);
                    horizontalMotion = moveDir * moveSpeed;
                    currentState = PlayerCombatState.Moving;

                    if (lockOnTarget == null && moveDir.sqrMagnitude > 0.001f)
                    {
                        transform.rotation = Quaternion.Slerp(
                            transform.rotation,
                            Quaternion.LookRotation(moveDir),
                            dt * 12f);
                    }
                }
                else
                {
                    currentState = PlayerCombatState.Idle;
                }
            }

            if (lockOnTarget != null)
            {
                Vector3 toTarget = lockOnTarget.position - transform.position;
                toTarget.y = 0f;
                if (toTarget.sqrMagnitude > 0.001f)
                {
                    transform.rotation = Quaternion.Slerp(
                        transform.rotation,
                        Quaternion.LookRotation(toTarget.normalized),
                        dt * 12f);
                }
            }

            Vector3 totalMotion = horizontalMotion + Vector3.up * verticalVelocity;
            characterController.Move(totalMotion * dt);

            // Hard safety clamp so the player can never leave the Colosseum or fall into the void
            Vector3 center = arenaCenter != null ? arenaCenter.position : Vector3.zero;
            bool needSnap = false;
            Vector3 safePos = transform.position;

            if (safePos.y < center.y - 4f)
            {
                safePos.y = center.y + 0.1f;
                verticalVelocity = 0f;
                needSnap = true;
            }

            Vector3 flat = new Vector3(safePos.x - center.x, 0f, safePos.z - center.z);
            float maxR = Mathf.Max(4f, arenaRadius);
            if (flat.magnitude > maxR)
            {
                flat = flat.normalized * maxR;
                safePos.x = center.x + flat.x;
                safePos.z = center.z + flat.z;
                needSnap = true;
            }

            if (needSnap)
            {
                characterController.enabled = false;
                transform.position = safePos;
                characterController.enabled = true;
            }
        }

        private Vector3 GetWorldMoveDirection(Vector2 moveInput)
        {
            if (lockOnTarget != null)
            {
                Vector3 forward = lockOnTarget.position - transform.position;
                forward.y = 0f;
                if (forward.sqrMagnitude > 0.001f)
                {
                    forward.Normalize();
                    Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
                    return (right * moveInput.x + forward * moveInput.y).normalized;
                }
            }

            return new Vector3(moveInput.x, 0f, moveInput.y).normalized;
        }

        private void HandleDodge(float dt, bool dodgePressed)
        {
            if (isDodging)
            {
                dodgeTimer -= dt;

                if (iFrameTimer > 0f)
                {
                    iFrameTimer -= dt;
                    if (iFrameTimer <= 0f && health != null)
                    {
                        health.SetInvulnerable(false);
                    }
                }

                if (dodgeTimer <= 0f)
                {
                    isDodging = false;
                    if (health != null)
                        health.SetInvulnerable(false);
                    iFrameTimer = 0f;
                    UpdateIdleOrMovingState();
                }

                return;
            }

            if (dodgePressed && !isMeleeAttacking && !isRangedAttacking && !isHealing && currentStamina >= dodgeStaminaCost * 0.5f)
            {
                currentStamina = Mathf.Max(0f, currentStamina - dodgeStaminaCost);
                staminaRegenTimer = staminaRegenDelay;
                isDodging = true;
                currentState = PlayerCombatState.Dodging;
                dodgeTimer = dodgeDuration;
                iFrameTimer = iFrameDuration;

                if (health != null)
                    health.SetInvulnerable(true);

                activeDodgeDirection = CalculateDodgeDirectionVector();
                DodgeDirection relativeDir = CalculateDodgeDirection(activeDodgeDirection);
                OnDodged?.Invoke(relativeDir);
                CombatEvents.RaisePlayerDodged(relativeDir);
            }
        }

        private Vector3 CalculateDodgeDirectionVector()
        {
            if (currentMoveInput.sqrMagnitude < 0.01f)
            {
                return transform.forward.sqrMagnitude > 0.001f ? transform.forward.normalized : Vector3.forward;
            }

            return GetWorldMoveDirection(currentMoveInput);
        }

        private DodgeDirection CalculateDodgeDirection(Vector3 worldDodgeDir)
        {
            Vector3 referenceForward = transform.forward;
            if (lockOnTarget != null)
            {
                Vector3 toTarget = lockOnTarget.position - transform.position;
                toTarget.y = 0f;
                if (toTarget.sqrMagnitude > 0.001f)
                {
                    referenceForward = toTarget.normalized;
                }
            }

            referenceForward.y = 0f;
            referenceForward.Normalize();
            Vector3 referenceRight = Vector3.Cross(Vector3.up, referenceForward).normalized;

            Vector3 flatDodge = new Vector3(worldDodgeDir.x, 0f, worldDodgeDir.z).normalized;
            float forwardDot = Vector3.Dot(flatDodge, referenceForward);
            float rightDot = Vector3.Dot(flatDodge, referenceRight);

            if (Mathf.Abs(rightDot) >= Mathf.Abs(forwardDot))
            {
                return rightDot >= 0f ? DodgeDirection.Right : DodgeDirection.Left;
            }

            return forwardDot >= 0f ? DodgeDirection.Forward : DodgeDirection.Back;
        }

        private void HandleMeleeAttack(bool meleePressed)
        {
            if (!meleePressed || isMeleeAttacking || isDodging || isRangedAttacking || isHealing)
                return;

            if (currentStamina < meleeStaminaCost * 0.5f)
                return;

            currentStamina = Mathf.Max(0f, currentStamina - meleeStaminaCost);
            staminaRegenTimer = staminaRegenDelay;
            isMeleeAttacking = true;
            currentState = PlayerCombatState.Melee;
            OnAttacked?.Invoke(false);
            CombatEvents.RaisePlayerAttacked(false);

            if (meleeCoroutine != null)
                StopCoroutine(meleeCoroutine);

            meleeCoroutine = StartCoroutine(MeleeAttackCoroutine());
        }

        private IEnumerator MeleeAttackCoroutine()
        {
            if (meleeStartupTime > 0f)
                yield return new WaitForSeconds(meleeStartupTime);

            if (meleeHitbox != null)
                meleeHitbox.Activate(meleeDamage, false, gameObject);

            if (meleeActiveTime > 0f)
                yield return new WaitForSeconds(meleeActiveTime);

            if (meleeHitbox != null)
                meleeHitbox.Deactivate();

            if (meleeRecoveryTime > 0f)
                yield return new WaitForSeconds(meleeRecoveryTime);

            isMeleeAttacking = false;
            meleeCoroutine = null;
            UpdateIdleOrMovingState();
        }

        private void HandleRangedAttack(bool rangedPressed)
        {
            if (!rangedPressed || isRangedAttacking || isDodging || isMeleeAttacking || isHealing)
                return;

            if (rangedCooldownTimer > 0f)
                return;

            isRangedAttacking = true;
            currentState = PlayerCombatState.Ranged;
            rangedCooldownTimer = rangedCooldown;
            rangedLockTimer = rangedLockTime;

            if (projectilePrefab != null)
            {
                Vector3 spawnPos = projectileSpawnPoint != null
                    ? projectileSpawnPoint.position
                    : transform.position + transform.forward * 0.8f + Vector3.up * 1.2f;

                Vector3 shootDirection = transform.forward;
                if (lockOnTarget != null)
                {
                    Vector3 aimPoint = lockOnTarget.position + Vector3.up * 1.0f;
                    shootDirection = (aimPoint - spawnPos).normalized;
                }

                GameObject projectileObj = Instantiate(projectilePrefab, spawnPos, Quaternion.LookRotation(shootDirection));
                Projectile projectile = projectileObj.GetComponent<Projectile>();
                if (projectile != null)
                {
                    projectile.Launch(shootDirection, rangedSpeed, rangedDamage, gameObject);
                }
            }

            OnAttacked?.Invoke(true);
            CombatEvents.RaisePlayerAttacked(true);
        }

        private void HandleHeal(float dt, bool healPressed)
        {
            if (isHealing)
            {
                healTimer -= dt;
                if (healTimer <= 0f)
                {
                    isHealing = false;
                    if (health != null)
                    {
                        float preHealNormalizedHp = health.NormalizedHp;
                        health.Heal(healAmount);
                        OnHealed?.Invoke(preHealNormalizedHp);
                        CombatEvents.RaisePlayerHealed(preHealNormalizedHp);
                    }
                    UpdateIdleOrMovingState();
                }

                return;
            }

            if (healPressed && !isDodging && !isMeleeAttacking && !isRangedAttacking)
            {
                bool hasFlask = useExternalBotInput || flasksRemaining > 0;
                if (hasFlask && health != null && health.CurrentHp < health.MaxHp)
                {
                    if (!useExternalBotInput)
                        flasksRemaining--;
                    isHealing = true;
                    currentState = PlayerCombatState.Healing;
                    healTimer = healDuration;
                }
            }
        }

        private void UpdateIdleOrMovingState()
        {
            if (isDodging || isMeleeAttacking || isRangedAttacking || isHealing)
                return;

            currentState = currentMoveInput.sqrMagnitude > 0.01f
                ? PlayerCombatState.Moving
                : PlayerCombatState.Idle;
        }

        public void InjectBotInput(Vector2 move, bool dodge, bool melee, bool ranged, bool heal)
        {
            useExternalBotInput = true;
            currentMoveInput = Vector2.ClampMagnitude(move, 1f);

            if (dodge) botDodgeRequested = true;
            if (melee) botMeleeRequested = true;
            if (ranged) botRangedRequested = true;
            if (heal) botHealRequested = true;
        }

        public void ResetPlayer(Vector3 spawnPos)
        {
            if (meleeCoroutine != null)
            {
                StopCoroutine(meleeCoroutine);
                meleeCoroutine = null;
            }

            if (meleeHitbox != null)
                meleeHitbox.Deactivate();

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

            if (health != null)
                health.ResetHealth();

            currentMoveInput = Vector2.zero;
            verticalVelocity = 0f;
            isDodging = false;
            isMeleeAttacking = false;
            isRangedAttacking = false;
            isHealing = false;
            botDodgeRequested = false;
            botMeleeRequested = false;
            botRangedRequested = false;
            botHealRequested = false;
            rangedCooldownTimer = 0f;
            rangedLockTimer = 0f;
            healTimer = 0f;
            dodgeTimer = 0f;
            iFrameTimer = 0f;
            currentStamina = maxStamina;
            staminaRegenTimer = 0f;
            flasksRemaining = maxFlasks;
            currentState = PlayerCombatState.Idle;
        }
    }
}

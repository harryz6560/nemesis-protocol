using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace NemesisProtocol.Player
{
    public class PlayerController : MonoBehaviour
    {
        [Header("Movement Settings")]
        [SerializeField] private float moveSpeed = 5f;
        [SerializeField] private float dodgeSpeed = 10f;
        [SerializeField] private float dodgeDuration = 0.35f;
        [SerializeField] private float iFrameDuration = 0.22f;
        [SerializeField] private float meleeStartupTime = 0.12f;
        [SerializeField] private float meleeActiveTime = 0.18f;
        [SerializeField] private float meleeRecoveryTime = 0.15f;
        [SerializeField] private float rangedCooldown = 0.5f;
        [SerializeField] private float healDuration = 0.6f;
        [SerializeField] private float healAmount = 35f;

        [Header("References")]
        [SerializeField] private CharacterController characterController;
        [SerializeField] private HealthComponent health;
        [SerializeField] private Hitbox meleeHitbox;
        [SerializeField] private GameObject projectilePrefab;
        [SerializeField] private Transform projectileSpawnPoint;
        [SerializeField] private Transform lockOnTarget;

        private InputAction moveAction;
        private InputAction dodgeAction;
        private InputAction meleeAction;
        private InputAction rangedAction;
        private InputAction healAction;

        private PlayerCombatState currentState = PlayerCombatState.Idle;
        private bool useExternalBotInput = false;
        private Vector2 currentMoveInput;
        private bool isDodging = false;
        private bool isMeleeAttacking = false;
        private bool isRangedAttacking = false;
        private bool isHealing = false;
        private float attackCooldownTimer = 0f;
        private float healTimer = 0f;
        private float dodgeTimer = 0f;
        private float iFrameTimer = 0f;
        private bool isInvulnerable = false;

        public PlayerCombatState CurrentState => currentState;

        private void Awake()
        {
            if (characterController == null)
                characterController = GetComponent<CharacterController>();

            if (health == null)
                health = GetComponent<HealthComponent>();

            if (meleeHitbox == null)
                meleeHitbox = GetComponentInChildren<Hitbox>();

            // Setup input actions
            var inputActions = new InputActionMap("Player");
            
            moveAction = inputActions.AddAction("Move", binding: "<Gamepad>/leftStick");
            dodgeAction = inputActions.AddAction("Dodge", binding: "<Gamepad>/buttonSouth");
            meleeAction = inputActions.AddAction("Melee", binding: "<Gamepad>/buttonWest");
            rangedAction = inputActions.AddAction("Ranged", binding: "<Gamepad>/buttonEast");
            healAction = inputActions.AddAction("Heal", binding: "<Gamepad>/buttonNorth");

            inputActions.Enable();
        }

        private void Start()
        {
            // Subscribe to events
            CombatEvents.OnPlayerDodged += OnPlayerDodged;
            CombatEvents.OnPlayerAttacked += OnPlayerAttacked;
            CombatEvents.OnPlayerHealed += OnPlayerHealed;
        }

        private void OnDestroy()
        {
            // Unsubscribe from events
            CombatEvents.OnPlayerDodged -= OnPlayerDodged;
            CombatEvents.OnPlayerAttacked -= OnPlayerAttacked;
            CombatEvents.OnPlayerHealed -= OnPlayerHealed;
        }

        private void Update()
        {
            if (useExternalBotInput)
                return;

            HandleMovement();
            HandleDodge();
            HandleMeleeAttack();
            HandleRangedAttack();
            HandleHeal();
        }

        private void HandleMovement()
        {
            if (isDodging || isMeleeAttacking || isRangedAttacking || isHealing)
            {
                // Stop movement during actions
                return;
            }

            Vector2 moveInput = moveAction.ReadValue<Vector2>();
            currentMoveInput = moveInput;

            if (moveInput.magnitude > 0.1f)
            {
                currentState = PlayerCombatState.Moving;
                Vector3 moveDirection = new Vector3(moveInput.x, 0, moveInput.y);
                characterController.Move(moveDirection * moveSpeed * Time.deltaTime);
            }
            else
            {
                currentState = PlayerCombatState.Idle;
            }
        }

        private void HandleDodge()
        {
            if (isDodging)
            {
                dodgeTimer -= Time.deltaTime;

                if (dodgeTimer <= 0)
                {
                    isDodging = false;
                    currentState = PlayerCombatState.Idle;
                    // Disable invulnerability after dodge
                    isInvulnerable = false;
                    iFrameTimer = 0f;
                }
                else if (iFrameTimer > 0)
                {
                    iFrameTimer -= Time.deltaTime;
                    if (iFrameTimer <= 0)
                    {
                        isInvulnerable = false;
                    }
                }
                else
                {
                    // Continue dodging movement
                    Vector3 dodgeDirection = CalculateDodgeDirection();
                    characterController.Move(dodgeDirection * dodgeSpeed * Time.deltaTime);
                }

                return;
            }

            if (dodgeAction.WasPressedThisFrame())
            {
                isDodging = true;
                currentState = PlayerCombatState.Dodging;
                dodgeTimer = dodgeDuration;
                iFrameTimer = iFrameDuration;
                isInvulnerable = true;

                // Calculate and raise dodge direction event
                DodgeDirection dir = CalculateDodgeDirection();
                CombatEvents.RaisePlayerDodged(dir);
            }
        }

        private DodgeDirection CalculateDodgeDirection()
        {
            if (currentMoveInput.magnitude < 0.1f)
            {
                return DodgeDirection.Forward; // Default forward if no input
            }

            float angle = Mathf.Atan2(currentMoveInput.x, currentMoveInput.y) * Mathf.Rad2Deg;
            angle = Mathf.Repeat(angle + 360f, 360f); // Normalize to [0, 360]

            if (angle >= 45f && angle < 135f)
                return DodgeDirection.Right;
            else if (angle >= 135f && angle < 225f)
                return DodgeDirection.Back;
            else if (angle >= 225f && angle < 315f)
                return DodgeDirection.Left;
            else
                return DodgeDirection.Forward;
        }

        private void HandleMeleeAttack()
        {
            if (isMeleeAttacking)
            {
                // Melee attack in progress - do nothing until finished
                return;
            }

            if (meleeAction.WasPressedThisFrame())
            {
                isMeleeAttacking = true;
                currentState = PlayerCombatState.Melee;

                // Activate hitbox for melee attack duration
                meleeHitbox.Activate(10f, false, gameObject); // 10 damage, melee attack

                // Start timer to deactivate hitbox after active time
                Invoke(nameof(DeactivateMeleeHitbox), meleeActiveTime);
            }
        }

        private void DeactivateMeleeHitbox()
        {
            if (meleeHitbox != null)
            {
                meleeHitbox.Deactivate();
            }
            isMeleeAttacking = false;
            currentState = PlayerCombatState.Idle;

            // Raise attack event
            CombatEvents.RaisePlayerAttacked(false);
        }

        private void HandleRangedAttack()
        {
            if (isRangedAttacking)
            {
                return; // Already attacking
            }

            if (rangedAction.WasPressedThisFrame() && attackCooldownTimer <= 0f)
            {
                isRangedAttacking = true;
                currentState = PlayerCombatState.Ranged;
                attackCooldownTimer = rangedCooldown;

                // Spawn projectile toward lock-on target or forward direction
                Vector3 shootDirection = Vector3.forward;
                if (lockOnTarget != null)
                {
                    shootDirection = (lockOnTarget.position - projectileSpawnPoint.position).normalized;
                }

                // Create projectile
                GameObject projectileObj = Instantiate(projectilePrefab, projectileSpawnPoint.position, Quaternion.identity);
                var projectile = projectileObj.GetComponent<Projectile>();
                if (projectile != null)
                {
                    projectile.Launch(shootDirection, 15f, 10f, gameObject); // Speed: 15, Damage: 10
                }

                // Raise attack event
                CombatEvents.RaisePlayerAttacked(true);
            }
        }

        private void HandleHeal()
        {
            if (isHealing)
            {
                healTimer -= Time.deltaTime;

                if (healTimer <= 0)
                {
                    isHealing = false;
                    currentState = PlayerCombatState.Idle;

                    // Heal player
                    health.Heal(healAmount);
                }

                return;
            }

            if (healAction.WasPressedThisFrame())
            {
                if (health.CurrentHp < health.MaxHp)
                {
                    isHealing = true;
                    currentState = PlayerCombatState.Healing;
                    healTimer = healDuration;
                }
            }
        }

        private void FixedUpdate()
        {
            // Update cooldown timers
            if (attackCooldownTimer > 0f)
            {
                attackCooldownTimer -= Time.deltaTime;
            }
        }

        public void InjectBotInput(Vector2 moveInput, bool dodgePressed, bool meleePressed, bool rangedPressed, bool healPressed)
        {
            useExternalBotInput = true;
            currentMoveInput = moveInput;

            if (dodgePressed && !isDodging)
            {
                isDodging = true;
                currentState = PlayerCombatState.Dodging;
                dodgeTimer = dodgeDuration;
                iFrameTimer = iFrameDuration;
                isInvulnerable = true;

                // Calculate and raise dodge direction event
                DodgeDirection dir = CalculateDodgeDirection();
                CombatEvents.RaisePlayerDodged(dir);
            }

            if (meleePressed && !isMeleeAttacking)
            {
                isMeleeAttacking = true;
                currentState = PlayerCombatState.Melee;

                // Activate hitbox for melee attack duration
                meleeHitbox.Activate(10f, false, gameObject); // 10 damage, melee attack

                // Start timer to deactivate hitbox after active time
                Invoke(nameof(DeactivateMeleeHitbox), meleeActiveTime);
            }

            if (rangedPressed && !isRangedAttacking && attackCooldownTimer <= 0f)
            {
                isRangedAttacking = true;
                currentState = PlayerCombatState.Ranged;
                attackCooldownTimer = rangedCooldown;

                // Spawn projectile toward lock-on target or forward direction
                Vector3 shootDirection = Vector3.forward;
                if (lockOnTarget != null)
                {
                    shootDirection = (lockOnTarget.position - projectileSpawnPoint.position).normalized;
                }

                // Create projectile
                GameObject projectileObj = Instantiate(projectilePrefab, projectileSpawnPoint.position, Quaternion.identity);
                var projectile = projectileObj.GetComponent<Projectile>();
                if (projectile != null)
                {
                    projectile.Launch(shootDirection, 15f, 10f, gameObject); // Speed: 15, Damage: 10
                }

                // Raise attack event
                CombatEvents.RaisePlayerAttacked(true);
            }

            if (healPressed && !isHealing && health.CurrentHp < health.MaxHp)
            {
                isHealing = true;
                currentState = PlayerCombatState.Healing;
                healTimer = healDuration;
            }
        }

        public void ResetPlayer()
        {
            // Temporarily disable character controller to teleport cleanly
            bool wasEnabled = characterController.enabled;
            characterController.enabled = false;

            // Reset position and state here if needed (you can add specific reset logic)
            // For now, just re-enable the controller
            characterController.enabled = wasEnabled;

            // Reset all combat states
            isDodging = false;
            isMeleeAttacking = false;
            isRangedAttacking = false;
            isHealing = false;
            attackCooldownTimer = 0f;
            healTimer = 0f;
            dodgeTimer = 0f;
            iFrameTimer = 0f;
            isInvulnerable = false;
            currentState = PlayerCombatState.Idle;
        }

        // Event handlers for combat events (if needed)
        private void OnPlayerDodged(DodgeDirection dir)
        {
            // Handle dodge event if needed
        }

        private void OnPlayerAttacked(bool isRanged)
        {
            // Handle attack event if needed
        }

        private void OnPlayerHealed(float normalizedHp)
        {
            // Handle heal event if needed
        }
    }
}
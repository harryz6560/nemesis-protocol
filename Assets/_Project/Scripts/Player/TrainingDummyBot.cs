using System;
using UnityEngine;
using NemesisProtocol.Player;
using NemesisProtocol.Core;

namespace NemesisProtocol.Player
{
    public class TrainingDummyBot : MonoBehaviour
    {
        [Header("Training Settings")]
        [SerializeField] private float archetypeSwitchInterval = 25f;
        [SerializeField] private PlayerController playerController;

        private float timeSinceLastSwitch = 0f;
        private int currentArchetypeIndex = 0;
        private bool isTraining = true;

        // Archetype configurations
        private struct ArchetypeConfig
        {
            public string name;
            public Vector2 moveInput;
            public bool dodgePressed;
            public bool meleePressed;
            public bool rangedPressed;
            public bool healPressed;
            public float dodgeFrequency; // How often to dodge (in seconds)
            public float nextDodgeTime;

            public ArchetypeConfig(string name, Vector2 moveInput, bool dodgePressed, bool meleePressed, bool rangedPressed, bool healPressed, float dodgeFrequency = 0f)
            {
                this.name = name;
                this.moveInput = moveInput;
                this.dodgePressed = dodgePressed;
                this.meleePressed = meleePressed;
                this.rangedPressed = rangedPressed;
                this.healPressed = healPressed;
                this.dodgeFrequency = dodgeFrequency;
                this.nextDodgeTime = 0f;
            }
        }

        private ArchetypeConfig[] archetypes;

        private void Awake()
        {
            if (playerController == null)
            {
                playerController = FindObjectOfType<PlayerController>();
                if (playerController == null)
                {
                    Debug.LogError("TrainingDummyBot: No PlayerController found in scene!");
                }
            }

            InitializeArchetypes();
        }

        private void InitializeArchetypes()
        {
            archetypes = new ArchetypeConfig[6];

            // LeftDodgeSpammer - Constant left dodging with movement
            archetypes[0] = new ArchetypeConfig("LeftDodgeSpammer", new Vector2(-0.5f, 0f), true, false, false, false, 0.3f);

            // RightDodgeSpammer - Constant right dodging with movement
            archetypes[1] = new ArchetypeConfig("RightDodgeSpammer", new Vector2(0.5f, 0f), true, false, false, false, 0.3f);

            // KitingArcher - Move forward while shooting and dodging occasionally
            archetypes[2] = new ArchetypeConfig("KitingArcher", new Vector2(0f, 1f), true, false, true, false, 0.5f);

            // GreedyMelee - Aggressive melee with little dodging
            archetypes[3] = new ArchetypeConfig("GreedyMelee", new Vector2(0f, 1f), false, true, false, false, 0f);

            // PanicHealer - Constant movement and healing when HP gets low
            archetypes[4] = new ArchetypeConfig("PanicHealer", new Vector2(0.5f, 0.5f), true, false, false, true, 0.8f);

            // Balanced - Mix of all actions with balanced dodging and combat
            archetypes[5] = new ArchetypeConfig("Balanced", new Vector2(0.3f, 0.7f), true, true, true, true, 0.4f);
        }

        private void Update()
        {
            if (!isTraining || playerController == null)
                return;

            timeSinceLastSwitch += Time.deltaTime;

            // Switch archetype every archetypeSwitchInterval seconds
            if (timeSinceLastSwitch >= archetypeSwitchInterval)
            {
                SwitchArchetype();
                timeSinceLastSwitch = 0f;
            }

            // Apply current archetype input to player controller
            ApplyArchetypeInput();
        }

        private void SwitchArchetype()
        {
            currentArchetypeIndex = (currentArchetypeIndex + 1) % archetypes.Length;
            Debug.Log($"Switched to archetype: {archetypes[currentArchetypeIndex].name}");
        }

        private void ApplyArchetypeInput()
        {
            var config = archetypes[currentArchetypeIndex];

            // Handle dodging frequency for archetypes that dodge
            if (config.dodgeFrequency > 0f)
            {
                if (Time.time >= config.nextDodgeTime)
                {
                    config.dodgePressed = true;
                    config.nextDodgeTime = Time.time + config.dodgeFrequency;
                }
                else
                {
                    config.dodgePressed = false;
                }
            }

            // Apply input to player controller
            playerController.InjectBotInput(
                config.moveInput,
                config.dodgePressed,
                config.meleePressed,
                config.rangedPressed,
                config.healPressed
            );
        }

        public void StartTraining()
        {
            isTraining = true;
            timeSinceLastSwitch = 0f;
            currentArchetypeIndex = 0;
        }

        public void StopTraining()
        {
            isTraining = false;
        }

        public void ResetTraining()
        {
            isTraining = true;
            timeSinceLastSwitch = 0f;
            currentArchetypeIndex = 0;
            foreach (var archetype in archetypes)
            {
                archetype.nextDodgeTime = 0f;
            }
        }
    }
}
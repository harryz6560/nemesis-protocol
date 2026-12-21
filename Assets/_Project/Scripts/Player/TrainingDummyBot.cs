using UnityEngine;
using NemesisProtocol.Core;

namespace NemesisProtocol.Player
{
    public enum DummyArchetype
    {
        LeftDodgeSpammer,
        RightDodgeSpammer,
        KitingArcher,
        GreedyMelee,
        PanicHealer,
        Balanced
    }

    public class TrainingDummyBot : MonoBehaviour
    {
        [Header("Training Settings")]
        [SerializeField] private float archetypeSwitchInterval = 25f;
        [SerializeField] private PlayerController playerController;
        [SerializeField] private HealthComponent playerHealth;
        [SerializeField] private Transform bossTransform;
        [SerializeField] private bool autoStart = true;

        private float timeSinceLastSwitch;
        private int currentArchetypeIndex;
        private bool isTraining;

        private float nextDodgeTime;
        private float nextMeleeTime;
        private float nextRangedTime;
        private float nextHealTime;

        public DummyArchetype CurrentArchetype => (DummyArchetype)currentArchetypeIndex;
        public bool AutoStart => autoStart;
        public bool IsTraining => isTraining;

        private static readonly int ArchetypeCount = 6;

        private void Awake()
        {
            if (playerController == null)
                playerController = FindAnyObjectByType<PlayerController>();

            if (playerController != null && playerHealth == null)
                playerHealth = playerController.GetComponent<HealthComponent>();

            if (playerController == null)
                Debug.LogError("TrainingDummyBot: No PlayerController found in scene!");

            isTraining = autoStart;
        }

        private void Update()
        {
            if (!isTraining || playerController == null)
                return;

            timeSinceLastSwitch += Time.deltaTime;
            if (timeSinceLastSwitch >= archetypeSwitchInterval)
            {
                SwitchArchetypeRandomly();
                timeSinceLastSwitch = 0f;
            }

            ApplyArchetypeInput();
        }

        private void SwitchArchetypeRandomly()
        {
            int nextIndex = Random.Range(0, ArchetypeCount - 1);
            if (nextIndex >= currentArchetypeIndex)
                nextIndex++;

            currentArchetypeIndex = nextIndex;
            ResetActionTimers();
        }

        private void ApplyArchetypeInput()
        {
            float now = Time.time;
            float distanceToBoss = bossTransform != null
                ? Vector3.Distance(playerController.transform.position, bossTransform.position)
                : 5f;
            float normalizedHp = playerHealth != null ? playerHealth.NormalizedHp : 1f;

            Vector2 move = Vector2.zero;
            bool dodge = false;
            bool melee = false;
            bool ranged = false;
            bool heal = false;

            switch (CurrentArchetype)
            {
                case DummyArchetype.LeftDodgeSpammer:
                    move = new Vector2(-1f, 0.1f);
                    if (now >= nextDodgeTime)
                    {
                        dodge = true;
                        nextDodgeTime = now + 0.65f;
                    }
                    if (distanceToBoss < 4f && now >= nextMeleeTime)
                    {
                        melee = true;
                        nextMeleeTime = now + 1.4f;
                    }
                    break;

                case DummyArchetype.RightDodgeSpammer:
                    move = new Vector2(1f, 0.1f);
                    if (now >= nextDodgeTime)
                    {
                        dodge = true;
                        nextDodgeTime = now + 0.65f;
                    }
                    if (distanceToBoss < 4f && now >= nextMeleeTime)
                    {
                        melee = true;
                        nextMeleeTime = now + 1.4f;
                    }
                    break;

                case DummyArchetype.KitingArcher:
                    move = distanceToBoss < 12f ? new Vector2(0.35f, -0.9f) : new Vector2(0.7f, 0f);
                    if (now >= nextRangedTime)
                    {
                        ranged = true;
                        nextRangedTime = now + 0.6f;
                    }
                    if (distanceToBoss < 5f && now >= nextDodgeTime)
                    {
                        dodge = true;
                        nextDodgeTime = now + 1.1f;
                    }
                    break;

                case DummyArchetype.GreedyMelee:
                    move = distanceToBoss > 3.2f ? new Vector2(0f, 1f) : new Vector2(0.2f, 0.3f);
                    if (distanceToBoss <= 4.5f && now >= nextMeleeTime)
                    {
                        melee = true;
                        nextMeleeTime = now + 0.55f;
                    }
                    break;

                case DummyArchetype.PanicHealer:
                    move = new Vector2(0.5f, -0.6f);
                    if (normalizedHp < 0.75f && now >= nextHealTime)
                    {
                        heal = true;
                        nextHealTime = now + 1.2f;
                    }
                    else if (now >= nextDodgeTime)
                    {
                        dodge = true;
                        nextDodgeTime = now + 0.9f;
                    }
                    break;

                case DummyArchetype.Balanced:
                    if (distanceToBoss > 8f)
                    {
                        move = new Vector2(0.4f, 0.7f);
                        if (now >= nextRangedTime)
                        {
                            ranged = true;
                            nextRangedTime = now + 1.1f;
                        }
                    }
                    else
                    {
                        move = new Vector2(Mathf.Sin(now * 0.8f), 0.3f);
                        if (now >= nextMeleeTime)
                        {
                            melee = true;
                            nextMeleeTime = now + 1.0f;
                        }
                    }

                    if (now >= nextDodgeTime)
                    {
                        dodge = true;
                        nextDodgeTime = now + 1.5f;
                    }

                    if (normalizedHp < 0.45f && now >= nextHealTime)
                    {
                        heal = true;
                        nextHealTime = now + 3.0f;
                    }
                    break;
            }

            playerController.InjectBotInput(move, dodge, melee, ranged, heal);
        }

        private void ResetActionTimers()
        {
            nextDodgeTime = 0f;
            nextMeleeTime = 0f;
            nextRangedTime = 0f;
            nextHealTime = 0f;
        }

        public void StartTraining()
        {
            isTraining = true;
            timeSinceLastSwitch = 0f;
            ResetActionTimers();
        }

        public void StopTraining()
        {
            isTraining = false;
            if (playerController != null)
                playerController.useExternalBotInput = false;
        }

        public void ResetTraining()
        {
            if (!autoStart)
            {
                isTraining = false;
                if (playerController != null)
                    playerController.useExternalBotInput = false;
                return;
            }

            isTraining = true;
            timeSinceLastSwitch = 0f;
            currentArchetypeIndex = Random.Range(0, ArchetypeCount);
            ResetActionTimers();
        }
    }
}

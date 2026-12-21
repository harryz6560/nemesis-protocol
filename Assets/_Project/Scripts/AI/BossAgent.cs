using System;
using Unity.MLAgents;
using Unity.MLAgents.Actuators;
using Unity.MLAgents.Sensors;
using UnityEngine;
using NemesisProtocol.Core;
using NemesisProtocol.AI;

namespace NemesisProtocol.AI
{
    public class BossAgent : Agent
    {
        [Header("References")]
        [SerializeField] private Transform playerTransform;
        [SerializeField] private Transform bossTransform;
        [SerializeField] private HealthComponent playerHealth;
        [SerializeField] private HealthComponent bossHealth;
        [SerializeField] private BossCombatController bossCombatController;
        [SerializeField] private HabitTracker habitTracker;

        [Header("Rewards")]
        [SerializeField] private float hitReward = 1.0f;
        [SerializeField] private float counterHabitHitReward = 1.5f;
        [SerializeField] private float damagedReward = -0.8f;
        [SerializeField] private float whiffReward = -0.1f;
        [SerializeField] private float stepPenalty = -0.001f;
        [SerializeField] private float killReward = 3.0f;
        [SerializeField] private float deathReward = -3.0f;

        // Observation vector components
        private const int SpatialCombatVectorLength = 16;
        private const int HabitVectorLength = 12;
        private const int TotalObservationLength = SpatialCombatVectorLength + HabitVectorLength;

        // Action components
        private const int ContinuousActionCount = 2;  // moveX, moveZ
        private const int DiscreteActionCount = 1;    // BossAction (size 6)
        private const int BossActionBranchSize = 6;

        // Cached references for performance
        private Vector3 lastPlayerPosition;
        private Vector3 lastBossPosition;
        private float lastPlayerHp;
        private float lastBossHp;
        private PlayerCombatState lastPlayerState;
        private bool isDead = false;
        private bool hasHit = false;
        private bool hasWhiffed = false;

        // Online adapter for DNA evolution
        private OnlineAdapter onlineAdapter;

        public override void Initialize()
        {
            base.Initialize();
            onlineAdapter = new OnlineAdapter();
            lastPlayerPosition = playerTransform.position;
            lastBossPosition = bossTransform.position;
            lastPlayerHp = playerHealth.CurrentHp;
            lastBossHp = bossHealth.CurrentHp;
            lastPlayerState = PlayerCombatState.Idle;
        }

        public override void CollectObservations(VectorSensor sensor)
        {
            // Spatial/combat observations (16 floats)
            Vector3 relativePosition = playerTransform.position - bossTransform.position;
            float distance = relativePosition.magnitude;

            // Normalize distance to [0, 1] range (assuming reasonable arena size)
            float normalizedDistance = Mathf.Clamp01(distance / 20f); // Assuming max arena radius of 20 units

            // Facing direction (dot product with player direction)
            Vector3 forward = bossTransform.forward;
            Vector3 playerDirection = (playerTransform.position - bossTransform.position).normalized;
            float facingDot = Vector3.Dot(forward, playerDirection);

            // Player and boss normalized HP
            float playerNormalizedHp = playerHealth.NormalizedHp;
            float bossNormalizedHp = bossHealth.NormalizedHp;

            // One-hot encoding of player combat state (6 floats)
            float[] playerStateOneHot = new float[6];
            playerStateOneHot[(int)lastPlayerState] = 1f;

            // Add spatial/combat observations to sensor
            sensor.AddObservation(relativePosition.x);         // 0
            sensor.AddObservation(relativePosition.y);         // 1
            sensor.AddObservation(relativePosition.z);         // 2
            sensor.AddObservation(distance);                   // 3
            sensor.AddObservation(normalizedDistance);         // 4
            sensor.AddObservation(facingDot);                  // 5
            sensor.AddObservation(playerNormalizedHp);         // 6
            sensor.AddObservation(bossNormalizedHp);           // 7
            sensor.AddObservation(playerStateOneHot[0]);       // 8
            sensor.AddObservation(playerStateOneHot[1]);       // 9
            sensor.AddObservation(playerStateOneHot[2]);       // 10
            sensor.AddObservation(playerStateOneHot[3]);       // 11
            sensor.AddObservation(playerStateOneHot[4]);       // 12
            sensor.AddObservation(playerStateOneHot[5]);       // 13

            // Habit vector observations (12 floats)
            HabitVector currentHabits = habitTracker.CurrentHabits;
            float[] habitArray = new float[HabitVector.FloatCount];
            currentHabits.CopyToArray(habitArray, 0);
            foreach (float habitValue in habitArray)
            {
                sensor.AddObservation(habitValue);
            }

            // Add step penalty to encourage efficient movement
            sensor.AddObservation(stepPenalty);
        }

        public override void OnActionReceived(ActionBuffers actionBuffers)
        {
            // Handle continuous actions (movement)
            float moveX = actionBuffers.ContinuousActions[0];
            float moveZ = actionBuffers.ContinuousActions[1];

            // Handle discrete action (BossAction)
            int bossActionIndex = actionBuffers.DiscreteActions[0];
            BossAction chosenAction = (BossAction)bossActionIndex;

            // Apply adaptation through OnlineAdapter
            float feintDelay = 0f;
            float[] normalizedScores = new float[BossActionBranchSize];
            BossAction adaptedAction = onlineAdapter.ApplyAdaptation(chosenAction, habitTracker.CurrentHabits, out feintDelay, out normalizedScores);

            // Record experience in the replay buffer for evolution
            onlineAdapter.RecordExperience(habitTracker.CurrentHabits, chosenAction, hasHit || hasWhiffed);

            // Execute action through BossCombatController
            if (!isDead && !bossCombatController.IsBusy)
            {
                bossCombatController.ExecuteAction(adaptedAction, feintDelay);
            }

            // Reset hit/whiff flags for next frame
            hasHit = false;
            hasWhiffed = false;

            // Raise telemetry update event for HUD display
            BossTelemetrySnapshot snapshot = new BossTelemetrySnapshot
            {
                ChosenAction = adaptedAction,
                ActionProbabilities = normalizedScores,
                PredictedPlayerPos = playerTransform.position,
                PredictionConfidence = 0.75f, // Placeholder confidence value
                CurrentHabits = habitTracker.CurrentHabits
            };
            CombatEvents.RaiseTelemetryUpdated(snapshot);

            // Apply step penalty reward
            AddReward(stepPenalty);
        }

        public override void Heuristic(in ActionBuffers actionBuffersOut)
        {
            // For manual control in editor, use continuous actions for movement
            var continuousActions = actionBuffersOut.ContinuousActions;
            continuousActions[0] = 0f;  // moveX (no input by default)
            continuousActions[1] = 0f;  // moveZ (no input by default)

            // Discrete action - use a fixed value for testing
            var discreteActions = actionBuffersOut.DiscreteActions;
            discreteActions[0] = 0;  // BossAction.IdleOrStrafe (default)
        }

        private void Update()
        {
            // Update last known positions and HPs for next frame's observations
            lastPlayerPosition = playerTransform.position;
            lastBossPosition = bossTransform.position;
            lastPlayerHp = playerHealth.CurrentHp;
            lastBossHp = bossHealth.CurrentHp;

            // Check if the boss is dead to apply death reward
            if (bossHealth.IsDead && !isDead)
            {
                isDead = true;
                AddReward(deathReward);
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (other.CompareTag("PlayerHitbox"))
            {
                // This is a hit from player to boss - apply reward
                hasHit = true;
                AddReward(hitReward);

                // If this counter-habit hit, apply higher reward
                float currentDistance = Vector3.Distance(playerTransform.position, bossTransform.position);
                if (currentDistance > 10f) // Example condition for counter-habit hit (far distance)
                {
                    AddReward(counterHabitHitReward);
                }
            }
            else if (other.CompareTag("PlayerProjectile"))
            {
                // This is a projectile hit from player to boss - apply damage reward
                hasWhiffed = true;
                AddReward(whiffReward);
            }
        }

        private void OnTriggerStay(Collider other)
        {
            if (other.CompareTag("PlayerHitbox") && !hasHit)
            {
                // Player hit landed on boss, apply reward
                hasHit = true;
                AddReward(hitReward);

                // If this counter-habit hit, apply higher reward
                float currentDistance = Vector3.Distance(playerTransform.position, bossTransform.position);
                if (currentDistance > 10f) // Example condition for counter-habit hit (far distance)
                {
                    AddReward(counterHabitHitReward);
                }
            }
        }

        private void OnTriggerExit(Collider other)
        {
            // No specific actions needed on exit
        }

        private void OnBossDamaged(float amount, bool isRanged)
        {
            // Apply damage reward to encourage offensive behavior
            AddReward(damagedReward);
        }

        private void OnPlayerDodged(DodgeDirection dir)
        {
            // This is handled through observations and actions in the agent
        }

        private void OnPlayerAttacked(bool isRanged)
        {
            // This is handled through observations and actions in the agent
        }

        private void OnPlayerHealed(float normalizedHp)
        {
            // This is handled through observations and actions in the agent
        }
    }
}
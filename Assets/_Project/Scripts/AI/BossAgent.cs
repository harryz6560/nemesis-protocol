using Unity.MLAgents;
using Unity.MLAgents.Actuators;
using Unity.MLAgents.Sensors;
using UnityEngine;
using NemesisProtocol.Core;
using NemesisProtocol.Boss;
using NemesisProtocol.Player;

namespace NemesisProtocol.AI
{
    public class BossAgent : Agent
    {
        [Header("References")]
        [SerializeField] private Transform playerTransform;
        [SerializeField] private Transform bossTransform;
        [SerializeField] private Transform arenaCenter;
        [SerializeField] private PlayerController playerController;
        [SerializeField] private HealthComponent playerHealth;
        [SerializeField] private HealthComponent bossHealth;
        [SerializeField] private BossCombatController bossCombatController;
        [SerializeField] private HabitTracker habitTracker;
        [SerializeField] private TrainingDummyBot trainingDummyBot;
        [SerializeField] private float arenaRadius = 45f;

        [Header("Episode Spawn Offsets")]
        [SerializeField] private Vector3 bossSpawnLocalOffset = new Vector3(0f, 0.1f, 14f);
        [SerializeField] private Vector3 playerSpawnLocalOffset = new Vector3(0f, 0.1f, -14f);

        [Header("Rewards")]
        [SerializeField] private float hitReward = 1.0f;
        [SerializeField] private float counterHabitHitReward = 1.5f;
        [SerializeField] private float damagedReward = -0.8f;
        [SerializeField] private float whiffReward = -0.1f;
        [SerializeField] private float stepPenalty = -0.001f;
        [SerializeField] private float killReward = 3.0f;
        [SerializeField] private float deathReward = -3.0f;

        // Exact 28-float observation layout: 16 spatial/combat + 12 HabitVector
        private const int BossActionBranchSize = 6;
        private const int PlayerStateCount = 6;

        private readonly float[] habitBuffer = new float[HabitVector.FloatCount];
        private readonly float[] rawPolicyScores = new float[BossActionBranchSize];
        private OnlineAdapter onlineAdapter;
        private HabitVector habitsAtActionStart;
        private bool episodeEnding;
        private bool subscribedToBossHealth;
        private bool isOfflinePpoTraining;
        private float nextHeuristicAttackTime;
        private float heuristicStrafeSign = 1f;
        private float nextStrafeFlipTime;

        public OnlineAdapter Adapter => onlineAdapter;

        public override void Initialize()
        {
            base.Initialize();

            if (bossTransform == null)
                bossTransform = transform;

            if (playerController == null && playerTransform != null)
                playerController = playerTransform.GetComponent<PlayerController>();

            if (playerHealth == null && playerTransform != null)
                playerHealth = playerTransform.GetComponent<HealthComponent>();

            if (bossHealth == null)
                bossHealth = GetComponent<HealthComponent>();

            if (bossCombatController == null)
                bossCombatController = GetComponent<BossCombatController>();

            isOfflinePpoTraining = Academy.Instance.IsCommunicatorOn;

            onlineAdapter = new OnlineAdapter();
            if (!isOfflinePpoTraining)
            {
                BossDNAPersistence.LoadDNA(onlineAdapter);
            }
            else if (MaxStep == 0)
            {
                // Cap training episodes so stalled fights reset cleanly
                MaxStep = 1200;
            }
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            if (bossHealth == null)
                bossHealth = GetComponent<HealthComponent>();

            if (bossHealth != null)
            {
                bossHealth.OnDamaged += HandleBossDamaged;
                subscribedToBossHealth = true;
            }
            else
            {
                CombatEvents.OnBossDamaged += HandleBossDamaged;
                subscribedToBossHealth = false;
            }

            if (bossCombatController != null)
                bossCombatController.OnActionCompleted += HandleActionCompleted;
        }

        protected override void OnDisable()
        {
            if (subscribedToBossHealth && bossHealth != null)
                bossHealth.OnDamaged -= HandleBossDamaged;
            else
                CombatEvents.OnBossDamaged -= HandleBossDamaged;

            subscribedToBossHealth = false;

            if (bossCombatController != null)
                bossCombatController.OnActionCompleted -= HandleActionCompleted;
            base.OnDisable();
        }

        private void OnApplicationQuit()
        {
            if (onlineAdapter != null && !isOfflinePpoTraining)
            {
                BossDNAPersistence.SaveDNA(onlineAdapter);
            }
        }

        public override void OnEpisodeBegin()
        {
            episodeEnding = false;

            Vector3 origin = arenaCenter != null ? arenaCenter.position : Vector3.zero;

            if (bossCombatController != null)
                bossCombatController.ResetBoss(origin + bossSpawnLocalOffset);
            else if (bossHealth != null)
                bossHealth.ResetHealth();

            if (playerController != null)
                playerController.ResetPlayer(origin + playerSpawnLocalOffset);
            else if (playerHealth != null)
                playerHealth.ResetHealth();

            if (habitTracker != null)
                habitTracker.ResetTracker();

            if (trainingDummyBot != null && trainingDummyBot.enabled && trainingDummyBot.AutoStart)
                trainingDummyBot.ResetTraining();
            else if (playerController != null)
                playerController.useExternalBotInput = false;
        }

        public override void CollectObservations(VectorSensor sensor)
        {
            if (playerTransform == null || bossTransform == null)
            {
                for (int i = 0; i < 28; i++)
                    sensor.AddObservation(0f);
                return;
            }

            float safeRadius = Mathf.Max(1f, arenaRadius);
            Vector3 relativePos = playerTransform.position - bossTransform.position;
            float distance = relativePos.magnitude;
            float normalizedDistance = Mathf.Clamp01(distance / safeRadius);

            Vector3 dirToPlayer = distance > 0.001f ? relativePos / distance : bossTransform.forward;
            float facingDot = Vector3.Dot(bossTransform.forward, dirToPlayer);
            float facingRightDot = Vector3.Dot(bossTransform.right, dirToPlayer);

            float bossNormalizedHp = bossHealth != null ? bossHealth.NormalizedHp : 1f;
            float playerNormalizedHp = playerHealth != null ? playerHealth.NormalizedHp : 1f;
            float bossBusyFlag = (bossCombatController != null && bossCombatController.IsBusy) ? 1f : 0f;

            Vector3 origin = arenaCenter != null ? arenaCenter.position : Vector3.zero;
            float bossCenterDistNorm = Mathf.Clamp01(Vector3.Distance(bossTransform.position, origin) / safeRadius);

            // Spatial & combat observations: exactly 16 floats [0..15]
            sensor.AddObservation(Mathf.Clamp(relativePos.x / safeRadius, -1f, 1f)); // 0
            sensor.AddObservation(Mathf.Clamp(relativePos.y / safeRadius, -1f, 1f)); // 1
            sensor.AddObservation(Mathf.Clamp(relativePos.z / safeRadius, -1f, 1f)); // 2
            sensor.AddObservation(normalizedDistance);                               // 3
            sensor.AddObservation(facingDot);                                        // 4
            sensor.AddObservation(facingRightDot);                                   // 5
            sensor.AddObservation(bossNormalizedHp);                                 // 6
            sensor.AddObservation(playerNormalizedHp);                               // 7
            sensor.AddObservation(bossBusyFlag);                                     // 8
            sensor.AddObservation(bossCenterDistNorm);                               // 9

            int stateIndex = playerController != null ? (int)playerController.CurrentState : 0;
            for (int i = 0; i < PlayerStateCount; i++)                               // 10..15
            {
                sensor.AddObservation(i == stateIndex ? 1f : 0f);
            }

            // Rolling habit vector observations: exactly 12 floats [16..27]
            HabitVector currentHabits = habitTracker != null ? habitTracker.CurrentHabits : default;
            currentHabits.CopyToArray(habitBuffer, 0);
            for (int i = 0; i < HabitVector.FloatCount; i++)
            {
                sensor.AddObservation(habitBuffer[i]);
            }
        }

        public override void OnActionReceived(ActionBuffers actionBuffers)
        {
            if (episodeEnding)
                return;

            // Continuous actions [0..1]: (moveX, moveZ)
            float moveX = actionBuffers.ContinuousActions[0];
            float moveZ = actionBuffers.ContinuousActions[1];

            // Discrete action [0]: BossAction (size 6)
            int actionIndex = Mathf.Clamp(actionBuffers.DiscreteActions[0], 0, BossActionBranchSize - 1);
            BossAction baseAction = (BossAction)actionIndex;

            HabitVector currentHabits = habitTracker != null ? habitTracker.CurrentHabits : default;

            float feintDelay = 0f;
            float[] normalizedScores;
            BossAction chosenAction;

            if (isOfflinePpoTraining)
            {
                // Clean on-policy PPO during offline training (no OnlineAdapter override)
                chosenAction = baseAction;
                for (int i = 0; i < BossActionBranchSize; i++)
                    rawPolicyScores[i] = i == actionIndex ? 1f : 0f;
                normalizedScores = rawPolicyScores;
            }
            else
            {
                chosenAction = onlineAdapter.ApplyAdaptation(baseAction, currentHabits, out feintDelay, out normalizedScores);
            }

            if (bossCombatController != null && !bossCombatController.IsBusy)
            {
                bossCombatController.Move(new Vector2(moveX, moveZ));
                if (chosenAction != BossAction.IdleOrStrafe && bossCombatController.CanAttack)
                {
                    habitsAtActionStart = currentHabits;
                    bossCombatController.ExecuteAction(chosenAction, feintDelay);
                }
            }

            // During parallel training, skip telemetry broadcasts from extra arenas to keep HUD clean
            if (!isOfflinePpoTraining || (arenaCenter != null && arenaCenter.position.sqrMagnitude < 1f))
            {
                Vector3 predictedPos = ComputePredictedPlayerPosition(currentHabits, out float confidence);
                BossTelemetrySnapshot snapshot = new BossTelemetrySnapshot
                {
                    ChosenAction = chosenAction,
                    ActionProbabilities = normalizedScores,
                    PredictedPlayerPos = predictedPos,
                    PredictionConfidence = confidence,
                    CurrentHabits = currentHabits
                };
                CombatEvents.RaiseTelemetryUpdated(snapshot);
            }

            AddReward(stepPenalty);
            CheckEpisodeTermination();
        }

        public override void Heuristic(in ActionBuffers actionBuffersOut)
        {
            ActionSegment<float> continuous = actionBuffersOut.ContinuousActions;
            ActionSegment<int> discrete = actionBuffersOut.DiscreteActions;

            if (playerTransform == null || bossTransform == null)
            {
                continuous[0] = 0f;
                continuous[1] = 0f;
                discrete[0] = (int)BossAction.IdleOrStrafe;
                return;
            }

            Vector3 toPlayer = playerTransform.position - bossTransform.position;
            toPlayer.y = 0f;
            float dist = toPlayer.magnitude;
            Vector3 dir = dist > 0.01f ? toPlayer / dist : bossTransform.forward;
            Vector3 right = Vector3.Cross(Vector3.up, dir);

            float now = Time.time;
            if (now >= nextStrafeFlipTime)
            {
                heuristicStrafeSign = Random.value < 0.5f ? -1f : 1f;
                nextStrafeFlipTime = now + Random.Range(2.0f, 4.0f);
            }

            // Aggressive pursuit when far, tactical strafing when mid/close
            Vector3 desiredMove = dist > 8.5f
                ? dir + right * (heuristicStrafeSign * 0.25f)
                : right * (heuristicStrafeSign * 0.85f) + dir * (dist > 5.5f ? 0.5f : -0.25f);
            desiredMove.Normalize();
            continuous[0] = desiredMove.x;
            continuous[1] = desiredMove.z;

            if (bossCombatController != null && bossCombatController.IsBusy)
            {
                discrete[0] = (int)BossAction.IdleOrStrafe;
                return;
            }

            if (now < nextHeuristicAttackTime)
            {
                discrete[0] = (int)BossAction.IdleOrStrafe;
                return;
            }

            HabitVector h = habitTracker != null ? habitTracker.CurrentHabits : default;
            PlayerCombatState pState = playerController != null ? playerController.CurrentState : PlayerCombatState.Idle;
            BossAction chosen = BossAction.IdleOrStrafe;

            // Counter ranged spam / live projectile threat with Obsidian Aegis
            if (pState == PlayerCombatState.Ranged && (dist > 8f || h.RangedUptimeRatio > 0.45f) && Random.value < 0.72f)
            {
                chosen = BossAction.ObsidianAegis;
            }
            // Close large gaps with Winged Pounce
            else if (dist > 11.5f)
            {
                chosen = (h.RangedUptimeRatio > 0.55f && Random.value < 0.35f)
                    ? BossAction.ObsidianAegis
                    : BossAction.WingedPounce;
            }
            // Punish directional dodge abuse with Tail Whip Sweep
            else if (dist <= 9.5f && (h.DodgeLeftRatio > 0.5f || h.DodgeRightRatio > 0.5f) && Random.value < 0.65f)
            {
                chosen = BossAction.TailWhipSweep;
            }
            // Punish greedy melee players with Crushing Bite (+ shockwave when mutated)
            else if (dist <= 6.8f && (h.MeleeGreedRatio > 0.5f || h.MutationAuraLevel > 0.3f) && Random.value < 0.6f)
            {
                chosen = BossAction.CrushingBite;
            }
            // Standard close-range mixup
            else if (dist <= 7.2f)
            {
                float roll = Random.value;
                if (roll < 0.45f) chosen = BossAction.ClawSwipe;
                else if (roll < 0.75f) chosen = BossAction.CrushingBite;
                else chosen = BossAction.TailWhipSweep;
            }
            else
            {
                chosen = BossAction.WingedPounce;
            }

            discrete[0] = (int)chosen;
            nextHeuristicAttackTime = now + Random.Range(0.75f, 1.35f);
        }

        private void CheckEpisodeTermination()
        {
            if (episodeEnding)
                return;

            if (bossHealth != null && bossHealth.IsDead)
            {
                episodeEnding = true;
                if (bossCombatController != null)
                    bossCombatController.SetAlive(false);
                AddReward(deathReward);
                FinishRound();
            }
            else if (playerHealth != null && playerHealth.IsDead)
            {
                episodeEnding = true;
                AddReward(killReward);
                FinishRound();
            }
        }

        private void FinishRound()
        {
            if (onlineAdapter != null && !isOfflinePpoTraining)
            {
                onlineAdapter.EvolveBetweenRounds();
                BossDNAPersistence.SaveDNA(onlineAdapter);
            }
            EndEpisode();
        }

        private void HandleActionCompleted(BossAction action, bool landedHit)
        {
            if (onlineAdapter != null && !isOfflinePpoTraining && action != BossAction.IdleOrStrafe)
            {
                onlineAdapter.RecordExperience(habitsAtActionStart, action, landedHit);
            }

            if (action == BossAction.IdleOrStrafe)
                return;

            if (landedHit)
            {
                bool isCounterHabit = IsCounterHabitAction(action, habitsAtActionStart);
                AddReward(isCounterHabit ? counterHabitHitReward : hitReward);
            }
            else
            {
                AddReward(whiffReward);
            }
        }

        private static bool IsCounterHabitAction(BossAction action, HabitVector habits)
        {
            switch (action)
            {
                case BossAction.TailWhipSweep:
                    return habits.MutationTailLevel > 0.3f || habits.DodgeLeftRatio > 0.5f || habits.DodgeRightRatio > 0.5f;
                case BossAction.ObsidianAegis:
                    return habits.MutationArmorLevel > 0.3f || habits.RangedUptimeRatio > 0.5f;
                case BossAction.CrushingBite:
                    return habits.MutationAuraLevel > 0.3f || habits.MeleeGreedRatio > 0.5f;
                default:
                    return false;
            }
        }

        private void HandleBossDamaged(float amount, bool isRanged)
        {
            AddReward(damagedReward);
            CheckEpisodeTermination();
        }

        private Vector3 ComputePredictedPlayerPosition(HabitVector habits, out float confidence)
        {
            if (playerTransform == null || bossTransform == null)
            {
                confidence = 0f;
                return Vector3.zero;
            }

            Vector3 toBoss = bossTransform.position - playerTransform.position;
            toBoss.y = 0f;
            Vector3 forward = toBoss.sqrMagnitude > 0.001f ? toBoss.normalized : playerTransform.forward;
            Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;

            float lateralBias = habits.DodgeRightRatio - habits.DodgeLeftRatio;
            float backBias = habits.DodgeBackRatio;
            Vector3 offset = (right * lateralBias - forward * backBias) * 3.5f;

            confidence = Mathf.Clamp01(Mathf.Max(
                Mathf.Max(habits.DodgeLeftRatio, habits.DodgeRightRatio),
                Mathf.Max(habits.DodgeBackRatio, habits.RangedUptimeRatio * 0.6f)));

            return playerTransform.position + offset;
        }
    }
}

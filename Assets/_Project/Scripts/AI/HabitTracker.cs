using System;
using System.Collections.Generic;
using UnityEngine;
using NemesisProtocol.Core;
using NemesisProtocol.Player;

namespace NemesisProtocol.AI
{
    public class HabitTracker : MonoBehaviour
    {
        [SerializeField] private Transform playerTransform;
        [SerializeField] private Transform bossTransform;
        [SerializeField] private PlayerController playerController;
        [SerializeField] private float arenaRadius = 45f;
        [SerializeField] private float windowSeconds = 30f;
        [SerializeField] private float sampleInterval = 0.25f;
        [SerializeField] private float attackAfterDodgeWindow = 2.0f;
        [SerializeField] private float mutationThreshold = 0.55f;
        [SerializeField] private float mutationRampRate = 0.35f;
        [SerializeField] private float mutationDecayRate = 0.15f;

        private struct TimedAttack
        {
            public float Time;
            public bool IsRanged;
            public bool FollowedDodge;
        }

        private struct TimedValue
        {
            public float Time;
            public float Value;
        }

        private readonly Queue<float> dodgeLeftTimestamps = new Queue<float>();
        private readonly Queue<float> dodgeRightTimestamps = new Queue<float>();
        private readonly Queue<float> dodgeBackTimestamps = new Queue<float>();
        private readonly Queue<float> dodgeForwardTimestamps = new Queue<float>();

        private readonly Queue<TimedAttack> attackSamples = new Queue<TimedAttack>();
        private readonly Queue<TimedValue> healSamples = new Queue<TimedValue>();
        private readonly Queue<TimedValue> distanceSamples = new Queue<TimedValue>();

        private float lastEngagementSampleTime = -1f;
        private float lastDodgeTime = -999f;

        private float mutationArmorLevel;
        private float mutationTailLevel;
        private float mutationAuraLevel;

        private float lastBroadcastArmorLevel;
        private float lastBroadcastTailLevel;
        private float lastBroadcastAuraLevel;

        public HabitVector CurrentHabits { get; private set; }

        /// <summary>Per-arena mutation event for isolated multi-arena training.</summary>
        public event Action<MutationType, float> OnMutationChanged;

        private bool subscribedToInstance;

        private void OnEnable()
        {
            if (playerController == null && playerTransform != null)
                playerController = playerTransform.GetComponent<PlayerController>();

            if (playerController != null)
            {
                playerController.OnDodged += HandlePlayerDodged;
                playerController.OnAttacked += HandlePlayerAttacked;
                playerController.OnHealed += HandlePlayerHealed;
                subscribedToInstance = true;
            }
            else
            {
                CombatEvents.OnPlayerDodged += HandlePlayerDodged;
                CombatEvents.OnPlayerAttacked += HandlePlayerAttacked;
                CombatEvents.OnPlayerHealed += HandlePlayerHealed;
                subscribedToInstance = false;
            }
        }

        private void OnDisable()
        {
            if (subscribedToInstance && playerController != null)
            {
                playerController.OnDodged -= HandlePlayerDodged;
                playerController.OnAttacked -= HandlePlayerAttacked;
                playerController.OnHealed -= HandlePlayerHealed;
            }
            else
            {
                CombatEvents.OnPlayerDodged -= HandlePlayerDodged;
                CombatEvents.OnPlayerAttacked -= HandlePlayerAttacked;
                CombatEvents.OnPlayerHealed -= HandlePlayerHealed;
            }
            subscribedToInstance = false;
        }

        private void Update()
        {
            float currentTime = Time.time;

            if (lastEngagementSampleTime < 0f || currentTime - lastEngagementSampleTime >= sampleInterval)
            {
                SampleEngagementDistance(currentTime);
                lastEngagementSampleTime = currentTime;
            }

            UpdateHabits(currentTime);
        }

        private void SampleEngagementDistance(float currentTime)
        {
            if (playerTransform == null || bossTransform == null)
                return;

            float safeRadius = Mathf.Max(1f, arenaRadius);
            float distance = Vector3.Distance(playerTransform.position, bossTransform.position);
            float normalizedDistance = Mathf.Clamp01(distance / safeRadius);
            distanceSamples.Enqueue(new TimedValue { Time = currentTime, Value = normalizedDistance });
        }

        private void HandlePlayerDodged(DodgeDirection dir)
        {
            float currentTime = Time.time;
            lastDodgeTime = currentTime;

            switch (dir)
            {
                case DodgeDirection.Left:
                    dodgeLeftTimestamps.Enqueue(currentTime);
                    break;
                case DodgeDirection.Right:
                    dodgeRightTimestamps.Enqueue(currentTime);
                    break;
                case DodgeDirection.Back:
                    dodgeBackTimestamps.Enqueue(currentTime);
                    break;
                case DodgeDirection.Forward:
                    dodgeForwardTimestamps.Enqueue(currentTime);
                    break;
            }
        }

        private void HandlePlayerAttacked(bool isRanged)
        {
            float currentTime = Time.time;
            bool followedDodge = (currentTime - lastDodgeTime) <= attackAfterDodgeWindow;
            attackSamples.Enqueue(new TimedAttack
            {
                Time = currentTime,
                IsRanged = isRanged,
                FollowedDodge = followedDodge
            });
        }

        private void HandlePlayerHealed(float normalizedHp)
        {
            healSamples.Enqueue(new TimedValue
            {
                Time = Time.time,
                Value = Mathf.Clamp01(normalizedHp)
            });
        }

        private void UpdateHabits(float currentTime)
        {
            RemoveOutdatedEntries(currentTime);

            // Dodge directional ratios across all recorded dodges in the rolling window
            int totalDodges = dodgeLeftTimestamps.Count + dodgeRightTimestamps.Count
                            + dodgeBackTimestamps.Count + dodgeForwardTimestamps.Count;
            float dodgeLeftRatio = totalDodges > 0 ? dodgeLeftTimestamps.Count / (float)totalDodges : 0f;
            float dodgeRightRatio = totalDodges > 0 ? dodgeRightTimestamps.Count / (float)totalDodges : 0f;
            float dodgeBackRatio = totalDodges > 0 ? dodgeBackTimestamps.Count / (float)totalDodges : 0f;

            // Combat style and reactive attack ratios (no allocations, no LINQ)
            int totalAttacks = attackSamples.Count;
            int rangedCount = 0;
            int meleeCount = 0;
            int postDodgeCount = 0;

            foreach (TimedAttack sample in attackSamples)
            {
                if (sample.IsRanged) rangedCount++;
                else meleeCount++;

                if (sample.FollowedDodge) postDodgeCount++;
            }

            float rangedUptimeRatio = totalAttacks > 0 ? rangedCount / (float)totalAttacks : 0f;
            float meleeGreedRatio = totalAttacks > 0 ? meleeCount / (float)totalAttacks : 0f;
            float attackAfterDodgeRate = totalAttacks > 0 ? postDodgeCount / (float)totalAttacks : 0f;

            // Average normalized engagement distance
            float avgEngagementDistance = 0f;
            if (distanceSamples.Count > 0)
            {
                foreach (TimedValue sample in distanceSamples)
                {
                    avgEngagementDistance += sample.Value;
                }
                avgEngagementDistance /= distanceSamples.Count;
            }

            // Average normalized HP at moment of heal
            float healHpThreshold = 0f;
            if (healSamples.Count > 0)
            {
                foreach (TimedValue sample in healSamples)
                {
                    healHpThreshold += sample.Value;
                }
                healHpThreshold /= healSamples.Count;
            }

            // Update mutation levels before building the snapshot so CurrentHabits is never stale
            UpdateMutationLevels(rangedUptimeRatio, dodgeLeftRatio, dodgeRightRatio, meleeGreedRatio);

            CurrentHabits = new HabitVector
            {
                DodgeLeftRatio = dodgeLeftRatio,
                DodgeRightRatio = dodgeRightRatio,
                DodgeBackRatio = dodgeBackRatio,
                RangedUptimeRatio = rangedUptimeRatio,
                MeleeGreedRatio = meleeGreedRatio,
                AvgEngagementDistanceNormalized = avgEngagementDistance,
                HealHpThreshold = healHpThreshold,
                AttackAfterDodgeRate = attackAfterDodgeRate,
                BlockOrParryRate = 0f,
                MutationArmorLevel = mutationArmorLevel,
                MutationTailLevel = mutationTailLevel,
                MutationAuraLevel = mutationAuraLevel
            };
        }

        private void RemoveOutdatedEntries(float currentTime)
        {
            while (dodgeLeftTimestamps.Count > 0 && currentTime - dodgeLeftTimestamps.Peek() > windowSeconds)
                dodgeLeftTimestamps.Dequeue();
            while (dodgeRightTimestamps.Count > 0 && currentTime - dodgeRightTimestamps.Peek() > windowSeconds)
                dodgeRightTimestamps.Dequeue();
            while (dodgeBackTimestamps.Count > 0 && currentTime - dodgeBackTimestamps.Peek() > windowSeconds)
                dodgeBackTimestamps.Dequeue();
            while (dodgeForwardTimestamps.Count > 0 && currentTime - dodgeForwardTimestamps.Peek() > windowSeconds)
                dodgeForwardTimestamps.Dequeue();

            while (attackSamples.Count > 0 && currentTime - attackSamples.Peek().Time > windowSeconds)
                attackSamples.Dequeue();

            while (healSamples.Count > 0 && currentTime - healSamples.Peek().Time > windowSeconds)
                healSamples.Dequeue();

            while (distanceSamples.Count > 0 && currentTime - distanceSamples.Peek().Time > windowSeconds)
                distanceSamples.Dequeue();
        }

        private void UpdateMutationLevels(float rangedUptimeRatio, float dodgeLeftRatio, float dodgeRightRatio, float meleeGreedRatio)
        {
            float dt = Time.deltaTime;

            // ObsidianArmor counters ranged spam
            float armorTarget = rangedUptimeRatio > mutationThreshold ? 1f : 0f;
            float armorRate = armorTarget > mutationArmorLevel ? mutationRampRate : mutationDecayRate;
            mutationArmorLevel = Mathf.MoveTowards(mutationArmorLevel, armorTarget, dt * armorRate);

            // HunterTailIK counters directional left/right dodge abuse
            float tailTarget = (dodgeLeftRatio > mutationThreshold || dodgeRightRatio > mutationThreshold) ? 1f : 0f;
            float tailRate = tailTarget > mutationTailLevel ? mutationRampRate : mutationDecayRate;
            mutationTailLevel = Mathf.MoveTowards(mutationTailLevel, tailTarget, dt * tailRate);

            // KineticFissureAura counters melee greed
            float auraTarget = meleeGreedRatio > mutationThreshold ? 1f : 0f;
            float auraRate = auraTarget > mutationAuraLevel ? mutationRampRate : mutationDecayRate;
            mutationAuraLevel = Mathf.MoveTowards(mutationAuraLevel, auraTarget, dt * auraRate);

            if (Mathf.Abs(mutationArmorLevel - lastBroadcastArmorLevel) >= 0.02f)
            {
                lastBroadcastArmorLevel = mutationArmorLevel;
                OnMutationChanged?.Invoke(MutationType.ObsidianArmor, mutationArmorLevel);
                CombatEvents.RaiseMutationLevelChanged(MutationType.ObsidianArmor, mutationArmorLevel);
            }

            if (Mathf.Abs(mutationTailLevel - lastBroadcastTailLevel) >= 0.02f)
            {
                lastBroadcastTailLevel = mutationTailLevel;
                OnMutationChanged?.Invoke(MutationType.HunterTailIK, mutationTailLevel);
                CombatEvents.RaiseMutationLevelChanged(MutationType.HunterTailIK, mutationTailLevel);
            }

            if (Mathf.Abs(mutationAuraLevel - lastBroadcastAuraLevel) >= 0.02f)
            {
                lastBroadcastAuraLevel = mutationAuraLevel;
                OnMutationChanged?.Invoke(MutationType.KineticFissureAura, mutationAuraLevel);
                CombatEvents.RaiseMutationLevelChanged(MutationType.KineticFissureAura, mutationAuraLevel);
            }
        }

        public string GetTopHabitSummary()
        {
            HabitVector h = CurrentHabits;
            string topLabel = "Balanced";
            float topValue = 0f;

            if (h.DodgeLeftRatio > topValue) { topValue = h.DodgeLeftRatio; topLabel = "Dodge-Left Bias"; }
            if (h.DodgeRightRatio > topValue) { topValue = h.DodgeRightRatio; topLabel = "Dodge-Right Bias"; }
            if (h.DodgeBackRatio > topValue) { topValue = h.DodgeBackRatio; topLabel = "Back-Dodge Bias"; }
            if (h.RangedUptimeRatio > topValue) { topValue = h.RangedUptimeRatio; topLabel = "Ranged Spam"; }
            if (h.MeleeGreedRatio > topValue) { topValue = h.MeleeGreedRatio; topLabel = "Melee Greed"; }
            if (h.AttackAfterDodgeRate > topValue) { topValue = h.AttackAfterDodgeRate; topLabel = "Dodge-Counter"; }

            if (topValue < 0.25f)
            {
                return "Top Habit: Gathering Data...";
            }

            return $"Top Habit: {topLabel} ({topValue * 100f:F0}%)";
        }

        public void ResetTracker()
        {
            dodgeLeftTimestamps.Clear();
            dodgeRightTimestamps.Clear();
            dodgeBackTimestamps.Clear();
            dodgeForwardTimestamps.Clear();
            attackSamples.Clear();
            healSamples.Clear();
            distanceSamples.Clear();

            lastEngagementSampleTime = -1f;
            lastDodgeTime = -999f;

            mutationArmorLevel = 0f;
            mutationTailLevel = 0f;
            mutationAuraLevel = 0f;

            lastBroadcastArmorLevel = 0f;
            lastBroadcastTailLevel = 0f;
            lastBroadcastAuraLevel = 0f;

            CurrentHabits = new HabitVector();

            OnMutationChanged?.Invoke(MutationType.ObsidianArmor, 0f);
            OnMutationChanged?.Invoke(MutationType.HunterTailIK, 0f);
            OnMutationChanged?.Invoke(MutationType.KineticFissureAura, 0f);

            CombatEvents.RaiseMutationLevelChanged(MutationType.ObsidianArmor, 0f);
            CombatEvents.RaiseMutationLevelChanged(MutationType.HunterTailIK, 0f);
            CombatEvents.RaiseMutationLevelChanged(MutationType.KineticFissureAura, 0f);
        }
    }
}

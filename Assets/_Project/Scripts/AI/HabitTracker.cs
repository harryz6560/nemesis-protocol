using System;
using System.Collections.Generic;
using UnityEngine;
using NemesisProtocol.Core;

namespace NemesisProtocol.AI
{
    public class HabitTracker : MonoBehaviour
    {
        [SerializeField] private Transform playerTransform;
        [SerializeField] private Transform bossTransform;
        [SerializeField] private float arenaRadius = 20f;
        [SerializeField] private float windowSeconds = 30f;

        private Queue<float> dodgeLeftTimestamps = new Queue<float>();
        private Queue<float> dodgeRightTimestamps = new Queue<float>();
        private Queue<float> dodgeBackTimestamps = new Queue<float>();

        private Queue<bool> isRangedAttackTimestamps = new Queue<bool>();
        private Queue<float> healTimestamps = new Queue<float>();
        private Queue<float> engagementDistanceTimestamps = new Queue<float>();
        private Queue<(float time, bool isRanged)> attackAfterDodgeTimestamps = new Queue<(float time, bool isRanged)>();

        private float lastEngagementSampleTime = 0f;

        public HabitVector CurrentHabits { get; private set; } = new HabitVector();

        private float mutationArmorLevel = 0f;
        private float mutationTailLevel = 0f;
        private float mutationAuraLevel = 0f;

        private float lastMutationArmorLevel = 0f;
        private float lastMutationTailLevel = 0f;
        private float lastMutationAuraLevel = 0f;

        private void OnEnable()
        {
            CombatEvents.OnPlayerDodged += HandlePlayerDodged;
            CombatEvents.OnPlayerAttacked += HandlePlayerAttacked;
            CombatEvents.OnPlayerHealed += HandlePlayerHealed;
        }

        private void OnDisable()
        {
            CombatEvents.OnPlayerDodged -= HandlePlayerDodged;
            CombatEvents.OnPlayerAttacked -= HandlePlayerAttacked;
            CombatEvents.OnPlayerHealed -= HandlePlayerHealed;
        }

        private void Update()
        {
            float currentTime = Time.time;

            // Sample engagement distance every 0.25 seconds
            if (currentTime - lastEngagementSampleTime >= 0.25f)
            {
                SampleEngagementDistance(currentTime);
                lastEngagementSampleTime = currentTime;
            }

            // Update habits based on current data
            UpdateHabits(currentTime);
        }

        private void SampleEngagementDistance(float currentTime)
        {
            if (playerTransform != null && bossTransform != null)
            {
                float distance = Vector3.Distance(playerTransform.position, bossTransform.position);
                float normalizedDistance = Mathf.Clamp01(distance / arenaRadius);
                engagementDistanceTimestamps.Enqueue(normalizedDistance);
            }
        }

        private void HandlePlayerDodged(DodgeDirection dir)
        {
            float currentTime = Time.time;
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
            }
        }

        private void HandlePlayerAttacked(bool isRanged)
        {
            float currentTime = Time.time;
            isRangedAttackTimestamps.Enqueue(isRanged);
            attackAfterDodgeTimestamps.Enqueue((currentTime, isRanged));
        }

        private void HandlePlayerHealed(float normalizedHp)
        {
            float currentTime = Time.time;
            healTimestamps.Enqueue(currentTime);
        }

        private void UpdateHabits(float currentTime)
        {
            // Remove outdated entries
            RemoveOutdatedEntries(currentTime);

            // Calculate dodge ratios (left, right, back)
            float totalDodges = dodgeLeftTimestamps.Count + dodgeRightTimestamps.Count + dodgeBackTimestamps.Count;
            float dodgeLeftRatio = totalDodges > 0 ? dodgeLeftTimestamps.Count / totalDodges : 0f;
            float dodgeRightRatio = totalDodges > 0 ? dodgeRightTimestamps.Count / totalDodges : 0f;
            float dodgeBackRatio = totalDodges > 0 ? dodgeBackTimestamps.Count / totalDodges : 0f;

            // Calculate ranged uptime ratio
            int rangedAttacks = 0;
            foreach (bool isRanged in isRangedAttackTimestamps)
            {
                if (isRanged) rangedAttacks++;
            }
            float rangedUptimeRatio = isRangedAttackTimestamps.Count > 0 ? rangedAttacks / (float)isRangedAttackTimestamps.Count : 0f;

            // Calculate melee greed ratio (assuming a simple approach)
            int meleeAttacks = 0;
            foreach (bool isRanged in isRangedAttackTimestamps)
            {
                if (!isRanged) meleeAttacks++;
            }
            float meleeGreedRatio = isRangedAttackTimestamps.Count > 0 ? meleeAttacks / (float)isRangedAttackTimestamps.Count : 0f;

            // Calculate average engagement distance
            float avgEngagementDistance = 0f;
            if (engagementDistanceTimestamps.Count > 0)
            {
                foreach (float distance in engagementDistanceTimestamps)
                {
                    avgEngagementDistance += distance;
                }
                avgEngagementDistance /= engagementDistanceTimestamps.Count;
            }

            // Calculate heal threshold (average time between heals)
            float healHpThreshold = 0f;
            if (healTimestamps.Count > 1)
            {
                float totalTime = 0f;
                float lastHealTime = healTimestamps.Peek();
                foreach (float healTime in healTimestamps)
                {
                    totalTime += healTime - lastHealTime;
                    lastHealTime = healTime;
                }
                healHpThreshold = totalTime / (healTimestamps.Count - 1);
            }

            // Calculate attack after dodge rate
            float attackAfterDodgeRate = 0f;
            if (attackAfterDodgeTimestamps.Count > 0)
            {
                int successfulAttacks = 0;
                foreach (var (attackTime, isRanged) in attackAfterDodgeTimestamps)
                {
                    if (currentTime - attackTime < 2.0f) // Within 2 seconds
                    {
                        successfulAttacks++;
                    }
                }
                attackAfterDodgeRate = attackAfterDodgeTimestamps.Count > 0 ? successfulAttacks / (float)attackAfterDodgeTimestamps.Count : 0f;
            }

            // Calculate block or parry rate (simplified)
            float blockOrParryRate = 0f; // Simplified for now - can be expanded based on more detailed tracking

            // Update habit vector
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
                BlockOrParryRate = blockOrParryRate,
                MutationArmorLevel = mutationArmorLevel,
                MutationTailLevel = mutationTailLevel,
                MutationAuraLevel = mutationAuraLevel
            };

            // Update mutation levels based on habit thresholds
            UpdateMutationLevels(rangedUptimeRatio, meleeGreedRatio, avgEngagementDistance);
        }

        private void RemoveOutdatedEntries(float currentTime)
        {
            // Remove outdated dodge entries
            while (dodgeLeftTimestamps.Count > 0 && currentTime - dodgeLeftTimestamps.Peek() > windowSeconds)
                dodgeLeftTimestamps.Dequeue();
            while (dodgeRightTimestamps.Count > 0 && currentTime - dodgeRightTimestamps.Peek() > windowSeconds)
                dodgeRightTimestamps.Dequeue();
            while (dodgeBackTimestamps.Count > 0 && currentTime - dodgeBackTimestamps.Peek() > windowSeconds)
                dodgeBackTimestamps.Dequeue();

            // Remove outdated attack entries
            while (isRangedAttackTimestamps.Count > 0 && currentTime - isRangedAttackTimestamps.Peek() > windowSeconds)
                isRangedAttackTimestamps.Dequeue();

            // Remove outdated heal entries
            while (healTimestamps.Count > 0 && currentTime - healTimestamps.Peek() > windowSeconds)
                healTimestamps.Dequeue();

            // Remove outdated engagement distance entries
            while (engagementDistanceTimestamps.Count > 0 && currentTime - engagementDistanceTimestamps.Peek() > windowSeconds)
                engagementDistanceTimestamps.Dequeue();

            // Remove outdated attack after dodge entries
            while (attackAfterDodgeTimestamps.Count > 0 && currentTime - attackAfterDodgeTimestamps.Peek().time > windowSeconds)
                attackAfterDodgeTimestamps.Dequeue();
        }

        private void UpdateMutationLevels(float rangedUptimeRatio, float meleeGreedRatio, float avgEngagementDistance)
        {
            // Armor mutation: ramps when RangedUptimeRatio exceeds 0.55f
            if (rangedUptimeRatio > 0.55f)
            {
                mutationArmorLevel = Mathf.MoveTowards(mutationArmorLevel, 1f, Time.deltaTime * 0.5f);
            }
            else
            {
                mutationArmorLevel = Mathf.MoveTowards(mutationArmorLevel, 0f, Time.deltaTime * 0.5f);
            }

            // Tail mutation: ramps when MeleeGreedRatio exceeds 0.55f
            if (meleeGreedRatio > 0.55f)
            {
                mutationTailLevel = Mathf.MoveTowards(mutationTailLevel, 1f, Time.deltaTime * 0.5f);
            }
            else
            {
                mutationTailLevel = Mathf.MoveTowards(mutationTailLevel, 0f, Time.deltaTime * 0.5f);
            }

            // Aura mutation: ramps when AvgEngagementDistanceNormalized exceeds 0.55f
            if (avgEngagementDistance > 0.55f)
            {
                mutationAuraLevel = Mathf.MoveTowards(mutationAuraLevel, 1f, Time.deltaTime * 0.5f);
            }
            else
            {
                mutationAuraLevel = Mathf.MoveTowards(mutationAuraLevel, 0f, Time.deltaTime * 0.5f);
            }

            // Raise events if mutation levels changed significantly (more than 0.02f)
            if (Mathf.Abs(mutationArmorLevel - lastMutationArmorLevel) > 0.02f)
            {
                CombatEvents.RaiseMutationLevelChanged(MutationType.ObsidianArmor, mutationArmorLevel);
                lastMutationArmorLevel = mutationArmorLevel;
            }

            if (Mathf.Abs(mutationTailLevel - lastMutationTailLevel) > 0.02f)
            {
                CombatEvents.RaiseMutationLevelChanged(MutationType.HunterTailIK, mutationTailLevel);
                lastMutationTailLevel = mutationTailLevel;
            }

            if (Mathf.Abs(mutationAuraLevel - lastMutationAuraLevel) > 0.02f)
            {
                CombatEvents.RaiseMutationLevelChanged(MutationType.KineticFissureAura, mutationAuraLevel);
                lastMutationAuraLevel = mutationAuraLevel;
            }
        }

        public void ResetTracker()
        {
            dodgeLeftTimestamps.Clear();
            dodgeRightTimestamps.Clear();
            dodgeBackTimestamps.Clear();
            isRangedAttackTimestamps.Clear();
            healTimestamps.Clear();
            engagementDistanceTimestamps.Clear();
            attackAfterDodgeTimestamps.Clear();

            mutationArmorLevel = 0f;
            mutationTailLevel = 0f;
            mutationAuraLevel = 0f;

            lastMutationArmorLevel = 0f;
            lastMutationTailLevel = 0f;
            lastMutationAuraLevel = 0f;

            lastEngagementSampleTime = 0f;
        }
    }
}
using System;
using UnityEngine;

namespace NemesisProtocol.Core
{
    /// <summary>
    /// High-level combat states for the Ashen Hunter (Player).
    /// Maps 1-to-1 to the 6-float one-hot encoding in BossAgent observations.
    /// </summary>
    public enum PlayerCombatState
    {
        Idle = 0,
        Moving = 1,
        Dodging = 2,
        Melee = 3,
        Ranged = 4,
        Healing = 5
    }

    public enum DodgeDirection
    {
        Left,
        Right,
        Back,
        Forward
    }

    /// <summary>
    /// Discrete action branch (Branch 0) for Vexarion's ML-Agents policy.
    /// </summary>
    public enum BossAction
    {
        IdleOrStrafe = 0,
        ClawSwipe = 1,          // Fast melee sweep
        CrushingBite = 2,       // Heavy overhead / lunge
        WingedPounce = 3,       // Gap closer
        TailWhipSweep = 4,      // Anti-dodge IK sweep (Mutated)
        ObsidianAegis = 5       // Projectile reflect / armor burst (Mutated)
    }

    public enum MutationType
    {
        ObsidianArmor,          // Counters ranged spam
        HunterTailIK,           // Counters directional dodge abuse
        KineticFissureAura      // Counters melee greed
    }

    /// <summary>
    /// Exact 12-float rolling habit vector fed into BossAgent (Observations 16..27)
    /// and displayed on the Neural Telemetry HUD.
    /// </summary>
    [Serializable]
    public struct HabitVector
    {
        // Dodge directional biases [0..1]
        public float DodgeLeftRatio;
        public float DodgeRightRatio;
        public float DodgeBackRatio;

        // Combat style ratios [0..1]
        public float RangedUptimeRatio;
        public float MeleeGreedRatio;

        // Positioning & sustain [0..1]
        public float AvgEngagementDistanceNormalized;
        public float HealHpThreshold;

        // Reactive habits [0..1]
        public float AttackAfterDodgeRate;
        public float BlockOrParryRate;

        // Current active mutation progress [0..1]
        public float MutationArmorLevel;
        public float MutationTailLevel;
        public float MutationAuraLevel;

        public const int FloatCount = 12;

        public void CopyToArray(float[] buffer, int startIndex)
        {
            buffer[startIndex + 0] = DodgeLeftRatio;
            buffer[startIndex + 1] = DodgeRightRatio;
            buffer[startIndex + 2] = DodgeBackRatio;
            buffer[startIndex + 3] = RangedUptimeRatio;
            buffer[startIndex + 4] = MeleeGreedRatio;
            buffer[startIndex + 5] = AvgEngagementDistanceNormalized;
            buffer[startIndex + 6] = HealHpThreshold;
            buffer[startIndex + 7] = AttackAfterDodgeRate;
            buffer[startIndex + 8] = BlockOrParryRate;
            buffer[startIndex + 9] = MutationArmorLevel;
            buffer[startIndex + 10] = MutationTailLevel;
            buffer[startIndex + 11] = MutationAuraLevel;
        }
    }

    /// <summary>
    /// Live telemetry snapshot exposed by BossAgent for the [TAB] HUD and floor heatmap.
    /// </summary>
    [Serializable]
    public struct BossTelemetrySnapshot
    {
        public BossAction ChosenAction;
        public float[] ActionProbabilities; // Length 6 (matches BossAction enum)
        public Vector3 PredictedPlayerPos;
        public float PredictionConfidence;  // [0..1]
        public HabitVector CurrentHabits;
    }

    public interface IDamageable
    {
        float CurrentHp { get; }
        float MaxHp { get; }
        float NormalizedHp { get; }
        bool IsDead { get; }
        void TakeDamage(float amount, Vector3 hitPoint, bool isRanged);
    }

    /// <summary>
    /// Decoupled static event bus so Player, HabitTracker, BossAgent, MutationController,
    /// and TelemetryHUD never need hard inspector references to each other.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class CombatEvents
    {
        public static event Action<DodgeDirection> OnPlayerDodged;
        public static event Action<bool> OnPlayerAttacked; // true = ranged, false = melee
        public static event Action<float> OnPlayerHealed;  // normalized HP at moment of heal
        public static event Action<float, bool> OnBossDamaged; // amount, isRanged
        public static event Action<float> OnPlayerDamaged;     // amount
        public static event Action<MutationType, float> OnMutationLevelChanged;
        public static event Action<BossTelemetrySnapshot> OnTelemetryUpdated;

        public static void RaisePlayerDodged(DodgeDirection dir) => OnPlayerDodged?.Invoke(dir);
        public static void RaisePlayerAttacked(bool isRanged) => OnPlayerAttacked?.Invoke(isRanged);
        public static void RaisePlayerHealed(float normalizedHp) => OnPlayerHealed?.Invoke(normalizedHp);
        public static void RaiseBossDamaged(float amount, bool isRanged) => OnBossDamaged?.Invoke(amount, isRanged);
        public static void RaisePlayerDamaged(float amount) => OnPlayerDamaged?.Invoke(amount);
        public static void RaiseMutationLevelChanged(MutationType type, float level) => OnMutationLevelChanged?.Invoke(type, level);
        public static void RaiseTelemetryUpdated(BossTelemetrySnapshot snapshot) => OnTelemetryUpdated?.Invoke(snapshot);
    }
}
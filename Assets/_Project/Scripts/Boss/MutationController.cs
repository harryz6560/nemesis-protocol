using System.Collections;
using UnityEngine;
using NemesisProtocol.Core;

namespace NemesisProtocol.Boss
{
    public class MutationController : MonoBehaviour
    {
        [Header("Mutation References")]
        [SerializeField] private MeshRenderer bossMesh;
        [SerializeField] private HealthComponent bossHealth;
        [SerializeField] private Transform hunterTailRoot;
        [SerializeField] private Transform tailIK;
        [SerializeField] private MaterialPropertyBlock materialPropertyBlock;

        [Header("Animation Smoothness")]
        [SerializeField] private float animationSmoothTime = 0.3f;

        private float currentArmorLevel = 0f;
        private float currentTailLevel = 0f;
        private float currentAuraLevel = 0f;

        private float targetArmorLevel = 0f;
        private float targetTailLevel = 0f;
        private float targetAuraLevel = 0f;

        private float armorVelocity = 0f;
        private float tailVelocity = 0f;
        private float auraVelocity = 0f;

        private void Awake()
        {
            if (bossHealth == null)
                bossHealth = GetComponent<HealthComponent>();
        }

        private void Start()
        {
            // Subscribe to mutation events
            CombatEvents.OnMutationLevelChanged += OnMutationLevelChanged;
        }

        private void OnDestroy()
        {
            // Unsubscribe from events
            CombatEvents.OnMutationLevelChanged -= OnMutationLevelChanged;
        }

        private void Update()
        {
            // Smoothly interpolate the values
            currentArmorLevel = Mathf.SmoothDamp(currentArmorLevel, targetArmorLevel, ref armorVelocity, animationSmoothTime);
            currentTailLevel = Mathf.SmoothDamp(currentTailLevel, targetTailLevel, ref tailVelocity, animationSmoothTime);
            currentAuraLevel = Mathf.SmoothDamp(currentAuraLevel, targetAuraLevel, ref auraVelocity, animationSmoothTime);

            // Drive the boss mesh blend shapes
            if (bossMesh != null)
            {
                bossMesh.SetBlendShapeWeight(0, currentArmorLevel * 100f); // Armor
                bossMesh.SetBlendShapeWeight(1, currentAuraLevel * 100f);  // Aura
            }

            // Drive the boss health ranged damage multiplier
            if (bossHealth != null)
            {
                bossHealth.SetRangedDamageMultiplier(Mathf.Lerp(1f, 0.4f, currentArmorLevel));
            }

            // Drive the hunter tail root scale
            if (hunterTailRoot != null)
            {
                hunterTailRoot.localScale = new Vector3(1f, 1f, Mathf.Lerp(1f, 2f, currentTailLevel));
            }

            // Drive the tail IK weight
            if (tailIK != null)
            {
                tailIK.GetComponent<UnityEngine.AI.NavMeshAgent>().weight = currentTailLevel;
            }

            // Drive material properties
            if (materialPropertyBlock != null)
            {
                materialPropertyBlock.SetFloat("_ArmorProgress", currentArmorLevel);
                materialPropertyBlock.SetFloat("_AuraProgress", currentAuraLevel);
                // Note: _FissureColor would be handled by the material itself or other systems
            }
        }

        private void OnMutationLevelChanged(MutationType type, float level)
        {
            switch (type)
            {
                case MutationType.ObsidianArmor:
                    targetArmorLevel = level;
                    break;
                case MutationType.HunterTailIK:
                    targetTailLevel = level;
                    break;
                case MutationType.KineticFissureAura:
                    targetAuraLevel = level;
                    break;
            }
        }
    }
}
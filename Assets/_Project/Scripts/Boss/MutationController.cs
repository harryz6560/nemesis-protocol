using UnityEngine;
using UnityEngine.Animations.Rigging;
using NemesisProtocol.Core;
using NemesisProtocol.AI;

namespace NemesisProtocol.Boss
{
    public class MutationController : MonoBehaviour
    {
        [Header("Mutation References")]
        [SerializeField] private SkinnedMeshRenderer bossMesh;
        [SerializeField] private Renderer fallbackRenderer;
        [SerializeField] private HealthComponent bossHealth;
        [SerializeField] private HabitTracker habitTracker;
        [SerializeField] private Transform hunterTailRoot;
        [SerializeField] private TwoBoneIKConstraint tailIK;

        [Header("Animation Smoothness")]
        [SerializeField] private float animationSmoothTime = 0.3f;

        [Header("Emissive Telegraph Colors (HDR)")]
        [SerializeField] private Color baselineColor = new Color(0f, 0.941f, 1f, 1f) * 2.5f;   // #00F0FF Electric Cyan
        [SerializeField] private Color armorColor = new Color(1f, 0.42f, 0.169f, 1f) * 3.0f;   // #FF6B2B Molten Amber
        [SerializeField] private Color tailColor = new Color(1f, 0.231f, 0.188f, 1f) * 3.0f;   // #FF3B30 Crimson Red
        [SerializeField] private Color auraColor = new Color(0.69f, 0.149f, 1f, 1f) * 3.0f;    // #B026FF Ultraviolet

        private static readonly int ArmorProgressId = Shader.PropertyToID("_ArmorProgress");
        private static readonly int AuraProgressId = Shader.PropertyToID("_AuraProgress");
        private static readonly int FissureColorId = Shader.PropertyToID("_FissureColor");
        private static readonly Vector3 DormantTailScale = new Vector3(0.001f, 0.001f, 0.001f);

        private float currentArmorLevel;
        private float currentTailLevel;
        private float currentAuraLevel;

        private float targetArmorLevel;
        private float targetTailLevel;
        private float targetAuraLevel;

        private float armorVelocity;
        private float tailVelocity;
        private float auraVelocity;

        private MaterialPropertyBlock materialPropertyBlock;

        private void Awake()
        {
            if (bossHealth == null)
                bossHealth = GetComponent<HealthComponent>();

            materialPropertyBlock = new MaterialPropertyBlock();

            if (hunterTailRoot != null)
                hunterTailRoot.localScale = DormantTailScale;

            if (tailIK != null)
                tailIK.weight = 0f;
        }

        private bool subscribedToHabitTracker;

        private void OnEnable()
        {
            if (habitTracker == null)
                habitTracker = GetComponent<HabitTracker>();

            if (habitTracker != null)
            {
                habitTracker.OnMutationChanged += OnMutationLevelChanged;
                subscribedToHabitTracker = true;
            }
            else
            {
                CombatEvents.OnMutationLevelChanged += OnMutationLevelChanged;
                subscribedToHabitTracker = false;
            }
        }

        private void OnDisable()
        {
            if (subscribedToHabitTracker && habitTracker != null)
                habitTracker.OnMutationChanged -= OnMutationLevelChanged;
            else
                CombatEvents.OnMutationLevelChanged -= OnMutationLevelChanged;
            subscribedToHabitTracker = false;
        }

        private void Update()
        {
            currentArmorLevel = Mathf.SmoothDamp(currentArmorLevel, targetArmorLevel, ref armorVelocity, animationSmoothTime);
            currentTailLevel = Mathf.SmoothDamp(currentTailLevel, targetTailLevel, ref tailVelocity, animationSmoothTime);
            currentAuraLevel = Mathf.SmoothDamp(currentAuraLevel, targetAuraLevel, ref auraVelocity, animationSmoothTime);

            Color fissureColor = ComputeFissureColor();
            Renderer activeRenderer = bossMesh != null ? bossMesh : fallbackRenderer;
            if (activeRenderer != null)
            {
                activeRenderer.GetPropertyBlock(materialPropertyBlock);
                materialPropertyBlock.SetFloat(ArmorProgressId, currentArmorLevel);
                materialPropertyBlock.SetFloat(AuraProgressId, currentAuraLevel);
                materialPropertyBlock.SetColor(FissureColorId, fissureColor);
                activeRenderer.SetPropertyBlock(materialPropertyBlock);
            }

            if (bossMesh != null && bossMesh.sharedMesh != null)
            {
                if (bossMesh.sharedMesh.blendShapeCount > 0)
                    bossMesh.SetBlendShapeWeight(0, currentArmorLevel * 100f); // Mut_ObsidianSpikes

                if (bossMesh.sharedMesh.blendShapeCount > 1)
                    bossMesh.SetBlendShapeWeight(1, currentAuraLevel * 100f); // Mut_ChestFissureVent
            }

            if (bossHealth != null)
            {
                bossHealth.SetRangedDamageMultiplier(Mathf.Lerp(1f, 0.4f, currentArmorLevel));
            }

            if (hunterTailRoot != null)
            {
                hunterTailRoot.localScale = Vector3.Lerp(DormantTailScale, Vector3.one, currentTailLevel);
            }

            if (tailIK != null)
            {
                tailIK.weight = currentTailLevel;
            }
        }

        private Color ComputeFissureColor()
        {
            Color color = baselineColor;
            float maxLevel = 0f;

            if (currentArmorLevel > maxLevel)
            {
                maxLevel = currentArmorLevel;
                color = Color.Lerp(baselineColor, armorColor, currentArmorLevel);
            }
            if (currentTailLevel > maxLevel)
            {
                maxLevel = currentTailLevel;
                color = Color.Lerp(baselineColor, tailColor, currentTailLevel);
            }
            if (currentAuraLevel > maxLevel)
            {
                color = Color.Lerp(baselineColor, auraColor, currentAuraLevel);
            }

            return color;
        }

        private void OnMutationLevelChanged(MutationType type, float level)
        {
            float clamped = Mathf.Clamp01(level);
            switch (type)
            {
                case MutationType.ObsidianArmor:
                    targetArmorLevel = clamped;
                    break;
                case MutationType.HunterTailIK:
                    targetTailLevel = clamped;
                    break;
                case MutationType.KineticFissureAura:
                    targetAuraLevel = clamped;
                    break;
            }
        }
    }
}

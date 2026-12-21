using UnityEngine;
using NemesisProtocol.Core;

namespace NemesisProtocol.Boss
{
    /// <summary>
    /// Procedural animator for Vexarion's articulated rig.
    /// Drives breathing, wing flaps, jaw snapping, head tracking, dorsal spike growth,
    /// chest fissure venting, barbed tail whipping, Aegis wing shielding, attack telegraphs,
    /// and damage hit-flashes without requiring external animation clips.
    /// </summary>
    public class DragonProceduralAnimator : MonoBehaviour
    {
        [Header("Articulated Rig References")]
        [SerializeField] private Transform bodyPivot;
        [SerializeField] private Transform neckPivot;
        [SerializeField] private Transform jawPivot;
        [SerializeField] private Transform leftWingPivot;
        [SerializeField] private Transform rightWingPivot;
        [SerializeField] private Transform tailPivot;
        [SerializeField] private Transform chestCore;
        [SerializeField] private Transform[] dorsalSpikes;
        [SerializeField] private Transform playerTransform;
        [SerializeField] private Renderer[] obsidianRenderers;

        [Header("Shield VFX")]
        [SerializeField] private GameObject aegisShieldVisual;

        private static readonly int TelegraphFlashId = Shader.PropertyToID("_TelegraphFlash");
        private static readonly int HitFlashId = Shader.PropertyToID("_HitFlash");
        private static readonly int ArmorProgressId = Shader.PropertyToID("_ArmorProgress");
        private static readonly int AuraProgressId = Shader.PropertyToID("_AuraProgress");
        private static readonly int FissureColorId = Shader.PropertyToID("_FissureColor");

        private MaterialPropertyBlock mpb;
        private BossAction activeAction = BossAction.IdleOrStrafe;
        private float actionElapsed;
        private float actionDuration = 0.6f;
        private bool isPerformingAction;

        private float hitFlash;
        private float telegraphFlash;
        private float armorLevel;
        private float tailLevel;
        private float auraLevel;

        private Vector3 baseBodyPos;
        private Vector3 baseChestScale = Vector3.one;
        private Quaternion baseLeftWingRot;
        private Quaternion baseRightWingRot;
        private Quaternion baseTailRot;
        private Quaternion baseNeckRot;
        private Quaternion baseJawRot;

        private void Awake()
        {
            mpb = new MaterialPropertyBlock();

            if (bodyPivot != null) baseBodyPos = bodyPivot.localPosition;
            if (chestCore != null) baseChestScale = chestCore.localScale;
            if (leftWingPivot != null) baseLeftWingRot = leftWingPivot.localRotation;
            if (rightWingPivot != null) baseRightWingRot = rightWingPivot.localRotation;
            if (tailPivot != null) baseTailRot = tailPivot.localRotation;
            if (neckPivot != null) baseNeckRot = neckPivot.localRotation;
            if (jawPivot != null) baseJawRot = jawPivot.localRotation;

            if (aegisShieldVisual != null)
                aegisShieldVisual.SetActive(false);
        }

        private void OnEnable()
        {
            CombatEvents.OnBossDamaged += HandleBossDamaged;
            CombatEvents.OnMutationLevelChanged += HandleMutationChanged;
        }

        private void OnDisable()
        {
            CombatEvents.OnBossDamaged -= HandleBossDamaged;
            CombatEvents.OnMutationLevelChanged -= HandleMutationChanged;
        }

        public void TriggerAction(BossAction action, float duration)
        {
            activeAction = action;
            actionElapsed = 0f;
            actionDuration = Mathf.Max(0.15f, duration);
            isPerformingAction = action != BossAction.IdleOrStrafe;

            if (aegisShieldVisual != null)
                aegisShieldVisual.SetActive(action == BossAction.ObsidianAegis);
        }

        public void EndAction()
        {
            isPerformingAction = false;
            activeAction = BossAction.IdleOrStrafe;
            if (aegisShieldVisual != null)
                aegisShieldVisual.SetActive(false);
        }

        private void HandleBossDamaged(float amount, bool isRanged)
        {
            hitFlash = 1f;
        }

        private void HandleMutationChanged(MutationType type, float level)
        {
            switch (type)
            {
                case MutationType.ObsidianArmor:
                    armorLevel = Mathf.Clamp01(level);
                    break;
                case MutationType.HunterTailIK:
                    tailLevel = Mathf.Clamp01(level);
                    break;
                case MutationType.KineticFissureAura:
                    auraLevel = Mathf.Clamp01(level);
                    break;
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            float t = Time.time;

            hitFlash = Mathf.MoveTowards(hitFlash, 0f, dt * 6f);

            float bodyY = Mathf.Sin(t * 1.8f) * 0.14f;
            float bodyPitch = 0f;
            float bodyYaw = 0f;
            float wingFlap = Mathf.Sin(t * 1.6f) * 10f;
            float wingFold = 0f;
            float jawOpen = 6f + Mathf.Sin(t * 1.8f) * 4f;
            float tailYaw = Mathf.Sin(t * 2.1f) * 14f;
            float tailPitch = Mathf.Sin(t * 1.2f) * 4f;
            float desiredTelegraph = 0f;

            if (isPerformingAction)
            {
                actionElapsed += dt;
                float p = Mathf.Clamp01(actionElapsed / actionDuration);

                switch (activeAction)
                {
                    case BossAction.ClawSwipe:
                        desiredTelegraph = p < 0.35f ? 0.7f : 0.2f;
                        bodyYaw = p < 0.35f ? Mathf.Lerp(0f, -24f, p / 0.35f) : Mathf.Lerp(-24f, 28f, (p - 0.35f) / 0.65f);
                        bodyPitch = Mathf.Sin(p * Mathf.PI) * 10f;
                        wingFlap += Mathf.Sin(p * Mathf.PI) * 20f;
                        jawOpen = 18f * Mathf.Sin(p * Mathf.PI);
                        break;

                    case BossAction.CrushingBite:
                        desiredTelegraph = p < 0.45f ? 1.0f : 0.3f;
                        if (p < 0.45f)
                        {
                            float w = p / 0.45f;
                            bodyY += w * 1.2f;
                            bodyPitch = -24f * w;
                            jawOpen = 38f * w;
                            wingFlap += 32f * w;
                        }
                        else
                        {
                            float s = (p - 0.45f) / 0.55f;
                            float slam = Mathf.Sin(Mathf.Min(1f, s * 2.2f) * Mathf.PI * 0.5f);
                            bodyY += Mathf.Lerp(1.2f, -0.55f, slam);
                            bodyPitch = Mathf.Lerp(-24f, 26f, slam);
                            jawOpen = Mathf.Lerp(38f, 2f, slam);
                            wingFlap -= 18f * slam;
                        }
                        break;

                    case BossAction.WingedPounce:
                        desiredTelegraph = 0.6f;
                        bodyY += Mathf.Sin(p * Mathf.PI) * 2.4f;
                        bodyPitch = Mathf.Lerp(-12f, 20f, p);
                        wingFlap = Mathf.Sin(p * Mathf.PI * 3f) * 38f;
                        jawOpen = 24f * Mathf.Sin(p * Mathf.PI);
                        break;

                    case BossAction.TailWhipSweep:
                        desiredTelegraph = p < 0.3f ? 0.85f : 0.35f;
                        if (p < 0.3f)
                        {
                            float c = p / 0.3f;
                            bodyYaw = -30f * c;
                            tailYaw = -65f * c;
                        }
                        else
                        {
                            float sw = (p - 0.3f) / 0.7f;
                            bodyYaw = Mathf.Lerp(-30f, 150f, sw);
                            tailYaw = Mathf.Lerp(-65f, 88f, Mathf.Sin(sw * Mathf.PI * 0.5f));
                        }
                        tailPitch = 6f;
                        break;

                    case BossAction.ObsidianAegis:
                        desiredTelegraph = 0.8f;
                        wingFold = Mathf.Sin(Mathf.Min(1f, p * 4f) * Mathf.PI * 0.5f) * 58f;
                        wingFlap = 0f;
                        bodyPitch = -6f;
                        bodyY -= 0.15f;
                        break;
                }
            }

            telegraphFlash = Mathf.Lerp(telegraphFlash, desiredTelegraph, dt * 10f);

            if (bodyPivot != null)
            {
                bodyPivot.localPosition = Vector3.Lerp(bodyPivot.localPosition, baseBodyPos + Vector3.up * bodyY, dt * 14f);
                bodyPivot.localRotation = Quaternion.Slerp(bodyPivot.localRotation, Quaternion.Euler(bodyPitch, bodyYaw, 0f), dt * 12f);
            }

            if (leftWingPivot != null)
            {
                Quaternion target = baseLeftWingRot * Quaternion.Euler(0f, wingFold, wingFlap);
                leftWingPivot.localRotation = Quaternion.Slerp(leftWingPivot.localRotation, target, dt * 12f);
            }

            if (rightWingPivot != null)
            {
                Quaternion target = baseRightWingRot * Quaternion.Euler(0f, -wingFold, -wingFlap);
                rightWingPivot.localRotation = Quaternion.Slerp(rightWingPivot.localRotation, target, dt * 12f);
            }

            if (tailPivot != null)
            {
                Quaternion target = baseTailRot * Quaternion.Euler(tailPitch, tailYaw, 0f);
                tailPivot.localRotation = Quaternion.Slerp(tailPivot.localRotation, target, dt * 14f);
            }

            if (jawPivot != null)
            {
                Quaternion target = baseJawRot * Quaternion.Euler(jawOpen, 0f, 0f);
                jawPivot.localRotation = Quaternion.Slerp(jawPivot.localRotation, target, dt * 14f);
            }

            // Head/neck tracks player smoothly
            if (neckPivot != null && playerTransform != null)
            {
                Vector3 localDir = transform.InverseTransformPoint(playerTransform.position + Vector3.up * 1.2f) - neckPivot.localPosition;
                float targetYaw = Mathf.Clamp(Mathf.Atan2(localDir.x, Mathf.Max(0.5f, localDir.z)) * Mathf.Rad2Deg, -42f, 42f);
                float targetPitch = Mathf.Clamp(-Mathf.Atan2(localDir.y, new Vector2(localDir.x, localDir.z).magnitude) * Mathf.Rad2Deg, -22f, 22f);
                neckPivot.localRotation = Quaternion.Slerp(neckPivot.localRotation, baseNeckRot * Quaternion.Euler(targetPitch, targetYaw, 0f), dt * 8f);
            }

            // Physically extrude dorsal obsidian spikes as ObsidianArmor grows
            if (dorsalSpikes != null)
            {
                float spikeScaleY = Mathf.Lerp(0.45f, 2.1f, armorLevel);
                float spikeWidth = Mathf.Lerp(0.8f, 1.35f, armorLevel);
                for (int i = 0; i < dorsalSpikes.Length; i++)
                {
                    if (dorsalSpikes[i] != null)
                    {
                        dorsalSpikes[i].localScale = Vector3.Lerp(
                            dorsalSpikes[i].localScale,
                            new Vector3(spikeWidth, spikeScaleY, spikeWidth),
                            dt * 6f);
                    }
                }
            }

            // Expand glowing chest core as KineticFissureAura grows
            if (chestCore != null)
            {
                float pulse = 1f + Mathf.Sin(t * (3f + auraLevel * 6f)) * 0.08f;
                float scaleFactor = Mathf.Lerp(0.65f, 1.55f, auraLevel) * pulse;
                chestCore.localScale = baseChestScale * scaleFactor;
            }

            // Push live shader telegraph/hit-flash/mutation parameters to all obsidian parts
            if (obsidianRenderers != null)
            {
                Color fissureColor = ComputeFissureColor();
                for (int i = 0; i < obsidianRenderers.Length; i++)
                {
                    Renderer r = obsidianRenderers[i];
                    if (r == null) continue;
                    r.GetPropertyBlock(mpb);
                    mpb.SetFloat(TelegraphFlashId, telegraphFlash);
                    mpb.SetFloat(HitFlashId, hitFlash);
                    mpb.SetFloat(ArmorProgressId, armorLevel);
                    mpb.SetFloat(AuraProgressId, auraLevel);
                    mpb.SetColor(FissureColorId, fissureColor);
                    r.SetPropertyBlock(mpb);
                }
            }
        }

        private Color ComputeFissureColor()
        {
            Color cyan = new Color(0f, 0.941f, 1f) * 2.5f;
            Color amber = new Color(1f, 0.42f, 0.169f) * 3.2f;
            Color crimson = new Color(1f, 0.231f, 0.188f) * 3.2f;
            Color violet = new Color(0.69f, 0.149f, 1f) * 3.2f;

            Color result = cyan;
            float max = 0f;
            if (armorLevel > max) { max = armorLevel; result = Color.Lerp(cyan, amber, armorLevel); }
            if (tailLevel > max) { max = tailLevel; result = Color.Lerp(cyan, crimson, tailLevel); }
            if (auraLevel > max) { result = Color.Lerp(cyan, violet, auraLevel); }
            return result;
        }
    }
}

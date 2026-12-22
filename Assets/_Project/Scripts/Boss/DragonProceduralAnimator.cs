using UnityEngine;
using NemesisProtocol.Core;

namespace NemesisProtocol.Boss
{
    /// <summary>
    /// Full articulated procedural battle animator for Vexarion, The Adaptive Wyrm.
    /// Drives quadruped gait stride, breathing, sweeping wing flaps, jaw snapping,
    /// head tracking, jaw cyan breath mist bursts, dorsal crystal armor growth,
    /// chest fissure venting, sickle tail whip coiling, Aegis honeycomb shield posing,
    /// attack telegraphs, and hit-flash reactions.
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
        [SerializeField] private Transform[] legPivots; // FL, FR, BL, BR
        [SerializeField] private Transform[] dorsalSpikes;
        [SerializeField] private Transform playerTransform;
        [SerializeField] private Renderer[] obsidianRenderers;

        [Header("Effects")]
        [SerializeField] private GameObject aegisShieldVisual;
        [SerializeField] private ParticleSystem breathMist;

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
        private Vector3 lastWorldPos;
        private float moveSpeedSmoothed;
        private float walkCycle;

        private Vector3 baseBodyPos;
        private Vector3 baseChestScale = Vector3.one;
        private Quaternion baseLeftWingRot;
        private Quaternion baseRightWingRot;
        private Quaternion baseTailRot;
        private Quaternion baseNeckRot;
        private Quaternion baseJawRot;
        private Quaternion[] baseLegRots;

        private void Awake()
        {
            mpb = new MaterialPropertyBlock();
            lastWorldPos = transform.position;

            if (bodyPivot != null) baseBodyPos = bodyPivot.localPosition;
            if (chestCore != null) baseChestScale = chestCore.localScale;
            if (leftWingPivot != null) baseLeftWingRot = leftWingPivot.localRotation;
            if (rightWingPivot != null) baseRightWingRot = rightWingPivot.localRotation;
            if (tailPivot != null) baseTailRot = tailPivot.localRotation;
            if (neckPivot != null) baseNeckRot = neckPivot.localRotation;
            if (jawPivot != null) baseJawRot = jawPivot.localRotation;

            if (legPivots != null && legPivots.Length > 0)
            {
                baseLegRots = new Quaternion[legPivots.Length];
                for (int i = 0; i < legPivots.Length; i++)
                    baseLegRots[i] = legPivots[i] != null ? legPivots[i].localRotation : Quaternion.identity;
            }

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

            if (breathMist != null && (action == BossAction.CrushingBite || action == BossAction.WingedPounce))
            {
                var emission = breathMist.emission;
                emission.rateOverTime = 55f;
            }
        }

        public void EndAction()
        {
            isPerformingAction = false;
            activeAction = BossAction.IdleOrStrafe;
            if (aegisShieldVisual != null)
                aegisShieldVisual.SetActive(false);
            if (breathMist != null)
            {
                var emission = breathMist.emission;
                emission.rateOverTime = 16f;
            }
        }

        private void HandleBossDamaged(float amount, bool isRanged)
        {
            hitFlash = 1f;
        }

        private void HandleMutationChanged(MutationType type, float level)
        {
            switch (type)
            {
                case MutationType.ObsidianArmor: armorLevel = Mathf.Clamp01(level); break;
                case MutationType.HunterTailIK: tailLevel = Mathf.Clamp01(level); break;
                case MutationType.KineticFissureAura: auraLevel = Mathf.Clamp01(level); break;
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            float t = Time.time;

            float instantSpeed = dt > 0.0001f ? Vector3.Distance(transform.position, lastWorldPos) / dt : 0f;
            lastWorldPos = transform.position;
            moveSpeedSmoothed = Mathf.Lerp(moveSpeedSmoothed, instantSpeed, dt * 8f);
            float walkWeight = Mathf.Clamp01(moveSpeedSmoothed / 6f);
            walkCycle += dt * Mathf.Lerp(1.8f, 6.2f, walkWeight);

            hitFlash = Mathf.MoveTowards(hitFlash, 0f, dt * 6f);

            float bodyY = Mathf.Sin(t * 1.9f) * 0.14f + Mathf.Abs(Mathf.Sin(walkCycle)) * 0.22f * walkWeight;
            float bodyPitch = 0f;
            float bodyYaw = 0f;
            float bodyRoll = Mathf.Sin(walkCycle) * 3.5f * walkWeight;
            float wingFlap = Mathf.Sin(t * 1.65f) * 10f + Mathf.Sin(walkCycle) * 6f * walkWeight;
            float wingFold = 0f;
            float jawOpen = 10f + Mathf.Sin(t * 1.9f) * 5f;
            float tailYaw = Mathf.Sin(t * 2.2f) * 16f + Mathf.Cos(walkCycle) * 12f * walkWeight;
            float tailPitch = Mathf.Sin(t * 1.25f) * 4f;
            float desiredTelegraph = 0f;
            float frontLegStrike = 0f;
            float rearUpAngle = 0f;

            if (isPerformingAction)
            {
                actionElapsed += dt;
                float p = Mathf.Clamp01(actionElapsed / actionDuration);

                switch (activeAction)
                {
                    case BossAction.ClawSwipe:
                        desiredTelegraph = p < 0.35f ? 0.78f : 0.25f;
                        bodyYaw = p < 0.35f ? Mathf.Lerp(0f, -28f, p / 0.35f) : Mathf.Lerp(-28f, 34f, (p - 0.35f) / 0.65f);
                        bodyPitch = p < 0.35f ? -12f * (p / 0.35f) : 14f * Mathf.Sin((p - 0.35f) / 0.65f * Mathf.PI);
                        frontLegStrike = p < 0.32f ? -48f * (p / 0.32f) : Mathf.Lerp(-48f, 52f, (p - 0.32f) / 0.68f);
                        wingFlap += Mathf.Sin(p * Mathf.PI) * 26f;
                        jawOpen = 24f * Mathf.Sin(p * Mathf.PI);
                        break;

                    case BossAction.CrushingBite:
                        desiredTelegraph = p < 0.45f ? 1.0f : 0.35f;
                        if (p < 0.45f)
                        {
                            float w = p / 0.45f;
                            bodyY += w * 1.9f;
                            rearUpAngle = -32f * w;
                            bodyPitch = rearUpAngle;
                            jawOpen = 44f * w;
                            wingFlap += 38f * w;
                        }
                        else
                        {
                            float s = (p - 0.45f) / 0.55f;
                            float slam = Mathf.Sin(Mathf.Min(1f, s * 2.4f) * Mathf.PI * 0.5f);
                            bodyY += Mathf.Lerp(1.9f, -0.65f, slam);
                            bodyPitch = Mathf.Lerp(-32f, 28f, slam);
                            jawOpen = Mathf.Lerp(44f, 4f, slam);
                            wingFlap -= 24f * slam;
                            frontLegStrike = Mathf.Lerp(-35f, 35f, slam);
                        }
                        break;

                    case BossAction.WingedPounce:
                        desiredTelegraph = 0.65f;
                        bodyY += Mathf.Sin(p * Mathf.PI) * 3.1f;
                        bodyPitch = Mathf.Lerp(-18f, 24f, p);
                        wingFlap = Mathf.Sin(p * Mathf.PI * 3.2f) * 44f;
                        jawOpen = 28f * Mathf.Sin(p * Mathf.PI);
                        frontLegStrike = 32f * Mathf.Sin(p * Mathf.PI);
                        break;

                    case BossAction.TailWhipSweep:
                        desiredTelegraph = p < 0.28f ? 0.90f : 0.40f;
                        if (p < 0.28f)
                        {
                            float c = p / 0.28f;
                            bodyYaw = -36f * c;
                            tailYaw = -72f * c;
                        }
                        else
                        {
                            float sw = (p - 0.28f) / 0.72f;
                            bodyYaw = Mathf.Lerp(-36f, 165f, sw);
                            tailYaw = Mathf.Lerp(-72f, 92f, Mathf.Sin(sw * Mathf.PI * 0.5f));
                        }
                        tailPitch = 8f;
                        break;

                    case BossAction.ObsidianAegis:
                        desiredTelegraph = 0.85f;
                        wingFold = Mathf.Sin(Mathf.Min(1f, p * 4f) * Mathf.PI * 0.5f) * 62f;
                        wingFlap = 0f;
                        bodyPitch = -14f;
                        bodyY += 0.35f;
                        jawOpen = 32f * Mathf.Sin(p * Mathf.PI);
                        break;
                }
            }

            telegraphFlash = Mathf.Lerp(telegraphFlash, desiredTelegraph, dt * 10f);

            if (bodyPivot != null)
            {
                bodyPivot.localPosition = Vector3.Lerp(bodyPivot.localPosition, baseBodyPos + Vector3.up * bodyY, dt * 14f);
                bodyPivot.localRotation = Quaternion.Slerp(bodyPivot.localRotation, Quaternion.Euler(bodyPitch, bodyYaw, bodyRoll), dt * 12f);
            }

            // Articulated quadruped leg stride + claw strike motion
            if (legPivots != null && baseLegRots != null)
            {
                for (int i = 0; i < legPivots.Length; i++)
                {
                    if (legPivots[i] == null) continue;
                    bool isFront = i < 2;
                    bool isLeft = (i % 2) == 0;
                    float stridePhase = (isFront ^ isLeft) ? walkCycle : walkCycle + Mathf.PI;
                    float pitch = Mathf.Sin(stridePhase) * 24f * walkWeight;
                    if (isFront && !isLeft && Mathf.Abs(frontLegStrike) > 0.1f)
                        pitch += frontLegStrike;
                    if (isFront && rearUpAngle < -1f)
                        pitch += rearUpAngle * 1.1f;

                    legPivots[i].localRotation = Quaternion.Slerp(legPivots[i].localRotation, baseLegRots[i] * Quaternion.Euler(pitch, 0f, 0f), dt * 14f);
                }
            }

            if (leftWingPivot != null)
                leftWingPivot.localRotation = Quaternion.Slerp(leftWingPivot.localRotation, baseLeftWingRot * Quaternion.Euler(0f, wingFold, -wingFlap), dt * 12f);
            if (rightWingPivot != null)
                rightWingPivot.localRotation = Quaternion.Slerp(rightWingPivot.localRotation, baseRightWingRot * Quaternion.Euler(0f, -wingFold, wingFlap), dt * 12f);
            if (tailPivot != null)
                tailPivot.localRotation = Quaternion.Slerp(tailPivot.localRotation, baseTailRot * Quaternion.Euler(tailPitch, tailYaw, 0f), dt * 15f);
            if (jawPivot != null)
                jawPivot.localRotation = Quaternion.Slerp(jawPivot.localRotation, baseJawRot * Quaternion.Euler(jawOpen, 0f, 0f), dt * 15f);

            if (neckPivot != null && playerTransform != null)
            {
                Vector3 localDir = transform.InverseTransformPoint(playerTransform.position + Vector3.up * 1.2f) - neckPivot.localPosition;
                float targetYaw = Mathf.Clamp(Mathf.Atan2(localDir.x, Mathf.Max(0.5f, localDir.z)) * Mathf.Rad2Deg, -45f, 45f);
                float targetPitch = Mathf.Clamp(-Mathf.Atan2(localDir.y, new Vector2(localDir.x, localDir.z).magnitude) * Mathf.Rad2Deg, -24f, 24f);
                neckPivot.localRotation = Quaternion.Slerp(neckPivot.localRotation, baseNeckRot * Quaternion.Euler(targetPitch, targetYaw, 0f), dt * 8f);
            }

            // Physically extrude dorsal obsidian spikes / shoulder armor crystals
            if (dorsalSpikes != null)
            {
                float spikeScaleY = Mathf.Lerp(0.55f, 2.25f, armorLevel);
                float spikeWidth = Mathf.Lerp(0.85f, 1.45f, armorLevel);
                for (int i = 0; i < dorsalSpikes.Length; i++)
                {
                    if (dorsalSpikes[i] != null)
                        dorsalSpikes[i].localScale = Vector3.Lerp(dorsalSpikes[i].localScale, new Vector3(spikeWidth, spikeScaleY, spikeWidth), dt * 6f);
                }
            }

            if (chestCore != null)
            {
                float pulse = 1f + Mathf.Sin(t * (3.2f + auraLevel * 6.5f)) * 0.1f;
                chestCore.localScale = baseChestScale * (Mathf.Lerp(0.65f, 1.65f, auraLevel) * pulse);
            }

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

            if (breathMist != null)
            {
                var main = breathMist.main;
                Color breathCol = ComputeFissureColor() * 0.55f;
                breathCol.a = 0.65f;
                main.startColor = breathCol;
            }
        }

        private Color ComputeFissureColor()
        {
            // Balanced HDR intensities so veins glow vividly WITHOUT washing out the dark obsidian dragon
            Color cyan = new Color(0f, 0.90f, 1f) * 1.25f;
            Color amber = new Color(1f, 0.42f, 0.14f) * 1.45f;
            Color crimson = new Color(1f, 0.20f, 0.16f) * 1.45f;
            Color violet = new Color(0.68f, 0.14f, 1f) * 1.45f;

            Color result = cyan;
            float max = 0f;
            if (armorLevel > max) { max = armorLevel; result = Color.Lerp(cyan, amber, armorLevel); }
            if (tailLevel > max) { max = tailLevel; result = Color.Lerp(cyan, crimson, tailLevel); }
            if (auraLevel > max) { result = Color.Lerp(cyan, violet, auraLevel); }
            return result;
        }
    }
}

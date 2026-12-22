using UnityEngine;
using NemesisProtocol.Core;

namespace NemesisProtocol.Player
{
    /// <summary>
    /// Full articulated procedural animator for the Ashen Hunter:
    /// two-legged running stride, armored arm swing, greatsword overhead/sweep combo,
    /// crossbow aim & recoil, dodge-roll tuck flip, fluttering cloak + dual scarf ribbons,
    /// and Crimson Flask kneel.
    /// </summary>
    public class HunterProceduralAnimator : MonoBehaviour
    {
        [SerializeField] private PlayerController playerController;
        [SerializeField] private Transform bodyPivot;
        [SerializeField] private Transform leftLegPivot;
        [SerializeField] private Transform rightLegPivot;
        [SerializeField] private Transform swordPivot;
        [SerializeField] private Transform cloakPivot;
        [SerializeField] private Transform scarfLeftPivot;
        [SerializeField] private Transform scarfRightPivot;
        [SerializeField] private Transform crossbowPivot;
        [SerializeField] private Renderer[] armorRenderers;

        private Vector3 baseBodyPos;
        private Quaternion baseSwordRot;
        private Quaternion baseCloakRot;
        private Vector3 baseCrossbowPos;
        private float meleeTimer;
        private float dodgeTimer;
        private float rangedRecoil;
        private float hitFlash;
        private float runCycle;
        private MaterialPropertyBlock mpb;

        private void Awake()
        {
            if (playerController == null)
                playerController = GetComponent<PlayerController>();

            mpb = new MaterialPropertyBlock();

            if (bodyPivot != null) baseBodyPos = bodyPivot.localPosition;
            if (swordPivot != null) baseSwordRot = swordPivot.localRotation;
            if (cloakPivot != null) baseCloakRot = cloakPivot.localRotation;
            if (crossbowPivot != null) baseCrossbowPos = crossbowPivot.localPosition;
        }

        private void OnEnable()
        {
            if (playerController != null)
            {
                playerController.OnAttacked += HandleAttacked;
                playerController.OnDodged += HandleDodged;
            }
            CombatEvents.OnPlayerDamaged += HandleDamaged;
        }

        private void OnDisable()
        {
            if (playerController != null)
            {
                playerController.OnAttacked -= HandleAttacked;
                playerController.OnDodged -= HandleDodged;
            }
            CombatEvents.OnPlayerDamaged -= HandleDamaged;
        }

        private void HandleAttacked(bool isRanged)
        {
            if (isRanged) rangedRecoil = 1f;
            else meleeTimer = 0.42f;
        }

        private void HandleDodged(DodgeDirection dir) => dodgeTimer = 0.35f;
        private void HandleDamaged(float amount) => hitFlash = 1f;

        private void Update()
        {
            float dt = Time.deltaTime;
            float t = Time.time;

            PlayerCombatState state = playerController != null ? playerController.CurrentState : PlayerCombatState.Idle;
            bool isMoving = state == PlayerCombatState.Moving;

            if (meleeTimer > 0f) meleeTimer = Mathf.Max(0f, meleeTimer - dt);
            if (dodgeTimer > 0f) dodgeTimer = Mathf.Max(0f, dodgeTimer - dt);
            rangedRecoil = Mathf.MoveTowards(rangedRecoil, 0f, dt * 6f);
            hitFlash = Mathf.MoveTowards(hitFlash, 0f, dt * 5f);

            runCycle += dt * (isMoving ? 11.5f : 1.5f);

            // Articulated two-legged stride
            if (leftLegPivot != null && rightLegPivot != null)
            {
                float swing = isMoving ? Mathf.Sin(runCycle) * 38f : 0f;
                if (dodgeTimer > 0f) swing = 45f;
                else if (state == PlayerCombatState.Healing) swing = 32f;

                leftLegPivot.localRotation = Quaternion.Slerp(leftLegPivot.localRotation, Quaternion.Euler(swing, 0f, 0f), dt * 16f);
                rightLegPivot.localRotation = Quaternion.Slerp(rightLegPivot.localRotation, Quaternion.Euler(-swing, 0f, 0f), dt * 16f);
            }

            if (bodyPivot != null)
            {
                Vector3 pos = baseBodyPos;
                Quaternion rot = Quaternion.identity;

                if (dodgeTimer > 0f)
                {
                    float p = 1f - dodgeTimer / 0.35f;
                    rot = Quaternion.Euler(p * 360f, 0f, 0f);
                    pos.y -= Mathf.Sin(p * Mathf.PI) * 0.38f;
                }
                else if (isMoving)
                {
                    pos.y += Mathf.Abs(Mathf.Sin(runCycle)) * 0.11f;
                    rot = Quaternion.Euler(12f, 0f, Mathf.Sin(runCycle) * 4.5f);
                }
                else if (state == PlayerCombatState.Healing)
                {
                    pos.y -= 0.30f;
                    rot = Quaternion.Euler(20f, 0f, 0f);
                }
                else
                {
                    pos.y += Mathf.Sin(t * 2.2f) * 0.03f;
                }

                bodyPivot.localPosition = Vector3.Lerp(bodyPivot.localPosition, pos, dt * 16f);
                bodyPivot.localRotation = dodgeTimer > 0f ? rot : Quaternion.Slerp(bodyPivot.localRotation, rot, dt * 12f);
            }

            if (swordPivot != null)
            {
                Quaternion target = baseSwordRot;
                if (meleeTimer > 0f)
                {
                    float p = 1f - meleeTimer / 0.42f;
                    float swing = p < 0.25f
                        ? Mathf.Lerp(0f, -72f, p / 0.25f)
                        : Mathf.Lerp(-72f, 128f, Mathf.SmoothStep(0f, 1f, (p - 0.25f) / 0.75f));
                    target = baseSwordRot * Quaternion.Euler(18f, swing, -28f * Mathf.Sin(p * Mathf.PI));
                }
                swordPivot.localRotation = Quaternion.Slerp(swordPivot.localRotation, target, dt * 24f);
            }

            if (crossbowPivot != null)
            {
                Vector3 targetPos = baseCrossbowPos - Vector3.forward * (rangedRecoil * 0.32f);
                crossbowPivot.localPosition = Vector3.Lerp(crossbowPivot.localPosition, targetPos, dt * 20f);
            }

            float flutter = isMoving ? 34f + Mathf.Sin(t * 15f) * 12f : 12f + Mathf.Sin(t * 3.2f) * 6f;
            if (dodgeTimer > 0f) flutter = 52f;
            if (cloakPivot != null)
                cloakPivot.localRotation = Quaternion.Slerp(cloakPivot.localRotation, baseCloakRot * Quaternion.Euler(flutter, 0f, 0f), dt * 10f);
            if (scarfLeftPivot != null)
                scarfLeftPivot.localRotation = Quaternion.Slerp(scarfLeftPivot.localRotation, Quaternion.Euler(flutter * 0.65f, -14f + Mathf.Sin(t * 6f) * 14f, 0f), dt * 10f);
            if (scarfRightPivot != null)
                scarfRightPivot.localRotation = Quaternion.Slerp(scarfRightPivot.localRotation, Quaternion.Euler(flutter * 0.55f, 14f + Mathf.Cos(t * 5.2f) * 14f, 0f), dt * 10f);

            if (armorRenderers != null && hitFlash > 0.01f)
            {
                Color flash = Color.Lerp(Color.white, new Color(2.4f, 0.35f, 0.35f), hitFlash);
                for (int i = 0; i < armorRenderers.Length; i++)
                {
                    if (armorRenderers[i] == null) continue;
                    armorRenderers[i].GetPropertyBlock(mpb);
                    mpb.SetColor("_BaseColor", flash);
                    armorRenderers[i].SetPropertyBlock(mpb);
                }
            }
            else if (armorRenderers != null)
            {
                for (int i = 0; i < armorRenderers.Length; i++)
                    if (armorRenderers[i] != null) armorRenderers[i].SetPropertyBlock(null);
            }
        }
    }
}

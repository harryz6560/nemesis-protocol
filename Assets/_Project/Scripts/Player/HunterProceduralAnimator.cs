using UnityEngine;
using NemesisProtocol.Core;

namespace NemesisProtocol.Player
{
    /// <summary>
    /// Procedural animator for the Ashen Hunter: running stride bob, tattered cloak sway,
    /// greatsword slash arc, crossbow recoil, dodge-roll flip, and Crimson Flask heal kneel.
    /// </summary>
    public class HunterProceduralAnimator : MonoBehaviour
    {
        [SerializeField] private PlayerController playerController;
        [SerializeField] private Transform bodyPivot;
        [SerializeField] private Transform swordPivot;
        [SerializeField] private Transform cloakPivot;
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
            CombatEvents.OnPlayerAttacked += HandleAttacked;
            CombatEvents.OnPlayerDodged += HandleDodged;
            CombatEvents.OnPlayerDamaged += HandleDamaged;
        }

        private void OnDisable()
        {
            CombatEvents.OnPlayerAttacked -= HandleAttacked;
            CombatEvents.OnPlayerDodged -= HandleDodged;
            CombatEvents.OnPlayerDamaged -= HandleDamaged;
        }

        private void HandleAttacked(bool isRanged)
        {
            if (isRanged)
                rangedRecoil = 1f;
            else
                meleeTimer = 0.42f;
        }

        private void HandleDodged(DodgeDirection dir)
        {
            dodgeTimer = 0.35f;
        }

        private void HandleDamaged(float amount)
        {
            hitFlash = 1f;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            float t = Time.time;

            PlayerCombatState state = playerController != null ? playerController.CurrentState : PlayerCombatState.Idle;

            if (meleeTimer > 0f) meleeTimer = Mathf.Max(0f, meleeTimer - dt);
            if (dodgeTimer > 0f) dodgeTimer = Mathf.Max(0f, dodgeTimer - dt);
            rangedRecoil = Mathf.MoveTowards(rangedRecoil, 0f, dt * 6f);
            hitFlash = Mathf.MoveTowards(hitFlash, 0f, dt * 5f);

            // Body motion: bob on run, spin on dodge, kneel on heal
            if (bodyPivot != null)
            {
                Vector3 pos = baseBodyPos;
                Quaternion rot = Quaternion.identity;

                if (dodgeTimer > 0f)
                {
                    float p = 1f - dodgeTimer / 0.35f;
                    rot = Quaternion.Euler(p * 360f, 0f, 0f);
                    pos.y -= Mathf.Sin(p * Mathf.PI) * 0.35f;
                }
                else if (state == PlayerCombatState.Moving)
                {
                    pos.y += Mathf.Abs(Mathf.Sin(t * 11f)) * 0.1f;
                    rot = Quaternion.Euler(10f, 0f, Mathf.Sin(t * 5.5f) * 4f);
                }
                else if (state == PlayerCombatState.Healing)
                {
                    pos.y -= 0.28f;
                    rot = Quaternion.Euler(18f, 0f, 0f);
                }
                else
                {
                    pos.y += Mathf.Sin(t * 2.2f) * 0.03f;
                }

                bodyPivot.localPosition = Vector3.Lerp(bodyPivot.localPosition, pos, dt * 16f);
                bodyPivot.localRotation = dodgeTimer > 0f ? rot : Quaternion.Slerp(bodyPivot.localRotation, rot, dt * 12f);
            }

            // Greatsword swing arc
            if (swordPivot != null)
            {
                Quaternion target = baseSwordRot;
                if (meleeTimer > 0f)
                {
                    float p = 1f - meleeTimer / 0.42f;
                    float swing = p < 0.25f
                        ? Mathf.Lerp(0f, -65f, p / 0.25f)
                        : Mathf.Lerp(-65f, 115f, Mathf.SmoothStep(0f, 1f, (p - 0.25f) / 0.75f));
                    target = baseSwordRot * Quaternion.Euler(15f, swing, -25f * Mathf.Sin(p * Mathf.PI));
                }
                swordPivot.localRotation = Quaternion.Slerp(swordPivot.localRotation, target, dt * 22f);
            }

            // Crossbow recoil
            if (crossbowPivot != null)
            {
                Vector3 targetPos = baseCrossbowPos - Vector3.forward * (rangedRecoil * 0.28f);
                crossbowPivot.localPosition = Vector3.Lerp(crossbowPivot.localPosition, targetPos, dt * 18f);
            }

            // Cloak sway
            if (cloakPivot != null)
            {
                float flutter = state == PlayerCombatState.Moving ? 28f + Mathf.Sin(t * 14f) * 10f : 8f + Mathf.Sin(t * 2.8f) * 5f;
                if (dodgeTimer > 0f) flutter = 45f;
                cloakPivot.localRotation = Quaternion.Slerp(cloakPivot.localRotation, baseCloakRot * Quaternion.Euler(flutter, 0f, 0f), dt * 10f);
            }

            // Brief crimson flash on taking damage
            if (armorRenderers != null && hitFlash > 0.01f)
            {
                Color flash = Color.Lerp(Color.white, new Color(2.2f, 0.35f, 0.35f), hitFlash);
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
                {
                    if (armorRenderers[i] == null) continue;
                    armorRenderers[i].SetPropertyBlock(null);
                }
            }
        }
    }
}

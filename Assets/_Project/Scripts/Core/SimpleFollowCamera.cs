using UnityEngine;

namespace NemesisProtocol.Core
{
    /// <summary>
    /// Smooth lock-on combat camera with adaptive framing for the 45m Colosseum,
    /// arena-edge clamp, and procedural screen shake driven by CombatVFXManager.
    /// </summary>
    public class SimpleFollowCamera : MonoBehaviour
    {
        [SerializeField] private Transform playerTarget;
        [SerializeField] private Transform bossTarget;
        [SerializeField] private Transform arenaCenter;
        [SerializeField] private float arenaRadius = 44f;
        [SerializeField] private float distanceBack = 10.5f;
        [SerializeField] private float heightOffset = 4.8f;
        [SerializeField] private float lookHeightOffset = 1.8f;
        [SerializeField] private float followSharpness = 7.5f;

        private float shakeAmplitude;
        private float shakeDuration;
        private float shakeTimer;

        public void AddShake(float amplitude, float duration)
        {
            shakeAmplitude = Mathf.Max(shakeAmplitude, amplitude);
            shakeDuration = Mathf.Max(0.05f, duration);
            shakeTimer = Mathf.Max(shakeTimer, duration);
        }

        private void LateUpdate()
        {
            if (playerTarget == null)
                return;

            Vector3 forward;
            Vector3 lookPoint;
            float separation = 10f;

            if (bossTarget != null)
            {
                Vector3 toBoss = bossTarget.position - playerTarget.position;
                toBoss.y = 0f;
                separation = toBoss.magnitude;
                forward = separation > 0.05f ? toBoss / separation : playerTarget.forward;
                lookPoint = Vector3.Lerp(playerTarget.position, bossTarget.position, 0.42f) + Vector3.up * lookHeightOffset;
            }
            else
            {
                forward = playerTarget.forward;
                lookPoint = playerTarget.position + Vector3.up * lookHeightOffset;
            }

            float dynamicBack = distanceBack + Mathf.Clamp((separation - 10f) * 0.22f, 0f, 7f);
            float dynamicHeight = heightOffset + Mathf.Clamp((separation - 10f) * 0.10f, 0f, 3.5f);
            Vector3 desiredPos = playerTarget.position - forward * dynamicBack + Vector3.up * dynamicHeight;

            // Keep camera comfortably inside the outer ruined colosseum ring
            Vector3 center = arenaCenter != null ? arenaCenter.position : Vector3.zero;
            Vector3 flatOffset = new Vector3(desiredPos.x - center.x, 0f, desiredPos.z - center.z);
            float maxCamRadius = Mathf.Max(10f, arenaRadius - 1.5f);
            if (flatOffset.magnitude > maxCamRadius)
            {
                flatOffset = flatOffset.normalized * maxCamRadius;
                desiredPos.x = center.x + flatOffset.x;
                desiredPos.z = center.z + flatOffset.z;
                desiredPos.y = Mathf.Max(desiredPos.y, center.y + dynamicHeight + 1.5f);
            }

            desiredPos.y = Mathf.Max(desiredPos.y, center.y + 1.8f);

            float t = 1f - Mathf.Exp(-followSharpness * Time.deltaTime);
            transform.position = Vector3.Lerp(transform.position, desiredPos, t);

            Vector3 lookDir = lookPoint - transform.position;
            if (lookDir.sqrMagnitude > 0.001f)
            {
                Quaternion desiredRot = Quaternion.LookRotation(lookDir.normalized);
                transform.rotation = Quaternion.Slerp(transform.rotation, desiredRot, t);
            }

            if (shakeTimer > 0f)
            {
                shakeTimer -= Time.deltaTime;
                float falloff = Mathf.Clamp01(shakeTimer / shakeDuration);
                transform.position += Random.insideUnitSphere * (shakeAmplitude * falloff);
                if (shakeTimer <= 0f)
                {
                    shakeAmplitude = 0f;
                }
            }
        }
    }
}

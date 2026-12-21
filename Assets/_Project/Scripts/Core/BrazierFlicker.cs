using UnityEngine;

namespace NemesisProtocol.Core
{
    /// <summary>
    /// Organic warm firelight flicker for the Sunken Colosseum braziers.
    /// </summary>
    public class BrazierFlicker : MonoBehaviour
    {
        [SerializeField] private Light targetLight;
        [SerializeField] private float baseIntensity = 26f;
        [SerializeField] private float flickerAmount = 7f;
        [SerializeField] private float flickerSpeed = 6.5f;

        private float phase;

        private void Awake()
        {
            if (targetLight == null)
                targetLight = GetComponent<Light>();
            phase = Random.Range(0f, 100f);
        }

        private void Update()
        {
            if (targetLight == null)
                return;

            float n = Mathf.PerlinNoise(Time.time * flickerSpeed, phase) * 2f - 1f;
            float n2 = Mathf.Sin(Time.time * 13.7f + phase) * 0.25f;
            targetLight.intensity = Mathf.Max(4f, baseIntensity + (n + n2) * flickerAmount);
        }
    }
}

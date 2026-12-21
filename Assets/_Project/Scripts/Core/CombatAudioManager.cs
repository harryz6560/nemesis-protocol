using UnityEngine;

namespace NemesisProtocol.Core
{
    /// <summary>
    /// Procedural sound synthesizer (zero external audio files needed).
    /// Generates sword slashes, crossbow twangs, heavy impacts, metallic deflects,
    /// dodge whooshes, heal chimes, dragon shockwave slams, and mutation rumbles.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class CombatAudioManager : MonoBehaviour
    {
        public static CombatAudioManager Instance { get; private set; }

        [SerializeField, Range(0f, 1f)] private float masterVolume = 0.55f;
        [SerializeField, Range(0f, 0.4f)] private float droneVolume = 0.18f;

        private AudioSource sfxSource;
        private AudioSource droneSource;
        private float currentMutationIntensity;
        private AudioClip swordWhoosh;
        private AudioClip crossbowTwang;
        private AudioClip hitHeavy;
        private AudioClip playerHurt;
        private AudioClip dodgeWhoosh;
        private AudioClip healChime;
        private AudioClip deflectClang;
        private AudioClip shockwaveSlam;
        private AudioClip mutationRumble;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            sfxSource = gameObject.AddComponent<AudioSource>();
            sfxSource.playOnAwake = false;
            sfxSource.spatialBlend = 0f;

            droneSource = gameObject.AddComponent<AudioSource>();
            droneSource.loop = true;
            droneSource.spatialBlend = 0f;
            droneSource.clip = BuildAmbientDrone();
            droneSource.volume = droneVolume;
            droneSource.Play();

            SynthesizeClips();
        }

        private void Update()
        {
            if (droneSource != null)
            {
                float targetVol = droneVolume * Mathf.Lerp(0.75f, 1.35f, currentMutationIntensity);
                droneSource.volume = Mathf.Lerp(droneSource.volume, targetVol, Time.unscaledDeltaTime * 2f);
                droneSource.pitch = Mathf.Lerp(droneSource.pitch, Mathf.Lerp(0.92f, 1.12f, currentMutationIntensity), Time.unscaledDeltaTime * 1.5f);
            }
        }

        private static AudioClip BuildAmbientDrone()
        {
            const float duration = 4f;
            int samples = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)SampleRate;
                float s1 = Mathf.Sin(t * Mathf.PI * 2f * 41.20f); // low E1 subterranean tone
                float s2 = Mathf.Sin(t * Mathf.PI * 2f * 61.74f) * 0.45f; // ominous fifth
                float s3 = Mathf.Sin(t * Mathf.PI * 2f * 82.41f) * 0.2f;
                float pulse = 0.72f + 0.28f * Mathf.Sin(t * Mathf.PI * 2f * 0.5f);
                data[i] = Mathf.Clamp((s1 + s2 + s3) * pulse * 0.4f, -1f, 1f);
            }
            AudioClip clip = AudioClip.Create("BossDrone", samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private void OnEnable()
        {
            CombatEvents.OnPlayerAttacked += HandlePlayerAttacked;
            CombatEvents.OnPlayerDodged += HandlePlayerDodged;
            CombatEvents.OnPlayerHealed += HandlePlayerHealed;
            CombatEvents.OnBossDamaged += HandleBossDamaged;
            CombatEvents.OnPlayerDamaged += HandlePlayerDamaged;
            CombatEvents.OnMutationLevelChanged += HandleMutationChanged;
        }

        private void OnDisable()
        {
            CombatEvents.OnPlayerAttacked -= HandlePlayerAttacked;
            CombatEvents.OnPlayerDodged -= HandlePlayerDodged;
            CombatEvents.OnPlayerHealed -= HandlePlayerHealed;
            CombatEvents.OnBossDamaged -= HandleBossDamaged;
            CombatEvents.OnPlayerDamaged -= HandlePlayerDamaged;
            CombatEvents.OnMutationLevelChanged -= HandleMutationChanged;
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private float lastMutSoundTime = -10f;

        private void HandlePlayerAttacked(bool isRanged)
        {
            Play(isRanged ? crossbowTwang : swordWhoosh, isRanged ? 0.55f : 0.45f, Random.Range(0.92f, 1.08f));
        }

        private void HandlePlayerDodged(DodgeDirection dir)
        {
            Play(dodgeWhoosh, 0.4f, Random.Range(0.95f, 1.1f));
        }

        private void HandlePlayerHealed(float hp)
        {
            Play(healChime, 0.55f, 1.0f);
        }

        private void HandleBossDamaged(float amount, bool isRanged)
        {
            Play(hitHeavy, isRanged ? 0.45f : 0.7f, Random.Range(0.85f, 1.12f));
        }

        private void HandlePlayerDamaged(float amount)
        {
            Play(playerHurt, 0.75f, Random.Range(0.85f, 1.05f));
        }

        private void HandleMutationChanged(MutationType type, float level)
        {
            currentMutationIntensity = Mathf.Max(currentMutationIntensity * 0.96f, level);
            if (level >= 0.5f && Time.time - lastMutSoundTime > 5f)
            {
                lastMutSoundTime = Time.time;
                Play(mutationRumble, 0.7f, Random.Range(0.9f, 1.08f));
            }
        }

        public void PlayDeflect() => Play(deflectClang, 0.85f, Random.Range(0.96f, 1.08f));
        public void PlayShockwave() => Play(shockwaveSlam, 0.9f, Random.Range(0.85f, 1.0f));
        public void PlayDragonRoar() => Play(mutationRumble, 0.75f, 0.75f);

        private void Play(AudioClip clip, float volume, float pitch)
        {
            if (clip == null || sfxSource == null)
                return;

            sfxSource.pitch = pitch;
            sfxSource.PlayOneShot(clip, volume * masterVolume);
        }

        private void SynthesizeClips()
        {
            swordWhoosh = BuildNoiseSweep("SwordWhoosh", 0.22f, 0.9f, 220f, 95f, true);
            dodgeWhoosh = BuildNoiseSweep("DodgeWhoosh", 0.26f, 0.65f, 180f, 120f, true);
            crossbowTwang = BuildTone("CrossbowTwang", 0.16f, 520f, 160f, 0.5f, 18f);
            hitHeavy = BuildImpact("HitHeavy", 0.2f, 130f, 45f, 0.85f);
            playerHurt = BuildImpact("PlayerHurt", 0.28f, 160f, 55f, 0.9f);
            healChime = BuildChord("HealChime", 0.55f, new[] { 440f, 554.37f, 659.25f });
            deflectClang = BuildChord("DeflectClang", 0.35f, new[] { 980f, 1480f, 2210f });
            shockwaveSlam = BuildImpact("ShockwaveSlam", 0.55f, 95f, 28f, 1.0f);
            mutationRumble = BuildTone("MutationRumble", 0.75f, 75f, 42f, 0.85f, 3.5f);
        }

        private const int SampleRate = 22050;

        private static AudioClip BuildNoiseSweep(string name, float duration, float amp, float fStart, float fEnd, bool soft)
        {
            int samples = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[samples];
            float lp = 0f;
            float phase = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)samples;
                float env = Mathf.Sin(t * Mathf.PI);
                float noise = (Random.value * 2f - 1f);
                lp = Mathf.Lerp(lp, noise, Mathf.Lerp(0.18f, 0.04f, t));
                float freq = Mathf.Lerp(fStart, fEnd, t);
                phase += freq / SampleRate;
                float tone = Mathf.Sin(phase * Mathf.PI * 2f) * (soft ? 0.25f : 0.4f);
                data[i] = Mathf.Clamp((lp * 0.8f + tone) * env * amp, -1f, 1f);
            }
            AudioClip clip = AudioClip.Create(name, samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip BuildTone(string name, float duration, float fStart, float fEnd, float amp, float decay)
        {
            int samples = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[samples];
            float phase = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)samples;
                float env = Mathf.Exp(-t * decay);
                float freq = Mathf.Lerp(fStart, fEnd, t);
                phase += freq / SampleRate;
                float s = Mathf.Sin(phase * Mathf.PI * 2f) + 0.3f * Mathf.Sin(phase * Mathf.PI * 4f);
                data[i] = Mathf.Clamp(s * env * amp * 0.65f, -1f, 1f);
            }
            AudioClip clip = AudioClip.Create(name, samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip BuildImpact(string name, float duration, float fStart, float fEnd, float amp)
        {
            int samples = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[samples];
            float phase = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)samples;
                float env = Mathf.Exp(-t * 8f);
                float freq = Mathf.Lerp(fStart, fEnd, t);
                phase += freq / SampleRate;
                float thump = Mathf.Sin(phase * Mathf.PI * 2f);
                float crack = (Random.value * 2f - 1f) * Mathf.Exp(-t * 22f) * 0.6f;
                data[i] = Mathf.Clamp((thump + crack) * env * amp, -1f, 1f);
            }
            AudioClip clip = AudioClip.Create(name, samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip BuildChord(string name, float duration, float[] freqs)
        {
            int samples = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[samples];
            float[] phases = new float[freqs.Length];
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)samples;
                float env = Mathf.Sin(Mathf.Min(1f, t * 12f) * Mathf.PI * 0.5f) * Mathf.Exp(-t * 5.2f);
                float sum = 0f;
                for (int f = 0; f < freqs.Length; f++)
                {
                    phases[f] += freqs[f] / SampleRate;
                    sum += Mathf.Sin(phases[f] * Mathf.PI * 2f);
                }
                data[i] = Mathf.Clamp((sum / freqs.Length) * env * 0.7f, -1f, 1f);
            }
            AudioClip clip = AudioClip.Create(name, samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}

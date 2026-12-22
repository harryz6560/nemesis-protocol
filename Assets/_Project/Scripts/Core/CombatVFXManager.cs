using System.Collections;
using UnityEngine;
using NemesisProtocol.Core;

namespace NemesisProtocol.Core
{
    /// <summary>
    /// Procedural VFX & juice manager (zero external textures/prefabs required).
    /// Spawns radial shockwave rings, hit sparks, ranged bursts, dodge afterimage puffs,
    /// heal spirals, projectile deflect flashes, mutation eruptions, hitstop, and camera shake.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class CombatVFXManager : MonoBehaviour
    {
        public static CombatVFXManager Instance { get; private set; }

        [Header("Scene References")]
        [SerializeField] private Transform playerTransform;
        [SerializeField] private Transform bossTransform;
        [SerializeField] private SimpleFollowCamera followCamera;
        [SerializeField] private Mesh debrisMesh;
        [SerializeField] private Mesh fissureDecalMesh;
        [SerializeField] private Material debrisMaterial;

        private Material additiveParticleMat;
        private Material ringMaterial;
        private Material slashArcMaterial;
        private Material fissureMaterial;
        private Texture2D softGlowTex;
        private Mesh discMesh;
        private Mesh slashArcMesh;
        private Coroutine hitstopCoroutine;
        private bool hitstopActive;
        private float lastArmorLvl;
        private float lastTailLvl;
        private float lastAuraLvl;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            CreateSharedResources();
        }

        private void OnEnable()
        {
            CombatEvents.OnBossDamaged += HandleBossDamaged;
            CombatEvents.OnPlayerDamaged += HandlePlayerDamaged;
            CombatEvents.OnPlayerDodged += HandlePlayerDodged;
            CombatEvents.OnPlayerAttacked += HandlePlayerAttacked;
            CombatEvents.OnPlayerHealed += HandlePlayerHealed;
            CombatEvents.OnMutationLevelChanged += HandleMutationChanged;
        }

        private void OnDisable()
        {
            CombatEvents.OnBossDamaged -= HandleBossDamaged;
            CombatEvents.OnPlayerDamaged -= HandlePlayerDamaged;
            CombatEvents.OnPlayerDodged -= HandlePlayerDodged;
            CombatEvents.OnPlayerAttacked -= HandlePlayerAttacked;
            CombatEvents.OnPlayerHealed -= HandlePlayerHealed;
            CombatEvents.OnMutationLevelChanged -= HandleMutationChanged;

            if (hitstopActive)
            {
                Time.timeScale = 1f;
                hitstopActive = false;
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;

            if (softGlowTex != null) Destroy(softGlowTex);
            if (additiveParticleMat != null) Destroy(additiveParticleMat);
            if (ringMaterial != null) Destroy(ringMaterial);
            if (slashArcMaterial != null) Destroy(slashArcMaterial);
            if (fissureMaterial != null) Destroy(fissureMaterial);
            if (discMesh != null) Destroy(discMesh);
            if (slashArcMesh != null) Destroy(slashArcMesh);
        }

        private void CreateSharedResources()
        {
            // Soft radial glow texture (64x64)
            const int size = 64;
            softGlowTex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            softGlowTex.wrapMode = TextureWrapMode.Clamp;
            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 2f - 1f;
                    float v = (y + 0.5f) / size * 2f - 1f;
                    float d = Mathf.Clamp01(Mathf.Sqrt(u * u + v * v));
                    float a = Mathf.Pow(1f - d, 2.2f);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            softGlowTex.SetPixels(pixels);
            softGlowTex.Apply();

            Shader particleShader = Shader.Find("NemesisProtocol/SoftParticle");
            if (particleShader == null)
                particleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (particleShader == null)
                particleShader = Shader.Find("Sprites/Default");

            additiveParticleMat = new Material(particleShader);
            if (additiveParticleMat.HasProperty("_BaseColor"))
                additiveParticleMat.SetColor("_BaseColor", Color.white);
            if (additiveParticleMat.HasProperty("_Softness"))
                additiveParticleMat.SetFloat("_Softness", 2.2f);
            if (additiveParticleMat.HasProperty("_SrcBlend"))
                additiveParticleMat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (additiveParticleMat.HasProperty("_DstBlend"))
                additiveParticleMat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            additiveParticleMat.renderQueue = 3000;

            ringMaterial = new Material(particleShader);
            if (ringMaterial.HasProperty("_Surface"))
                ringMaterial.SetFloat("_Surface", 1f);
            ringMaterial.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            ringMaterial.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
            ringMaterial.SetInt("_ZWrite", 0);
            ringMaterial.renderQueue = 3001;

            discMesh = CreateRingMesh(40, 0.78f, 1.0f);
            slashArcMesh = CreateSlashArcMesh(24, 140f, 0.65f, 1.0f);

            Shader slashShader = Shader.Find("NemesisProtocol/SlashArc");
            if (slashShader == null) slashShader = particleShader;
            slashArcMaterial = new Material(slashShader);

            Shader fissureShader = Shader.Find("NemesisProtocol/CrackedFissure");
            if (fissureShader == null) fissureShader = particleShader;
            fissureMaterial = new Material(fissureShader);
        }

        public void SpawnFissureAndDebris(Vector3 position, float radius, Color color, int debrisCount = 12)
        {
            if (fissureDecalMesh != null && fissureMaterial != null)
            {
                GameObject decal = new GameObject("VFX_CrackedFissure");
                decal.transform.position = new Vector3(position.x, 0.08f, position.z);
                decal.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                decal.AddComponent<MeshFilter>().sharedMesh = fissureDecalMesh;
                MeshRenderer mr = decal.AddComponent<MeshRenderer>();
                mr.sharedMaterial = fissureMaterial;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                StartCoroutine(AnimateFissure(decal, mr, radius, color, 2.2f));
            }

            if (debrisMesh != null && debrisMaterial != null)
            {
                for (int i = 0; i < debrisCount; i++)
                {
                    float a = Random.Range(0f, Mathf.PI * 2f);
                    float dist = Random.Range(0.8f, radius * 0.65f);
                    Vector3 spawn = new Vector3(position.x + Mathf.Cos(a) * dist, 0.35f, position.z + Mathf.Sin(a) * dist);
                    GameObject rock = new GameObject("VFX_Debris");
                    rock.transform.position = spawn;
                    rock.transform.rotation = Random.rotation;
                    rock.transform.localScale = Vector3.one * Random.Range(0.45f, 1.15f);
                    rock.AddComponent<MeshFilter>().sharedMesh = debrisMesh;
                    rock.AddComponent<MeshRenderer>().sharedMaterial = debrisMaterial;
                    Rigidbody rb = rock.AddComponent<Rigidbody>();
                    rb.linearVelocity = new Vector3(Mathf.Cos(a) * Random.Range(2f, 7f), Random.Range(6f, 13f), Mathf.Sin(a) * Random.Range(2f, 7f));
                    rb.angularVelocity = Random.insideUnitSphere * 8f;
                    Destroy(rock, Random.Range(1.1f, 1.8f));
                }
            }
        }

        private IEnumerator AnimateFissure(GameObject go, MeshRenderer mr, float radius, Color color, float duration)
        {
            MaterialPropertyBlock mpb = new MaterialPropertyBlock();
            int colorId = Shader.PropertyToID("_BaseColor");
            float elapsed = 0f;
            while (elapsed < duration && go != null)
            {
                float t = elapsed / duration;
                float expand = Mathf.Lerp(0.35f, radius, 1f - Mathf.Pow(1f - Mathf.Min(1f, t * 4f), 3f));
                go.transform.localScale = new Vector3(expand, 1f, expand);
                Color c = color * 1.45f;
                c.a = Mathf.Clamp01(1f - Mathf.Pow(t, 1.6f));
                mpb.SetColor(colorId, c);
                mr.SetPropertyBlock(mpb);
                elapsed += Time.deltaTime;
                yield return null;
            }
            if (go != null) Destroy(go);
        }

        private static Mesh CreateSlashArcMesh(int segments, float arcDegrees, float innerRadius, float outerRadius)
        {
            Mesh mesh = new Mesh();
            Vector3[] verts = new Vector3[(segments + 1) * 2];
            Vector2[] uvs = new Vector2[(segments + 1) * 2];
            int[] tris = new int[segments * 6];
            float startRad = -arcDegrees * 0.5f * Mathf.Deg2Rad;
            float spanRad = arcDegrees * Mathf.Deg2Rad;

            for (int i = 0; i <= segments; i++)
            {
                float u = i / (float)segments;
                float a = startRad + spanRad * u;
                float x = Mathf.Sin(a);
                float z = Mathf.Cos(a);
                float widthTaper = Mathf.Sin(u * Mathf.PI);
                float rIn = Mathf.Lerp(outerRadius, innerRadius, widthTaper);

                verts[i * 2] = new Vector3(x * rIn, 0f, z * rIn);
                verts[i * 2 + 1] = new Vector3(x * outerRadius, 0f, z * outerRadius);
                uvs[i * 2] = new Vector2(u, 0f);
                uvs[i * 2 + 1] = new Vector2(u, 1f);
            }

            for (int i = 0; i < segments; i++)
            {
                int t = i * 6;
                int a = i * 2;
                tris[t + 0] = a;
                tris[t + 1] = a + 3;
                tris[t + 2] = a + 1;
                tris[t + 3] = a;
                tris[t + 4] = a + 2;
                tris[t + 5] = a + 3;
            }

            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            return mesh;
        }

        public void PlaySlashArc(Vector3 position, Quaternion rotation, float scale, Color color, float duration = 0.24f)
        {
            if (slashArcMesh == null || slashArcMaterial == null)
                return;

            GameObject go = new GameObject("VFX_SlashArc");
            go.transform.position = position;
            go.transform.rotation = rotation;
            go.transform.localScale = Vector3.one * scale;

            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = slashArcMesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = slashArcMaterial;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            StartCoroutine(AnimateSlashArc(go, mr, rotation, scale, color, duration));
        }

        private IEnumerator AnimateSlashArc(GameObject go, MeshRenderer mr, Quaternion baseRot, float baseScale, Color color, float duration)
        {
            MaterialPropertyBlock mpb = new MaterialPropertyBlock();
            int colorId = Shader.PropertyToID("_BaseColor");
            float elapsed = 0f;

            while (elapsed < duration && go != null)
            {
                float t = elapsed / duration;
                go.transform.rotation = baseRot * Quaternion.Euler(0f, Mathf.Lerp(-48f, 52f, t), 0f);
                go.transform.localScale = Vector3.one * (baseScale * Mathf.Lerp(0.85f, 1.18f, t));

                Color c = color * 2.2f;
                c.a = Mathf.Clamp01(1f - t * t);
                mpb.SetColor(colorId, c);
                mr.SetPropertyBlock(mpb);

                elapsed += Time.deltaTime;
                yield return null;
            }

            if (go != null)
                Destroy(go);
        }

        private static Mesh CreateRingMesh(int segments, float innerRadius, float outerRadius)
        {
            Mesh mesh = new Mesh();
            Vector3[] verts = new Vector3[segments * 2];
            int[] tris = new int[segments * 6];
            for (int i = 0; i < segments; i++)
            {
                float a = (i / (float)segments) * Mathf.PI * 2f;
                float cos = Mathf.Cos(a);
                float sin = Mathf.Sin(a);
                verts[i * 2] = new Vector3(cos * innerRadius, 0f, sin * innerRadius);
                verts[i * 2 + 1] = new Vector3(cos * outerRadius, 0f, sin * outerRadius);

                int next = (i + 1) % segments;
                int t = i * 6;
                tris[t + 0] = i * 2;
                tris[t + 1] = next * 2 + 1;
                tris[t + 2] = i * 2 + 1;
                tris[t + 3] = i * 2;
                tris[t + 4] = next * 2;
                tris[t + 5] = next * 2 + 1;
            }
            mesh.vertices = verts;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            return mesh;
        }

        private void HandleBossDamaged(float amount, bool isRanged)
        {
            Vector3 pos = bossTransform != null ? bossTransform.position + Vector3.up * 2.4f : Vector3.up * 2f;
            Color sparkColor = isRanged ? new Color(0.1f, 0.95f, 1f) : new Color(1f, 0.85f, 0.45f);
            SpawnBurst(pos, sparkColor, isRanged ? 16 : 24, isRanged ? 9f : 12f, 0.45f, 0.35f);

            if (!isRanged && amount >= 15f)
            {
                TriggerHitstop(0.03f);
                TriggerCameraShake(0.28f, 0.16f);
            }
            else
            {
                TriggerCameraShake(0.12f, 0.1f);
            }
        }

        private void HandlePlayerDamaged(float amount)
        {
            Vector3 pos = playerTransform != null ? playerTransform.position + Vector3.up * 1.1f : Vector3.up;
            SpawnBurst(pos, new Color(1f, 0.18f, 0.15f), 22, 10f, 0.5f, 0.3f);
            TriggerHitstop(0.04f);
            TriggerCameraShake(0.45f, 0.25f);
        }

        private void HandlePlayerDodged(DodgeDirection dir)
        {
            if (playerTransform == null)
                return;

            SpawnBurst(playerTransform.position + Vector3.up * 0.4f, new Color(0.65f, 0.78f, 1f, 0.75f), 14, 4.5f, 0.4f, 0.45f);
        }

        private void HandlePlayerAttacked(bool isRanged)
        {
            if (playerTransform == null)
                return;

            if (isRanged)
            {
                Vector3 muzzle = playerTransform.position + playerTransform.forward * 1.0f + Vector3.up * 1.2f;
                SpawnBurst(muzzle, new Color(0.0f, 0.95f, 1.0f), 12, 6f, 0.22f, 0.28f);
            }
            else
            {
                Vector3 slashPos = playerTransform.position + Vector3.up * 1.15f;
                Quaternion slashRot = playerTransform.rotation * Quaternion.Euler(0f, 0f, -18f);
                PlaySlashArc(slashPos, slashRot, 3.0f, new Color(0.25f, 0.92f, 1.0f), 0.24f);
                SpawnBurst(slashPos + playerTransform.forward * 1.6f, new Color(0.55f, 0.92f, 1f), 10, 6.5f, 0.25f, 0.25f);
            }
        }

        private void HandlePlayerHealed(float normalizedHp)
        {
            if (playerTransform == null)
                return;

            SpawnBurst(playerTransform.position + Vector3.up * 0.9f, new Color(1f, 0.25f, 0.38f), 28, 4.5f, 0.85f, 0.32f, riseUpward: true);
            SpawnShockwaveRing(playerTransform.position + Vector3.up * 0.12f, 3.2f, new Color(1f, 0.25f, 0.38f), 0.55f);
        }

        private void HandleMutationChanged(MutationType type, float level)
        {
            if (bossTransform == null)
                return;

            // Fire dramatic eruption burst when a mutation crosses 0.55 or 0.95 upward
            float prev = type == MutationType.ObsidianArmor ? lastArmorLvl
                : type == MutationType.HunterTailIK ? lastTailLvl
                : lastAuraLvl;

            if (type == MutationType.ObsidianArmor) lastArmorLvl = level;
            else if (type == MutationType.HunterTailIK) lastTailLvl = level;
            else lastAuraLvl = level;

            if ((prev < 0.5f && level >= 0.5f) || (prev < 0.95f && level >= 0.95f))
            {
                Color color = type == MutationType.ObsidianArmor ? new Color(1f, 0.42f, 0.17f)
                    : type == MutationType.HunterTailIK ? new Color(1f, 0.23f, 0.19f)
                    : new Color(0.69f, 0.15f, 1f);

                SpawnShockwaveRing(bossTransform.position + Vector3.up * 0.2f, 12f, color, 0.7f);
                SpawnBurst(bossTransform.position + Vector3.up * 2.5f, color, 40, 14f, 0.9f, 0.55f, riseUpward: true);
                TriggerCameraShake(0.35f, 0.35f);
            }
        }

        public void PlayShockwave(Vector3 position, float radius, Color color)
        {
            SpawnShockwaveRing(new Vector3(position.x, 0.16f, position.z), radius * 1.4f, color, 0.55f);
            SpawnFissureAndDebris(position, radius * 1.15f, color, 14);
            SpawnBurst(new Vector3(position.x, 0.6f, position.z), color, 42, 16f, 0.75f, 0.6f, riseUpward: true);
            TriggerCameraShake(0.65f, 0.35f);
        }

        public void PlayAegisReflect(Vector3 position)
        {
            SpawnShockwaveRing(position, 4.5f, new Color(1f, 0.5f, 0.15f), 0.35f);
            SpawnBurst(position, new Color(1f, 0.65f, 0.2f), 26, 12f, 0.45f, 0.35f);
            TriggerCameraShake(0.25f, 0.15f);
        }

        public void PlayTailSweepVFX(Vector3 bossPos, float radius)
        {
            SpawnShockwaveRing(new Vector3(bossPos.x, 0.9f, bossPos.z), radius, new Color(1f, 0.2f, 0.18f), 0.38f);
            SpawnBurst(bossPos + Vector3.up * 1.3f, new Color(1f, 0.23f, 0.19f), 24, 14f, 0.4f, 0.45f);
        }

        public void PlayPounceLanding(Vector3 bossPos)
        {
            SpawnShockwaveRing(new Vector3(bossPos.x, 0.15f, bossPos.z), 7.5f, new Color(0.55f, 0.85f, 1f), 0.45f);
            SpawnBurst(bossPos + Vector3.up * 0.4f, new Color(0.75f, 0.82f, 0.95f), 26, 10f, 0.55f, 0.5f);
            TriggerCameraShake(0.45f, 0.25f);
        }

        public void TriggerCameraShake(float amplitude, float duration)
        {
            if (followCamera != null)
            {
                followCamera.AddShake(amplitude, duration);
            }
        }

        public void TriggerHitstop(float duration)
        {
            if (hitstopActive)
                return;

            if (hitstopCoroutine != null)
                StopCoroutine(hitstopCoroutine);

            hitstopCoroutine = StartCoroutine(HitstopRoutine(duration));
        }

        private IEnumerator HitstopRoutine(float duration)
        {
            hitstopActive = true;
            Time.timeScale = 0.08f;
            yield return new WaitForSecondsRealtime(duration);
            Time.timeScale = 1f;
            hitstopActive = false;
            hitstopCoroutine = null;
        }

        private void SpawnBurst(Vector3 pos, Color color, int count, float speed, float lifetime, float size, bool riseUpward = false)
        {
            if (additiveParticleMat == null)
                return;

            GameObject go = new GameObject("VFX_Burst");
            go.transform.position = pos;

            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.duration = 0.2f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.55f, lifetime);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.4f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.5f, size * 1.25f);
            main.startColor = color;
            main.gravityModifier = riseUpward ? -0.45f : 0.7f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = count;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.45f;

            var colorOverLife = ps.colorOverLifetime;
            colorOverLife.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(color * 1.6f, 0f), new GradientColorKey(color * 0.4f, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            colorOverLife.color = g;

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));

            ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.material = additiveParticleMat;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            ps.Play();
            Destroy(go, lifetime + 0.4f);
        }

        private void SpawnShockwaveRing(Vector3 pos, float maxRadius, Color color, float duration)
        {
            if (discMesh == null || ringMaterial == null)
                return;

            GameObject go = new GameObject("VFX_ShockwaveRing");
            go.transform.position = pos;

            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = discMesh;

            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = ringMaterial;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            StartCoroutine(AnimateRing(go, mr, maxRadius, color, duration));
        }

        private IEnumerator AnimateRing(GameObject go, MeshRenderer mr, float maxRadius, Color color, float duration)
        {
            MaterialPropertyBlock mpb = new MaterialPropertyBlock();
            int colorId = Shader.PropertyToID("_BaseColor");
            int legacyColorId = Shader.PropertyToID("_Color");
            float elapsed = 0f;

            while (elapsed < duration && go != null)
            {
                float t = elapsed / duration;
                float eased = 1f - Mathf.Pow(1f - t, 3f);
                float scale = Mathf.Lerp(0.4f, maxRadius, eased);
                go.transform.localScale = new Vector3(scale, 1f, scale);

                Color c = color * 1.45f;
                c.a = Mathf.Clamp01(1f - t);
                mpb.SetColor(colorId, c);
                mpb.SetColor(legacyColorId, c);
                mr.SetPropertyBlock(mpb);

                elapsed += Time.deltaTime;
                yield return null;
            }

            if (go != null)
                Destroy(go);
        }
    }
}

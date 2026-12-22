using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Unity.MLAgents;
using Unity.MLAgents.Actuators;
using Unity.MLAgents.Policies;
using Unity.InferenceEngine;
using NemesisProtocol.AI;
using NemesisProtocol.Boss;
using NemesisProtocol.Core;
using NemesisProtocol.Player;
using NemesisProtocol.UI;

namespace NemesisProtocol.EditorTools
{
    /// <summary>
    /// Master one-click builder for NEMESIS PROTOCOL:
    /// Generates sculpted organic dragon & hunter meshes (with real Blendshapes!), Gothic ruin kit,
    /// procedural PBR scale & stone textures, Night Storm Skybox, URP Bloom/ACES/Vignette post-processing,
    /// flickering ember braziers, drifting ash, mesh slash arcs, procedural audio + dynamic drone,
    /// stamina & Crimson Flasks, Title & Pause menus, [TAB] neural telemetry + heatmap, and DNA sharing.
    /// </summary>
    public static class NemesisGrayboxBuilder
    {
        private const string ScenesFolder = "Assets/_Project/Scenes";
        private const string PrefabsFolder = "Assets/_Project/Prefabs";
        private const string MaterialsFolder = "Assets/_Project/Materials";
        private const string ProjectilePrefabPath = PrefabsFolder + "/CrossbowBolt.prefab";
        private const string TrainedModelPath = "Assets/_Project/Models/VexarionDragon.onnx";
        private const string VolumeProfilePath = ProceduralArtGenerator.ArtRoot + "/ColosseumVolumeProfile.asset";

        private const float ArenaRadius = 45f;
        private const float ArenaSpacing = 140f;

        private static readonly string[] BossActionNames =
        {
            "IdleOrStrafe",
            "ClawSwipe",
            "CrushingBite",
            "WingedPounce",
            "TailWhipSweep",
            "ObsidianAegis"
        };

        private static readonly string[] MutationNames =
        {
            "Obsidian Armor",
            "Hunter Tail IK",
            "Kinetic Fissure Aura"
        };

        [MenuItem("Tools/Nemesis Protocol/Build Colosseum (Playable — Full VFX & AI)")]
        public static void BuildPlayableScene()
        {
            BuildScene(trainingMode: false, arenaCount: 1, scenePath: ScenesFolder + "/Colosseum.unity");
        }

        [MenuItem("Tools/Nemesis Protocol/Build Colosseum (Training — 1 Arena)")]
        public static void BuildTrainingSceneSingle()
        {
            BuildScene(trainingMode: true, arenaCount: 1, scenePath: ScenesFolder + "/Colosseum_Training.unity");
        }

        [MenuItem("Tools/Nemesis Protocol/Build Colosseum (Training — 4x Parallel)")]
        public static void BuildTrainingSceneMulti()
        {
            BuildScene(trainingMode: true, arenaCount: 4, scenePath: ScenesFolder + "/Colosseum_Training_4x.unity");
        }

        private struct MaterialPalette
        {
            public Material skybox;
            public Material floor;
            public Material dragon;
            public Material dragonWing;
            public Material dragonCore;
            public Material dragonEye;
            public Material hunterArmor;
            public Material hunterCloak;
            public Material hunterBlade;
            public Material stone;
            public Material darkStone;
            public Material projectile;
            public Material tail;
            public Material aegis;
            public Material flameParticle;
            public Material ashParticle;
            public Material brazierMetal;
        }

        private struct PlayerRefs
        {
            public GameObject root;
            public HealthComponent health;
            public PlayerController controller;
        }

        private struct BossRefs
        {
            public GameObject root;
            public HealthComponent health;
            public BossCombatController combat;
            public HabitTracker habitTracker;
            public BossAgent agent;
        }

        private static void BuildScene(bool trainingMode, int arenaCount, string scenePath)
        {
            EnsureFolder(ScenesFolder);
            EnsureFolder(PrefabsFolder);
            EnsureFolder(MaterialsFolder);

            ProceduralArtGenerator.ArtBundle art = ProceduralArtGenerator.GenerateOrLoadAll();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            MaterialPalette mats = CreateOrLoadPalette(art);
            GameObject projectilePrefab = CreateOrUpdateProjectilePrefab(mats.projectile);

            ConfigureAtmosphereAndLighting(mats.skybox);
            BuildPostProcessingVolume();

            PlayerRefs primaryPlayer = default;
            BossRefs primaryBoss = default;
            Renderer primaryFloorRenderer = null;

            for (int i = 0; i < arenaCount; i++)
            {
                Vector3 origin = arenaCount == 1
                    ? Vector3.zero
                    : new Vector3((i % 2) * ArenaSpacing, 0f, (i / 2) * ArenaSpacing);

                GameObject arenaRoot = new GameObject(arenaCount == 1 ? "SunkenColosseum" : $"SunkenColosseum_{i:00}");
                arenaRoot.transform.position = origin;

                Renderer floorRenderer = BuildArena(arenaRoot.transform, art, mats, includeAmbience: i == 0);
                PlayerRefs player = BuildPlayer(arenaRoot.transform, origin, art, mats, projectilePrefab);
                BossRefs boss = BuildBoss(arenaRoot.transform, origin, art, mats, player, trainingMode);

                SetRef(player.controller, "lockOnTarget", boss.root.transform);
                SetRef(player.controller, "arenaCenter", arenaRoot.transform);
                SetFloat(player.controller, "arenaRadius", ArenaRadius - 1.5f);

                TrainingDummyBot dummyBot = BuildTrainingBot(arenaRoot.transform, player, boss.root.transform, trainingMode);
                SetRef(boss.agent, "trainingDummyBot", dummyBot);

                if (i == 0)
                {
                    primaryPlayer = player;
                    primaryBoss = boss;
                    primaryFloorRenderer = floorRenderer;
                }
            }

            SimpleFollowCamera cam = BuildCamera(primaryPlayer.root.transform, primaryBoss.root.transform, primaryBoss.root.transform.parent);
            BuildManagers(primaryPlayer.root.transform, primaryBoss.root.transform, cam, art, mats.stone);
            BuildUI(primaryPlayer.health, primaryBoss.health, primaryPlayer.controller, primaryBoss.agent, primaryBoss.habitTracker, primaryFloorRenderer, showTitleScreen: !trainingMode);

            EditorSceneManager.SaveScene(scene, scenePath);
            AddSceneToBuildSettings(scenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            string label = trainingMode
                ? $"Training ({arenaCount}x parallel)"
                : (AssetDatabase.LoadAssetAtPath<ModelAsset>(TrainedModelPath) != null
                    ? "Playable (Trained ONNX Brain + OnlineAdapter + Full VFX & Audio)"
                    : "Playable (Habit-Reading Heuristic AI + OnlineAdapter + Full VFX & Audio)");
            Debug.Log($"[Nemesis Protocol] Built {label} scene at {scenePath}. Press Play to enter the Sunken Colosseum!");
        }

        private static MaterialPalette CreateOrLoadPalette(ProceduralArtGenerator.ArtBundle art)
        {
            Material skyMat = GetOrCreateShaderMaterial(MaterialsFolder + "/M_NightStormSkybox.mat", "NemesisProtocol/NightStormSkybox", Color.black);
            Material dragonMat = GetOrCreateShaderMaterial(MaterialsFolder + "/M_DragonObsidian.mat", "NemesisProtocol/DragonObsidian", new Color(0.11f, 0.11f, 0.15f));
            if (dragonMat.HasProperty("_BaseMap")) dragonMat.SetTexture("_BaseMap", art.scaleAlbedo);
            if (dragonMat.HasProperty("_NormalMap")) dragonMat.SetTexture("_NormalMap", art.scaleNormal);
            if (dragonMat.HasProperty("_FissureMask")) dragonMat.SetTexture("_FissureMask", art.scaleFissureMask);

            Material stoneMat = GetOrCreateUrpLitMaterial(MaterialsFolder + "/M_StonePillar.mat", new Color(0.32f, 0.31f, 0.36f), smoothness: 0.22f);
            if (stoneMat.HasProperty("_BaseMap")) stoneMat.SetTexture("_BaseMap", art.stoneAlbedo);
            if (stoneMat.HasProperty("_BumpMap")) { stoneMat.SetTexture("_BumpMap", art.stoneNormal); stoneMat.EnableKeyword("_NORMALMAP"); }

            Material darkStoneMat = GetOrCreateUrpLitMaterial(MaterialsFolder + "/M_DarkStone.mat", new Color(0.17f, 0.17f, 0.22f), smoothness: 0.28f);
            if (darkStoneMat.HasProperty("_BaseMap")) darkStoneMat.SetTexture("_BaseMap", art.stoneAlbedo);
            if (darkStoneMat.HasProperty("_BumpMap")) { darkStoneMat.SetTexture("_BumpMap", art.stoneNormal); darkStoneMat.EnableKeyword("_NORMALMAP"); }

            Material floorMat = GetOrCreateShaderMaterial(MaterialsFolder + "/M_ArenaHeatmap.mat", "NemesisProtocol/ArenaHeatmap", new Color(0.38f, 0.39f, 0.46f));
            if (floorMat.HasProperty("_ArenaRadius")) floorMat.SetFloat("_ArenaRadius", ArenaRadius);
            if (floorMat.HasProperty("_BaseMap")) floorMat.SetTexture("_BaseMap", art.stoneAlbedo);
            if (floorMat.HasProperty("_NormalMap")) floorMat.SetTexture("_NormalMap", art.stoneNormal);
            if (floorMat.HasProperty("_RuneColor")) floorMat.SetColor("_RuneColor", new Color(0f, 0.92f, 1.2f));

            Material wingMat = GetOrCreateUrpLitMaterial(MaterialsFolder + "/M_DragonWing.mat", new Color(0.85f, 0.72f, 0.68f), smoothness: 0.34f);
            if (wingMat.HasProperty("_BaseMap")) wingMat.SetTexture("_BaseMap", art.wingAlbedo);
            if (wingMat.HasProperty("_BumpMap")) { wingMat.SetTexture("_BumpMap", art.wingNormal); wingMat.EnableKeyword("_NORMALMAP"); }

            Material bladeMat = GetOrCreateUrpLitMaterial(MaterialsFolder + "/M_HunterBlade.mat", Color.white, emissive: true, emissionIntensity: 2.2f, metallic: 0.90f, smoothness: 0.88f);
            if (bladeMat.HasProperty("_BaseMap")) bladeMat.SetTexture("_BaseMap", art.bladeAlbedo);
            if (bladeMat.HasProperty("_EmissionMap")) bladeMat.SetTexture("_EmissionMap", art.bladeAlbedo);

            Material aegisMat = GetOrCreateShaderMaterial(MaterialsFolder + "/M_ObsidianAegis.mat", "NemesisProtocol/ObsidianAegisShield", new Color(1.0f, 0.48f, 0.16f));

            return new MaterialPalette
            {
                skybox = skyMat,
                floor = floorMat,
                dragon = dragonMat,
                dragonWing = wingMat,
                dragonCore = GetOrCreateUrpLitMaterial(MaterialsFolder + "/M_DragonCore.mat", new Color(0.0f, 0.94f, 1.0f), emissive: true, emissionIntensity: 5.5f),
                dragonEye = GetOrCreateUrpLitMaterial(MaterialsFolder + "/M_DragonEye.mat", new Color(0.1f, 0.94f, 1.0f), emissive: true, emissionIntensity: 6.5f),
                hunterArmor = GetOrCreateUrpLitMaterial(MaterialsFolder + "/M_HunterArmor.mat", new Color(0.32f, 0.35f, 0.42f), metallic: 0.82f, smoothness: 0.65f),
                hunterCloak = GetOrCreateUrpLitMaterial(MaterialsFolder + "/M_HunterCloak.mat", new Color(0.36f, 0.06f, 0.08f), smoothness: 0.18f),
                hunterBlade = bladeMat,
                stone = stoneMat,
                darkStone = darkStoneMat,
                projectile = GetOrCreateUrpLitMaterial(MaterialsFolder + "/M_CrossbowBolt.mat", new Color(0.0f, 0.94f, 1.0f), emissive: true, emissionIntensity: 5.2f),
                tail = GetOrCreateUrpLitMaterial(MaterialsFolder + "/M_HunterTail.mat", new Color(1.0f, 0.22f, 0.18f), emissive: true, emissionIntensity: 4.6f),
                aegis = aegisMat,
                brazierMetal = GetOrCreateUrpLitMaterial(MaterialsFolder + "/M_BrazierMetal.mat", new Color(0.18f, 0.16f, 0.15f), metallic: 0.88f, smoothness: 0.50f),
                flameParticle = GetOrCreateParticleMaterial(MaterialsFolder + "/M_FlameParticle.mat", additive: true, art.softParticle),
                ashParticle = GetOrCreateParticleMaterial(MaterialsFolder + "/M_AshParticle.mat", additive: false, art.softParticle)
            };
        }

        private static void ConfigureAtmosphereAndLighting(Material skyboxMat)
        {
            RenderSettings.skybox = skyboxMat;

            GameObject moonObj = new GameObject("Moonlight_Key");
            Light moon = moonObj.AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.color = new Color(0.76f, 0.86f, 1.0f);
            moon.intensity = 1.9f;
            moon.shadows = LightShadows.Soft;
            moonObj.transform.rotation = Quaternion.Euler(42f, -36f, 0f);

            GameObject rimObj = new GameObject("Canyon_RimLight");
            Light rim = rimObj.AddComponent<Light>();
            rim.type = LightType.Directional;
            rim.color = new Color(1.0f, 0.52f, 0.28f);
            rim.intensity = 0.55f;
            rim.shadows = LightShadows.None;
            rimObj.transform.rotation = Quaternion.Euler(20f, 142f, 0f);

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.16f, 0.21f, 0.34f);
            RenderSettings.ambientEquatorColor = new Color(0.14f, 0.13f, 0.19f);
            RenderSettings.ambientGroundColor = new Color(0.05f, 0.04f, 0.06f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.04f, 0.05f, 0.09f);
            RenderSettings.fogDensity = 0.0072f;
        }

        private static void BuildPostProcessingVolume()
        {
            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, VolumeProfilePath);
            }

            if (!profile.TryGet(out Bloom bloom)) bloom = profile.Add<Bloom>(true);
            bloom.active = true;
            bloom.threshold.Override(1.08f);
            bloom.intensity.Override(0.45f);
            bloom.scatter.Override(0.62f);

            if (!profile.TryGet(out Tonemapping tone)) tone = profile.Add<Tonemapping>(true);
            tone.active = true;
            tone.mode.Override(TonemappingMode.ACES);

            if (!profile.TryGet(out ColorAdjustments colorAdj)) colorAdj = profile.Add<ColorAdjustments>(true);
            colorAdj.active = true;
            colorAdj.postExposure.Override(0.22f);
            colorAdj.contrast.Override(14f);
            colorAdj.saturation.Override(12f);

            if (!profile.TryGet(out Vignette vig)) vig = profile.Add<Vignette>(true);
            vig.active = true;
            vig.intensity.Override(0.28f);
            vig.smoothness.Override(0.45f);

            EditorUtility.SetDirty(profile);

            GameObject volObj = new GameObject("GlobalPostProcessVolume");
            Volume volume = volObj.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 1f;
            volume.profile = profile;
        }

        private static Renderer BuildArena(Transform parent, ProceduralArtGenerator.ArtBundle art, MaterialPalette mats, bool includeAmbience)
        {
            // Solid flat BoxCollider slab — top face EXACTLY at y = 0.0f
            GameObject floorColliderObj = new GameObject("ColosseumFloorCollider");
            floorColliderObj.transform.SetParent(parent, false);
            floorColliderObj.transform.localPosition = new Vector3(0f, -2.0f, 0f);
            BoxCollider floorBox = floorColliderObj.AddComponent<BoxCollider>();
            floorBox.size = new Vector3(132f, 4.0f, 132f);

            // Visual circular floor (collider removed)
            GameObject floorVisual = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            floorVisual.name = "ColosseumFloor";
            floorVisual.transform.SetParent(parent, false);
            floorVisual.transform.localPosition = new Vector3(0f, -0.05f, 0f);
            floorVisual.transform.localScale = new Vector3((ArenaRadius + 4f) * 2f, 0.05f, (ArenaRadius + 4f) * 2f);
            Object.DestroyImmediate(floorVisual.GetComponent<Collider>());
            Renderer floorRenderer = floorVisual.GetComponent<Renderer>();
            floorRenderer.sharedMaterial = mats.floor;

            // Outer stone foundation
            GameObject apron = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            apron.name = "AmphitheaterBase";
            apron.transform.SetParent(parent, false);
            apron.transform.localPosition = new Vector3(0f, -0.6f, 0f);
            apron.transform.localScale = new Vector3(150f, 0.5f, 150f);
            Object.DestroyImmediate(apron.GetComponent<Collider>());
            apron.GetComponent<Renderer>().sharedMaterial = mats.darkStone;

            // 16 fluted broken Gothic columns + pointed archways + overlapping perimeter walls + tiered seating
            const int segments = 16;
            for (int i = 0; i < segments; i++)
            {
                float angle = i * (Mathf.PI * 2f / segments);
                float deg = -angle * Mathf.Rad2Deg;
                Vector3 radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));

                float heightScale = (i % 3 == 0) ? 1.25f : (i % 2 == 0) ? 0.96f : 0.72f;
                GameObject pillar = CreateMeshObject($"FlutedPillar_{i:00}", art.flutedPillar, mats.stone, parent,
                    radial * (ArenaRadius + 1.2f), Quaternion.Euler(0f, deg + (i * 23f), (i % 5 == 0) ? 2.2f : 0f),
                    new Vector3(1.1f, heightScale, 1.1f));
                MeshCollider pCol = pillar.AddComponent<MeshCollider>();
                pCol.convex = true;

                // Pointed Gothic archways spanning pairs of taller columns
                if (i % 2 == 0)
                {
                    float nextAngle = (i + 1) * (Mathf.PI * 2f / segments);
                    float midA = (angle + nextAngle) * 0.5f;
                    Vector3 midDir = new Vector3(Mathf.Cos(midA), 0f, Mathf.Sin(midA));
                    CreateMeshObject($"GothicArch_{i:00}", art.gothicArch, mats.stone, parent,
                        midDir * (ArenaRadius + 1.5f) + Vector3.up * 8.4f,
                        Quaternion.Euler(0f, -midA * Mathf.Rad2Deg, 0f), Vector3.one);
                }

                // Overlapping solid containment walls
                float wallMidA = angle + (Mathf.PI / segments);
                Vector3 wallDir = new Vector3(Mathf.Cos(wallMidA), 0f, Mathf.Sin(wallMidA));
                GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                wall.name = $"ArenaWall_{i:00}";
                wall.transform.SetParent(parent, false);
                wall.transform.localPosition = wallDir * (ArenaRadius + 1.4f) + Vector3.up * 2.1f;
                wall.transform.localRotation = Quaternion.Euler(0f, -wallMidA * Mathf.Rad2Deg, 0f);
                wall.transform.localScale = new Vector3(2.4f, 4.4f, 22f);
                wall.GetComponent<Renderer>().sharedMaterial = mats.darkStone;

                // Outer tiered colosseum amphitheater rings
                for (int tier = 0; tier < 2; tier++)
                {
                    GameObject seat = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    seat.name = $"Tier{tier + 1}_{i:00}";
                    seat.transform.SetParent(parent, false);
                    float tr = ArenaRadius + 8.0f + tier * 8.0f;
                    float th = 4.6f + tier * 5.8f;
                    seat.transform.localPosition = wallDir * tr + Vector3.up * (th * 0.5f);
                    seat.transform.localRotation = Quaternion.Euler(0f, -wallMidA * Mathf.Rad2Deg, 0f);
                    seat.transform.localScale = new Vector3(7.6f, th, 28f + tier * 5f);
                    Object.DestroyImmediate(seat.GetComponent<Collider>());
                    seat.GetComponent<Renderer>().sharedMaterial = tier == 0 ? mats.darkStone : mats.stone;
                }

                // 8 sculpted Gothic ember braziers with flickering firelights
                if (i % 2 == 1)
                {
                    BuildBrazier(parent, radial * (ArenaRadius - 3.0f), art.brazierBowl, mats, includeLight: includeAmbience);
                }
            }

            // Ground rolling mist + ambient drifting ash/embers
            if (includeAmbience)
            {
                BuildAmbientAsh(parent, mats.ashParticle);
                BuildGroundMist(parent, mats.ashParticle);
            }

            return floorRenderer;
        }

        private static void BuildGroundMist(Transform parent, Material mistMat)
        {
            GameObject go = new GameObject("GroundMist");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0.9f, 0f);

            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 10f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(7f, 12f);
            main.startColor = new Color(0.30f, 0.38f, 0.54f, 0.045f);
            main.maxParticles = 38;
            main.prewarm = true;

            var emission = ps.emission;
            emission.rateOverTime = 5f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = ArenaRadius * 0.85f;
            shape.rotation = new Vector3(90f, 0f, 0f);

            ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
            r.material = mistMat;
            r.shadowCastingMode = ShadowCastingMode.Off;
        }

        private static void BuildBrazier(Transform parent, Vector3 localPos, Mesh bowlMesh, MaterialPalette mats, bool includeLight)
        {
            GameObject brazier = new GameObject("GothicBrazier");
            brazier.transform.SetParent(parent, false);
            brazier.transform.localPosition = localPos;

            CreateMeshObject("BrazierBody", bowlMesh, mats.brazierMetal, brazier.transform, Vector3.zero, Quaternion.identity, Vector3.one);

            GameObject flameObj = new GameObject("Flame");
            flameObj.transform.SetParent(brazier.transform, false);
            flameObj.transform.localPosition = new Vector3(0f, 2.35f, 0f);
            ParticleSystem ps = flameObj.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.65f, 1.35f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.6f, 3.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.55f, 1.15f);
            main.startColor = new Color(1f, 0.45f, 0.12f, 0.95f);
            main.gravityModifier = -0.3f;
            var emission = ps.emission;
            emission.rateOverTime = 28f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.radius = 0.65f;
            shape.angle = 18f;
            var colorOverLife = ps.colorOverLifetime;
            colorOverLife.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.8f, 0.25f), 0f), new GradientColorKey(new Color(0.95f, 0.14f, 0.04f), 1f) },
                new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0f, 1f) });
            colorOverLife.color = g;
            ParticleSystemRenderer r = flameObj.GetComponent<ParticleSystemRenderer>();
            r.material = mats.flameParticle;
            r.shadowCastingMode = ShadowCastingMode.Off;

            if (includeLight)
            {
                GameObject lightObj = new GameObject("FireLight");
                lightObj.transform.SetParent(brazier.transform, false);
                lightObj.transform.localPosition = new Vector3(0f, 3.4f, 0f);
                Light pt = lightObj.AddComponent<Light>();
                pt.type = LightType.Point;
                pt.color = new Color(1f, 0.48f, 0.16f);
                pt.intensity = 28f;
                pt.range = 28f;
                pt.shadows = LightShadows.None;
                lightObj.AddComponent<BrazierFlicker>();
            }
        }

        private static void BuildAmbientAsh(Transform parent, Material ashMat)
        {
            GameObject go = new GameObject("AmbientAsh");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 14f, 0f);

            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 11f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.9f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.09f, 0.24f);
            main.startColor = new Color(0.92f, 0.72f, 0.56f, 0.6f);
            main.maxParticles = 320;
            main.prewarm = true;

            var emission = ps.emission;
            emission.rateOverTime = 36f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(ArenaRadius * 1.9f, 20f, ArenaRadius * 1.9f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.x = new ParticleSystem.MinMaxCurve(0.35f, 1.0f);
            vel.y = new ParticleSystem.MinMaxCurve(-0.95f, -0.35f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f);

            ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
            r.material = ashMat;
            r.shadowCastingMode = ShadowCastingMode.Off;
        }

        private static GameObject CreateOrUpdateProjectilePrefab(Material projectileMat)
        {
            GameObject temp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            temp.name = "CrossbowBolt";
            temp.transform.localScale = new Vector3(0.32f, 0.32f, 1.0f);
            temp.GetComponent<Renderer>().sharedMaterial = projectileMat;

            SphereCollider col = temp.GetComponent<SphereCollider>();
            col.isTrigger = true;
            col.radius = 0.75f;

            Rigidbody rb = temp.AddComponent<Rigidbody>();
            rb.useGravity = false;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            TrailRenderer trail = temp.AddComponent<TrailRenderer>();
            trail.time = 0.26f;
            trail.startWidth = 0.32f;
            trail.endWidth = 0.02f;
            trail.sharedMaterial = projectileMat;
            trail.shadowCastingMode = ShadowCastingMode.Off;

            temp.AddComponent<Projectile>();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(temp, ProjectilePrefabPath);
            Object.DestroyImmediate(temp);
            return prefab;
        }

        private static PlayerRefs BuildPlayer(Transform parent, Vector3 origin, ProceduralArtGenerator.ArtBundle art, MaterialPalette mats, GameObject projectilePrefab)
        {
            GameObject root = new GameObject("AshenHunter");
            root.tag = "Player";
            root.transform.SetParent(parent, true);
            root.transform.position = origin + new Vector3(0f, 0.1f, -14f);

            CharacterController cc = root.AddComponent<CharacterController>();
            cc.center = new Vector3(0f, 0.9f, 0f);
            cc.height = 1.8f;
            cc.radius = 0.45f;

            Transform bodyPivot = new GameObject("BodyPivot").transform;
            bodyPivot.SetParent(root.transform, false);
            bodyPivot.localPosition = new Vector3(0f, 0.9f, 0f);

            List<Renderer> armorRenderers = new List<Renderer>();
            armorRenderers.Add(CreateMeshObject("HunterTorso", art.hunterTorso, mats.hunterArmor, bodyPivot, Vector3.zero, Quaternion.identity, Vector3.one).GetComponent<Renderer>());
            armorRenderers.Add(CreateMeshObject("LeftPauldron", art.obsidianCluster, mats.hunterArmor, bodyPivot, new Vector3(-0.46f, 0.34f, 0f), Quaternion.Euler(0f, 0f, 52f), new Vector3(0.34f, 0.24f, 0.34f)).GetComponent<Renderer>());
            armorRenderers.Add(CreateMeshObject("RightPauldron", art.obsidianCluster, mats.hunterArmor, bodyPivot, new Vector3(0.46f, 0.34f, 0f), Quaternion.Euler(0f, 0f, -52f), new Vector3(0.34f, 0.24f, 0.34f)).GetComponent<Renderer>());
            armorRenderers.Add(CreateMeshObject("HunterHelm", art.hunterHelm, mats.hunterArmor, bodyPivot, new Vector3(0f, 0.68f, 0f), Quaternion.identity, Vector3.one).GetComponent<Renderer>());
            CreateVisualPart(PrimitiveType.Cube, "VisorGlow", bodyPivot, new Vector3(0f, 0.72f, 0.24f), new Vector3(0.24f, 0.05f, 0.06f), mats.dragonCore);

            // Articulated armored legs + arms
            Transform leftLegPivot = new GameObject("LeftLegPivot").transform;
            leftLegPivot.SetParent(root.transform, false);
            leftLegPivot.localPosition = new Vector3(-0.18f, 0.85f, 0f);
            armorRenderers.Add(CreateMeshObject("LeftLeg", art.hunterLeg, mats.hunterArmor, leftLegPivot, Vector3.zero, Quaternion.identity, Vector3.one).GetComponent<Renderer>());

            Transform rightLegPivot = new GameObject("RightLegPivot").transform;
            rightLegPivot.SetParent(root.transform, false);
            rightLegPivot.localPosition = new Vector3(0.18f, 0.85f, 0f);
            armorRenderers.Add(CreateMeshObject("RightLeg", art.hunterLeg, mats.hunterArmor, rightLegPivot, Vector3.zero, Quaternion.identity, Vector3.one).GetComponent<Renderer>());

            armorRenderers.Add(CreateMeshObject("LeftArm", art.hunterArm, mats.hunterArmor, bodyPivot, new Vector3(-0.44f, 0.34f, 0.04f), Quaternion.Euler(-28f, 0f, 12f), Vector3.one).GetComponent<Renderer>());
            armorRenderers.Add(CreateMeshObject("RightArm", art.hunterArm, mats.hunterArmor, bodyPivot, new Vector3(0.44f, 0.34f, 0.04f), Quaternion.Euler(-18f, 0f, -12f), Vector3.one).GetComponent<Renderer>());

            // Flowing tattered crimson cloak + twin fluttering neck scarf ribbons
            Transform cloakPivot = new GameObject("CloakPivot").transform;
            cloakPivot.SetParent(bodyPivot, false);
            cloakPivot.localPosition = new Vector3(0f, 0.44f, -0.22f);
            CreateMeshObject("TatteredCloak", art.hunterCloak, mats.hunterCloak, cloakPivot, Vector3.zero, Quaternion.identity, Vector3.one);

            Transform scarfLeftPivot = new GameObject("ScarfLeftPivot").transform;
            scarfLeftPivot.SetParent(bodyPivot, false);
            scarfLeftPivot.localPosition = new Vector3(-0.14f, 0.56f, -0.18f);
            CreateMeshObject("ScarfLeft", art.hunterScarf, mats.hunterCloak, scarfLeftPivot, Vector3.zero, Quaternion.identity, Vector3.one);

            Transform scarfRightPivot = new GameObject("ScarfRightPivot").transform;
            scarfRightPivot.SetParent(bodyPivot, false);
            scarfRightPivot.localPosition = new Vector3(0.14f, 0.56f, -0.18f);
            CreateMeshObject("ScarfRight", art.hunterScarf, mats.hunterCloak, scarfRightPivot, Vector3.zero, Quaternion.identity, Vector3.one * 0.85f);

            // Sculpted Runed Greatsword
            Transform swordPivot = new GameObject("SwordPivot").transform;
            swordPivot.SetParent(bodyPivot, false);
            swordPivot.localPosition = new Vector3(0.50f, 0.14f, 0.22f);
            CreateVisualPart(PrimitiveType.Cube, "Crossguard", swordPivot, new Vector3(0f, 0f, 0.08f), new Vector3(0.52f, 0.09f, 0.10f), mats.brazierMetal);
            CreateMeshObject("RunedGreatsword", art.greatswordBlade, mats.hunterBlade, swordPivot, new Vector3(0f, 0f, 0.12f), Quaternion.identity, Vector3.one);

            // Sculpted Arcane Wrist-Crossbow
            Transform crossbowPivot = new GameObject("CrossbowPivot").transform;
            crossbowPivot.SetParent(bodyPivot, false);
            crossbowPivot.localPosition = new Vector3(-0.48f, 0.12f, 0.34f);
            CreateVisualPart(PrimitiveType.Cube, "Stock", crossbowPivot, Vector3.zero, new Vector3(0.12f, 0.12f, 0.56f), mats.brazierMetal);
            CreateMeshObject("CrossbowBow", art.crossbowBow, mats.dragonCore, crossbowPivot, new Vector3(0f, 0f, 0.16f), Quaternion.identity, Vector3.one);

            Hitbox meleeHitbox = CreateHitbox(root.transform, "MeleeHitbox", new Vector3(0f, 1.1f, 1.9f), new Vector3(3.0f, 2.0f, 3.4f));
            Transform spawnPoint = new GameObject("ProjectileSpawn").transform;
            spawnPoint.SetParent(root.transform, false);
            spawnPoint.localPosition = new Vector3(-0.45f, 1.15f, 1.15f);

            HealthComponent health = root.AddComponent<HealthComponent>();
            SetFloat(health, "maxHp", 100f);
            SetBool(health, "isBoss", false);

            PlayerController controller = root.AddComponent<PlayerController>();
            SetRef(controller, "characterController", cc);
            SetRef(controller, "health", health);
            SetRef(controller, "meleeHitbox", meleeHitbox);
            SetRef(controller, "projectilePrefab", projectilePrefab);
            SetRef(controller, "projectileSpawnPoint", spawnPoint);

            HunterProceduralAnimator hunterAnim = root.AddComponent<HunterProceduralAnimator>();
            SetRef(hunterAnim, "playerController", controller);
            SetRef(hunterAnim, "bodyPivot", bodyPivot);
            SetRef(hunterAnim, "leftLegPivot", leftLegPivot);
            SetRef(hunterAnim, "rightLegPivot", rightLegPivot);
            SetRef(hunterAnim, "swordPivot", swordPivot);
            SetRef(hunterAnim, "cloakPivot", cloakPivot);
            SetRef(hunterAnim, "scarfLeftPivot", scarfLeftPivot);
            SetRef(hunterAnim, "scarfRightPivot", scarfRightPivot);
            SetRef(hunterAnim, "crossbowPivot", crossbowPivot);
            SetObjectArray(hunterAnim, "armorRenderers", armorRenderers.ToArray());

            return new PlayerRefs { root = root, health = health, controller = controller };
        }

        private static BossRefs BuildBoss(Transform parent, Vector3 origin, ProceduralArtGenerator.ArtBundle art, MaterialPalette mats, PlayerRefs player, bool trainingMode)
        {
            GameObject root = new GameObject("Vexarion");
            root.transform.SetParent(parent, true);
            root.transform.position = origin + new Vector3(0f, 0.1f, 14f);
            root.transform.rotation = Quaternion.Euler(0f, 180f, 0f);

            CharacterController cc = root.AddComponent<CharacterController>();
            cc.center = new Vector3(0f, 2.4f, 0f);
            cc.height = 4.8f;
            cc.radius = 2.1f;

            List<Renderer> obsidianRenderers = new List<Renderer>();

            Transform bodyPivot = new GameObject("BodyPivot").transform;
            bodyPivot.SetParent(root.transform, false);
            bodyPivot.localPosition = new Vector3(0f, 2.6f, 0f);

            // Real SkinnedMeshRenderer with baked Mut_ObsidianSpikes & Mut_ChestFissureVent Blendshapes!
            GameObject torsoObj = new GameObject("DragonTorso");
            torsoObj.transform.SetParent(bodyPivot, false);
            SkinnedMeshRenderer torsoSmr = torsoObj.AddComponent<SkinnedMeshRenderer>();
            torsoSmr.sharedMesh = art.dragonTorso;
            torsoSmr.sharedMaterial = mats.dragon;
            obsidianRenderers.Add(torsoSmr);

            Transform chestCore = CreateVisualPart(PrimitiveType.Sphere, "ChestFissureCore", bodyPivot, new Vector3(0f, -0.35f, 1.85f), new Vector3(1.55f, 1.35f, 1.15f), mats.dragonCore).transform;

            // 4 articulated quadruped legs with upper thigh, lower shin, and splayed clawed talons
            Vector3[] legPositions =
            {
                new Vector3(-1.60f, -0.35f, 1.65f), new Vector3(1.60f, -0.35f, 1.65f),
                new Vector3(-1.68f, -0.35f, -1.90f), new Vector3(1.68f, -0.35f, -1.90f)
            };
            Transform[] legPivots = new Transform[4];
            for (int l = 0; l < legPositions.Length; l++)
            {
                Transform lp = new GameObject($"LegPivot_{l}").transform;
                lp.SetParent(bodyPivot, false);
                lp.localPosition = legPositions[l];
                legPivots[l] = lp;
                obsidianRenderers.Add(CreateMeshObject($"LegUpper_{l}", art.dragonLegUpper, mats.dragon, lp, Vector3.zero, Quaternion.identity, Vector3.one).GetComponent<Renderer>());
                obsidianRenderers.Add(CreateMeshObject($"LegLower_{l}", art.dragonLegLower, mats.dragon, lp, new Vector3(0f, -1.3f, -0.4f), Quaternion.identity, Vector3.one).GetComponent<Renderer>());
                obsidianRenderers.Add(CreateMeshObject($"ClawFoot_{l}", art.dragonClawFoot, mats.dragon, lp, new Vector3(0f, -2.45f, 0.05f), Quaternion.identity, Vector3.one).GetComponent<Renderer>());
            }

            // 5 sculpted obsidian crystal armor clusters along spine & shoulders
            Transform[] dorsalSpikes = new Transform[7];
            for (int s = 0; s < 5; s++)
            {
                GameObject spike = CreateMeshObject($"ObsidianSpike_{s}", art.obsidianSpike, mats.dragon, bodyPivot,
                    new Vector3(0f, 1.48f, 1.85f - s * 1.05f), Quaternion.Euler(-26f, 0f, 0f), Vector3.one * (1.05f - s * 0.08f));
                dorsalSpikes[s] = spike.transform;
                obsidianRenderers.Add(spike.GetComponent<Renderer>());
            }
            for (int side = 0; side < 2; side++)
            {
                float sx = side == 0 ? -1.45f : 1.45f;
                GameObject cluster = CreateMeshObject(side == 0 ? "L_ShoulderArmor" : "R_ShoulderArmor", art.obsidianCluster, mats.dragon, bodyPivot,
                    new Vector3(sx, 1.25f, 1.55f), Quaternion.Euler(-12f, 0f, side == 0 ? 32f : -32f), Vector3.one * 0.85f);
                dorsalSpikes[5 + side] = cluster.transform;
                obsidianRenderers.Add(cluster.GetComponent<Renderer>());
            }

            // Articulated curved neck + sculpted horned skull + crown horns + fangs + glowing cyan eyes + breath mist
            Transform neckPivot = new GameObject("NeckPivot").transform;
            neckPivot.SetParent(bodyPivot, false);
            neckPivot.localPosition = new Vector3(0f, 0.55f, 2.25f);
            obsidianRenderers.Add(CreateMeshObject("Neck", art.dragonNeck, mats.dragon, neckPivot, Vector3.zero, Quaternion.identity, Vector3.one).GetComponent<Renderer>());
            obsidianRenderers.Add(CreateMeshObject("Head", art.dragonSkull, mats.dragon, neckPivot, new Vector3(0f, 1.98f, 2.45f), Quaternion.identity, Vector3.one).GetComponent<Renderer>());
            CreateMeshObject("UpperFangs", art.dragonFangs, mats.stone, neckPivot, new Vector3(0f, 1.82f, 2.55f), Quaternion.identity, Vector3.one);

            for (int side = -1; side <= 1; side += 2)
            {
                obsidianRenderers.Add(CreateMeshObject(side < 0 ? "LeftHorn" : "RightHorn", art.dragonHorn, mats.dragon, neckPivot,
                    new Vector3(side * 0.68f, 2.42f, 1.85f), Quaternion.Euler(-8f, side * 24f, side * -14f), Vector3.one).GetComponent<Renderer>());
                obsidianRenderers.Add(CreateMeshObject(side < 0 ? "LeftCheekHorn" : "RightCheekHorn", art.dragonHornSmall, mats.dragon, neckPivot,
                    new Vector3(side * 0.86f, 2.02f, 1.90f), Quaternion.Euler(6f, side * 42f, side * -28f), Vector3.one).GetComponent<Renderer>());
                CreateVisualPart(PrimitiveType.Sphere, side < 0 ? "LeftEye" : "RightEye", neckPivot,
                    new Vector3(side * 0.66f, 2.18f, 3.05f), new Vector3(0.28f, 0.18f, 0.30f), mats.dragonEye);
            }

            Transform jawPivot = new GameObject("JawPivot").transform;
            jawPivot.SetParent(neckPivot, false);
            jawPivot.localPosition = new Vector3(0f, 1.60f, 2.38f);
            obsidianRenderers.Add(CreateMeshObject("Jaw", art.dragonJaw, mats.dragon, jawPivot, new Vector3(0f, -0.06f, 0.22f), Quaternion.identity, Vector3.one).GetComponent<Renderer>());
            CreateMeshObject("LowerFangs", art.dragonFangs, mats.stone, jawPivot, new Vector3(0f, 0.04f, 0.25f), Quaternion.Euler(180f, 0f, 0f), Vector3.one * 0.88f);

            // Live glowing cyan breath mist exhaling from Vexarion's maw!
            GameObject breathObj = new GameObject("BreathMist");
            breathObj.transform.SetParent(neckPivot, false);
            breathObj.transform.localPosition = new Vector3(0f, 1.78f, 3.95f);
            ParticleSystem breathPs = breathObj.AddComponent<ParticleSystem>();
            var bMain = breathPs.main;
            bMain.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 1.1f);
            bMain.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 6.0f);
            bMain.startSize = new ParticleSystem.MinMaxCurve(0.35f, 1.15f);
            bMain.startColor = new Color(0.1f, 0.94f, 1f, 0.65f);
            bMain.gravityModifier = -0.08f;
            var bEm = breathPs.emission;
            bEm.rateOverTime = 16f;
            var bShape = breathPs.shape;
            bShape.shapeType = ParticleSystemShapeType.Cone;
            bShape.angle = 22f;
            bShape.radius = 0.28f;
            var bCol = breathPs.colorOverLifetime;
            bCol.enabled = true;
            Gradient bg = new Gradient();
            bg.SetKeys(new[] { new GradientColorKey(new Color(0.3f, 0.95f, 1f), 0f), new GradientColorKey(new Color(0f, 0.55f, 0.9f), 1f) },
                new[] { new GradientAlphaKey(0.75f, 0f), new GradientAlphaKey(0f, 1f) });
            bCol.color = bg;
            ParticleSystemRenderer breathRend = breathObj.GetComponent<ParticleSystemRenderer>();
            breathRend.material = mats.flameParticle;
            breathRend.shadowCastingMode = ShadowCastingMode.Off;

            // Broad arched multi-fingered bat wings (~22m wingspan!)
            Transform leftWingPivot = new GameObject("LeftWingPivot").transform;
            leftWingPivot.SetParent(bodyPivot, false);
            leftWingPivot.localPosition = new Vector3(-1.35f, 1.1f, 0.65f);
            CreateMeshObject("LeftWingMembrane", art.dragonWing, mats.dragonWing, leftWingPivot, Vector3.zero, Quaternion.identity, new Vector3(-1f, 1f, 1f));
            obsidianRenderers.Add(CreateMeshObject("LeftWingBones", art.dragonWingBones, mats.dragon, leftWingPivot, Vector3.zero, Quaternion.identity, new Vector3(-1f, 1f, 1f)).GetComponent<Renderer>());

            Transform rightWingPivot = new GameObject("RightWingPivot").transform;
            rightWingPivot.SetParent(bodyPivot, false);
            rightWingPivot.localPosition = new Vector3(1.35f, 1.1f, 0.65f);
            CreateMeshObject("RightWingMembrane", art.dragonWing, mats.dragonWing, rightWingPivot, Vector3.zero, Quaternion.identity, Vector3.one);
            obsidianRenderers.Add(CreateMeshObject("RightWingBones", art.dragonWingBones, mats.dragon, rightWingPivot, Vector3.zero, Quaternion.identity, Vector3.one).GetComponent<Renderer>());

            // Smooth tapering tail + dormant sculpted curved sickle blade (crimson HunterTailIK!)
            Transform tailPivot = new GameObject("TailPivot").transform;
            tailPivot.SetParent(bodyPivot, false);
            tailPivot.localPosition = new Vector3(0f, -0.2f, -2.95f);
            obsidianRenderers.Add(CreateMeshObject("Tail", art.dragonTail, mats.dragon, tailPivot, Vector3.zero, Quaternion.identity, Vector3.one).GetComponent<Renderer>());
            GameObject hunterTail = CreateMeshObject("HunterTailRoot", art.dragonSickleBlade, mats.tail, tailPivot, new Vector3(0f, 0.35f, -7.8f), Quaternion.identity, new Vector3(0.001f, 0.001f, 0.001f));

            // Hex-energy Obsidian Aegis shield dome
            GameObject aegisVisual = CreateVisualPart(PrimitiveType.Sphere, "AegisBarrier", bodyPivot, new Vector3(0f, 0.3f, 0.4f), new Vector3(11.5f, 8.2f, 11.5f), mats.aegis);
            aegisVisual.SetActive(false);

            // Attack hitboxes
            Hitbox clawHitbox = CreateHitbox(root.transform, "ClawSwipeHitbox", new Vector3(0f, 1.8f, 4.2f), new Vector3(7.0f, 3.2f, 4.8f));
            Hitbox biteHitbox = CreateHitbox(root.transform, "CrushingBiteHitbox", new Vector3(0f, 2.0f, 5.0f), new Vector3(5.5f, 3.8f, 6.2f));
            Hitbox pounceHitbox = CreateHitbox(root.transform, "WingedPounceHitbox", new Vector3(0f, 2.0f, 2.0f), new Vector3(7.0f, 3.6f, 6.8f));
            Hitbox tailHitbox = CreateHitbox(root.transform, "TailWhipSweepHitbox", new Vector3(0f, 1.6f, -0.8f), new Vector3(13.0f, 2.8f, 9.5f));

            HealthComponent health = root.AddComponent<HealthComponent>();
            SetFloat(health, "maxHp", 450f);
            SetBool(health, "isBoss", true);

            DragonProceduralAnimator dragonAnim = root.AddComponent<DragonProceduralAnimator>();
            SetRef(dragonAnim, "bodyPivot", bodyPivot);
            SetRef(dragonAnim, "neckPivot", neckPivot);
            SetRef(dragonAnim, "jawPivot", jawPivot);
            SetRef(dragonAnim, "leftWingPivot", leftWingPivot);
            SetRef(dragonAnim, "rightWingPivot", rightWingPivot);
            SetRef(dragonAnim, "tailPivot", tailPivot);
            SetRef(dragonAnim, "chestCore", chestCore);
            SetObjectArray(dragonAnim, "legPivots", legPivots);
            SetObjectArray(dragonAnim, "dorsalSpikes", dorsalSpikes);
            SetRef(dragonAnim, "playerTransform", player.root.transform);
            SetObjectArray(dragonAnim, "obsidianRenderers", obsidianRenderers.ToArray());
            SetRef(dragonAnim, "aegisShieldVisual", aegisVisual);
            SetRef(dragonAnim, "breathMist", breathPs);

            BossCombatController combat = root.AddComponent<BossCombatController>();
            SetRef(combat, "healthComponent", health);
            SetRef(combat, "playerHealth", player.health);
            SetRef(combat, "characterController", cc);
            SetRef(combat, "proceduralAnimator", dragonAnim);
            SetRef(combat, "playerTransform", player.root.transform);
            SetRef(combat, "arenaCenter", parent);
            SetFloat(combat, "arenaRadius", ArenaRadius - 2.5f);
            SetRef(combat, "clawSwipeHitbox", clawHitbox);
            SetRef(combat, "crushingBiteHitbox", biteHitbox);
            SetRef(combat, "wingedPounceHitbox", pounceHitbox);
            SetRef(combat, "tailWhipSweepHitbox", tailHitbox);

            HabitTracker habitTracker = root.AddComponent<HabitTracker>();
            SetRef(habitTracker, "playerTransform", player.root.transform);
            SetRef(habitTracker, "bossTransform", root.transform);
            SetRef(habitTracker, "playerController", player.controller);
            SetFloat(habitTracker, "arenaRadius", ArenaRadius);

            SetRef(combat, "habitTracker", habitTracker);

            MutationController mutationController = root.AddComponent<MutationController>();
            SetRef(mutationController, "bossMesh", torsoSmr);
            SetRef(mutationController, "bossHealth", health);
            SetRef(mutationController, "habitTracker", habitTracker);
            SetRef(mutationController, "hunterTailRoot", hunterTail.transform);

            BossAgent agent = root.AddComponent<BossAgent>();
            BehaviorParameters bp = root.GetComponent<BehaviorParameters>();
            if (bp == null) bp = root.AddComponent<BehaviorParameters>();
            bp.BehaviorName = "VexarionDragon";
            ModelAsset trainedModel = !trainingMode ? AssetDatabase.LoadAssetAtPath<ModelAsset>(TrainedModelPath) : null;
            if (trainingMode)
            {
                bp.BehaviorType = BehaviorType.Default;
            }
            else if (trainedModel != null)
            {
                bp.Model = trainedModel;
                bp.BehaviorType = BehaviorType.InferenceOnly;
            }
            else
            {
                bp.BehaviorType = BehaviorType.HeuristicOnly;
            }
            bp.BrainParameters.VectorObservationSize = 28;
            bp.BrainParameters.NumStackedVectorObservations = 1;
            bp.BrainParameters.ActionSpec = new ActionSpec(2, new[] { 6 });

            DecisionRequester requester = root.AddComponent<DecisionRequester>();
            requester.DecisionPeriod = 5;
            requester.TakeActionsBetweenDecisions = true;

            SetRef(agent, "playerTransform", player.root.transform);
            SetRef(agent, "bossTransform", root.transform);
            SetRef(agent, "arenaCenter", parent);
            SetRef(agent, "playerController", player.controller);
            SetRef(agent, "playerHealth", player.health);
            SetRef(agent, "bossHealth", health);
            SetRef(agent, "bossCombatController", combat);
            SetRef(agent, "habitTracker", habitTracker);
            SetFloat(agent, "arenaRadius", ArenaRadius);

            return new BossRefs { root = root, health = health, combat = combat, habitTracker = habitTracker, agent = agent };
        }

        private static GameObject CreateMeshObject(string name, Mesh mesh, Material mat, Transform parent, Vector3 localPos, Quaternion localRot, Vector3 localScale)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = localScale;
            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            return go;
        }

        private static GameObject CreateVisualPart(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 localScale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        private static Hitbox CreateHitbox(Transform parent, string name, Vector3 localPos, Vector3 size)
        {
            GameObject obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = localPos;
            BoxCollider col = obj.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.size = size;
            col.enabled = false;
            return obj.AddComponent<Hitbox>();
        }

        private static TrainingDummyBot BuildTrainingBot(Transform parent, PlayerRefs player, Transform bossTransform, bool autoStart)
        {
            GameObject obj = new GameObject("TrainingDummyBot");
            obj.transform.SetParent(parent, false);
            TrainingDummyBot bot = obj.AddComponent<TrainingDummyBot>();
            SetRef(bot, "playerController", player.controller);
            SetRef(bot, "playerHealth", player.health);
            SetRef(bot, "bossTransform", bossTransform);
            SetBool(bot, "autoStart", autoStart);
            bot.enabled = autoStart;
            return bot;
        }

        private static SimpleFollowCamera BuildCamera(Transform player, Transform boss, Transform arenaCenter)
        {
            GameObject camObj = new GameObject("Main Camera");
            camObj.tag = "MainCamera";
            Camera cam = camObj.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.farClipPlane = 300f;
            UniversalAdditionalCameraData urpCam = camObj.AddComponent<UniversalAdditionalCameraData>();
            urpCam.renderPostProcessing = true;
            camObj.AddComponent<AudioListener>();
            camObj.transform.position = new Vector3(0f, 6.5f, -24f);

            SimpleFollowCamera follow = camObj.AddComponent<SimpleFollowCamera>();
            SetRef(follow, "playerTarget", player);
            SetRef(follow, "bossTarget", boss);
            SetRef(follow, "arenaCenter", arenaCenter);
            SetFloat(follow, "arenaRadius", ArenaRadius - 1f);
            return follow;
        }

        private static void BuildManagers(Transform player, Transform boss, SimpleFollowCamera followCam, ProceduralArtGenerator.ArtBundle art, Material debrisMat)
        {
            GameObject mgr = new GameObject("CombatSystems");
            CombatVFXManager vfx = mgr.AddComponent<CombatVFXManager>();
            SetRef(vfx, "playerTransform", player);
            SetRef(vfx, "bossTransform", boss);
            SetRef(vfx, "followCamera", followCam);
            SetRef(vfx, "debrisMesh", art.rubbleChunk);
            SetRef(vfx, "fissureDecalMesh", art.crackedGroundDecal);
            SetRef(vfx, "debrisMaterial", debrisMat);
            mgr.AddComponent<CombatAudioManager>();
        }

        private static void BuildUI(
            HealthComponent playerHealth,
            HealthComponent bossHealth,
            PlayerController playerController,
            BossAgent bossAgent,
            HabitTracker habitTracker,
            Renderer floorRenderer,
            bool showTitleScreen)
        {
            GameObject eventSystemObj = new GameObject("EventSystem");
            eventSystemObj.AddComponent<EventSystem>();
            eventSystemObj.AddComponent<InputSystemUIInputModule>();

            GameObject canvasObj = new GameObject("GameCanvas");
            Canvas canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            canvasObj.AddComponent<GraphicRaycaster>();

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            // Gameplay HUD container (hidden while on Title screen)
            GameObject hudGroup = new GameObject("GameplayHUD");
            hudGroup.transform.SetParent(canvasObj.transform, false);
            RectTransform hudRt = hudGroup.AddComponent<RectTransform>();
            hudRt.anchorMin = Vector2.zero;
            hudRt.anchorMax = Vector2.one;
            hudRt.offsetMin = Vector2.zero;
            hudRt.offsetMax = Vector2.zero;

            CombatHUD combatHud = canvasObj.AddComponent<CombatHUD>();

            Text bossTitle = CreateText(hudGroup.transform, "BossTitle", "VEXARION, THE ADAPTIVE WYRM  •  DNA GEN 0", font, 22,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -26f), new Vector2(820f, 30f), TextAnchor.MiddleCenter, Color.white);
            Slider bossHp = CreateSlider(hudGroup.transform, "BossHpBar",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -58f), new Vector2(780f, 22f), new Color(0.88f, 0.18f, 0.18f));
            Text mutBadges = CreateText(hudGroup.transform, "MutationBadges", "", font, 14,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -84f), new Vector2(780f, 22f), TextAnchor.MiddleCenter, new Color(1f, 0.65f, 0.25f));
            Text roundText = CreateText(hudGroup.transform, "RoundCounter", "HUNTER 0  —  0 WYRM", font, 15,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(130f, -32f), new Vector2(240f, 26f), TextAnchor.MiddleLeft, new Color(0.85f, 0.9f, 1f));

            CreateText(hudGroup.transform, "PlayerLabel", "THE ASHEN HUNTER", font, 16,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(180f, 102f), new Vector2(320f, 24f), TextAnchor.MiddleLeft, Color.white);
            Slider playerHp = CreateSlider(hudGroup.transform, "PlayerHpBar",
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(180f, 76f), new Vector2(320f, 20f), new Color(0.18f, 0.80f, 0.45f));
            Slider playerStamina = CreateSlider(hudGroup.transform, "PlayerStaminaBar",
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(160f, 52f), new Vector2(280f, 12f), new Color(0.95f, 0.78f, 0.22f));
            Slider boltCd = CreateSlider(hudGroup.transform, "CrossbowCooldownBar",
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(130f, 32f), new Vector2(220f, 10f), new Color(0f, 0.92f, 1f));
            Text flaskText = CreateText(hudGroup.transform, "FlaskCounter", "FLASKS: 3 / 3 [R]", font, 14,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(430f, 52f), new Vector2(180f, 20f), TextAnchor.MiddleLeft, new Color(1f, 0.35f, 0.45f));

            Text controlsHint = CreateText(hudGroup.transform, "ControlsHint",
                "WASD Move  •  Space Dodge  •  LMB/J Greatsword  •  RMB/K Crossbow  •  R Flask  •  TAB Telemetry  •  ESC Pause", font, 14,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(980f, 24f), TextAnchor.MiddleCenter, new Color(0.82f, 0.87f, 0.94f, 0.85f));
            controlsHint.raycastTarget = false;

            Text banner = CreateText(hudGroup.transform, "StatusBanner", "", font, 30,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 180f), new Vector2(960f, 52f), TextAnchor.MiddleCenter, new Color(1f, 0.78f, 0.25f));

            // --- [TAB] Telemetry Panel ---
            GameObject panel = new GameObject("TelemetryPanel");
            panel.transform.SetParent(hudGroup.transform, false);
            RectTransform panelRt = panel.AddComponent<RectTransform>();
            panelRt.anchorMin = new Vector2(1f, 1f);
            panelRt.anchorMax = new Vector2(1f, 1f);
            panelRt.pivot = new Vector2(1f, 1f);
            panelRt.anchoredPosition = new Vector2(-24f, -24f);
            panelRt.sizeDelta = new Vector2(368f, 528f);
            panel.AddComponent<Image>().color = new Color(0.05f, 0.07f, 0.11f, 0.90f);

            CreateText(panel.transform, "Header", "NEURAL TELEMETRY [TAB]", font, 18,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(336f, 28f), TextAnchor.MiddleCenter, new Color(0f, 0.94f, 1f));
            Text habitText = CreateText(panel.transform, "HabitSummary", "Top Habit: Gathering Data...", font, 14,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -54f), new Vector2(336f, 24f), TextAnchor.MiddleLeft, Color.white);

            Slider[] actionBars = new Slider[BossActionNames.Length];
            float y = -92f;
            for (int i = 0; i < BossActionNames.Length; i++)
            {
                CreateText(panel.transform, $"ActLbl_{i}", BossActionNames[i], font, 13,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(88f, y), new Vector2(140f, 18f), TextAnchor.MiddleLeft, new Color(0.85f, 0.9f, 0.95f));
                actionBars[i] = CreateSlider(panel.transform, $"ActBar_{i}",
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(250f, y), new Vector2(180f, 14f), new Color(0f, 0.85f, 1f));
                actionBars[i].value = 0f;
                y -= 28f;
            }

            y -= 14f;
            Slider[] mutationBars = new Slider[MutationNames.Length];
            Color[] mutColors = { new Color(1f, 0.42f, 0.17f), new Color(1f, 0.23f, 0.19f), new Color(0.69f, 0.15f, 1f) };
            for (int i = 0; i < MutationNames.Length; i++)
            {
                CreateText(panel.transform, $"MutLbl_{i}", MutationNames[i], font, 13,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(96f, y), new Vector2(156f, 18f), TextAnchor.MiddleLeft, mutColors[i]);
                mutationBars[i] = CreateSlider(panel.transform, $"MutBar_{i}",
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(256f, y), new Vector2(168f, 14f), mutColors[i]);
                mutationBars[i].value = 0f;
                y -= 30f;
            }

            y -= 18f;
            CreateText(panel.transform, "DnaLabel", "SHAREABLE BOSS DNA (NEMS-)", font, 12,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(336f, 18f), TextAnchor.MiddleLeft, new Color(0.8f, 0.85f, 0.9f));
            y -= 28f;
            InputField dnaInput = CreateInputField(panel.transform, "DnaInput", font, new Vector2(0f, y), new Vector2(332f, 30f));
            y -= 38f;
            Button exportBtn = CreateButton(panel.transform, "ExportBtn", "Copy DNA", font, new Vector2(-84f, y), new Vector2(158f, 28f));
            Button importBtn = CreateButton(panel.transform, "ImportBtn", "Load DNA", font, new Vector2(84f, y), new Vector2(158f, 28f));
            y -= 30f;
            Text dnaStatus = CreateText(panel.transform, "DnaStatus", "", font, 12,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(332f, 20f), TextAnchor.MiddleCenter, new Color(0.75f, 0.95f, 0.8f));

            UnityEditor.Events.UnityEventTools.AddPersistentListener(exportBtn.onClick, combatHud.OnExportDNAClicked);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(importBtn.onClick, combatHud.OnImportDNAClicked);

            // --- Title Screen & Pause Menu ---
            GameFlowManager flow = canvasObj.AddComponent<GameFlowManager>();

            GameObject titlePanel = CreateOverlayPanel(canvasObj.transform, "TitlePanel", new Color(0.02f, 0.03f, 0.06f, 0.68f));
            CreateText(titlePanel.transform, "Title", "NEMESIS PROTOCOL", font, 64,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 120f), new Vector2(1000f, 80f), TextAnchor.MiddleCenter, new Color(0f, 0.94f, 1f));
            CreateText(titlePanel.transform, "Subtitle", "VEXARION, THE ADAPTIVE WYRM  •  SUNKEN COLOSSEUM", font, 20,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 62f), new Vector2(900f, 32f), TextAnchor.MiddleCenter, new Color(0.88f, 0.90f, 0.95f));
            Button playBtn = CreateButton(titlePanel.transform, "PlayBtn", "ENTER THE COLOSSEUM", font, new Vector2(0f, -20f), new Vector2(340f, 52f));
            Button titleQuitBtn = CreateButton(titlePanel.transform, "QuitBtn", "QUIT", font, new Vector2(0f, -88f), new Vector2(220f, 40f));
            ((RectTransform)playBtn.transform).anchorMin = ((RectTransform)playBtn.transform).anchorMax = new Vector2(0.5f, 0.5f);
            ((RectTransform)titleQuitBtn.transform).anchorMin = ((RectTransform)titleQuitBtn.transform).anchorMax = new Vector2(0.5f, 0.5f);

            GameObject pausePanel = CreateOverlayPanel(canvasObj.transform, "PausePanel", new Color(0.02f, 0.03f, 0.06f, 0.78f));
            CreateText(pausePanel.transform, "PauseTitle", "PAUSED", font, 42,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 120f), new Vector2(400f, 56f), TextAnchor.MiddleCenter, Color.white);
            CreateText(pausePanel.transform, "VolLabel", "MASTER VOLUME", font, 14,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 50f), new Vector2(260f, 22f), TextAnchor.MiddleCenter, new Color(0.85f, 0.9f, 0.95f));
            Slider volSlider = CreateSlider(pausePanel.transform, "VolumeSlider",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 22f), new Vector2(280f, 18f), new Color(0f, 0.88f, 1f));
            volSlider.interactable = true;
            Button resumeBtn = CreateButton(pausePanel.transform, "ResumeBtn", "RESUME", font, new Vector2(0f, -40f), new Vector2(240f, 42f));
            Button pauseQuitBtn = CreateButton(pausePanel.transform, "PauseQuitBtn", "QUIT", font, new Vector2(0f, -94f), new Vector2(240f, 42f));
            ((RectTransform)resumeBtn.transform).anchorMin = ((RectTransform)resumeBtn.transform).anchorMax = new Vector2(0.5f, 0.5f);
            ((RectTransform)pauseQuitBtn.transform).anchorMin = ((RectTransform)pauseQuitBtn.transform).anchorMax = new Vector2(0.5f, 0.5f);

            UnityEditor.Events.UnityEventTools.AddPersistentListener(playBtn.onClick, flow.StartGame);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(titleQuitBtn.onClick, flow.QuitGame);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(resumeBtn.onClick, flow.ResumeGame);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(pauseQuitBtn.onClick, flow.QuitGame);

            SetRef(flow, "titlePanel", titlePanel);
            SetRef(flow, "pausePanel", pausePanel);
            SetRef(flow, "gameplayHudGroup", hudGroup);
            SetRef(flow, "volumeSlider", volSlider);
            SetBool(flow, "startOnTitleScreen", showTitleScreen);

            SetRef(combatHud, "playerHealth", playerHealth);
            SetRef(combatHud, "bossHealth", bossHealth);
            SetRef(combatHud, "playerController", playerController);
            SetRef(combatHud, "bossAgent", bossAgent);
            SetRef(combatHud, "playerHpBar", playerHp);
            SetRef(combatHud, "playerStaminaBar", playerStamina);
            SetRef(combatHud, "bossHpBar", bossHp);
            SetRef(combatHud, "rangedCooldownBar", boltCd);
            SetRef(combatHud, "flaskCounterText", flaskText);
            SetRef(combatHud, "bossTitleText", bossTitle);
            SetRef(combatHud, "activeMutationsText", mutBadges);
            SetRef(combatHud, "statusBannerText", banner);
            SetRef(combatHud, "roundCounterText", roundText);
            SetRef(combatHud, "dnaInputField", dnaInput);
            SetRef(combatHud, "dnaStatusText", dnaStatus);

            TelemetryHUD telemetry = canvasObj.AddComponent<TelemetryHUD>();
            SetRef(telemetry, "hudPanel", panel);
            SetObjectArray(telemetry, "actionProbabilityBars", actionBars);
            SetObjectArray(telemetry, "mutationBars", mutationBars);
            SetRef(telemetry, "habitSummaryText", habitText);
            SetRef(telemetry, "habitTracker", habitTracker);
            SetRef(telemetry, "floorRenderer", floorRenderer);

            panel.SetActive(false);
            pausePanel.SetActive(false);
            titlePanel.SetActive(showTitleScreen);
            hudGroup.SetActive(!showTitleScreen);
        }

        private static GameObject CreateOverlayPanel(Transform parent, string name, Color bg)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            go.AddComponent<Image>().color = bg;
            return go;
        }

        private static Text CreateText(Transform parent, string name, string content, Font font, int size,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 rectSize, TextAnchor alignment, Color color)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = rectSize;

            Text text = go.AddComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.text = content;
            text.alignment = alignment;
            text.color = color;
            return text;
        }

        private static Slider CreateSlider(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 size, Color fillColor)
        {
            GameObject root = new GameObject(name);
            root.transform.SetParent(parent, false);
            RectTransform rt = root.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            GameObject bg = new GameObject("Background");
            bg.transform.SetParent(root.transform, false);
            RectTransform bgRt = bg.AddComponent<RectTransform>();
            bgRt.anchorMin = Vector2.zero; bgRt.anchorMax = Vector2.one;
            bgRt.offsetMin = Vector2.zero; bgRt.offsetMax = Vector2.zero;
            bg.AddComponent<Image>().color = new Color(0.11f, 0.12f, 0.16f, 0.92f);

            GameObject fillArea = new GameObject("Fill Area");
            fillArea.transform.SetParent(root.transform, false);
            RectTransform faRt = fillArea.AddComponent<RectTransform>();
            faRt.anchorMin = Vector2.zero; faRt.anchorMax = Vector2.one;
            faRt.offsetMin = new Vector2(2f, 2f); faRt.offsetMax = new Vector2(-2f, -2f);

            GameObject fill = new GameObject("Fill");
            fill.transform.SetParent(fillArea.transform, false);
            RectTransform fillRt = fill.AddComponent<RectTransform>();
            fillRt.anchorMin = Vector2.zero; fillRt.anchorMax = Vector2.one;
            fillRt.offsetMin = Vector2.zero; fillRt.offsetMax = Vector2.zero;
            fill.AddComponent<Image>().color = fillColor;

            Slider slider = root.AddComponent<Slider>();
            slider.interactable = false;
            slider.fillRect = fillRt;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = 1f;
            return slider;
        }

        private static InputField CreateInputField(Transform parent, string name, Font font, Vector2 pos, Vector2 size)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            go.AddComponent<Image>().color = new Color(0.12f, 0.14f, 0.19f, 1f);
            Text text = CreateText(go.transform, "Text", "", font, 12,
                Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-12f, -4f), TextAnchor.MiddleLeft, Color.white);
            text.supportRichText = false;
            InputField field = go.AddComponent<InputField>();
            field.textComponent = text;
            return field;
        }

        private static Button CreateButton(Transform parent, string name, string label, Font font, Vector2 pos, Vector2 size)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            Image img = go.AddComponent<Image>();
            img.color = new Color(0.18f, 0.24f, 0.34f, 0.96f);
            CreateText(go.transform, "Label", label, font, 14, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, TextAnchor.MiddleCenter, Color.white);
            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            return btn;
        }

        private static Material GetOrCreateShaderMaterial(string path, string shaderName, Color baseColor)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find(shaderName);
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
            if (mat == null) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, path); }
            else if (mat.shader != shader) mat.shader = shader;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
            return mat;
        }

        private static Material GetOrCreateUrpLitMaterial(string path, Color color, bool emissive = false, float emissionIntensity = 2.5f, float metallic = 0f, float smoothness = 0.25f)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) shader = Shader.Find("Standard");
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (emissive && mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", color * emissionIntensity);
            }
            return mat;
        }

        private static Material GetOrCreateParticleMaterial(string path, bool additive, Texture2D particleTex)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find("NemesisProtocol/SoftParticle");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) shader = Shader.Find("Particles/Standard Unlit");

            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Softness")) mat.SetFloat("_Softness", additive ? 2.2f : 2.8f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            mat.renderQueue = 3000;
            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssetIfDirty(mat);
            return mat;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string[] parts = path.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                    AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }

        private static void AddSceneToBuildSettings(string scenePath)
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            foreach (var s in scenes) if (s.path == scenePath) return;
            scenes.Add(new EditorBuildSettingsScene(scenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static void SetRef(Object target, string fieldName, Object value)
        {
            SerializedObject so = new SerializedObject(target);
            SerializedProperty prop = so.FindProperty(fieldName);
            if (prop != null) { prop.objectReferenceValue = value; so.ApplyModifiedPropertiesWithoutUndo(); }
        }

        private static void SetFloat(Object target, string fieldName, float value)
        {
            SerializedObject so = new SerializedObject(target);
            SerializedProperty prop = so.FindProperty(fieldName);
            if (prop != null) { prop.floatValue = value; so.ApplyModifiedPropertiesWithoutUndo(); }
        }

        private static void SetBool(Object target, string fieldName, bool value)
        {
            SerializedObject so = new SerializedObject(target);
            SerializedProperty prop = so.FindProperty(fieldName);
            if (prop != null) { prop.boolValue = value; so.ApplyModifiedPropertiesWithoutUndo(); }
        }

        private static void SetObjectArray<T>(Object target, string fieldName, T[] values) where T : Object
        {
            SerializedObject so = new SerializedObject(target);
            SerializedProperty prop = so.FindProperty(fieldName);
            if (prop != null && prop.isArray)
            {
                prop.arraySize = values.Length;
                for (int i = 0; i < values.Length; i++)
                    prop.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }
    }
}

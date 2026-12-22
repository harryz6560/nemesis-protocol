using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace NemesisProtocol.EditorTools
{
    /// <summary>
    /// High-detail procedural 3D asset & PBR texture generator inspired by the Nemesis Protocol key art.
    /// Sculpts articulated dragon anatomy (muscular torso with baked blendshapes, horned crowned skull,
    /// fanged jaw, multi-fingered swept bat wings with warm leather PBR texture, clawed legs with talons,
    /// curved sickle tail blade, crystal obsidian armor clusters), articulated Ashen Hunter (breastplate,
    /// articulated legs/boots, hooded visor helm, flowing scarf + tattered cloak, runed greatsword,
    /// bowed wrist-crossbow), Colosseum fluted colonnades/arches, and seamless PBR textures.
    /// </summary>
    public static class ProceduralArtGenerator
    {
        public const string ArtRoot = "Assets/_Project/GeneratedArt";

        public struct ArtBundle
        {
            public Mesh dragonTorso;
            public Mesh dragonNeck;
            public Mesh dragonSkull;
            public Mesh dragonJaw;
            public Mesh dragonFangs;
            public Mesh dragonWing;
            public Mesh dragonWingBones;
            public Mesh dragonLegUpper;
            public Mesh dragonLegLower;
            public Mesh dragonClawFoot;
            public Mesh dragonTail;
            public Mesh dragonSickleBlade;
            public Mesh obsidianSpike;
            public Mesh obsidianCluster;
            public Mesh dragonHorn;
            public Mesh dragonHornSmall;

            public Mesh hunterTorso;
            public Mesh hunterLeg;
            public Mesh hunterArm;
            public Mesh hunterHelm;
            public Mesh hunterCloak;
            public Mesh hunterScarf;
            public Mesh greatswordBlade;
            public Mesh crossbowBow;

            public Mesh flutedPillar;
            public Mesh gothicArch;
            public Mesh brazierBowl;
            public Mesh rubbleChunk;
            public Mesh crackedGroundDecal;

            public Texture2D scaleAlbedo;
            public Texture2D scaleNormal;
            public Texture2D scaleFissureMask;
            public Texture2D wingAlbedo;
            public Texture2D wingNormal;
            public Texture2D stoneAlbedo;
            public Texture2D stoneNormal;
            public Texture2D bladeAlbedo;
            public Texture2D softParticle;
        }

        public static ArtBundle GenerateOrLoadAll()
        {
            EnsureFolder(ArtRoot);

            ArtBundle b = new ArtBundle
            {
                dragonTorso = SaveMesh("M_DragonTorso", BuildDragonTorsoWithBlendshapes()),
                dragonNeck = SaveMesh("M_DragonNeck", BuildCurvedLoft(new[]
                {
                    (new Vector3(0f, 0.0f, 0.0f), new Vector2(0.92f, 1.00f)),
                    (new Vector3(0f, 0.55f, 0.72f), new Vector2(0.76f, 0.86f)),
                    (new Vector3(0f, 1.15f, 1.38f), new Vector2(0.66f, 0.74f)),
                    (new Vector3(0f, 1.72f, 1.98f), new Vector2(0.58f, 0.66f)),
                    (new Vector3(0f, 1.92f, 2.38f), new Vector2(0.54f, 0.58f))
                }, 20, ridgeTop: true, keelBottom: true)),
                dragonSkull = SaveMesh("M_DragonSkull", BuildDragonSkull()),
                dragonJaw = SaveMesh("M_DragonJaw", BuildDragonJaw()),
                dragonFangs = SaveMesh("M_DragonFangs", BuildDragonFangs()),
                dragonWing = SaveMesh("M_DragonWing", BuildDragonWingMembrane()),
                dragonWingBones = SaveMesh("M_DragonWingBones", BuildDragonWingBones()),
                dragonLegUpper = SaveMesh("M_DragonLegUpper", BuildCurvedLoft(new[]
                {
                    (new Vector3(0f, 0.0f, 0.0f), new Vector2(0.68f, 0.84f)),
                    (new Vector3(0f, -0.7f, -0.25f), new Vector2(0.52f, 0.62f)),
                    (new Vector3(0f, -1.35f, -0.45f), new Vector2(0.40f, 0.46f))
                }, 14, ridgeTop: true)),
                dragonLegLower = SaveMesh("M_DragonLegLower", BuildCurvedLoft(new[]
                {
                    (new Vector3(0f, 0.0f, 0.0f), new Vector2(0.42f, 0.46f)),
                    (new Vector3(0f, -0.65f, 0.25f), new Vector2(0.32f, 0.36f)),
                    (new Vector3(0f, -1.25f, 0.48f), new Vector2(0.30f, 0.34f))
                }, 14)),
                dragonClawFoot = SaveMesh("M_DragonClawFoot", BuildDragonClawFoot()),
                dragonTail = SaveMesh("M_DragonTail", BuildDragonTail()),
                dragonSickleBlade = SaveMesh("M_DragonSickleBlade", BuildSickleTailBlade()),
                obsidianSpike = SaveMesh("M_ObsidianSpike", BuildCrystalShard(0.48f, 1.85f, 7, 0.32f)),
                obsidianCluster = SaveMesh("M_ObsidianCluster", BuildCrystalCluster()),
                dragonHorn = SaveMesh("M_DragonHorn", BuildCurvedHorn(2.65f, 0.30f)),
                dragonHornSmall = SaveMesh("M_DragonHornSmall", BuildCurvedHorn(1.35f, 0.18f)),

                hunterTorso = SaveMesh("M_HunterTorso", BuildHunterTorso()),
                hunterLeg = SaveMesh("M_HunterLeg", BuildHunterLeg()),
                hunterArm = SaveMesh("M_HunterArm", BuildHunterArm()),
                hunterHelm = SaveMesh("M_HunterHelm", BuildHunterHelm()),
                hunterCloak = SaveMesh("M_HunterCloak", BuildTatteredCloak()),
                hunterScarf = SaveMesh("M_HunterScarf", BuildFlowingScarf()),
                greatswordBlade = SaveMesh("M_GreatswordBlade", BuildGreatswordBlade()),
                crossbowBow = SaveMesh("M_CrossbowBow", BuildCrossbowBow()),

                flutedPillar = SaveMesh("M_FlutedPillar", BuildFlutedBrokenPillar(1.65f, 13f)),
                gothicArch = SaveMesh("M_GothicArch", BuildGothicArch(18.5f, 6.2f, 2.2f)),
                brazierBowl = SaveMesh("M_BrazierBowl", BuildBrazierBowl()),
                rubbleChunk = SaveMesh("M_RubbleChunk", BuildRockChunk()),
                crackedGroundDecal = SaveMesh("M_CrackedGroundDecal", BuildFlatDisc(32)),

                scaleAlbedo = GenerateScaleTexture("T_DragonScale_Albedo", TextureKind.Albedo),
                scaleNormal = GenerateScaleTexture("T_DragonScale_Normal", TextureKind.Normal),
                scaleFissureMask = GenerateScaleTexture("T_DragonScale_Fissure", TextureKind.Mask),
                wingAlbedo = GenerateWingTexture("T_DragonWing_Albedo", isNormal: false),
                wingNormal = GenerateWingTexture("T_DragonWing_Normal", isNormal: true),
                stoneAlbedo = GenerateStoneTexture("T_ColosseumStone_Albedo", isNormal: false),
                stoneNormal = GenerateStoneTexture("T_ColosseumStone_Normal", isNormal: true),
                bladeAlbedo = GenerateRuneBladeTexture("T_RunedBlade_Albedo"),
                softParticle = GenerateSoftParticleTexture("T_SoftParticle")
            };

            AssetDatabase.SaveAssets();
            return b;
        }

        private enum TextureKind { Albedo, Normal, Mask }

        // -------------------- DRAGON MESHES --------------------

        private static Mesh BuildDragonTorsoWithBlendshapes()
        {
            var profile = new[]
            {
                (new Vector3(0f, -0.40f, -3.2f), new Vector2(0.76f, 0.78f)),
                (new Vector3(0f, -0.08f, -2.1f), new Vector2(1.26f, 1.18f)),
                (new Vector3(0f, 0.14f, -0.9f), new Vector2(1.42f, 1.38f)),
                (new Vector3(0f, 0.28f, 0.55f), new Vector2(1.88f, 1.76f)), // deep muscular ribcage
                (new Vector3(0f, 0.44f, 1.85f), new Vector2(1.74f, 1.62f)), // broad shoulders
                (new Vector3(0f, 0.52f, 2.75f), new Vector2(1.02f, 1.00f))
            };

            Mesh mesh = BuildCurvedLoft(profile, 28, ridgeTop: true, keelBottom: true);
            Vector3[] baseVerts = mesh.vertices;
            Vector3[] deltaSpikes = new Vector3[baseVerts.Length];
            Vector3[] deltaChest = new Vector3[baseVerts.Length];

            for (int i = 0; i < baseVerts.Length; i++)
            {
                Vector3 v = baseVerts[i];
                if (v.y > 0.62f && Mathf.Abs(v.x) < 1.15f)
                {
                    float jagged = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(v.z * 4.2f));
                    deltaSpikes[i] = new Vector3(0f, jagged * 1.35f, -0.18f);
                }
                if (v.z > -0.2f && v.z < 2.2f && v.y < 0.28f)
                {
                    deltaChest[i] = new Vector3(Mathf.Sign(v.x) * 0.48f, -0.28f, 0.34f);
                }
            }

            mesh.AddBlendShapeFrame("Mut_ObsidianSpikes", 100f, deltaSpikes, null, null);
            mesh.AddBlendShapeFrame("Mut_ChestFissureVent", 100f, deltaChest, null, null);
            return mesh;
        }

        private static Mesh BuildDragonSkull()
        {
            var profile = new[]
            {
                (new Vector3(0f, 0.0f, -0.85f), new Vector2(1.02f, 0.78f)),
                (new Vector3(0f, 0.16f, -0.05f), new Vector2(1.12f, 0.72f)), // armored brow ridge
                (new Vector3(0f, 0.05f, 0.85f), new Vector2(0.76f, 0.52f)),
                (new Vector3(0f, -0.02f, 1.85f), new Vector2(0.50f, 0.36f)),
                (new Vector3(0f, -0.16f, 2.45f), new Vector2(0.24f, 0.20f))  // hooked nasal tip
            };
            return BuildCurvedLoft(profile, 18, ridgeTop: true);
        }

        private static Mesh BuildDragonJaw()
        {
            var profile = new[]
            {
                (new Vector3(0f, 0.0f, -0.35f), new Vector2(0.70f, 0.26f)),
                (new Vector3(0f, -0.06f, 0.70f), new Vector2(0.52f, 0.22f)),
                (new Vector3(0f, 0.02f, 1.72f), new Vector2(0.26f, 0.16f))
            };
            return BuildCurvedLoft(profile, 14, keelBottom: true);
        }

        private static Mesh BuildDragonFangs()
        {
            // Two rows of sharp conical fangs for upper & lower jaws
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i < 6; i++)
                {
                    float z = 0.25f + i * 0.26f;
                    float x = side * Mathf.Lerp(0.46f, 0.18f, i / 5f);
                    float len = (i == 4) ? 0.34f : 0.20f;
                    AppendCone(verts, uvs, tris, new Vector3(x, -0.02f, z), Vector3.down, 0.065f, len, 6);
                }
            }
            Mesh m = new Mesh();
            m.SetVertices(verts); m.SetUVs(0, uvs); m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            return m;
        }

        private static Mesh BuildDragonWingMembrane()
        {
            // Broad swept bat-like membrane matching the iconic arch silhouette in the key art
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            Vector3[] leadEdge =
            {
                new Vector3(0.0f, 0.0f, 0.0f),
                new Vector3(3.1f, 2.2f, 1.1f),   // high arched elbow
                new Vector3(6.4f, 4.1f, 0.4f),   // towering wing wrist crest
                new Vector3(10.8f, 2.2f, -2.0f)  // swept outer tip
            };
            Vector3[] trailEdge =
            {
                new Vector3(0.0f, -0.5f, -3.6f),
                new Vector3(2.9f, 0.4f, -2.9f),
                new Vector3(5.8f, 1.2f, -4.4f),
                new Vector3(9.4f, 0.2f, -3.8f)
            };

            const int steps = 28;
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                Vector3 lead = SamplePolyline(leadEdge, t);
                Vector3 trail = SamplePolyline(trailEdge, t);
                float scallop = Mathf.Abs(Mathf.Sin(t * Mathf.PI * 4f));
                trail += (lead - trail) * (0.28f * scallop);

                verts.Add(lead);
                verts.Add(Vector3.Lerp(lead, trail, 0.48f) + Vector3.up * 0.22f);
                verts.Add(trail);
                uvs.Add(new Vector2(t, 1f));
                uvs.Add(new Vector2(t, 0.5f));
                uvs.Add(new Vector2(t, 0f));
            }

            for (int i = 0; i < steps; i++)
            {
                int a = i * 3;
                int b = (i + 1) * 3;
                AddDoubleSidedQuad(tris, a, b, b + 1, a + 1);
                AddDoubleSidedQuad(tris, a + 1, b + 1, b + 2, a + 2);
            }

            Mesh m = new Mesh();
            m.SetVertices(verts); m.SetUVs(0, uvs); m.SetTriangles(tris, 0);
            m.RecalculateNormals(); m.RecalculateTangents();
            return m;
        }

        private static Mesh BuildDragonWingBones()
        {
            // Raised obsidian arm spar, wrist thumb claw, and 4 radiating finger struts
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            Vector3 wrist = new Vector3(6.4f, 4.1f, 0.4f);
            AppendTube(verts, uvs, tris, new Vector3(0f, 0f, 0f), new Vector3(3.1f, 2.2f, 1.1f), 0.34f, 0.26f, 8);
            AppendTube(verts, uvs, tris, new Vector3(3.1f, 2.2f, 1.1f), wrist, 0.26f, 0.20f, 8);
            AppendCone(verts, uvs, tris, wrist, new Vector3(0.3f, 0.9f, 0.5f).normalized, 0.19f, 1.25f, 7); // thumb spur

            Vector3[] tips =
            {
                new Vector3(10.8f, 2.2f, -2.0f),
                new Vector3(9.4f, 0.2f, -3.8f),
                new Vector3(6.9f, 0.7f, -4.3f),
                new Vector3(4.3f, 0.5f, -3.7f)
            };
            for (int i = 0; i < tips.Length; i++)
                AppendTube(verts, uvs, tris, wrist, tips[i], 0.14f, 0.04f, 6);

            Mesh m = new Mesh();
            m.SetVertices(verts); m.SetUVs(0, uvs); m.SetTriangles(tris, 0);
            m.RecalculateNormals(); m.RecalculateTangents();
            return m;
        }

        private static Mesh BuildDragonClawFoot()
        {
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            AppendTube(verts, uvs, tris, new Vector3(0f, 0.22f, 0f), new Vector3(0f, 0.0f, 0.25f), 0.36f, 0.42f, 8);
            float[] angles = { -38f, -12f, 12f, 38f };
            for (int i = 0; i < angles.Length; i++)
            {
                Vector3 dir = Quaternion.Euler(0f, angles[i], 0f) * Vector3.forward;
                Vector3 knuckle = new Vector3(0f, 0.08f, 0.2f) + dir * 0.62f;
                AppendTube(verts, uvs, tris, new Vector3(0f, 0.12f, 0.1f), knuckle, 0.16f, 0.11f, 6);
                AppendCone(verts, uvs, tris, knuckle, (dir + Vector3.down * 0.45f).normalized, 0.11f, 0.48f, 6);
            }
            Mesh m = new Mesh();
            m.SetVertices(verts); m.SetUVs(0, uvs); m.SetTriangles(tris, 0);
            m.RecalculateNormals(); m.RecalculateTangents();
            return m;
        }

        private static Mesh BuildDragonTail()
        {
            var profile = new[]
            {
                (new Vector3(0f, 0.0f, 0.0f), new Vector2(0.92f, 0.80f)),
                (new Vector3(0f, -0.18f, -1.9f), new Vector2(0.68f, 0.60f)),
                (new Vector3(0f, -0.28f, -3.9f), new Vector2(0.46f, 0.42f)),
                (new Vector3(0f, -0.05f, -5.9f), new Vector2(0.30f, 0.28f)),
                (new Vector3(0f, 0.35f, -7.8f), new Vector2(0.18f, 0.18f))
            };
            return BuildCurvedLoft(profile, 16, ridgeTop: true);
        }

        private static Mesh BuildSickleTailBlade()
        {
            // Curved crescent scythe blade matching the crimson Hunter Tail mutation artwork!
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            const int segs = 14;
            for (int i = 0; i <= segs; i++)
            {
                float t = i / (float)segs;
                float a = t * 1.9f;
                Vector3 inner = new Vector3(-Mathf.Sin(a) * 1.4f, 0f, -Mathf.Cos(a) * 1.1f - t * 1.8f);
                float bladeW = Mathf.Sin(t * Mathf.PI) * 1.25f + (1f - t) * 0.25f;
                Vector3 outer = inner + new Vector3(Mathf.Cos(a) * bladeW, 0f, -Mathf.Sin(a) * bladeW * 0.6f);
                Vector3 midTop = Vector3.Lerp(inner, outer, 0.32f) + Vector3.up * (0.16f * (1f - t * 0.6f));
                Vector3 midBot = Vector3.Lerp(inner, outer, 0.32f) - Vector3.up * (0.16f * (1f - t * 0.6f));

                verts.Add(inner); verts.Add(midTop); verts.Add(outer); verts.Add(midBot);
                uvs.Add(new Vector2(t, 0f)); uvs.Add(new Vector2(t, 0.5f));
                uvs.Add(new Vector2(t, 1f)); uvs.Add(new Vector2(t, 0.5f));
            }
            for (int i = 0; i < segs; i++)
            {
                int a = i * 4, b = (i + 1) * 4;
                AddQuad(tris, a, b, b + 1, a + 1);
                AddQuad(tris, a + 1, b + 1, b + 2, a + 2);
                AddQuad(tris, a + 2, b + 2, b + 3, a + 3);
                AddQuad(tris, a + 3, b + 3, b, a);
            }
            Mesh m = new Mesh();
            m.SetVertices(verts); m.SetUVs(0, uvs); m.SetTriangles(tris, 0);
            m.RecalculateNormals(); m.RecalculateTangents();
            return m;
        }

        private static Mesh BuildCrystalCluster()
        {
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            AppendCone(verts, uvs, tris, Vector3.zero, Vector3.up, 0.42f, 2.2f, 6);
            AppendCone(verts, uvs, tris, new Vector3(0.32f, 0f, -0.15f), new Vector3(0.42f, 0.88f, -0.2f).normalized, 0.28f, 1.5f, 6);
            AppendCone(verts, uvs, tris, new Vector3(-0.32f, 0f, -0.12f), new Vector3(-0.38f, 0.9f, -0.22f).normalized, 0.26f, 1.35f, 6);
            AppendCone(verts, uvs, tris, new Vector3(0f, 0f, -0.35f), new Vector3(0f, 0.7f, -0.7f).normalized, 0.24f, 1.25f, 6);
            Mesh m = new Mesh();
            m.SetVertices(verts); m.SetUVs(0, uvs); m.SetTriangles(tris, 0);
            m.RecalculateNormals(); m.RecalculateTangents();
            return m;
        }

        private static Mesh BuildCrystalShard(float radius, float height, int sides, float bendZ)
        {
            var profile = new[]
            {
                (new Vector3(0f, 0f, 0f), new Vector2(radius, radius * 1.3f)),
                (new Vector3(0f, height * 0.45f, -bendZ * 0.4f), new Vector2(radius * 0.78f, radius * 0.95f)),
                (new Vector3(0f, height, -bendZ), new Vector2(0.03f, 0.03f))
            };
            return BuildCurvedLoft(profile, sides);
        }

        private static Mesh BuildCurvedHorn(float length, float baseRadius)
        {
            var profile = new[]
            {
                (new Vector3(0f, 0f, 0f), new Vector2(baseRadius, baseRadius)),
                (new Vector3(0f, length * 0.35f, -length * 0.30f), new Vector2(baseRadius * 0.68f, baseRadius * 0.68f)),
                (new Vector3(0f, length * 0.72f, -length * 0.70f), new Vector2(baseRadius * 0.38f, baseRadius * 0.38f)),
                (new Vector3(0f, length * 0.96f, -length * 1.08f), new Vector2(0.03f, 0.03f))
            };
            return BuildCurvedLoft(profile, 12);
        }

        // -------------------- HUNTER MESHES --------------------

        private static Mesh BuildHunterTorso()
        {
            var profile = new[]
            {
                (new Vector3(0f, -0.35f, 0f), new Vector2(0.28f, 0.22f)),
                (new Vector3(0f, 0.05f, 0f), new Vector2(0.25f, 0.20f)),
                (new Vector3(0f, 0.44f, 0.05f), new Vector2(0.42f, 0.32f)), // sculpted breastplate
                (new Vector3(0f, 0.62f, 0f), new Vector2(0.30f, 0.22f))
            };
            return BuildCurvedLoft(profile, 16, keelBottom: true);
        }

        private static Mesh BuildHunterLeg()
        {
            var profile = new[]
            {
                (new Vector3(0f, 0.0f, 0f), new Vector2(0.16f, 0.17f)),
                (new Vector3(0f, -0.45f, 0.03f), new Vector2(0.12f, 0.13f)), // knee greave
                (new Vector3(0f, -0.82f, -0.02f), new Vector2(0.10f, 0.12f)),
                (new Vector3(0f, -0.92f, 0.14f), new Vector2(0.12f, 0.20f))   // armored boot
            };
            return BuildCurvedLoft(profile, 10);
        }

        private static Mesh BuildHunterArm()
        {
            var profile = new[]
            {
                (new Vector3(0f, 0.0f, 0f), new Vector2(0.12f, 0.12f)),
                (new Vector3(0f, -0.32f, 0.04f), new Vector2(0.10f, 0.10f)),
                (new Vector3(0f, -0.62f, 0.12f), new Vector2(0.11f, 0.10f)) // armored gauntlet
            };
            return BuildCurvedLoft(profile, 10);
        }

        private static Mesh BuildHunterHelm()
        {
            var profile = new[]
            {
                (new Vector3(0f, -0.14f, 0f), new Vector2(0.20f, 0.22f)),
                (new Vector3(0f, 0.08f, 0.04f), new Vector2(0.25f, 0.27f)),
                (new Vector3(0f, 0.34f, -0.06f), new Vector2(0.17f, 0.24f)),
                (new Vector3(0f, 0.48f, -0.22f), new Vector2(0.03f, 0.06f)) // pointed assassin hood
            };
            return BuildCurvedLoft(profile, 14);
        }

        private static Mesh BuildTatteredCloak()
        {
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            const int segX = 10, segY = 8;
            for (int y = 0; y <= segY; y++)
            {
                float v = y / (float)segY;
                float width = Mathf.Lerp(0.38f, 0.72f, v);
                float bendZ = -v * v * 0.34f;
                for (int x = 0; x <= segX; x++)
                {
                    float u = x / (float)segX;
                    float px = (u - 0.5f) * 2f * width;
                    float tatter = (y >= segY - 1) ? Mathf.Abs(Mathf.Sin(u * Mathf.PI * 6f)) * (0.28f * (y - segY + 2) * 0.5f) : 0f;
                    verts.Add(new Vector3(px, -v * 1.38f + tatter, bendZ - Mathf.Abs(u - 0.5f) * 0.1f));
                    uvs.Add(new Vector2(u, v));
                }
            }
            for (int y = 0; y < segY; y++)
                for (int x = 0; x < segX; x++)
                {
                    int i0 = y * (segX + 1) + x;
                    AddDoubleSidedQuad(tris, i0, i0 + 1, i0 + segX + 2, i0 + segX + 1);
                }
            Mesh m = new Mesh();
            m.SetVertices(verts); m.SetUVs(0, uvs); m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            return m;
        }

        private static Mesh BuildFlowingScarf()
        {
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            const int segs = 10;
            for (int i = 0; i <= segs; i++)
            {
                float t = i / (float)segs;
                float z = -t * 1.35f;
                float y = Mathf.Sin(t * 4.5f) * 0.12f - t * 0.15f;
                float w = Mathf.Lerp(0.14f, 0.04f, t);
                verts.Add(new Vector3(-w, y, z));
                verts.Add(new Vector3(w, y, z));
                uvs.Add(new Vector2(0f, t)); uvs.Add(new Vector2(1f, t));
            }
            for (int i = 0; i < segs; i++)
            {
                int a = i * 2;
                AddDoubleSidedQuad(tris, a, a + 1, a + 3, a + 2);
            }
            Mesh m = new Mesh();
            m.SetVertices(verts); m.SetUVs(0, uvs); m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            return m;
        }

        private static Mesh BuildGreatswordBlade()
        {
            var profile = new[]
            {
                (new Vector3(0f, 0f, 0.0f), new Vector2(0.16f, 0.036f)),
                (new Vector3(0f, 0f, 0.95f), new Vector2(0.20f, 0.030f)),
                (new Vector3(0f, 0f, 1.95f), new Vector2(0.14f, 0.024f)),
                (new Vector3(0f, 0f, 2.48f), new Vector2(0.01f, 0.008f))
            };
            return BuildCurvedLoft(profile, 8);
        }

        private static Mesh BuildCrossbowBow()
        {
            var profile = new[]
            {
                (new Vector3(-0.38f, 0f, -0.07f), new Vector2(0.02f, 0.02f)),
                (new Vector3(-0.24f, 0f, 0.10f), new Vector2(0.035f, 0.035f)),
                (new Vector3(0.0f, 0f, 0.18f), new Vector2(0.048f, 0.048f)),
                (new Vector3(0.24f, 0f, 0.10f), new Vector2(0.035f, 0.035f)),
                (new Vector3(0.38f, 0f, -0.07f), new Vector2(0.02f, 0.02f))
            };
            return BuildCurvedLoft(profile, 8);
        }

        // -------------------- ENVIRONMENT MESHES --------------------

        private static Mesh BuildFlutedBrokenPillar(float radius, float height)
        {
            const int sides = 24;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            float[] heights = { 0f, 0.08f, 0.12f, 0.85f, 0.92f, 1.0f };
            float[] scales = { 1.42f, 1.32f, 1.0f, 0.95f, 1.24f, 1.02f };

            for (int r = 0; r < heights.Length; r++)
            {
                for (int s = 0; s <= sides; s++)
                {
                    float u = s / (float)sides;
                    float a = u * Mathf.PI * 2f;
                    float flute = (r == 2 || r == 3) ? (0.92f + 0.08f * Mathf.Cos(a * 12f)) : 1f;
                    float rad = radius * scales[r] * flute;
                    float y = heights[r] * height;
                    if (r == heights.Length - 1)
                        y -= Mathf.Abs(Mathf.Sin(a * 3f + 0.7f)) * (height * 0.12f);
                    verts.Add(new Vector3(Mathf.Cos(a) * rad, y, Mathf.Sin(a) * rad));
                    uvs.Add(new Vector2(u * 2f, heights[r] * 3f));
                }
            }

            int stride = sides + 1;
            for (int r = 0; r < heights.Length - 1; r++)
                for (int s = 0; s < sides; s++)
                {
                    int i0 = r * stride + s;
                    AddQuad(tris, i0, i0 + stride, i0 + stride + 1, i0 + 1);
                }

            int centerIdx = verts.Count;
            verts.Add(new Vector3(0f, height * 0.92f, 0f));
            uvs.Add(new Vector2(0.5f, 0.5f));
            int topStart = (heights.Length - 1) * stride;
            for (int s = 0; s < sides; s++)
            {
                tris.Add(topStart + s); tris.Add(centerIdx); tris.Add(topStart + s + 1);
            }

            Mesh m = new Mesh();
            m.SetVertices(verts); m.SetUVs(0, uvs); m.SetTriangles(tris, 0);
            m.RecalculateNormals(); m.RecalculateTangents();
            return m;
        }

        private static Mesh BuildGothicArch(float span, float rise, float thickness)
        {
            const int segs = 18;
            var profile = new (Vector3, Vector2)[segs + 1];
            for (int i = 0; i <= segs; i++)
            {
                float t = i / (float)segs;
                float z = (t - 0.5f) * span;
                float archY = (1f - Mathf.Pow(Mathf.Abs(t * 2f - 1f), 1.48f)) * rise;
                profile[i] = (new Vector3(0f, archY, z), new Vector2(thickness * 0.65f, thickness * 0.58f));
            }
            return BuildCurvedLoft(profile, 8);
        }

        private static Mesh BuildBrazierBowl()
        {
            var profile = new[]
            {
                (new Vector3(0f, 0f, 0f), new Vector2(0.45f, 0.45f)),
                (new Vector3(0f, 0.55f, 0f), new Vector2(0.24f, 0.24f)),
                (new Vector3(0f, 1.45f, 0f), new Vector2(0.32f, 0.32f)),
                (new Vector3(0f, 1.98f, 0f), new Vector2(0.88f, 0.88f)),
                (new Vector3(0f, 2.40f, 0f), new Vector2(1.15f, 1.15f)),
                (new Vector3(0f, 2.22f, 0f), new Vector2(0.92f, 0.92f))
            };
            return BuildCurvedLoft(profile, 14);
        }

        private static Mesh BuildRockChunk()
        {
            Mesh m = new Mesh();
            Vector3[] verts =
            {
                new Vector3(0f, 0.6f, 0f), new Vector3(0.55f, 0.1f, 0.45f),
                new Vector3(-0.55f, 0.2f, 0.35f), new Vector3(-0.35f, 0.15f, -0.55f),
                new Vector3(0.50f, 0.05f, -0.45f), new Vector3(0f, -0.45f, 0f)
            };
            int[] tris = { 0,1,2, 0,2,3, 0,3,4, 0,4,1, 5,2,1, 5,3,2, 5,4,3, 5,1,4 };
            m.vertices = verts; m.triangles = tris;
            m.RecalculateNormals();
            return m;
        }

        private static Mesh BuildFlatDisc(int segs)
        {
            var verts = new Vector3[segs + 1];
            var uvs = new Vector2[segs + 1];
            var tris = new int[segs * 3];
            verts[0] = Vector3.zero; uvs[0] = new Vector2(0.5f, 0.5f);
            for (int i = 0; i < segs; i++)
            {
                float a = i / (float)segs * Mathf.PI * 2f;
                verts[i + 1] = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                uvs[i + 1] = new Vector2(Mathf.Cos(a) * 0.5f + 0.5f, Mathf.Sin(a) * 0.5f + 0.5f);
                tris[i * 3] = 0; tris[i * 3 + 1] = (i + 1) % segs + 1; tris[i * 3 + 2] = i + 1;
            }
            Mesh m = new Mesh { vertices = verts, uv = uvs, triangles = tris };
            m.RecalculateNormals();
            return m;
        }

        // -------------------- GEOMETRY HELPERS --------------------

        private static void AppendTube(List<Vector3> verts, List<Vector2> uvs, List<int> tris, Vector3 a, Vector3 b, float rA, float rB, int segs)
        {
            int start = verts.Count;
            Vector3 dir = (b - a).normalized;
            Vector3 refUp = Mathf.Abs(Vector3.Dot(dir, Vector3.up)) > 0.9f ? Vector3.forward : Vector3.up;
            Vector3 right = Vector3.Cross(refUp, dir).normalized;
            Vector3 up = Vector3.Cross(dir, right).normalized;

            for (int i = 0; i <= segs; i++)
            {
                float u = i / (float)segs;
                float ang = u * Mathf.PI * 2f;
                Vector3 offset = right * Mathf.Cos(ang) + up * Mathf.Sin(ang);
                verts.Add(a + offset * rA); uvs.Add(new Vector2(u, 0f));
                verts.Add(b + offset * rB); uvs.Add(new Vector2(u, 1f));
            }
            for (int i = 0; i < segs; i++)
            {
                int k = start + i * 2;
                AddQuad(tris, k, k + 1, k + 3, k + 2);
            }
        }

        private static void AppendCone(List<Vector3> verts, List<Vector2> uvs, List<int> tris, Vector3 basePos, Vector3 dir, float radius, float length, int segs)
        {
            int start = verts.Count;
            Vector3 d = dir.normalized;
            Vector3 refUp = Mathf.Abs(Vector3.Dot(d, Vector3.up)) > 0.9f ? Vector3.forward : Vector3.up;
            Vector3 right = Vector3.Cross(refUp, d).normalized;
            Vector3 up = Vector3.Cross(d, right).normalized;

            Vector3 tip = basePos + d * length;
            verts.Add(tip); uvs.Add(new Vector2(0.5f, 1f));
            for (int i = 0; i <= segs; i++)
            {
                float u = i / (float)segs;
                float ang = u * Mathf.PI * 2f;
                verts.Add(basePos + (right * Mathf.Cos(ang) + up * Mathf.Sin(ang)) * radius);
                uvs.Add(new Vector2(u, 0f));
            }
            for (int i = 0; i < segs; i++)
            {
                tris.Add(start); tris.Add(start + 1 + i + 1); tris.Add(start + 1 + i);
            }
        }

        private static Mesh BuildCurvedLoft((Vector3 center, Vector2 radii)[] sections, int ringSegments, bool ridgeTop = false, bool keelBottom = false)
        {
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            for (int s = 0; s < sections.Length; s++)
            {
                Vector3 c = sections[s].center;
                Vector2 r = sections[s].radii;
                Vector3 tangent = s == 0
                    ? (sections[1].center - sections[0].center).normalized
                    : s == sections.Length - 1
                        ? (sections[s].center - sections[s - 1].center).normalized
                        : (sections[s + 1].center - sections[s - 1].center).normalized;

                if (tangent.sqrMagnitude < 0.001f) tangent = Vector3.forward;
                Vector3 refUp = Mathf.Abs(Vector3.Dot(tangent, Vector3.up)) > 0.9f ? Vector3.forward : Vector3.up;
                Vector3 right = Vector3.Cross(refUp, tangent).normalized;
                Vector3 up = Vector3.Cross(tangent, right).normalized;

                float v = s / (float)(sections.Length - 1);
                for (int i = 0; i <= ringSegments; i++)
                {
                    float u = i / (float)ringSegments;
                    float a = u * Mathf.PI * 2f;
                    float cos = Mathf.Cos(a);
                    float sin = Mathf.Sin(a);
                    float rx = r.x, ry = r.y;
                    if (ridgeTop && sin > 0.7f) ry *= 1.18f;
                    if (keelBottom && sin < -0.6f) ry *= 1.15f;
                    verts.Add(c + right * (cos * rx) + up * (sin * ry));
                    uvs.Add(new Vector2(u, v));
                }
            }

            int stride = ringSegments + 1;
            for (int s = 0; s < sections.Length - 1; s++)
                for (int i = 0; i < ringSegments; i++)
                {
                    int i0 = s * stride + i;
                    AddQuad(tris, i0, i0 + stride, i0 + stride + 1, i0 + 1);
                }

            int startCap = verts.Count;
            verts.Add(sections[0].center); uvs.Add(new Vector2(0.5f, 0f));
            for (int i = 0; i < ringSegments; i++) { tris.Add(startCap); tris.Add(i + 1); tris.Add(i); }

            int endCap = verts.Count;
            int lastStart = (sections.Length - 1) * stride;
            verts.Add(sections[sections.Length - 1].center); uvs.Add(new Vector2(0.5f, 1f));
            for (int i = 0; i < ringSegments; i++) { tris.Add(endCap); tris.Add(lastStart + i); tris.Add(lastStart + i + 1); }

            Mesh m = new Mesh();
            m.SetVertices(verts); m.SetUVs(0, uvs); m.SetTriangles(tris, 0);
            m.RecalculateNormals(); m.RecalculateTangents();
            return m;
        }

        private static Vector3 SamplePolyline(Vector3[] pts, float t)
        {
            float scaled = t * (pts.Length - 1);
            int idx = Mathf.Clamp(Mathf.FloorToInt(scaled), 0, pts.Length - 2);
            return Vector3.Lerp(pts[idx], pts[idx + 1], scaled - idx);
        }

        private static void AddQuad(List<int> tris, int a, int b, int c, int d)
        {
            tris.Add(a); tris.Add(b); tris.Add(c);
            tris.Add(a); tris.Add(c); tris.Add(d);
        }

        private static void AddDoubleSidedQuad(List<int> tris, int a, int b, int c, int d)
        {
            AddQuad(tris, a, b, c, d);
            AddQuad(tris, b, a, d, c);
        }

        // -------------------- PROCEDURAL PBR TEXTURES --------------------

        private static Texture2D GenerateScaleTexture(string name, TextureKind kind)
        {
            string path = $"{ArtRoot}/{name}.png";
            const int size = 512;
            float[,] height = new float[size, size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size * 18f;
                    float v = y / (float)size * 18f;
                    int row = Mathf.FloorToInt(v);
                    float fx = Mathf.Repeat(u + (row % 2 == 0 ? 0f : 0.5f), 1f) - 0.5f;
                    float fy = Mathf.Repeat(v, 1f) - 0.5f;
                    float d = Mathf.Sqrt(fx * fx * 1.45f + fy * fy);
                    float micro = Mathf.PerlinNoise(x * 0.08f, y * 0.08f) * 0.14f;
                    height[x, y] = Mathf.Clamp01(1f - d * 1.85f + micro);
                }
            }
            return WriteHeightDerivedTexture(path, height, size, kind, 3.8f);
        }

        private static Texture2D GenerateWingTexture(string name, bool isNormal)
        {
            string path = $"{ArtRoot}/{name}.png";
            const int size = 256;
            float[,] height = new float[size, size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size;
                    float v = y / (float)size;
                    float veins = Mathf.Abs(Mathf.Sin((u * 14f + Mathf.PerlinNoise(u * 6f, v * 6f) * 1.4f)));
                    float ridge = Mathf.SmoothStep(0.18f, 0.02f, veins);
                    float pore = Mathf.PerlinNoise(u * 22f, v * 22f) * 0.35f;
                    height[x, y] = Mathf.Clamp01(0.42f + pore + ridge * 0.25f);
                }
            }

            if (!isNormal)
            {
                Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true, false);
                Color[] px = new Color[size * size];
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float h = height[x, y];
                        // Warm reddish-brown leathery membrane matching the key art wings!
                        px[y * size + x] = new Color(Mathf.Lerp(0.18f, 0.48f, h), Mathf.Lerp(0.08f, 0.22f, h), Mathf.Lerp(0.07f, 0.15f, h), 1f);
                    }
                return SaveTexture(path, tex, px, isNormal: false, sRGB: true);
            }

            return WriteHeightDerivedTexture(path, height, size, TextureKind.Normal, 2.6f);
        }

        private static Texture2D GenerateStoneTexture(string name, bool isNormal)
        {
            string path = $"{ArtRoot}/{name}.png";
            const int size = 512;
            float[,] height = new float[size, size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size;
                    float v = y / (float)size;
                    int row = Mathf.FloorToInt(v * 6f);
                    float bu = Mathf.Repeat(u * 4f + (row % 2 == 0 ? 0f : 0.5f), 1f);
                    float bv = Mathf.Repeat(v * 6f, 1f);
                    float edge = Mathf.Min(Mathf.Min(bu, 1f - bu), Mathf.Min(bv, 1f - bv));
                    float block = Mathf.SmoothStep(0.0f, 0.08f, edge);
                    float grit = Mathf.PerlinNoise(u * 24f, v * 24f) * 0.3f + Mathf.PerlinNoise(u * 64f, v * 64f) * 0.18f;
                    height[x, y] = Mathf.Clamp01(block * (0.62f + grit * 0.38f));
                }
            }
            return WriteHeightDerivedTexture(path, height, size, isNormal ? TextureKind.Normal : TextureKind.Albedo, 3.2f, stoneTint: true);
        }

        private static Texture2D GenerateRuneBladeTexture(string name)
        {
            string path = $"{ArtRoot}/{name}.png";
            const int size = 256;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true, false);
            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size;
                    float v = y / (float)size;
                    float fuller = Mathf.SmoothStep(0.08f, 0.0f, Mathf.Abs(u - 0.5f));
                    float rune = fuller * (Mathf.Abs(Mathf.Sin(v * 28f)) > 0.65f ? 1f : 0f);
                    Color steel = new Color(0.32f, 0.44f, 0.56f, 1f);
                    Color glow = new Color(0.0f, 0.95f, 1.0f, 1f);
                    px[y * size + x] = Color.Lerp(steel, glow, rune * 0.95f);
                }
            return SaveTexture(path, tex, px, isNormal: false, sRGB: true);
        }

        private static Texture2D GenerateSoftParticleTexture(string name)
        {
            string path = $"{ArtRoot}/{name}.png";
            const int size = 128;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true, false);
            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 2f - 1f;
                    float v = (y + 0.5f) / size * 2f - 1f;
                    float d = Mathf.Clamp01(Mathf.Sqrt(u * u + v * v));
                    // Smooth radial Gaussian-like falloff so particles NEVER look like squares!
                    float alpha = Mathf.Pow(1f - d, 2.6f) * Mathf.SmoothStep(1f, 0.72f, d);
                    px[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(path);
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.alphaIsTransparency = true;
                importer.sRGBTexture = true;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Texture2D WriteHeightDerivedTexture(string path, float[,] height, int size, TextureKind kind, float normalStrength, bool stoneTint = false)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true, kind != TextureKind.Albedo);
            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float h = height[x, y];
                    if (kind == TextureKind.Albedo)
                    {
                        float shade = stoneTint ? Mathf.Lerp(0.24f, 0.95f, h) : Mathf.Lerp(0.16f, 0.92f, h * h);
                        px[y * size + x] = stoneTint
                            ? new Color(shade * 0.92f, shade * 0.91f, shade, 1f)
                            : new Color(shade * 0.80f, shade * 0.85f, shade * 0.95f, 1f);
                    }
                    else if (kind == TextureKind.Mask)
                    {
                        float fissure = Mathf.SmoothStep(0.34f, 0.02f, h);
                        px[y * size + x] = new Color(fissure, fissure, fissure, 1f);
                    }
                    else
                    {
                        float hL = height[(x + size - 1) % size, y];
                        float hR = height[(x + 1) % size, y];
                        float hD = height[x, (y + size - 1) % size];
                        float hU = height[x, (y + 1) % size];
                        Vector3 n = new Vector3((hL - hR) * normalStrength, (hD - hU) * normalStrength, 1f).normalized;
                        px[y * size + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
                    }
                }
            return SaveTexture(path, tex, px, isNormal: kind == TextureKind.Normal, sRGB: kind == TextureKind.Albedo);
        }

        private static Texture2D SaveTexture(string path, Texture2D tex, Color[] px, bool isNormal, bool sRGB)
        {
            tex.SetPixels(px);
            tex.Apply();
            System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(path);
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                importer.wrapMode = TextureWrapMode.Repeat;
                if (isNormal) importer.textureType = TextureImporterType.NormalMap;
                importer.sRGBTexture = sRGB;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Mesh SaveMesh(string name, Mesh mesh)
        {
            string path = $"{ArtRoot}/{name}.asset";
            if (AssetDatabase.LoadAssetAtPath<Mesh>(path) != null)
                AssetDatabase.DeleteAsset(path);
            mesh.name = name;
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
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
    }
}

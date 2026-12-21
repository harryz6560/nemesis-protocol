using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace NemesisProtocol.EditorTools
{
    /// <summary>
    /// Procedurally sculpts smooth organic dark-fantasy 3D meshes (with real Blendshapes
    /// on Vexarion's torso!), Gothic ruin architecture, and seamless PBR textures
    /// (obsidian dragon scale albedo, normal, fissure mask, and weathered colosseum basalt).
    /// All assets are saved cleanly under Assets/_Project/GeneratedArt via AssetDatabase.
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
            public Mesh dragonWing;
            public Mesh dragonLeg;
            public Mesh dragonTail;
            public Mesh dragonTailBlade;
            public Mesh obsidianSpike;
            public Mesh dragonHorn;

            public Mesh hunterTorso;
            public Mesh hunterHelm;
            public Mesh hunterCloak;
            public Mesh greatswordBlade;
            public Mesh crossbowBow;

            public Mesh flutedPillar;
            public Mesh gothicArch;
            public Mesh brazierBowl;

            public Texture2D scaleAlbedo;
            public Texture2D scaleNormal;
            public Texture2D scaleFissureMask;
            public Texture2D stoneAlbedo;
            public Texture2D stoneNormal;
        }

        public static ArtBundle GenerateOrLoadAll()
        {
            EnsureFolder(ArtRoot);

            ArtBundle b = new ArtBundle
            {
                dragonTorso = SaveMesh("M_DragonTorso", BuildDragonTorsoWithBlendshapes()),
                dragonNeck = SaveMesh("M_DragonNeck", BuildCurvedLoft(new[]
                {
                    (new Vector3(0f, 0.0f, 0.0f), new Vector2(0.85f, 0.92f)),
                    (new Vector3(0f, 0.55f, 0.75f), new Vector2(0.70f, 0.78f)),
                    (new Vector3(0f, 1.25f, 1.45f), new Vector2(0.62f, 0.68f)),
                    (new Vector3(0f, 1.75f, 2.05f), new Vector2(0.58f, 0.62f))
                }, 16, ridgeTop: true)),
                dragonSkull = SaveMesh("M_DragonSkull", BuildDragonSkull()),
                dragonJaw = SaveMesh("M_DragonJaw", BuildDragonJaw()),
                dragonWing = SaveMesh("M_DragonWing", BuildDragonWing()),
                dragonLeg = SaveMesh("M_DragonLeg", BuildDragonLeg()),
                dragonTail = SaveMesh("M_DragonTail", BuildDragonTail()),
                dragonTailBlade = SaveMesh("M_DragonTailBlade", BuildBarbedTailBlade()),
                obsidianSpike = SaveMesh("M_ObsidianSpike", BuildCrystalShard(0.45f, 1.65f, 6, 0.25f)),
                dragonHorn = SaveMesh("M_DragonHorn", BuildCurvedHorn(2.2f, 0.28f)),

                hunterTorso = SaveMesh("M_HunterTorso", BuildHunterTorso()),
                hunterHelm = SaveMesh("M_HunterHelm", BuildHunterHelm()),
                hunterCloak = SaveMesh("M_HunterCloak", BuildTatteredCloak()),
                greatswordBlade = SaveMesh("M_GreatswordBlade", BuildGreatswordBlade()),
                crossbowBow = SaveMesh("M_CrossbowBow", BuildCrossbowBow()),

                flutedPillar = SaveMesh("M_FlutedPillar", BuildFlutedBrokenPillar(1.65f, 13f)),
                gothicArch = SaveMesh("M_GothicArch", BuildGothicArch(18.5f, 6.2f, 2.2f)),
                brazierBowl = SaveMesh("M_BrazierBowl", BuildBrazierBowl()),

                scaleAlbedo = GenerateScaleTexture("T_DragonScale_Albedo", TextureKind.Albedo),
                scaleNormal = GenerateScaleTexture("T_DragonScale_Normal", TextureKind.Normal),
                scaleFissureMask = GenerateScaleTexture("T_DragonScale_Fissure", TextureKind.Mask),
                stoneAlbedo = GenerateStoneTexture("T_ColosseumStone_Albedo", isNormal: false),
                stoneNormal = GenerateStoneTexture("T_ColosseumStone_Normal", isNormal: true)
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
                (new Vector3(0f, -0.35f, -3.1f), new Vector2(0.70f, 0.72f)),
                (new Vector3(0f, -0.05f, -2.0f), new Vector2(1.25f, 1.15f)),
                (new Vector3(0f, 0.15f, -0.8f), new Vector2(1.42f, 1.38f)),
                (new Vector3(0f, 0.30f, 0.6f), new Vector2(1.78f, 1.68f)), // muscular chest
                (new Vector3(0f, 0.42f, 1.75f), new Vector2(1.62f, 1.52f)), // shoulder girdle
                (new Vector3(0f, 0.50f, 2.65f), new Vector2(0.95f, 0.96f))
            };

            Mesh mesh = BuildCurvedLoft(profile, 22, ridgeTop: true, keelBottom: true);
            Vector3[] baseVerts = mesh.vertices;
            Vector3[] deltaSpikes = new Vector3[baseVerts.Length];
            Vector3[] deltaChest = new Vector3[baseVerts.Length];

            for (int i = 0; i < baseVerts.Length; i++)
            {
                Vector3 v = baseVerts[i];
                // Blendshape 0: Mut_ObsidianSpikes — extrudes jagged dorsal plates along spine & shoulders
                if (v.y > 0.6f && Mathf.Abs(v.x) < 1.1f)
                {
                    float jagged = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(v.z * 3.8f));
                    deltaSpikes[i] = new Vector3(0f, jagged * 1.15f, -0.15f);
                }
                // Blendshape 1: Mut_ChestFissureVent — widens ribcage/chest core forward
                if (v.z > -0.2f && v.z < 2.1f && v.y < 0.25f)
                {
                    deltaChest[i] = new Vector3(Mathf.Sign(v.x) * 0.42f, -0.22f, 0.28f);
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
                (new Vector3(0f, 0.0f, -0.8f), new Vector2(0.95f, 0.72f)), // broad cranium
                (new Vector3(0f, 0.12f, -0.1f), new Vector2(1.05f, 0.68f)), // brow ridge
                (new Vector3(0f, 0.04f, 0.8f), new Vector2(0.72f, 0.48f)),  // mid snout
                (new Vector3(0f, -0.02f, 1.75f), new Vector2(0.46f, 0.34f)), // nostrils
                (new Vector3(0f, -0.12f, 2.25f), new Vector2(0.22f, 0.18f))  // hooked snout tip
            };
            return BuildCurvedLoft(profile, 14, ridgeTop: true);
        }

        private static Mesh BuildDragonJaw()
        {
            var profile = new[]
            {
                (new Vector3(0f, 0.0f, -0.35f), new Vector2(0.65f, 0.24f)),
                (new Vector3(0f, -0.05f, 0.65f), new Vector2(0.48f, 0.20f)),
                (new Vector3(0f, 0.02f, 1.55f), new Vector2(0.24f, 0.15f))
            };
            return BuildCurvedLoft(profile, 10, keelBottom: true);
        }

        private static Mesh BuildDragonWing()
        {
            // Bat-like swept dragon wing with scalloped trailing membrane (extends along +X)
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            Vector3[] leadEdge =
            {
                new Vector3(0.0f, 0.0f, 0.0f),
                new Vector3(2.8f, 1.6f, 0.9f),   // wing elbow
                new Vector3(5.8f, 2.6f, 0.2f),   // wrist crest
                new Vector3(9.4f, 1.7f, -1.5f)   // outer wingtip
            };
            Vector3[] trailEdge =
            {
                new Vector3(0.0f, -0.3f, -3.4f),
                new Vector3(2.6f, 0.3f, -2.5f),
                new Vector3(5.2f, 0.8f, -3.8f),
                new Vector3(8.1f, 0.4f, -3.2f)
            };

            const int steps = 16;
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                Vector3 lead = SamplePolyline(leadEdge, t);
                Vector3 trail = SamplePolyline(trailEdge, t);
                // Scallop inward between wing finger struts
                float scallop = Mathf.Abs(Mathf.Sin(t * Mathf.PI * 3f));
                trail += (lead - trail) * (0.28f * scallop);

                // Thickness ridge along leading bone spar
                verts.Add(lead + Vector3.up * 0.14f);
                verts.Add(lead - Vector3.up * 0.10f);
                verts.Add(trail);

                uvs.Add(new Vector2(t, 1f));
                uvs.Add(new Vector2(t, 0.8f));
                uvs.Add(new Vector2(t, 0f));
            }

            for (int i = 0; i < steps; i++)
            {
                int a = i * 3;
                int b = (i + 1) * 3;
                // Upper membrane + leading spar
                AddQuad(tris, a, b, b + 2, a + 2);
                AddQuad(tris, b, a, a + 1, b + 1);
                // Underside membrane
                AddQuad(tris, b + 2, b + 1, a + 1, a + 2);
            }

            Mesh m = new Mesh();
            m.SetVertices(verts);
            m.SetUVs(0, uvs);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateTangents();
            return m;
        }

        private static Mesh BuildDragonLeg()
        {
            var profile = new[]
            {
                (new Vector3(0f, 1.3f, 0.0f), new Vector2(0.68f, 0.78f)),  // hip/shoulder
                (new Vector3(0f, 0.45f, -0.35f), new Vector2(0.46f, 0.50f)), // knee
                (new Vector3(0f, -0.65f, 0.2f), new Vector2(0.32f, 0.36f)), // ankle
                (new Vector3(0f, -1.25f, 0.55f), new Vector2(0.58f, 0.72f)) // splayed clawed paw
            };
            return BuildCurvedLoft(profile, 12);
        }

        private static Mesh BuildDragonTail()
        {
            var profile = new[]
            {
                (new Vector3(0f, 0.0f, 0.0f), new Vector2(0.85f, 0.75f)),
                (new Vector3(0f, -0.15f, -1.8f), new Vector2(0.62f, 0.55f)),
                (new Vector3(0f, -0.25f, -3.7f), new Vector2(0.44f, 0.40f)),
                (new Vector3(0f, -0.10f, -5.6f), new Vector2(0.28f, 0.26f)),
                (new Vector3(0f, 0.12f, -7.2f), new Vector2(0.16f, 0.16f))
            };
            return BuildCurvedLoft(profile, 14, ridgeTop: true);
        }

        private static Mesh BuildBarbedTailBlade()
        {
            // Razor-edged diamond/spearhead barbed blade for mutated HunterTailIK
            Vector3[] verts =
            {
                new Vector3(0f, 0f, 0.0f),
                new Vector3(0f, 0.22f, -1.1f),
                new Vector3(0f, -0.22f, -1.1f),
                new Vector3(-1.15f, 0f, -0.7f),
                new Vector3(1.15f, 0f, -0.7f),
                new Vector3(0f, 0f, -2.9f),
                new Vector3(-0.7f, 0f, -1.7f),
                new Vector3(0.7f, 0f, -1.7f)
            };
            int[] tris =
            {
                0,1,3, 0,4,1, 0,3,2, 0,2,4,
                1,6,3, 1,4,7, 2,3,6, 2,7,4,
                1,5,6, 1,7,5, 2,6,5, 2,5,7
            };
            Mesh m = new Mesh { vertices = verts, triangles = tris };
            m.RecalculateNormals();
            m.RecalculateTangents();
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
                (new Vector3(0f, length * 0.35f, -length * 0.32f), new Vector2(baseRadius * 0.68f, baseRadius * 0.68f)),
                (new Vector3(0f, length * 0.72f, -length * 0.72f), new Vector2(baseRadius * 0.38f, baseRadius * 0.38f)),
                (new Vector3(0f, length * 0.92f, -length * 1.05f), new Vector2(0.03f, 0.03f))
            };
            return BuildCurvedLoft(profile, 10);
        }

        // -------------------- HUNTER MESHES --------------------

        private static Mesh BuildHunterTorso()
        {
            var profile = new[]
            {
                (new Vector3(0f, -0.78f, 0f), new Vector2(0.28f, 0.22f)),
                (new Vector3(0f, -0.15f, 0f), new Vector2(0.25f, 0.20f)), // tapered waist
                (new Vector3(0f, 0.35f, 0.04f), new Vector2(0.42f, 0.30f)), // armored chest
                (new Vector3(0f, 0.56f, 0f), new Vector2(0.32f, 0.22f))
            };
            return BuildCurvedLoft(profile, 14, keelBottom: true);
        }

        private static Mesh BuildHunterHelm()
        {
            var profile = new[]
            {
                (new Vector3(0f, -0.15f, 0f), new Vector2(0.20f, 0.22f)),
                (new Vector3(0f, 0.08f, 0.02f), new Vector2(0.24f, 0.26f)),
                (new Vector3(0f, 0.32f, -0.04f), new Vector2(0.16f, 0.22f)),
                (new Vector3(0f, 0.46f, -0.16f), new Vector2(0.04f, 0.08f)) // peaked hood tip
            };
            return BuildCurvedLoft(profile, 12);
        }

        private static Mesh BuildTatteredCloak()
        {
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            const int segX = 8;
            const int segY = 6;
            for (int y = 0; y <= segY; y++)
            {
                float v = y / (float)segY;
                float width = Mathf.Lerp(0.36f, 0.62f, v);
                float bendZ = -v * v * 0.22f;
                for (int x = 0; x <= segX; x++)
                {
                    float u = x / (float)segX;
                    float px = (u - 0.5f) * 2f * width;
                    float tatter = (y == segY) ? Mathf.Abs(Mathf.Sin(u * Mathf.PI * 5f)) * 0.22f : 0f;
                    verts.Add(new Vector3(px, -v * 1.25f + tatter, bendZ - Mathf.Abs(u - 0.5f) * 0.08f));
                    uvs.Add(new Vector2(u, v));
                }
            }
            for (int y = 0; y < segY; y++)
            {
                for (int x = 0; x < segX; x++)
                {
                    int i0 = y * (segX + 1) + x;
                    int i1 = i0 + 1;
                    int i2 = i0 + segX + 1;
                    int i3 = i2 + 1;
                    AddQuad(tris, i0, i1, i3, i2);
                    AddQuad(tris, i1, i0, i2, i3);
                }
            }
            Mesh m = new Mesh();
            m.SetVertices(verts);
            m.SetUVs(0, uvs);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            return m;
        }

        private static Mesh BuildGreatswordBlade()
        {
            var profile = new[]
            {
                (new Vector3(0f, 0f, 0.0f), new Vector2(0.14f, 0.032f)),
                (new Vector3(0f, 0f, 0.9f), new Vector2(0.18f, 0.028f)),
                (new Vector3(0f, 0f, 1.85f), new Vector2(0.12f, 0.022f)),
                (new Vector3(0f, 0f, 2.35f), new Vector2(0.01f, 0.008f))
            };
            return BuildCurvedLoft(profile, 6);
        }

        private static Mesh BuildCrossbowBow()
        {
            var profile = new[]
            {
                (new Vector3(-0.36f, 0f, -0.06f), new Vector2(0.02f, 0.02f)),
                (new Vector3(-0.22f, 0f, 0.10f), new Vector2(0.035f, 0.035f)),
                (new Vector3(0.0f, 0f, 0.16f), new Vector2(0.045f, 0.045f)),
                (new Vector3(0.22f, 0f, 0.10f), new Vector2(0.035f, 0.035f)),
                (new Vector3(0.36f, 0f, -0.06f), new Vector2(0.02f, 0.02f))
            };
            return BuildCurvedLoft(profile, 8);
        }

        // -------------------- ENVIRONMENT MESHES --------------------

        private static Mesh BuildFlutedBrokenPillar(float radius, float height)
        {
            const int sides = 20;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            float[] heights = { 0f, 0.1f, 0.14f, 0.85f, 1.0f };
            float[] scales = { 1.35f, 1.28f, 1.0f, 0.94f, 0.88f };

            for (int r = 0; r < heights.Length; r++)
            {
                for (int s = 0; s <= sides; s++)
                {
                    float u = s / (float)sides;
                    float a = u * Mathf.PI * 2f;
                    float flute = (r == 2 || r == 3) ? (0.93f + 0.07f * Mathf.Cos(a * 10f)) : 1f;
                    float rad = radius * scales[r] * flute;
                    float y = heights[r] * height;
                    if (r == heights.Length - 1)
                        y -= Mathf.Abs(Mathf.Sin(a * 3f + 0.7f)) * (height * 0.14f); // jagged broken top
                    verts.Add(new Vector3(Mathf.Cos(a) * rad, y, Mathf.Sin(a) * rad));
                    uvs.Add(new Vector2(u * 2f, heights[r] * 3f));
                }
            }

            int stride = sides + 1;
            for (int r = 0; r < heights.Length - 1; r++)
            {
                for (int s = 0; s < sides; s++)
                {
                    int i0 = r * stride + s;
                    int i1 = i0 + 1;
                    int i2 = i0 + stride;
                    int i3 = i2 + 1;
                    AddQuad(tris, i0, i2, i3, i1);
                }
            }

            // Cap top center
            int centerIdx = verts.Count;
            verts.Add(new Vector3(0f, height * 0.90f, 0f));
            uvs.Add(new Vector2(0.5f, 0.5f));
            int topStart = (heights.Length - 1) * stride;
            for (int s = 0; s < sides; s++)
            {
                tris.Add(topStart + s);
                tris.Add(centerIdx);
                tris.Add(topStart + s + 1);
            }

            Mesh m = new Mesh();
            m.SetVertices(verts);
            m.SetUVs(0, uvs);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateTangents();
            return m;
        }

        private static Mesh BuildGothicArch(float span, float rise, float thickness)
        {
            const int segs = 16;
            var profile = new (Vector3, Vector2)[segs + 1];
            for (int i = 0; i <= segs; i++)
            {
                float t = i / (float)segs;
                float z = (t - 0.5f) * span;
                float archY = (1f - Mathf.Pow(Mathf.Abs(t * 2f - 1f), 1.45f)) * rise; // pointed gothic curve
                profile[i] = (new Vector3(0f, archY, z), new Vector2(thickness * 0.65f, thickness * 0.55f));
            }
            return BuildCurvedLoft(profile, 8);
        }

        private static Mesh BuildBrazierBowl()
        {
            var profile = new[]
            {
                (new Vector3(0f, 0f, 0f), new Vector2(0.28f, 0.28f)),
                (new Vector3(0f, 0.55f, 0f), new Vector2(0.22f, 0.22f)),
                (new Vector3(0f, 1.45f, 0f), new Vector2(0.32f, 0.32f)),
                (new Vector3(0f, 1.95f, 0f), new Vector2(0.82f, 0.82f)),
                (new Vector3(0f, 2.35f, 0f), new Vector2(1.05f, 1.05f)),
                (new Vector3(0f, 2.18f, 0f), new Vector2(0.86f, 0.86f))
            };
            return BuildCurvedLoft(profile, 14);
        }

        // -------------------- LOFTING HELPER --------------------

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

                    float rx = r.x;
                    float ry = r.y;
                    if (ridgeTop && sin > 0.7f)
                        ry *= 1.18f;
                    if (keelBottom && sin < -0.6f)
                        ry *= 1.14f;

                    verts.Add(c + right * (cos * rx) + up * (sin * ry));
                    uvs.Add(new Vector2(u, v));
                }
            }

            int stride = ringSegments + 1;
            for (int s = 0; s < sections.Length - 1; s++)
            {
                for (int i = 0; i < ringSegments; i++)
                {
                    int i0 = s * stride + i;
                    int i1 = i0 + 1;
                    int i2 = i0 + stride;
                    int i3 = i2 + 1;
                    AddQuad(tris, i0, i2, i3, i1);
                }
            }

            // Cap start & end
            int startCap = verts.Count;
            verts.Add(sections[0].center);
            uvs.Add(new Vector2(0.5f, 0f));
            for (int i = 0; i < ringSegments; i++)
            {
                tris.Add(startCap);
                tris.Add(i + 1);
                tris.Add(i);
            }

            int endCap = verts.Count;
            int lastStart = (sections.Length - 1) * stride;
            verts.Add(sections[sections.Length - 1].center);
            uvs.Add(new Vector2(0.5f, 1f));
            for (int i = 0; i < ringSegments; i++)
            {
                tris.Add(endCap);
                tris.Add(lastStart + i);
                tris.Add(lastStart + i + 1);
            }

            Mesh m = new Mesh();
            m.SetVertices(verts);
            m.SetUVs(0, uvs);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateTangents();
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

        // -------------------- PROCEDURAL PBR TEXTURES --------------------

        private static Texture2D GenerateScaleTexture(string name, TextureKind kind)
        {
            string path = $"{ArtRoot}/{name}.png";
            Texture2D existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null)
                return existing;

            const int size = 256;
            float[,] height = new float[size, size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size * 12f;
                    float v = y / (float)size * 12f;
                    int row = Mathf.FloorToInt(v);
                    float fx = Mathf.Repeat(u + (row % 2 == 0 ? 0f : 0.5f), 1f) - 0.5f;
                    float fy = Mathf.Repeat(v, 1f) - 0.5f;
                    float d = Mathf.Sqrt(fx * fx * 1.4f + fy * fy);
                    height[x, y] = Mathf.Clamp01(1f - d * 1.9f);
                }
            }

            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true, kind != TextureKind.Albedo);
            Color[] px = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float h = height[x, y];
                    if (kind == TextureKind.Albedo)
                    {
                        float shade = Mathf.Lerp(0.18f, 0.92f, h * h);
                        px[y * size + x] = new Color(shade * 0.85f, shade * 0.88f, shade, 1f);
                    }
                    else if (kind == TextureKind.Mask)
                    {
                        // Glow cracks in the gaps between obsidian scales
                        float fissure = Mathf.SmoothStep(0.32f, 0.02f, h);
                        px[y * size + x] = new Color(fissure, fissure, fissure, 1f);
                    }
                    else
                    {
                        float hL = height[(x + size - 1) % size, y];
                        float hR = height[(x + 1) % size, y];
                        float hD = height[x, (y + size - 1) % size];
                        float hU = height[x, (y + 1) % size];
                        Vector3 n = new Vector3((hL - hR) * 3.2f, (hD - hU) * 3.2f, 1f).normalized;
                        px[y * size + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
                    }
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
                importer.wrapMode = TextureWrapMode.Repeat;
                if (kind == TextureKind.Normal)
                    importer.textureType = TextureImporterType.NormalMap;
                importer.sRGBTexture = kind == TextureKind.Albedo;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Texture2D GenerateStoneTexture(string name, bool isNormal)
        {
            string path = $"{ArtRoot}/{name}.png";
            Texture2D existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null)
                return existing;

            const int size = 256;
            float[,] height = new float[size, size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size;
                    float v = y / (float)size;
                    int row = Mathf.FloorToInt(v * 6f);
                    float bu = Mathf.Repeat(u * 3f + (row % 2 == 0 ? 0f : 0.5f), 1f);
                    float bv = Mathf.Repeat(v * 6f, 1f);
                    float edge = Mathf.Min(Mathf.Min(bu, 1f - bu), Mathf.Min(bv, 1f - bv));
                    float block = Mathf.SmoothStep(0.0f, 0.08f, edge);
                    float grit = Mathf.PerlinNoise(u * 18f, v * 18f) * 0.35f + Mathf.PerlinNoise(u * 48f, v * 48f) * 0.15f;
                    height[x, y] = Mathf.Clamp01(block * (0.65f + grit * 0.35f));
                }
            }

            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true, isNormal);
            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    if (!isNormal)
                    {
                        float h = height[x, y];
                        float s = Mathf.Lerp(0.32f, 1.0f, h);
                        px[y * size + x] = new Color(s * 0.94f, s * 0.92f, s * 1.0f, 1f);
                    }
                    else
                    {
                        float hL = height[(x + size - 1) % size, y];
                        float hR = height[(x + 1) % size, y];
                        float hD = height[x, (y + size - 1) % size];
                        float hU = height[x, (y + 1) % size];
                        Vector3 n = new Vector3((hL - hR) * 2.8f, (hD - hU) * 2.8f, 1f).normalized;
                        px[y * size + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
                    }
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
                importer.wrapMode = TextureWrapMode.Repeat;
                if (isNormal) importer.textureType = TextureImporterType.NormalMap;
                importer.sRGBTexture = !isNormal;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Mesh SaveMesh(string name, Mesh mesh)
        {
            string path = $"{ArtRoot}/{name}.asset";
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null)
            {
                AssetDatabase.DeleteAsset(path);
            }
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

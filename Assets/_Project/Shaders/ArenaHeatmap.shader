Shader "NemesisProtocol/ArenaHeatmap"
{
    Properties
    {
        _BaseColor ("Base Stone Color", Color) = (0.11, 0.11, 0.14, 1)
        _AltStoneColor ("Alt Stone Color", Color) = (0.16, 0.16, 0.20, 1)
        _CrackColor ("Crack / Mortar Color", Color) = (0.04, 0.04, 0.06, 1)
        _RuneColor ("Arena Ring Rune Color (HDR)", Color) = (0.0, 0.72, 0.95, 1)
        _HeatmapColor ("Heatmap Color (HDR)", Color) = (0.0, 0.94, 1.0, 1)
        _ArenaRadius ("Arena Radius", Float) = 45.0
        _HeatmapCenter ("Heatmap Center", Vector) = (0, 0, 0, 0)
        _HeatmapRadius ("Heatmap Radius", Float) = 6.0
        _HeatmapIntensity ("Heatmap Intensity", Range(0, 1)) = 0.0
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        LOD 200

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float fogCoord : TEXCOORD2;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _AltStoneColor;
                half4 _CrackColor;
                half4 _RuneColor;
                half4 _HeatmapColor;
                float _ArenaRadius;
                float4 _HeatmapCenter;
                float _HeatmapRadius;
                float _HeatmapIntensity;
            CBUFFER_END

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionHCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.fogCoord = ComputeFogFactor(posInputs.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 wp = IN.positionWS.xz;
                float dist = length(wp);

                // Flagstone grid with subtle per-tile variation
                float2 cell = floor(wp * 0.35);
                float2 f = abs(frac(wp * 0.35) - 0.5);
                float tileRand = hash21(cell);
                float mortar = smoothstep(0.45, 0.49, max(f.x, f.y));
                float grain = hash21(floor(wp * 3.0)) * 0.05;

                half3 stone = lerp(_BaseColor.rgb, _AltStoneColor.rgb, tileRand) + grain;
                stone = lerp(stone, _CrackColor.rgb, mortar * 0.85);

                // Concentric carved colosseum battle rings
                float rOuter = smoothstep(0.28, 0.05, abs(dist - (_ArenaRadius - 2.0)));
                float rMid = smoothstep(0.22, 0.04, abs(dist - (_ArenaRadius * 0.52)));
                float rInner = smoothstep(0.20, 0.04, abs(dist - 9.0));
                float angle = atan2(wp.y, wp.x);
                float spokes = smoothstep(0.025, 0.0, abs(sin(angle * 8.0))) * step(9.0, dist) * step(dist, _ArenaRadius - 2.0);
                float runePulse = 0.55 + 0.45 * sin(_Time.y * 1.4 - dist * 0.08);
                half3 runes = _RuneColor.rgb * (rOuter * 0.9 + rMid * 0.45 + rInner * 0.65 + spokes * 0.14) * runePulse;

                // Darkening near outer rim for vignette depth
                float rimDarken = smoothstep(_ArenaRadius * 0.45, _ArenaRadius + 2.0, dist);
                stone *= lerp(1.0, 0.58, rimDarken);

                // Main directional light + cool moonlight ambient
                Light mainLight = GetMainLight();
                float ndotl = saturate(dot(normalize(IN.normalWS), mainLight.direction));
                half3 lit = stone * (mainLight.color * ndotl + half3(0.24, 0.27, 0.36)) + runes;

                // Ground prediction heatmap driven by TelemetryHUD via MaterialPropertyBlock
                float radius = max(_HeatmapRadius, 0.1);
                float distToHeat = length(wp - _HeatmapCenter.xz);
                float core = saturate(1.0 - distToHeat / radius);
                float heatPulse = 0.72 + 0.28 * sin(_Time.y * 5.2 - distToHeat * 2.1);
                float heatRing = smoothstep(0.18, 0.0, abs(distToHeat - radius * 0.86));
                float crossX = smoothstep(0.12, 0.0, abs(wp.x - _HeatmapCenter.x)) * step(distToHeat, radius * 0.65);
                float crossZ = smoothstep(0.12, 0.0, abs(wp.y - _HeatmapCenter.z)) * step(distToHeat, radius * 0.65);
                half3 heat = _HeatmapColor.rgb * (core * core * 0.9 + heatRing * 0.95 + (crossX + crossZ) * 0.35) * heatPulse * saturate(_HeatmapIntensity);

                half3 color = MixFog(lit + heat, IN.fogCoord);
                return half4(color, 1.0);
            }
            ENDHLSL
        }
    }
}

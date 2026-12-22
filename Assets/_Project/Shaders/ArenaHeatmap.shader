Shader "NemesisProtocol/ArenaHeatmap"
{
    Properties
    {
        _BaseColor ("Base Stone Color", Color) = (0.16, 0.16, 0.20, 1)
        _BaseMap ("Stone Albedo Map", 2D) = "white" {}
        _NormalMap ("Stone Normal Map", 2D) = "bump" {}
        _RuneColor ("Arena Ring Rune Color (HDR)", Color) = (0.0, 1.4, 1.9, 1)
        _HeatmapColor ("Heatmap Color (HDR)", Color) = (0.0, 1.8, 2.2, 1)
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

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_NormalMap); SAMPLER(sampler_NormalMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 tangentWS : TEXCOORD2;
                float3 bitangentWS : TEXCOORD3;
                float fogCoord : TEXCOORD4;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _RuneColor;
                half4 _HeatmapColor;
                float _ArenaRadius;
                float4 _HeatmapCenter;
                float _HeatmapRadius;
                float _HeatmapIntensity;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS, IN.tangentOS);
                OUT.positionHCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = normInputs.normalWS;
                OUT.tangentWS = normInputs.tangentWS;
                OUT.bitangentWS = normInputs.bitangentWS;
                OUT.fogCoord = ComputeFogFactor(posInputs.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 wp = IN.positionWS.xz;
                float dist = length(wp);
                float2 tileUV = wp * 0.14;

                half3 albedoTex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, tileUV).rgb;
                half3 nTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, tileUV), 1.45);
                float3x3 tbn = float3x3(normalize(IN.tangentWS), normalize(IN.bitangentWS), normalize(IN.normalWS));
                float3 n = normalize(mul(nTS, tbn));

                half3 stone = _BaseColor.rgb * albedoTex * 2.1;

                // Sleek carved glowing concentric arcane battle rings
                float rOuter = smoothstep(0.22, 0.03, abs(dist - (_ArenaRadius - 2.2)));
                float rMid = smoothstep(0.14, 0.02, abs(dist - 19.5));
                float rMid2 = smoothstep(0.12, 0.02, abs(dist - 16.5));
                float rInner = smoothstep(0.14, 0.02, abs(dist - 8.5));
                float angle = atan2(wp.y, wp.x);
                float glyphRing = smoothstep(0.84, 0.96, sin(angle * 32.0)) * smoothstep(0.75, 0.15, abs(dist - 18.0));
                float runePulse = 0.72 + 0.28 * sin(_Time.y * 1.6 - dist * 0.07);
                half3 runes = _RuneColor.rgb * (rOuter * 0.6 + rMid * 0.65 + rMid2 * 0.45 + rInner * 0.45 + glyphRing * 0.35) * runePulse;

                // Slight edge vignette darkening
                float rimDarken = smoothstep(_ArenaRadius * 0.45, _ArenaRadius + 2.0, dist);
                stone *= lerp(1.0, 0.55, rimDarken);

                Light mainLight = GetMainLight();
                float ndotl = saturate(dot(n, mainLight.direction));
                half3 lit = stone * (mainLight.color * ndotl + half3(0.26, 0.30, 0.40)) + runes;

                // Ground prediction heatmap / tactical reticle beneath target
                float radius = max(_HeatmapRadius, 0.1);
                float dHeat = length(wp - _HeatmapCenter.xz);
                float core = saturate(1.0 - dHeat / radius);
                float heatPulse = 0.75 + 0.25 * sin(_Time.y * 4.5 - dHeat * 2.0);
                float ring1 = smoothstep(0.16, 0.0, abs(dHeat - radius * 0.90));
                float ring2 = smoothstep(0.12, 0.0, abs(dHeat - radius * 0.56));
                float angH = atan2(wp.y - _HeatmapCenter.z, wp.x - _HeatmapCenter.x);
                float spokes = smoothstep(0.04, 0.0, abs(sin(angH * 4.0))) * step(dHeat, radius * 0.92);
                half3 heat = _HeatmapColor.rgb * (core * core * 0.55 + ring1 * 1.15 + ring2 * 0.8 + spokes * 0.45) * heatPulse * saturate(_HeatmapIntensity);

                half3 color = MixFog(lit + heat, IN.fogCoord);
                return half4(color, 1.0);
            }
            ENDHLSL
        }
    }
}

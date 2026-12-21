Shader "NemesisProtocol/DragonObsidian"
{
    Properties
    {
        _BaseColor ("Obsidian Base Color", Color) = (0.09, 0.09, 0.12, 1)
        _ArmorColor ("Molten Armor Color", Color) = (0.26, 0.14, 0.08, 1)
        _FissureColor ("Fissure Color (HDR)", Color) = (0.0, 2.35, 2.5, 1)
        _BaseMap ("Scale Albedo Map", 2D) = "white" {}
        _NormalMap ("Scale Normal Map", 2D) = "bump" {}
        _FissureMask ("Fissure Mask", 2D) = "black" {}
        _TelegraphFlash ("Telegraph Flash", Range(0, 1)) = 0.0
        _HitFlash ("Hit Flash", Range(0, 1)) = 0.0
        _ArmorProgress ("Armor Progress", Range(0, 1)) = 0.0
        _AuraProgress ("Aura Progress", Range(0, 1)) = 0.0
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
            TEXTURE2D(_FissureMask); SAMPLER(sampler_FissureMask);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 positionOS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 tangentWS : TEXCOORD2;
                float3 bitangentWS : TEXCOORD3;
                float3 viewDirWS : TEXCOORD4;
                float2 uv : TEXCOORD5;
                float fogCoord : TEXCOORD6;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _ArmorColor;
                half4 _FissureColor;
                float4 _BaseMap_ST;
                float _TelegraphFlash;
                float _HitFlash;
                float _ArmorProgress;
                float _AuraProgress;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS, IN.tangentOS);
                OUT.positionHCS = posInputs.positionCS;
                OUT.positionOS = IN.positionOS.xyz;
                OUT.normalWS = normInputs.normalWS;
                OUT.tangentWS = normInputs.tangentWS;
                OUT.bitangentWS = normInputs.bitangentWS;
                OUT.viewDirWS = GetWorldSpaceViewDir(posInputs.positionWS);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.fogCoord = ComputeFogFactor(posInputs.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half3 texScale = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv * 2.5).rgb;
                half3 nTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, IN.uv * 2.5), 1.35);
                half maskTex = SAMPLE_TEXTURE2D(_FissureMask, sampler_FissureMask, IN.uv * 2.0).r;

                float3x3 tbn = float3x3(normalize(IN.tangentWS), normalize(IN.bitangentWS), normalize(IN.normalWS));
                float3 n = normalize(mul(nTS, tbn));
                float3 v = normalize(IN.viewDirWS);

                // Combine baked fissure mask with subtle animated veins
                float ridge = sin(IN.positionOS.x * 7.5 + sin(IN.positionOS.z * 6.0) * 1.3);
                float procVein = smoothstep(0.16, 0.015, abs(sin(IN.positionOS.y * 8.5 + ridge * 1.4)));
                float vein = saturate(maskTex * 1.15 + procVein * 0.45);
                float fresnel = pow(1.0 - saturate(dot(n, v)), 2.8);
                float pulse = 0.72 + 0.28 * sin(_Time.y * (2.6 + _AuraProgress * 5.2));

                half3 baseAlbedo = lerp(_BaseColor.rgb, _ArmorColor.rgb, saturate(_ArmorProgress)) * lerp(half3(1,1,1), texScale, 0.75);
                Light mainLight = GetMainLight();
                float ndotl = saturate(dot(n, mainLight.direction));
                half3 h = normalize(mainLight.direction + v);
                float spec = pow(saturate(dot(n, h)), 34.0) * 0.65;
                half3 lit = baseAlbedo * (mainLight.color * ndotl + half3(0.22, 0.24, 0.34)) + mainLight.color * spec;

                float emissiveStrength = (vein * (0.78 + _AuraProgress * 1.35 + _ArmorProgress * 0.75) + fresnel * (0.48 + _AuraProgress * 0.9)) * pulse;
                half3 emission = _FissureColor.rgb * emissiveStrength + _FissureColor.rgb * (_TelegraphFlash * 1.9);

                half3 color = lerp(lit + emission, half3(2.4, 2.4, 2.6), saturate(_HitFlash));
                color = MixFog(color, IN.fogCoord);
                return half4(color, 1.0);
            }
            ENDHLSL
        }
    }
}

Shader "NemesisProtocol/ObsidianAegisShield"
{
    Properties
    {
        _Color ("Shield Color (HDR)", Color) = (1.0, 0.50, 0.15, 1)
        _CoreAlpha ("Core Alpha", Range(0, 1)) = 0.10
        _RimPower ("Rim Power", Range(0.5, 6)) = 2.2
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha One
        ZWrite Off
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 positionOS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 viewDirWS : TEXCOORD2;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _CoreAlpha;
                float _RimPower;
            CBUFFER_END

            float hexDist(float2 p)
            {
                p = abs(p);
                return max(dot(p, normalize(float2(1.0, 1.73205))), p.x);
            }

            float hexEdge(float2 uv)
            {
                float2 r = float2(1.0, 1.73205);
                float2 h = r * 0.5;
                float2 a = fmod(abs(uv), r) - h;
                float2 b = fmod(abs(uv) - h, r) - h;
                float2 gv = dot(a, a) < dot(b, b) ? a : b;
                return smoothstep(0.41, 0.48, hexDist(gv));
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionHCS = posInputs.positionCS;
                OUT.positionOS = IN.positionOS.xyz;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.viewDirWS = GetWorldSpaceViewDir(posInputs.positionWS);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 n = normalize(IN.normalWS);
                float3 v = normalize(IN.viewDirWS);
                float fresnel = pow(1.0 - saturate(abs(dot(n, v))), _RimPower);

                // Crisp honeycomb lattice matching the Obsidian Armor Aegis artwork
                float2 triUV = float2(atan2(IN.positionOS.x, IN.positionOS.z) * 3.8, IN.positionOS.y * 6.5);
                float edge = hexEdge(triUV * 1.45);
                float pulse = 0.8 + 0.2 * sin(_Time.y * 7.5 - IN.positionOS.y * 9.0);

                float intensity = (fresnel * 1.9 + edge * 1.35 + _CoreAlpha) * pulse;
                return half4(_Color.rgb * 2.2 * intensity, saturate(intensity * 0.82));
            }
            ENDHLSL
        }
    }
}

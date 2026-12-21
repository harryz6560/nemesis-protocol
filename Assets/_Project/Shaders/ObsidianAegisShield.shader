Shader "NemesisProtocol/ObsidianAegisShield"
{
    Properties
    {
        _Color ("Shield Color (HDR)", Color) = (1.0, 0.48, 0.16, 1)
        _CoreAlpha ("Core Alpha", Range(0, 1)) = 0.18
        _RimPower ("Rim Power", Range(0.5, 6)) = 2.6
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

                // Hex-inspired energy lattice across the shield surface
                float2 p = IN.positionOS.xz * 7.5 + IN.positionOS.y * 2.5;
                float lineA = abs(sin(p.x * 1.732 + p.y));
                float lineB = abs(sin(p.x * 1.732 - p.y));
                float lineC = abs(sin(p.y * 2.0));
                float grid = smoothstep(0.18, 0.02, min(lineA, min(lineB, lineC)));

                float scan = 0.72 + 0.28 * sin(IN.positionOS.y * 12.0 - _Time.y * 7.5);
                float intensity = (fresnel * 1.65 + grid * 0.75 + _CoreAlpha) * scan;
                return half4(_Color.rgb * 1.8 * intensity, saturate(intensity * 0.75));
            }
            ENDHLSL
        }
    }
}

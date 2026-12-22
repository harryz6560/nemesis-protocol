Shader "NemesisProtocol/CrackedFissure"
{
    Properties
    {
        _BaseColor ("Fissure Color (HDR)", Color) = (0.7, 0.16, 1.0, 1.0)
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
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 p = IN.uv * 2.0 - 1.0;
                float r = length(p);
                float ang = atan2(p.y, p.x);

                // Jagged radial lightning/ground cracks radiating from impact center
                float jitter = sin(r * 18.0 + ang * 3.0) * 0.18;
                float rays = pow(saturate(1.0 - abs(sin((ang + jitter) * 5.0))), 6.0);
                float rays2 = pow(saturate(1.0 - abs(sin((ang * 1.7 - jitter) * 7.0))), 8.0);
                float core = saturate(1.0 - r * 2.2);
                float fade = saturate(1.0 - r);

                float mask = (core * 0.9 + (rays + rays2 * 0.7) * fade) * smoothstep(1.0, 0.6, r);
                return half4(_BaseColor.rgb * (1.2 + mask * 2.2), saturate(mask * _BaseColor.a));
            }
            ENDHLSL
        }
    }
}

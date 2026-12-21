Shader "NemesisProtocol/SlashArc"
{
    Properties
    {
        _BaseColor ("Slash Color (HDR)", Color) = (0.2, 0.95, 1.0, 1)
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
                // Sharp leading edge + soft trailing energy fade
                float arcFade = sin(IN.uv.x * 3.14159);
                float edgeSharp = pow(saturate(IN.uv.y), 1.6);
                float alpha = saturate(arcFade * edgeSharp * _BaseColor.a);
                half3 col = _BaseColor.rgb * (1.2 + edgeSharp * 1.8);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}

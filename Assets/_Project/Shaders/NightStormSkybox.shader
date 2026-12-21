Shader "NemesisProtocol/NightStormSkybox"
{
    Properties
    {
        _ZenithColor ("Zenith Color", Color) = (0.02, 0.03, 0.07, 1)
        _MidSkyColor ("Mid Sky Color", Color) = (0.06, 0.08, 0.16, 1)
        _HorizonColor ("Horizon Glow Color", Color) = (0.14, 0.19, 0.28, 1)
        _CloudColor ("Storm Cloud Color", Color) = (0.10, 0.12, 0.20, 1)
        _MoonDir ("Moon Direction", Vector) = (0.35, 0.42, 0.84, 0)
        _MoonColor ("Moon Color (HDR)", Color) = (1.6, 1.8, 2.4, 1)
    }

    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 dir : TEXCOORD0;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _ZenithColor;
                half4 _MidSkyColor;
                half4 _HorizonColor;
                half4 _CloudColor;
                float4 _MoonDir;
                half4 _MoonColor;
            CBUFFER_END

            float hash(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453123);
            }

            float noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = hash(i);
                float b = hash(i + float2(1.0, 0.0));
                float c = hash(i + float2(0.0, 1.0));
                float d = hash(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float fbm(float2 p)
            {
                float v = 0.0;
                float a = 0.5;
                for (int i = 0; i < 4; i++)
                {
                    v += a * noise(p);
                    p *= 2.04;
                    a *= 0.5;
                }
                return v;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.dir = IN.positionOS.xyz;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 d = normalize(IN.dir);
                float h = saturate(d.y);

                half3 sky = lerp(_HorizonColor.rgb, _MidSkyColor.rgb, smoothstep(0.0, 0.35, h));
                sky = lerp(sky, _ZenithColor.rgb, smoothstep(0.28, 0.88, h));

                // Stars in upper dome
                float2 starUV = d.xz / (abs(d.y) + 0.15) * 90.0;
                float starVal = hash(floor(starUV));
                float starMask = step(0.9965, starVal) * smoothstep(0.08, 0.35, h);
                float twinkle = 0.6 + 0.4 * sin(_Time.y * 3.0 + starVal * 40.0);
                sky += half3(0.85, 0.92, 1.0) * (starMask * twinkle * 0.9);

                // Swirling storm clouds
                float2 cloudUV = d.xz / (max(d.y, 0.08) + 0.12) * 1.4 + float2(_Time.y * 0.018, _Time.y * 0.008);
                float clouds = fbm(cloudUV);
                float cloudMask = smoothstep(0.38, 0.78, clouds) * smoothstep(0.01, 0.25, h);
                sky = lerp(sky, _CloudColor.rgb + half3(0.02, 0.03, 0.05) * (1.0 - clouds), cloudMask * 0.72);

                // Eclipsed moon + atmospheric halo
                float3 moonDir = normalize(_MoonDir.xyz);
                float mDot = dot(d, moonDir);
                float halo = pow(saturate(mDot), 18.0) * 0.42;
                float disc = smoothstep(0.9955, 0.9968, mDot);
                float eclipseCut = smoothstep(0.9942, 0.9962, dot(d, normalize(moonDir + float3(0.035, 0.018, 0.0))));
                half3 moon = _MoonColor.rgb * (halo + disc * (1.0 - eclipseCut * 0.88));
                sky += moon * (1.0 - cloudMask * 0.45);

                // Faint cyan arcane glow on the horizon behind Vexarion
                float horizonGlow = pow(1.0 - saturate(abs(d.y)), 6.0) * 0.18;
                sky += half3(0.0, 0.45, 0.65) * horizonGlow;

                return half4(sky, 1.0);
            }
            ENDHLSL
        }
    }
}

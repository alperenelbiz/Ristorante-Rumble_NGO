// Sky of the cartoon look: a gradient, a few soft clouds and, at night, stars. LightingManager blends its colours.
Shader "RistoranteRumble/Sky"
{
    Properties
    {
        _Top("Top", Color) = (0.09, 0.53, 0.91, 1)
        _Horizon("Horizon", Color) = (0.66, 0.89, 1, 1)
        _Clouds("Clouds (alpha: how many)", Color) = (1, 0.98, 0.95, 0.7)
        _Stars("Stars", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Top;
                half4 _Horizon;
                half4 _Clouds;
                half _Stars;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 direction : TEXCOORD0;
            };

            Varyings Vert(float4 position : POSITION)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(position.xyz);
                output.direction = position.xyz;
                return output;
            }

            float2 Random(float2 cell)
            {
                return frac(sin(float2(dot(cell, float2(127.1, 311.7)), dot(cell, float2(269.5, 183.3)))) * 43758.5453);
            }

            float Noise(float2 p)
            {
                float2 cell = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Random(cell).x, Random(cell + float2(1, 0)).x, f.x),
                            lerp(Random(cell + float2(0, 1)).x, Random(cell + 1).x, f.x), f.y);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 direction = normalize(input.direction);
                float up = saturate(direction.y);
                half3 color = lerp(_Horizon.rgb, _Top.rgb, pow(up, 0.55));

                float2 plane = direction.xz / (up + 0.25) * 2;
                float cloud = Noise(plane) * 0.55 + Noise(plane * 2.1 + 5) * 0.3 + Noise(plane * 4.3 + 9) * 0.15;
                cloud = smoothstep(0.52, 0.68, cloud) * smoothstep(0.02, 0.2, direction.y) * _Clouds.a;

                float2 grid = direction.xz / (up + 0.4) * 34;
                float2 star = Random(floor(grid));
                float shine = step(0.9, star.x) * (1 - smoothstep(0.03, 0.09, length(frac(grid) - 0.3 - 0.4 * star.yx)));
                color += _Stars * shine * smoothstep(0.05, 0.3, direction.y);
                return half4(lerp(color, _Clouds.rgb, cloud), 1);
            }
            ENDHLSL
        }
    }
}

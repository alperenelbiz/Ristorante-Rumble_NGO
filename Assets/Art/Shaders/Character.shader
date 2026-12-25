// Cartoon characters: two soft light bands, a warm glow where light comes through skin and cloth, and a rim light.
// The mesh has one material. The x of its uv picks one of 16 parts, whose looks come from two 16x1 textures.
Shader "RistoranteRumble/Character"
{
    Properties
    {
        _OutfitColor("Outfit colour", Color) = (0.94, 0.24, 0.24, 1)
        [NoScaleOffset] _Colors("Part colours (alpha: takes the outfit colour)", 2D) = "white" {}
        [NoScaleOffset] _Surface("Part surface (roughness, scatter, rim, glow)", 2D) = "gray" {}
        _ScatterColor("Scatter colour", Color) = (1, 0.36, 0.22, 1)
        _RimColor("Rim colour", Color) = (0.75, 0.70, 0.58, 1)
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _OutfitColor;
                half4 _ScatterColor;
                half4 _RimColor;
            CBUFFER_END
            TEXTURE2D(_Colors);
            TEXTURE2D(_Surface);

            struct Attributes
            {
                float4 position : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normal : TEXCOORD1;
                nointerpolation float part : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.position.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normal = TransformObjectToWorldNormal(input.normal);
                output.part = input.uv.x * 16;
                return output;
            }

            half3 Lit(half3 color, half4 surface, float3 normal, float3 view, float3 toLight, half3 light, half shadow)
            {
                float facing = dot(normal, toLight);
                half band = lerp(smoothstep(-0.12, 0.75, facing), smoothstep(-0.04, 0.1, facing) * 0.62 + smoothstep(0.38, 0.55, facing) * 0.38, 0.6);
                half3 result = color * band * shadow;

                half wrapped = saturate((facing + 0.55) / 1.55) - saturate(facing);
                half through = pow(saturate(dot(view, -normalize(toLight + normal * 0.35))), 2.5);
                result += _ScatterColor.rgb * (color * 0.5 + 0.5) * (wrapped * 0.75 * lerp(0.3, 1, shadow) + through * 1.3 * lerp(0.35, 1, shadow)) * surface.g;

                half gloss = 1 - surface.r;
                half highlight = smoothstep(0.985 - 0.25 * surface.r, 1, dot(normal, normalize(toLight + view)));
                result += highlight * gloss * smoothstep(0, 0.15, facing) * shadow;
                return result * light;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                int3 part = int3(input.part, 0, 0);
                half4 color = _Colors.Load(part);
                half4 surface = _Surface.Load(part);
                half3 base = lerp(color.rgb, _OutfitColor.rgb, color.a);

                float3 normal = normalize(input.normal);
                float3 view = normalize(GetWorldSpaceViewDir(input.positionWS));

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                half occlusion = 1;
                #if defined(_SCREEN_SPACE_OCCLUSION)
                occlusion = SampleAmbientOcclusion(inputData.normalizedScreenSpaceUV);
                #endif

                Light sun = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half3 result = base * SampleSH(normal) * occlusion;
                result += Lit(base, surface, normal, view, sun.direction, sun.color, sun.shadowAttenuation) * lerp(1, occlusion, 0.5);

                #if defined(_ADDITIONAL_LIGHTS)
                uint lightCount = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(lightCount)
                    Light lamp = GetAdditionalLight(lightIndex, input.positionWS, half4(1, 1, 1, 1));
                    result += Lit(base, surface, normal, view, lamp.direction, lamp.color * min(lamp.distanceAttenuation, 1.2), lamp.shadowAttenuation);
                LIGHT_LOOP_END
                #endif

                half edge = smoothstep(0.52, 0.86, 1 - saturate(dot(normal, view))) * (0.35 + 0.65 * saturate(normal.y + 0.35));
                result += edge * _RimColor.rgb * (base * 0.6 + 0.4) * surface.b * occlusion * lerp(0.5, 1, sun.shadowAttenuation) * sun.color;
                return half4(result + base * surface.a, 1);
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}

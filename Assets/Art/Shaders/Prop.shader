// Restaurant pieces and food, lit like the characters. All of them share one material per team, so they batch.
// The x of the first uv picks a part of the palette, its y is ambient occlusion baked into the model.
// The second uv places plaster, wood grain and weave. docs/visual-style/models makes the models and both textures.
Shader "RistoranteRumble/Prop"
{
    Properties
    {
        _TeamColor("Team colour", Color) = (0.94, 0.24, 0.24, 1)
        [NoScaleOffset] _Palette("Palette (rows: colour, surface, detail, flags)", 2D) = "white" {}
        [NoScaleOffset] _Detail("Plaster, wood grain, weave", 2D) = "gray" {}
        _DetailTiling("Detail tiles per metre", Float) = 1.3
        _DetailColor("Detail in the colour", Range(0, 1)) = 0.3
        _DetailHeight("Detail height in metres", Range(0, 0.05)) = 0.006
        _RimColor("Rim colour", Color) = (0.75, 0.70, 0.58, 1)
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _TeamColor;
            half4 _RimColor;
            float _DetailTiling;
            half _DetailColor;
            float _DetailHeight;
        CBUFFER_END
        ENDHLSL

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
            #include "CartoonLighting.hlsl"

            #define PALETTE_WIDTH 64
            #define GLOW_SCALE 4

            TEXTURE2D(_Palette);
            TEXTURE2D(_Detail);
            SAMPLER(sampler_Detail);
            float _NightAmount; // set by LightingManager: 0 by day, 1 at night

            struct Attributes
            {
                float4 position : POSITION;
                float3 normal : NORMAL;
                float2 part : TEXCOORD0;
                float2 detail : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normal : TEXCOORD1;
                nointerpolation float part : TEXCOORD2;
                float3 detailAndOcclusion : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.position.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normal = TransformObjectToWorldNormal(input.normal);
                output.part = input.part.x * PALETTE_WIDTH;
                output.detailAndOcclusion = float3(input.detail * _DetailTiling, input.part.y);
                return output;
            }

            // Tilts the normal along the slope of a height field, without tangents in the mesh
            float3 Bump(float3 normal, float3 position, float height)
            {
                float3 stepX = ddx(position), stepY = ddy(position);
                float3 acrossX = cross(stepY, normal), acrossY = cross(normal, stepX);
                float area = dot(stepX, acrossX);
                float3 slope = sign(area) * (ddx(height) * acrossX + ddy(height) * acrossY);
                return normalize(max(abs(area), 1e-10) * normal - slope);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                int part = int(input.part);
                half3 color = SRGBToLinear(_Palette.Load(int3(part, 0, 0)).rgb);
                half3 surface = _Palette.Load(int3(part, 1, 0)).rgb;
                half3 strength = _Palette.Load(int3(part, 2, 0)).rgb;
                half3 flags = _Palette.Load(int3(part, 3, 0)).rgb; // glow, takes the team colour, glows at night only

                half3 detail = SAMPLE_TEXTURE2D(_Detail, sampler_Detail, input.detailAndOcclusion.xy).rgb;
                half height = dot(detail - 0.5, strength);

                CartoonSurface look;
                look.color = lerp(color, _TeamColor.rgb, flags.g) * (1 + height * _DetailColor * 2);
                look.roughness = saturate(surface.r + height * 0.3);
                look.scatter = surface.g;
                look.rim = surface.b;
                look.glow = look.color * flags.r * GLOW_SCALE * lerp(1, 0.12 + 0.88 * _NightAmount, flags.b);
                look.occlusion = input.detailAndOcclusion.z;
                float3 normal = Bump(normalize(input.normal), input.positionWS, height * _DetailHeight);
                return half4(CartoonShade(look, look.color, _RimColor.rgb, normal, input.positionWS, input.positionCS), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "CartoonDepth.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #include "CartoonDepth.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment NormalsFrag
            #include "CartoonDepth.hlsl"
            ENDHLSL
        }
    }
}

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

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _OutfitColor;
            half4 _ScatterColor;
            half4 _RimColor;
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

            half4 Frag(Varyings input) : SV_Target
            {
                int3 part = int3(input.part, 0, 0);
                half4 color = _Colors.Load(part);
                half4 surface = _Surface.Load(part);

                CartoonSurface look;
                look.color = lerp(color.rgb, _OutfitColor.rgb, color.a);
                look.roughness = surface.r;
                look.scatter = surface.g;
                look.rim = surface.b;
                look.glow = look.color * surface.a;
                look.occlusion = 1;
                return half4(CartoonShade(look, _ScatterColor.rgb, _RimColor.rgb, normalize(input.normal), input.positionWS, input.positionCS), 1);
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

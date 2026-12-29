// The light of the cartoon look, shared by characters and restaurant pieces: two soft light bands,
// a warm glow where light comes through skin, cloth and food, and a rim light.
#ifndef CARTOON_LIGHTING_INCLUDED
#define CARTOON_LIGHTING_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

struct CartoonSurface
{
    half3 color;
    half roughness;
    half scatter;
    half rim;
    half3 glow;
    half occlusion; // baked into the model
};

half3 CartoonLight(CartoonSurface surface, half3 scatterColor, float3 normal, float3 view, float3 toLight, half3 light, half shadow)
{
    float facing = dot(normal, toLight);
    half band = lerp(smoothstep(-0.12, 0.75, facing), smoothstep(-0.04, 0.1, facing) * 0.62 + smoothstep(0.38, 0.55, facing) * 0.38, 0.6);
    half3 result = surface.color * band * shadow;

    half wrapped = saturate((facing + 0.55) / 1.55) - saturate(facing);
    half through = pow(saturate(dot(view, -normalize(toLight + normal * 0.35))), 2.5);
    result += scatterColor * (surface.color * 0.5 + 0.5) * (wrapped * 0.75 * lerp(0.3, 1, shadow) + through * 1.3 * lerp(0.35, 1, shadow)) * surface.scatter;

    half gloss = 1 - surface.roughness;
    half highlight = smoothstep(0.985 - 0.25 * surface.roughness, 1, dot(normal, normalize(toLight + view)));
    result += highlight * gloss * smoothstep(0, 0.15, facing) * shadow;
    return result * light;
}

half3 CartoonShade(CartoonSurface surface, half3 scatterColor, half3 rimColor, float3 normal, float3 positionWS, float4 positionCS)
{
    float3 view = normalize(GetWorldSpaceViewDir(positionWS));

    // The light loop of Forward+ reads these two
    InputData inputData = (InputData)0;
    inputData.positionWS = positionWS;
    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(positionCS);
    half occlusion = surface.occlusion;
    #if defined(_SCREEN_SPACE_OCCLUSION)
    occlusion *= SampleAmbientOcclusion(inputData.normalizedScreenSpaceUV);
    #endif
    half direct = lerp(1, occlusion, 0.5);

    Light sun = GetMainLight(TransformWorldToShadowCoord(positionWS));
    half3 result = surface.color * SampleSH(normal) * occlusion;
    result += CartoonLight(surface, scatterColor, normal, view, sun.direction, sun.color, sun.shadowAttenuation) * direct;

    #if defined(_ADDITIONAL_LIGHTS)
    uint lightCount = GetAdditionalLightsCount();
    LIGHT_LOOP_BEGIN(lightCount)
        Light lamp = GetAdditionalLight(lightIndex, positionWS, half4(1, 1, 1, 1));
        half strength = lamp.distanceAttenuation / (1 + 2.4 * lamp.distanceAttenuation); // or a wall right beside a lamp burns out to white
        result += CartoonLight(surface, scatterColor, normal, view, lamp.direction, lamp.color * strength, lamp.shadowAttenuation) * surface.occlusion;
    LIGHT_LOOP_END
    #endif

    half edge = smoothstep(0.52, 0.86, 1 - saturate(dot(normal, view))) * (0.35 + 0.65 * saturate(normal.y + 0.35));
    result += edge * rimColor * (surface.color * 0.6 + 0.4) * surface.rim * occlusion * lerp(0.5, 1, sun.shadowAttenuation) * sun.color;
    return result + surface.glow;
}

#endif

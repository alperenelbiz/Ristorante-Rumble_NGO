// Shadow, depth and normal passes for opaque models without any texture lookup. Lit's own passes would work too,
// but their material buffer looks different and that switches the SRP Batcher off.
#ifndef CARTOON_DEPTH_INCLUDED
#define CARTOON_DEPTH_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

float3 _LightDirection;
float3 _LightPosition;

struct DepthInput
{
    float4 position : POSITION;
    float3 normal : NORMAL;
};

struct DepthVaryings
{
    float4 positionCS : SV_POSITION;
    float3 normal : TEXCOORD0;
};

DepthVaryings ShadowVert(DepthInput input)
{
    DepthVaryings output;
    float3 position = TransformObjectToWorld(input.position.xyz);
    output.normal = TransformObjectToWorldNormal(input.normal);
    #if _CASTING_PUNCTUAL_LIGHT_SHADOW
    float3 toLight = normalize(_LightPosition - position);
    #else
    float3 toLight = _LightDirection;
    #endif
    output.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(position, output.normal, toLight)));
    return output;
}

DepthVaryings DepthVert(DepthInput input)
{
    DepthVaryings output;
    output.positionCS = TransformObjectToHClip(input.position.xyz);
    output.normal = TransformObjectToWorldNormal(input.normal);
    return output;
}

half4 ShadowFrag(DepthVaryings input) : SV_Target { return 0; }

half DepthFrag(DepthVaryings input) : SV_Target { return input.positionCS.z; }

half4 NormalsFrag(DepthVaryings input) : SV_Target { return half4(NormalizeNormalPerPixel(input.normal), 0); }

#endif

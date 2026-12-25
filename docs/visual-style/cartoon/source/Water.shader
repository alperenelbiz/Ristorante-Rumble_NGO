Shader "Rumble/Water" { SubShader{ Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent"} Pass{ Tags{"LightMode"="UniversalForward"} ZWrite Off Blend Off
HLSLPROGRAM
#pragma vertex vert
#pragma fragment frag
#pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
#pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_HIGH
#include "ToonCommon.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
TEXTURE2D(_PlanarTex); SAMPLER(sampler_PlanarTex);
struct V{ float4 cs:SV_POSITION; float3 ws:TEXCOORD0; }; V vert(float4 p:POSITION){ V o; o.ws=TransformObjectToWorld(p.xyz); o.cs=TransformWorldToHClip(o.ws); return o; }
float H(float2 p){ return vnoise(float3(p*float2(1.1,2.2),_T*.7))*.6+vnoise(float3(p*float2(2.7,5),_T))*.28+vnoise(float3(p*9,_T*1.6))*.08; }
float4 frag(V i):SV_Target{ float2 e=float2(.03,0); float h=H(i.ws.xz); float3 N=normalize(float3((h-H(i.ws.xz+e.xy))/e.x*.09,1,(h-H(i.ws.xz+e.yx))/e.x*.09)); float3 Vd=normalize(GetWorldSpaceViewDir(i.ws)); float2 uv=GetNormalizedScreenSpaceUV(i.cs);
 float eye=LinearEyeDepth(i.cs.z,_ZBufferParams); float2 ru=uv+N.xz*.035; float dep=LinearEyeDepth(SampleSceneDepth(ru),_ZBufferParams)-eye; if(dep<0){ ru=uv; } float raw=LinearEyeDepth(SampleSceneDepth(uv),_ZBufferParams)-eye; dep=max(0,LinearEyeDepth(SampleSceneDepth(ru),_ZBufferParams)-eye);
 float3 under=SampleSceneColor(ru); float3 deep=lerp(float3(.02,.36,.42),float3(.015,.05,.14),_Night), shal=lerp(float3(.35,.95,.85),float3(.12,.3,.5),_Night); float3 c=lerp(under*shal,deep,saturate(1-exp(-dep*.33)));
 float f=pow(1-saturate(dot(N,Vd)),3)*.8+.16; float3 r=SAMPLE_TEXTURE2D(_PlanarTex,sampler_PlanarTex,uv+N.xz*float2(.07,.05)).rgb; c=lerp(c,r,saturate(f)*_FxRefl);
 Light ml=GetMainLight(TransformWorldToShadowCoord(i.ws)); float s=pow(saturate(dot(N,normalize(ml.direction+Vd))),260); c+=smoothstep(.25,.5,s)*ml.color*1.4*ml.shadowAttenuation;
 float fo=1-smoothstep(0,.32,raw); fo=smoothstep(.42,.55,fo*.8+vnoise(float3(i.ws.xz*7,_T))*.4-.05)*step(.001,raw); c=lerp(c,lerp(float3(.95,1,1),float3(.35,.45,.7),_Night),fo*.8); return float4(c,1); }
ENDHLSL } } }

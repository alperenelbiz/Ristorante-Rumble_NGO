Shader "Rumble/Sky" { SubShader{ Tags{"Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox"} Cull Off ZWrite Off Pass{
HLSLPROGRAM
#pragma vertex vert
#pragma fragment frag
#include "ToonCommon.hlsl"
struct V{ float4 cs:SV_POSITION; float3 d:TEXCOORD0; }; V vert(float4 p:POSITION){ V o; o.d=p.xyz; o.cs=TransformObjectToHClip(p.xyz); return o; }
float4 frag(V i):SV_Target{ return float4(skyCol(normalize(i.d)),1); }
ENDHLSL } } }

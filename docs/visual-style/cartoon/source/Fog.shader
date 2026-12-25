Shader "Rumble/VolFog" { SubShader{ Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Transparent+500" "RenderType"="Transparent"} Pass{ Tags{"LightMode"="UniversalForward"} ZWrite Off ZTest Always Cull Front Blend One OneMinusSrcAlpha
HLSLPROGRAM
#pragma vertex vert
#pragma fragment frag
#pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
#include "ToonCommon.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
float4 _FogP[8],_FogC[8]; int _FogN; float3 _FogSun,_FogAmb; float _FogD;
struct V{ float4 cs:SV_POSITION; float3 ws:TEXCOORD0; }; V vert(float4 p:POSITION){ V o; o.ws=TransformObjectToWorld(p.xyz); o.cs=TransformWorldToHClip(o.ws); return o; }
float4 frag(V i):SV_Target{ float2 uv=GetNormalizedScreenSpaceUV(i.cs); float3 sp=ComputeWorldSpacePosition(uv,SampleSceneDepth(uv),UNITY_MATRIX_I_VP); float3 o=_WorldSpaceCameraPos; float3 d=sp-o; float len=min(length(d),32); d=normalize(d); const int N=14; float st=len/N; float j=InterleavedGradientNoise(i.cs.xy,0); clip(len-.01); float T=1; float3 acc=0; float fogNoise=.55+.9*vnoise((o+d*min(len*.6,9))*float3(.7,1.1,.7)+_T*.1); Light ml=GetMainLight(); float ph=.45+1.1*pow(saturate(dot(d,ml.direction)*.5+.5),4);
 for(int k=0;k<N;k++){ float3 p=o+d*(k+j)*st; float den=_FogD*(.35+exp(-max(0,p.y+.3)*.42))*fogNoise; float sh=MainLightRealtimeShadow(TransformWorldToShadowCoord(p)); float3 L=_FogAmb+_FogSun*sh*ph; for(int q=0;q<_FogN;q++){ float3 v=_FogP[q].xyz-p; float r=dot(v,v); L+=_FogC[q].rgb*saturate(1-r/(_FogP[q].w*_FogP[q].w))/(.35+r); } float a=1-exp(-den*st); acc+=T*a*L; T*=1-a; }
 return float4(acc,1-T); }
ENDHLSL } } }

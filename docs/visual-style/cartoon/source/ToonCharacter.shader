Shader "Rumble/ToonCharacter" { Properties{ _BaseColor("c",Color)=(1,1,1,1) _Color2("c2",Color)=(1,1,1,1) _Checker("ch",Float)=0 [NoScaleOffset]_NrmA("n",2DArray)=""{} [NoScaleOffset]_MaskA("m",2DArray)=""{} [NoScaleOffset]_Pal("palette",2D)="white"{} _Tile("tile",Float)=1 _Bump("b",Float)=1 _Rough("r",Range(0,1))=.6 _Metal("metal",Float)=0 _SSS("sss",Float)=0 _SSSColor("sc",Color)=(1,.3,.2,1) [HDR]_Emit("e",Color)=(0,0,0,0) _Var("v",Float)=.12 _Cutoff("co",Float)=.5 _Rim("rim",Float)=1 _Rest("rest",Float)=0 }
SubShader{ Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
Pass{ Name "FWD" Tags{"LightMode"="UniversalForward"}
HLSLPROGRAM
#pragma target 4.5
#pragma vertex vert
#pragma fragment frag
#pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
#pragma multi_compile _ _ADDITIONAL_LIGHTS
#pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
#pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
#pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
#pragma multi_compile _ _CLUSTER_LIGHT_LOOP
#include "ToonCommon.hlsl"
CBUFFER_START(UnityPerMaterial) float4 _BaseColor,_Color2,_SSSColor,_Emit; float _Checker,_Tile,_Bump,_Rough,_Metal,_SSS,_Var,_Cutoff,_Rim,_Rest; CBUFFER_END
TEXTURE2D_ARRAY(_NrmA); TEXTURE2D_ARRAY(_MaskA); SAMPLER(sampler_NrmA); TEXTURE2D(_Pal);
static float4 pBase,pSss,pA,pB;
struct A{ float4 p:POSITION; float3 n:NORMAL; float2 uv:TEXCOORD0; float3 rp:TEXCOORD2; float3 rn:TEXCOORD3; }; struct V{ float4 cs:SV_POSITION; float3 ws:TEXCOORD0; float3 n:TEXCOORD1; float3 os:TEXCOORD2; float3 on:TEXCOORD3; nointerpolation float pal:TEXCOORD4; };
V vert(A i){ V o; o.pal=i.uv.x*16; o.ws=TransformObjectToWorld(i.p.xyz); o.cs=TransformWorldToHClip(o.ws); o.n=TransformObjectToWorldNormal(i.n); o.os=_Rest>0?i.rp:i.p.xyz; o.on=_Rest>0?i.rn:i.n; return o; }
float bands(float x,float w){ float s=smoothstep(-.12-w,.75,x); float t=smoothstep(-.04-w,.1,x)*.62+smoothstep(.38,.55,x)*.38; return lerp(s,t,.6); }
float3 lit(float3 base,float3 N,float3 Vd,float3 L,float3 lc,float sh,float rough,float sss){
  float nl=dot(N,L); float3 c=base*bands(nl,sss*.12)*sh*lc;
  float wrap=saturate((nl+.55)/1.55)-saturate(nl); float back=pow(saturate(dot(Vd,-normalize(L+N*.35))),2.5);
  c+=pSss.rgb*(base*.5+.5)*(wrap*.75*lerp(.3,1,sh)+back*1.3*lerp(.35,1,sh))*sss*lc;
  float3 H=normalize(L+Vd); float a=max(rough*rough,.01); float nh=saturate(dot(N,H)); float d=nh*nh*(a*a-1)+1; float D=a*a/(3.14*d*d); float sp=min(D*.05/max(.1,saturate(dot(L,H))),6); sp=lerp(sp,smoothstep(.25,.6,sp)*min(1.6,sp+.4),.55*(1-rough));
  c+=lerp(1,base*2.2,pA.w)*sp*smoothstep(0,.15,nl)*sh*lc*lerp(.9,1.8,pA.w); return c; }
float4 frag(V i,bool ff:SV_IsFrontFace):SV_Target{
  int k=(int)i.pal; pBase=_Pal.Load(int3(k,0,0)); pSss=_Pal.Load(int3(k,1,0)); pA=_Pal.Load(int3(k,2,0)); pB=_Pal.Load(int3(k,3,0));
  float3 N=normalize(i.n), on=normalize(i.on); float3 V_=normalize(GetWorldSpaceViewDir(i.ws)); float3 q=i.os/pB.x; float3 w=pow(abs(on),6); w/=dot(w,1);
  float3 nx=SAMPLE_TEXTURE2D_ARRAY(_NrmA,sampler_NrmA,q.zy,pB.z).xyz*2-1, ny=SAMPLE_TEXTURE2D_ARRAY(_NrmA,sampler_NrmA,q.xz,pB.z).xyz*2-1, nz=SAMPLE_TEXTURE2D_ARRAY(_NrmA,sampler_NrmA,q.xy,pB.z).xyz*2-1;
  float3 m=SAMPLE_TEXTURE2D_ARRAY(_MaskA,sampler_NrmA,q.zy,pB.z).xyz*w.x+SAMPLE_TEXTURE2D_ARRAY(_MaskA,sampler_NrmA,q.xz,pB.z).xyz*w.y+SAMPLE_TEXTURE2D_ARRAY(_MaskA,sampler_NrmA,q.xy,pB.z).xyz*w.z;
  float3 dn=float3(0,nx.y,nx.x)*w.x+float3(ny.x,0,ny.y)*w.y+float3(nz.x,nz.y,0)*w.z;
  float3 Ng=N; N=normalize(N+TransformObjectToWorldDir(dn+1e-6,false)*pA.x*_FxNormal);
  float3 base=pBase.rgb; 
  float3 np=_Rest>0?i.os+5:i.ws; float n=fbm2(np*1.7)*.65+vnoise(np*8)*.35; base*=1+(pA.y*(n-.5)*3.2+(m.z-.5)*pA.y*2.2)*_FxNoise; base=lerp(base,base*base*float3(1,.92,.95),saturate(.5-n)*pA.y*3*_FxNoise);
  float cav=lerp(1,saturate(.45+m.y),_FxNormal*saturate(pA.x)); base*=lerp(.72,1,cav);
  float rough=lerp(.62,saturate(pBase.a+(m.x-.5)*.75),_FxRough);
  InputData inputData=(InputData)0; inputData.positionWS=i.ws; inputData.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.cs); 
  float ao=1; 
  #if defined(_SCREEN_SPACE_OCCLUSION)
  ao=lerp(1,SampleAmbientOcclusion(inputData.normalizedScreenSpaceUV),_FxAO);
  #endif
  float3 amb=lerp(lerp(_AmbGnd,_AmbEq,saturate(N.y+1)),_AmbSky,saturate(N.y)); float3 aoc=lerp(float3(.30,.16,.24),1,ao);
  float3 c=base*amb*aoc; Light ml=GetMainLight(TransformWorldToShadowCoord(i.ws)); float sh=ml.shadowAttenuation; float s=pSss.a*_FxSSS;
  c+=lit(base,N,V_,ml.direction,ml.color,sh,rough,s)*lerp(aoc,1,.45);
  #if defined(_ADDITIONAL_LIGHTS)
  uint cnt=GetAdditionalLightsCount();
  LIGHT_LOOP_BEGIN(cnt)
    Light l=GetAdditionalLight(lightIndex,i.ws,half4(1,1,1,1)); c+=lit(base,N,V_,l.direction,l.color*min(l.distanceAttenuation,1.2),l.shadowAttenuation,rough,s)*lerp(aoc,1,.4);
  LIGHT_LOOP_END
  #endif
  float f=1-saturate(dot(N,V_)); float3 R=reflect(-V_,N); float3 env=R.y>0?skyFlat(R):lerp(_SkyHor,_AmbGnd,saturate(-R.y*3)); c+=env*(pA.w*lerp(.75,.12,rough)*base*1.6+.35*pow(f,4)*(1-rough)*(1-pA.w))*ao;
  float rim=smoothstep(.52,.86,f)*(.35+.65*saturate(Ng.y+.35)); float3 rc=lerp(float3(1,.93,.78)*.75,float3(.38,.5,1)*.55,_Night); c+=rim*rc*(base*.6+.4)*_FxRim*pA.z*ao*lerp(.5,1,sh);
  float under=saturate((_WaterY-i.ws.y)*4); float above=(1-under)*exp(-max(0,i.ws.y-_WaterY)*1.1)*saturate(1-abs(Ng.y))*saturate((-3.2-i.ws.z)*3); float cm=(under*1.5+above*.75)*_FxCaus;
  if(cm>.01){ float2 cp=lerp(i.ws.xz,float2(i.ws.x+i.ws.z,i.ws.y*1.2),step(abs(Ng.y),.5)); c+=caustic(cp)*cm*lerp(float3(.75,.95,.8),float3(.25,.42,.7),_Night)*(base+.15); }
  return float4(c+(pBase.rgb*pB.y)*lerp(.35,1.15,saturate(dot(N,V_)))*lerp(.8,1.2,n),1); }
ENDHLSL }
UsePass "Universal Render Pipeline/Lit/SHADOWCASTER"
UsePass "Universal Render Pipeline/Lit/DEPTHONLY"
UsePass "Universal Render Pipeline/Lit/DEPTHNORMALS"
} }

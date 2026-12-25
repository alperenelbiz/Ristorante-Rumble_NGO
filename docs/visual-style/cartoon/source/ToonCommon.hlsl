#ifndef TOONC
#define TOONC
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
float _T,_WaterY,_FxNoise,_FxNormal,_FxRough,_FxAO,_FxSSS,_FxRefl,_FxCaus,_FxRim; float3 _AmbSky,_AmbEq,_AmbGnd,_SkyTop,_SkyHor; float _Night;
float h31(float3 p){ p=frac(p*.3183099+.1); p*=17; return frac(p.x*p.y*p.z*(p.x+p.y+p.z)); }
float vnoise(float3 x){ float3 i=floor(x),f=frac(x); f=f*f*(3-2*f); return lerp(lerp(lerp(h31(i),h31(i+float3(1,0,0)),f.x),lerp(h31(i+float3(0,1,0)),h31(i+float3(1,1,0)),f.x),f.y),lerp(lerp(h31(i+float3(0,0,1)),h31(i+float3(1,0,1)),f.x),lerp(h31(i+float3(0,1,1)),h31(i+float3(1,1,1)),f.x),f.y),f.z); }
float fbm(float3 p){ return vnoise(p)*.5+vnoise(p*2.03+7)*.28+vnoise(p*4.1+3)*.15+vnoise(p*8.2)*.07; }
float2 h22(float2 p){ p=float2(dot(p,float2(127.1,311.7)),dot(p,float2(269.5,183.3))); return frac(sin(p)*43758.5453); }
float cell(float2 x,float t){ float2 n=floor(x),f=frac(x); float a=8,b=8; for(int j=-1;j<=1;j++) for(int i=-1;i<=1;i++){ float2 g=float2(i,j); float2 o=h22(n+g); o=.5+.5*sin(t+6.2831*o); float d=length(g+o-f); if(d<a){b=a;a=d;} else b=min(b,d);} return b-a; }
float caustic(float2 p){ float2 w=float2(vnoise(float3(p*1.3,_T*.4)),vnoise(float3(p*1.3+9,_T*.4)))*.6; float c=1-smoothstep(0,.13,cell(p*1.5+w,_T)); float d=1-smoothstep(0,.1,cell(p*2.3-w+4,_T*1.2)); return c*.8+d*.45; }
float fbm2(float3 p){ return vnoise(p)*.62+vnoise(p*2.3+7)*.38; }
float3 skyFlat(float3 d){ return lerp(_SkyHor,_SkyTop,sqrt(saturate(d.y))); }
float3 skyCol(float3 d){ float h=saturate(d.y); float3 c=lerp(_SkyHor,_SkyTop,pow(h,.55)); if(d.y>.015){ float2 q=d.xz/(d.y+.22)*1.5; float n=fbm(float3(q,2)); c=lerp(c,lerp(float3(1.05,1,.96),float3(.17,.16,.33),_Night),smoothstep(.5,.62,n)*.8*smoothstep(.015,.16,d.y)); float2 s=d.xy*70; float2 so=h22(floor(s)); c+=_Night*step(.965,so.x)*(1-smoothstep(.02,.07,length(frac(s)-.3-.4*so.yx)))*1.6*(1-smoothstep(.48,.55,n)); } return c; }
#endif

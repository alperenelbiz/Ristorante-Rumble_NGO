using System; using System.Collections.Generic; using UnityEngine;
// Meshes and tileable normal/mask textures made in code.
public static class ToonKit {
  public static float N2(float x,float y,int per){ int xi=Mathf.FloorToInt(x),yi=Mathf.FloorToInt(y); float fx=x-xi,fy=y-yi; fx=fx*fx*(3-2*fx); fy=fy*fy*(3-2*fy); float h(int a,int b){ a=((a%per)+per)%per; b=((b%per)+per)%per; uint n=(uint)(a*374761393+b*668265263+per*974711); n=(n^(n>>13))*1274126177; return ((n^(n>>16))&0xffff)/65535f; } return Mathf.Lerp(Mathf.Lerp(h(xi,yi),h(xi+1,yi),fx),Mathf.Lerp(h(xi,yi+1),h(xi+1,yi+1),fx),fy); }
  public static float F(float u,float v,int p,int oct=4){ float s=0,a=.5f; for(int i=0;i<oct;i++){ s+=a*N2(u*p,v*p,p); a*=.5f; p*=2; } return s/(1-Mathf.Pow(.5f,oct)); }
  static float Hsh(int a,int b){ uint n=(uint)(a*73856093^b*19349663); n=(n^(n>>13))*1274126177; return ((n^(n>>16))&0xffff)/65535f; }
  static (float,float) Vor(float u,float v,int p){ float x=u*p,y=v*p; int xi=Mathf.FloorToInt(x),yi=Mathf.FloorToInt(y); float a=9,b=9; for(int i=-1;i<=1;i++)for(int j=-1;j<=1;j++){ int cx=((xi+i)%p+p)%p,cy=((yi+j)%p+p)%p; float dx=xi+i+.15f+.7f*Hsh(cx,cy)-x,dy=yi+j+.15f+.7f*Hsh(cx+91,cy+17)-y; float d=Mathf.Sqrt(dx*dx+dy*dy); if(d<a){b=a;a=d;} else if(d<b) b=d; } return (a,b-a); }
  static float SS(float a,float b,float x){ x=Mathf.Clamp01((x-a)/(b-a)); return x*x*(3-2*x); }
  // height, roughness, color variation of each surface, all periodic in 0..1
  static (float,float,float) Surf(string k,float u,float v){ switch(k){
    case "plaster": { float f=F(u,v,5,5); float g=SS(.42f,.62f,F(v,u,3,3)); return (f*.7f+g*.3f,.45f+f*.3f,g); }
    case "wood": { int pl=Mathf.FloorToInt(v*4); float e=v*4-pl; float edge=SS(0,.07f,e)*SS(0,.07f,1-e); float w=F(u,v,4,2)*.09f; float g=.5f+.5f*Mathf.Sin((v+w)*Mathf.PI*2*22+Hsh(pl,3)*6); float fi=N2(u*6,v*90,90); return (edge*(.7f+.2f*g+.1f*fi),.35f+.4f*g*fi+(1-edge)*.3f,.25f+.3f*g+.45f*Hsh(pl,5)); }
    case "tile": { float x=u*2%1,y=v*2%1; float e=Mathf.Min(Mathf.Min(x,1-x),Mathf.Min(y,1-y)); float b=SS(.012f,.055f,e); float f=F(u,v,6,4); return (b*.85f+f*.15f*b,Mathf.Lerp(.95f,.18f+.55f*SS(.4f,.65f,f),b),b*Hsh((int)(u*2),(int)(v*2))+(1-b)*.2f); }
    case "stone": { var (a,b)=Vor(u,v,5); float s=SS(.02f,.2f,b); float f=F(u,v,8,4); return (s*(.75f-a*.25f)+f*.22f,.5f+f*.4f,s*(.3f+.6f*f)); }
    case "cloth": { float a=Mathf.Abs(Mathf.Sin(u*Mathf.PI*48)),b=Mathf.Abs(Mathf.Sin(v*Mathf.PI*48)); bool c=((int)(u*48)+(int)(v*48))%2==0; return ((c?a:b)*.6f+F(u,v,4,3)*.4f,.85f,F(u,v,6,3)); }
    case "metal": { var (a,b)=Vor(u,v,7); float f=F(u,v,10,3); return (1-Mathf.Clamp01(a*a*1.2f),.25f+.5f*SS(.45f,.7f,f),f); }
    case "crust": { float f=F(u,v,7,5); float r=1-Mathf.Abs(2*F(v,u,5,4)-1); return (f*.6f+r*.4f,.55f+f*.3f,f); }
    default: { float f=F(u,v,14,3); return (f,.4f+.3f*f,f); } } }
  static readonly Dictionary<string,(Texture2D,Texture2D)> tex=new();
  public static (Texture2D,Texture2D) Tex(string k){ if(tex.TryGetValue(k,out var t)&&t.Item1) return t; const int n=512; var h=new float[n*n]; var mk=new Color32[n*n]; System.Threading.Tasks.Parallel.For(0,n,y=>{ for(int x=0;x<n;x++){ var (a,b,c)=Surf(k,(x+.5f)/n,(y+.5f)/n); h[y*n+x]=a; mk[y*n+x]=new Color(Mathf.Clamp01(b),Mathf.Clamp01(a),Mathf.Clamp01(c),1); } });
    var nm=new Color32[n*n]; for(int y=0;y<n;y++)for(int x=0;x<n;x++){ float dx=(h[y*n+(x+1)%n]-h[y*n+(x+n-1)%n])*9f,dy=(h[((y+1)%n)*n+x]-h[((y+n-1)%n)*n+x])*9f; var v=new Vector3(-dx,-dy,1).normalized; nm[y*n+x]=new Color(v.x*.5f+.5f,v.y*.5f+.5f,v.z*.5f+.5f,1); }
    Texture2D Mk(Color32[] c){ var q=new Texture2D(n,n,TextureFormat.RGBA32,true,true){wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Trilinear,anisoLevel=8,hideFlags=HideFlags.HideAndDontSave}; q.SetPixels32(c); q.Apply(true); return q; } return tex[k]=(Mk(nm),Mk(mk)); }
  public static Mesh RBox(Vector3 s,float r,int k=5){ var h=s/2; r=Mathf.Min(r,Mathf.Min(h.x,Mathf.Min(h.y,h.z))*.999f); float[] Ax(float a){ var l=new List<float>(); for(int i=0;i<=k;i++) l.Add(-a+r*i/k); for(int i=0;i<=k;i++) l.Add(a-r+r*i/k); return l.ToArray(); } var ax=new[]{Ax(h.x),Ax(h.y),Ax(h.z)}; var v=new List<Vector3>(); var n=new List<Vector3>(); var t=new List<int>(); int m=2*k+2;
    for(int d=0;d<3;d++) foreach(var sg in new[]{-1f,1f}){ int a=(d+1)%3,b=(d+2)%3,o=v.Count; for(int i=0;i<m;i++)for(int j=0;j<m;j++){ var p=Vector3.zero; p[d]=sg*h[d]; p[a]=ax[a][i]; p[b]=ax[b][j]; var c=new Vector3(Mathf.Clamp(p.x,-h.x+r,h.x-r),Mathf.Clamp(p.y,-h.y+r,h.y-r),Mathf.Clamp(p.z,-h.z+r,h.z-r)); var q=(p-c).normalized; v.Add(c+q*r); n.Add(q); }
      for(int i=0;i<m-1;i++)for(int j=0;j<m-1;j++){ int p=o+i*m+j; if(sg>0) t.AddRange(new[]{p,p+m,p+1,p+1,p+m,p+m+1}); else t.AddRange(new[]{p,p+1,p+m,p+1,p+m+1,p+m}); } }
    return Fin(v,n,t); }
  static Mesh Fin(List<Vector3> v,List<Vector3> n,List<int> t){ var m=new Mesh{indexFormat=UnityEngine.Rendering.IndexFormat.UInt32,hideFlags=HideFlags.HideAndDontSave}; m.SetVertices(v); m.SetNormals(n); m.SetTriangles(t,0); m.RecalculateBounds(); return m; }
  // smooth outline (radius, height) turned around the y axis, bottom to top
  public static Mesh Lathe(Vector2[] p,bool smooth=true,int seg=40){ var l=new List<Vector2>(); if(!smooth){ for(int i=0;i<p.Length-1;i++) for(int k=0;k<3;k++) l.Add(Vector2.Lerp(p[i],p[i+1],k/3f)); l.Add(p[^1]); } else { for(int i=0;i<p.Length-1;i++){ var a=p[Math.Max(i-1,0)];var b=p[i];var c=p[i+1];var d=p[Math.Min(i+2,p.Length-1)]; for(int k=0;k<8;k++){ float t=k/8f; var q=.5f*(2*b+(c-a)*t+(2*a-5*b+4*c-d)*t*t+(3*b-a-3*c+d)*t*t*t); q.x=Mathf.Max(q.x,0); l.Add(q);} } l.Add(p[^1]); }
    var v=new List<Vector3>();var n=new List<Vector3>();var tr=new List<int>(); int M=l.Count; for(int i=0;i<M;i++){ var tg=(l[Math.Min(i+1,M-1)]-l[Math.Max(i-1,0)]).normalized; for(int s=0;s<=seg;s++){ float a=s*Mathf.PI*2/seg; var d=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a)); v.Add(d*l[i].x+Vector3.up*l[i].y); n.Add((d*tg.y-Vector3.up*tg.x).normalized); } }
    for(int i=0;i<M-1;i++)for(int s=0;s<seg;s++){ int q=i*(seg+1)+s; tr.AddRange(new[]{q,q+seg+1,q+1,q+1,q+seg+1,q+seg+2}); } return Fin(v,n,tr); }
  public static Mesh Blob(Vector3 r,float amp,float fr,int seed=0){ const int A=36,B=24; var v=new List<Vector3>();var t=new List<int>(); Vector3 P(float a,float b){ var d=new Vector3(Mathf.Cos(a)*Mathf.Sin(b),-Mathf.Cos(b),Mathf.Sin(a)*Mathf.Sin(b)); float k=1+amp*(Mathf.PerlinNoise(d.x*fr+seed*3.1f+20,d.y*fr+d.z*fr*.8f+20)-.5f)*2; return Vector3.Scale(d,r)*k; }
    var n=new List<Vector3>(); for(int j=0;j<=B;j++)for(int i=0;i<=A;i++){ float a=i*Mathf.PI*2/A,b=Mathf.Clamp(j*Mathf.PI/B,.02f,Mathf.PI-.02f); v.Add(P(a,b)); n.Add(Vector3.Cross((P(a,b+.02f)-P(a,b-.02f)).normalized*10,(P(a+.02f,b)-P(a-.02f,b))*(1000/r.magnitude)).normalized); }
    for(int j=0;j<B;j++)for(int i=0;i<A;i++){ int q=j*(A+1)+i; t.AddRange(new[]{q,q+A+1,q+1,q+1,q+A+1,q+A+2}); } return Fin(v,n,t); }
}

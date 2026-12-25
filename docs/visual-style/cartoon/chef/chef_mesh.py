# Step 1 of 2: the mesh, the skeleton and the IK. Run chef_anim.py after it in the same Blender.
import bpy, bmesh, math
from mathutils import Vector, Matrix
OUT="@OUT@"
for o in list(bpy.data.objects): bpy.data.objects.remove(o)
for coll in (bpy.data.meshes,bpy.data.materials,bpy.data.armatures,bpy.data.lights,bpy.data.cameras):
    for d in list(coll): coll.remove(d)
def srgb(h): return tuple(((int(h[i:i+2],16)/255+.055)/1.055)**2.4 for i in (0,2,4))+(1,)
def mat(n,h,rough=.6):
    m=bpy.data.materials.new(n); m.use_nodes=True; b=next(x for x in m.node_tree.nodes if x.type=='BSDF_PRINCIPLED'); b.inputs['Base Color'].default_value=srgb(h); b.inputs['Roughness'].default_value=rough; m.diffuse_color=srgb(h); return m
M={n:mat(n,h,r) for n,h,r in [('Skin','FFBE93',.5),('Rosy','FF9A76',.45),('Jacket','FFF4E4',.8),('Trousers','4A4560',.8),('Shoe','5A2E1E',.3),('Team','F03E3E',.75),('Hat','FFF8EC',.8),('Hair','5A2E1A',.5),('EyeWhite','FFFFFF',.15),('Pupil','1B1220',.1),('Mouth','A8323A',.4),('Button','F7A23A',.3),('Glint','FFFFFF',.1)]}
def ss(a,b,x):
    t=max(0,min(1,(x-a)/(b-a))); return t*t*(3-2*t)

# --- building blocks: rings of quads only, no remesh and no decimate
def cap(bm,r,flip):
    n=len(r)
    for i in range(n//2-1):
        q=(r[i],r[i+1],r[n-2-i],r[n-1-i]); bm.faces.new(q if not flip else tuple(reversed(q)))
def rings(bm,R,c0=False,c1=False,closed=True):
    V=[[bm.verts.new(p) for p in r] for r in R]; n=len(V[0])
    for a,b in zip(V,V[1:]):
        for k in range(n if closed else n-1): bm.faces.new((a[k],a[(k+1)%n],b[(k+1)%n],b[k]))
    if c0: cap(bm,V[0],True)
    if c1: cap(bm,V[-1],False)
    return V
def ell(bm,c,r,rot=None,n=10,rows=5):
    m=Matrix.Translation(Vector(c))@(rot or Matrix.Identity(4)); R=[]
    for i in range(rows):
        t=.38+(math.pi-.76)*i/(rows-1); R.append([m@Vector((r[0]*math.sin(t)*math.cos(2*math.pi*k/n),r[1]*math.sin(t)*math.sin(2*math.pi*k/n),-r[2]*math.cos(t))) for k in range(n)])
    rings(bm,R,True,True)
def dome(bm,c,r,rot=None,n=12,rows=3):  # half ball that looks at the front
    m=Matrix.Translation(Vector(c))@(rot or Matrix.Identity(4)); R=[]
    for i in range(rows):
        t=math.pi/2-(math.pi/2-.36)*i/(rows-1); R.append([m@Vector((r[0]*math.sin(t)*math.cos(2*math.pi*k/n),-r[1]*math.cos(t),r[2]*math.sin(t)*math.sin(2*math.pi*k/n))) for k in range(n)])
    rings(bm,R,False,True)
def tube(bm,pts,rad,seg=8,sub=2,flat=1.0):
    P=[Vector(p) for p in pts]; pp=[];rr=[]
    for i in range(len(P)-1):
        a,b,c,d=P[max(i-1,0)],P[i],P[i+1],P[min(i+2,len(P)-1)]
        for k in range(sub):
            t=k/sub; pp.append(.5*(2*b+(c-a)*t+(2*a-5*b+4*c-d)*t*t+(3*b-a-3*c+d)*t**3)); rr.append(rad[i]*(1-ss(0,1,t))+rad[i+1]*ss(0,1,t))
    pp.append(P[-1]); rr.append(rad[-1]); d0=(pp[0]-pp[1]).normalized(); d1=(pp[-1]-pp[-2]).normalized()
    L=[(pp[0]+d0*rr[0]*.8,rr[0]*.55)]+list(zip(pp,rr))+[(pp[-1]+d1*rr[-1]*.8,rr[-1]*.55)]; tg=(L[1][0]-L[0][0]).normalized(); up=Vector((0,0,1)) if abs(tg.z)<.9 else Vector((0,1,0)); u=tg.cross(up).normalized(); R=[]
    for i,(p,r) in enumerate(L):
        t=(L[min(i+1,len(L)-1)][0]-L[max(i-1,0)][0]).normalized(); u=(u-t*u.dot(t)).normalized(); v=t.cross(u); R.append([p+(u*math.cos(2*math.pi*k/seg)+v*math.sin(2*math.pi*k/seg)*flat)*r for k in range(seg)])
    rings(bm,R,True,True)
parts=[]; NAMES=list(M)
def part(name,material,bm,weight,sub=0,mirror=False):
    if mirror:
        g=bmesh.ops.duplicate(bm,geom=bm.verts[:]+bm.edges[:]+bm.faces[:]); vs=[x for x in g['geom'] if isinstance(x,bmesh.types.BMVert)]; fs=[x for x in g['geom'] if isinstance(x,bmesh.types.BMFace)]
        for v in vs: v.co.x*=-1
        bmesh.ops.reverse_faces(bm,faces=fs)
    old=[f.normal.copy() for f in bm.faces]; bm.normal_update(); old=[f.normal.copy() for f in bm.faces]; bmesh.ops.recalc_face_normals(bm,faces=bm.faces[:]); bm.normal_update()
    turned=[f for f,n in zip(bm.faces,old) if f.normal.dot(n)<0]
    if turned: print('TURNED',name,len(turned),'of',len(bm.faces))
    if name not in ('Belt','Scarf'): bmesh.ops.reverse_faces(bm,faces=turned)
    me=bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); o=bpy.data.objects.new(name,me); bpy.context.collection.objects.link(o)
    if sub:
        a=o.modifiers.new('u','SUBSURF'); a.levels=sub; dg=bpy.context.evaluated_depsgraph_get(); dg.update(); n=bpy.data.meshes.new_from_object(o.evaluated_get(dg)); o.modifiers.clear(); o.data=n; n.name=name
    me=o.data; me.materials.clear(); me.materials.append(M[material]); uv=me.uv_layers.new(name='Palette') if not me.uv_layers else me.uv_layers[0]
    for d in uv.data: d.uv=((NAMES.index(material)+.5)/16,.5)   # one small palette for the whole character
    for p in me.polygons: p.use_smooth=True; p.material_index=0
    parts.append((o,weight)); return o
# --- shape of the torso, shared with the apron
TP=[(.40,.215),(.46,.262),(.55,.288),(.64,.285),(.73,.262),(.82,.226),(.90,.185),(.97,.135),(1.02,.10)]
def tr(z):
    for (a,ra),(b,rb) in zip(TP,TP[1:]):
        if z<=b: t=max(0,(z-a)/(b-a)); return ra+(rb-ra)*ss(0,1,t)*.5+(rb-ra)*t*.5
    return TP[-1][1]
SY=.9
def belly(z): return .03*math.exp(-((z-.60)/.13)**2)
def surf(z,a,off,skirt=0):  # angle 0 is the front
    r=(max(tr(z),.287-.05*(.55-z)) if skirt and z<.55 else tr(z))+off; return Vector((r*math.sin(a),-(r*SY+belly(z)*max(0,math.cos(a)))*math.cos(a),z))
def apw(z): return 1.38-(1.38-.56)*ss(.67,.75,z)
# torso with the sleeves joined to it: a 3x3 opening on each side becomes the first 12 sided loop of the arm
def jacket(bm):
    n=20; Z=[.395,.42,.48,.56,.64,.72,.80,.865,.93,.985,1.02]; V=[]
    for i,z in enumerate(Z): V.append([bm.verts.new(surf(z,2*math.pi*(k+.5)/n,-.045 if i==0 else 0)) for k in range(n)])
    lo=6; hole=[(i,k) for i in range(lo,lo+3) for k in (3,4,5,13,14,15)]
    for i in range(len(Z)-1):
        for k in range(n):
            if (i,k) not in hole: bm.faces.new((V[i][k],V[i][(k+1)%n],V[i+1][(k+1)%n],V[i+1][k]))
    cap(bm,V[0],True); h=lo+3
    for s in (1,-1):
        K=[3,4,5,6] if s>0 else [16,15,14,13]
        B=[V[lo][k] for k in K]+[V[lo+1][K[3]],V[lo+2][K[3]]]+[V[h][k] for k in reversed(K)]+[V[lo+2][K[0]],V[lo+1][K[0]]]; prev=B
        for x,r in ((.225,.098),(.27,.097),(.33,.094),(.385,.092),(.42,.093),(.455,.090),(.52,.085),(.60,.080)):
            ring=[bm.verts.new((s*x,.01+r*math.cos(math.radians(-135+30*j)),.93+r*math.sin(math.radians(-135+30*j)))) for j in range(12)]
            for j in range(12):
                q=(prev[j],prev[(j+1)%12],ring[(j+1)%12],ring[j]); bm.faces.new(q if s>0 else tuple(reversed(q)))
            prev=ring
# --- weights: (x,z)->{bone:weight}; T pose, so arms run along x
def side(x): return 'Left' if x>0 else 'Right'
def wTorso(c):
    s=side(c.x); ax=abs(c.x); arm=ss(.13,.25,ax)*ss(.76,.86,c.z); fore=ss(.36,.48,ax); sh=ss(.06,.13,ax)*ss(.84,.92,c.z)*(1-arm)*.5
    body=1-arm-sh; ch=ss(.72,.93,c.z); hp=1-ss(.56,.86,c.z); return {s+'UpperArm':arm*(1-fore),s+'LowerArm':arm*fore,s+'Shoulder':sh,'Chest':body*ch,'Hips':body*(1-ch)*hp,'Spine':body*(1-ch)*(1-hp)}
def wApron(c):
    leg=(1-ss(.34,.50,c.z))*.45; l=ss(-.12,.12,c.x); w={k:v*(1-leg) for k,v in wTorso(Vector((min(max(c.x,-.05),.05),c.y,c.z))).items()}; w['LeftUpperLeg']=leg*l; w['RightUpperLeg']=leg*(1-l); return w
def wLeg(c):
    s=side(c.x); hip=ss(.40,.52,c.z); knee=1-ss(.23,.33,c.z); mid=ss(.0,.06,abs(c.x)); up=(1-hip)*(1-knee); o='Right' if s=='Left' else 'Left'; return {'Hips':hip,s+'UpperLeg':up*(.5+.5*mid),o+'UpperLeg':up*(.5-.5*mid),s+'LowerLeg':(1-hip)*knee}
def wShoe(c): s=side(c.x); t=1-ss(-.15,-.08,c.y); return {s+'Foot':1-t,s+'Toes':t}
def wHead(c): return {'Head':1}
def wHat(c): return {'Hat':1}
def wLid(c): return {side(c.x)+'Eyelid':1}
def wBrow(c): return {side(c.x)+'Brow':1}
def wMouth(c): return {'Mouth':1}
def wTache(c): return {'Moustache':1}
def wMid(c): return wTorso(Vector((0,c.y,c.z)))
def wNeck(c): t=ss(.98,1.06,c.z); return {'Neck':t,'Chest':1-t}
FING=(('Index',-.0365,.045,-.014),('Middle',.0111,.062,.0),('Little',.0582,.043,.014))
TB=Vector((.6725,-.055,.93)); TD=Vector((.074,-.086,-.010)).normalized()
def wHand(c):
    s=side(c.x); p=Vector((abs(c.x),c.y,c.z)); k=(p-TB).dot(TD)
    if p.y<-.066 and p.x<.775 and k>0: a=ss(.004,.036,k); b=ss(.050,.074,k); return {s+'Hand':1-a,s+'Thumb1':a*(1-b),s+'Thumb2':a*b}
    best=None
    for n,y,e,yo in FING:
        t=(p.x-.75)/(e*1.25); d=abs(p.y-y-yo*max(t,0))
        if best is None or d<best[0]: best=(d,n,t)
    d,n,t=best; a=ss(-.22,.22,t); b=ss(.42,.72,t); return {s+'Hand':1-a,s+n+'1':a*(1-b),s+n+'2':a*b}
def wFore(c): return {side(c.x)+'LowerArm':1}
def wHeadSkin(c): t=ss(1.0,1.09,c.z); return {'Head':t,'Neck':1-t}

B_=bmesh.new(); jacket(B_); part('Jacket','Jacket',B_,'wTorso')
def leg(bm):
    rings(bm,[[Vector((x+r*math.cos(2*math.pi*k/12),y+r*math.sin(2*math.pi*k/12),z)) for k in range(12)] for x,y,z,r in ((.11,.005,.45,.118),(.115,.004,.36,.115),(.118,.002,.315,.111),(.12,.0,.28,.110),(.121,.001,.245,.107),(.123,.004,.18,.103),(.125,.007,.112,.106),(.125,.007,.105,.088))][::-1])
B_=bmesh.new(); leg(B_); part('Trousers','Trousers',B_,'wLeg',0,True)
def shoe(bm):
    rings(bm,[[Vector((x+rx*math.cos(2*math.pi*k/12),y,max(0,.062+rz*math.sin(2*math.pi*k/12)))) for k in range(12)] for x,y,rx,rz in ((.125,.098,.048,.05),(.125,.07,.078,.07),(.126,.02,.088,.085),(.128,-.045,.092,.078),(.132,-.105,.1,.073),(.135,-.16,.094,.064),(.136,-.2,.07,.046),(.136,-.217,.04,.026))],True,True)
B_=bmesh.new(); shoe(B_); part('Shoes','Shoe',B_,'wShoe',0,True)
# hand cage: palm loop of 8, three fingers grow from the end quads, the thumb from the front quad
def hand(bm):
    Y=(-.063,-.02,.022,.064); V=[]
    for x,w,h,dz in ((.60,.72,.04,0),(.645,.95,.046,0),(.70,1.12,.049,0),(.75,1.12,.044,-.002)): V.append([bm.verts.new((x,.01+y*w,.93+dz+h)) for y in Y]+[bm.verts.new((x,.01+y*w,.93+dz-h)) for y in reversed(Y)])
    for i in range(3):
        for k in range(8):
            if i==1 and k==7: continue
            bm.faces.new((V[i][k],V[i+1][k],V[i+1][(k+1)%8],V[i][(k+1)%8]))
    for f,(e,yo) in enumerate(((.045,-.014),(.062,.0),(.043,.014))):
        q=[V[3][f],V[3][f+1],V[3][6-f],V[3][7-f]]; c=sum((v.co for v in q),Vector())/4; prev=q
        for t,sc in ((.42,.98),(.85,.96),(1.25,.72)):
            nx=[bm.verts.new(c+Vector((e*t*1.25,yo*t,-.006*t*t))+Vector((0,(v.co.y-c.y)*sc*.93,(v.co.z-c.z)*sc*.86))) for v in q]
            for k in range(4): bm.faces.new((prev[k],nx[k],nx[(k+1)%4],prev[(k+1)%4]))
            prev=nx
        bm.faces.new((prev[3],prev[2],prev[1],prev[0]))
    q=[V[1][7],V[1][0],V[2][0],V[2][7]]; c=sum((v.co for v in q),Vector())/4; prev=q
    for d,sc,ang in ((Vector((.012,-.036,-.004)),.95,.25),(Vector((.040,-.066,-.008)),.92,.6),(Vector((.074,-.086,-.010)),.68,.8)):
        R=Matrix.Rotation(ang,3,'Z'); nx=[bm.verts.new(c+d+R@((v.co-c)*sc)) for v in q]
        for k in range(4): bm.faces.new((prev[k],nx[k],nx[(k+1)%4],prev[(k+1)%4]))
        prev=nx
    bm.faces.new((prev[3],prev[2],prev[1],prev[0]))
B_=bmesh.new(); hand(B_); bmesh.ops.recalc_face_normals(B_,faces=B_.faces[:]); part('Hands','Skin',B_,'wHand',1,True)
def cuff(bm): rings(bm,[[Vector((x,.01+r*math.cos(2*math.pi*k/14),.93+r*math.sin(2*math.pi*k/14))) for k in range(14)] for x,r in ((.562,.078),(.566,.096),(.58,.102),(.62,.102),(.634,.094),(.632,.055),(.628,.028))],False,True)
B_=bmesh.new(); cuff(B_); part('Cuffs','Team',B_,'wFore',0,True)
# --- head and neck are one piece of loops; the part under the hat is left out
def env(z):
    a=1-((z-1.34)/.285)**2; b=1-((z-1.235)/.19)**2; x=max(.298*math.sqrt(max(a,0)),.29*math.sqrt(max(b,0)),.105); y=max(.28*math.sqrt(max(a,0)),.265*math.sqrt(max(b,0)),.105); return x,y,-.010*ss(1.10,1.2,z)*(1-ss(1.28,1.38,z))
def hp(z,a,off=0): x,y,c=env(z); return Vector(((x+off)*math.sin(a),c-(y+off)*math.cos(a),z))
B_=bmesh.new(); rings(B_,[[hp(z,2*math.pi*k/22) for k in range(22)] for z in (.985,1.045,1.075,1.105,1.15,1.21,1.27,1.33,1.39,1.45,1.505,1.545)]); part('HeadSkin','Skin',B_,'wHeadSkin')
B_=bmesh.new(); ell(B_,(.305,.012,1.30),(.042,.06,.078),None,8,5); part('Ears','Skin',B_,'wHead',0,True)
B_=bmesh.new(); ell(B_,(0,-.312,1.295),(.074,.07,.066),None,12,6); part('Nose','Rosy',B_,'wHead')
B_=bmesh.new(); dome(B_,(.185,-.212,1.235),(.060,.03,.042),Matrix.Rotation(.7,4,'Z'),10,3); part('Cheeks','Rosy',B_,'wHead',0,True)
B_=bmesh.new(); dome(B_,(.103,-.248,1.40),(.077,.045,.098),Matrix.Rotation(.3,4,'Z'),16,4); part('Eyes','EyeWhite',B_,'wHead',0,True)
B_=bmesh.new(); dome(B_,(.09,-.286,1.392),(.041,.017,.058),Matrix.Rotation(.25,4,'Z'),12,3); part('Pupils','Pupil',B_,'wHead',0,True)
B_=bmesh.new(); dome(B_,(.076,-.302,1.418),(.013,.006,.017),None,8,2); dome(B_,(-.104,-.301,1.418),(.013,.006,.017),None,8,2); part('Glints','Glint',B_,'wHead')
def lid(bm):
    R=Matrix.Translation(Vector((.103,-.246,1.40)))@Matrix.Rotation(.3,4,'Z')@Matrix.Rotation(.16,4,'Y'); rings(bm,[[R@Vector((.085*math.sin(t)*math.cos(2*math.pi*k/16),.054*math.sin(t)*math.sin(2*math.pi*k/16),.106*math.cos(t))) for k in range(16)] for t in (.88,.84,.62,.36)],True,True)
B_=bmesh.new(); lid(B_); part('Eyelids','Skin',B_,'wLid',0,True)
B_=bmesh.new(); tube(B_,[(.045,-.292,1.502),(.105,-.285,1.518),(.178,-.235,1.478)],[.016,.025,.013],8,3); part('Brows','Hair',B_,'wBrow',0,True)
B_=bmesh.new(); tube(B_,[(.0,-.322,1.232),(.06,-.338,1.222),(.13,-.315,1.196),(.195,-.268,1.206),(.222,-.24,1.252),(.196,-.258,1.272)],[.034,.045,.036,.023,.014,.008],10,3); part('Moustache','Hair',B_,'wTache',0,True)
B_=bmesh.new(); dome(B_,(0,-.262,1.158),(.058,.03,.026),None,12,3); part('Mouth','Mouth',B_,'wMouth')
def hair(bm):
    nu,Z=24,(1.135,1.155,1.195,1.24,1.285,1.335,1.39,1.45,1.52); R=[]
    for i,z in enumerate(Z):
        row=[]
        for j in range(nu+1):
            u=2*j/nu-1; A=1.02+.62*ss(1.29,1.37,z); a=math.pi+u*A; low=1-ss(1.24,1.32,z); o=.022+.02*(1-abs(u))+low*(.026+.034*math.cos(u*math.pi*4)); e=j in (0,nu) or i==0; row.append(hp(max(z,1.13),a,-.015 if e else o))
        R.append(row)
    rings(bm,R,closed=False)
B_=bmesh.new(); hair(B_); part('Hair','Hair',B_,'wHead')
# --- clothes: only the faces you can see
def patch(bm,z0,z1,wf,off,th,nz,na,back=0):
    G=[]
    for i in range(nz+1):
        z=z0+(z1-z0)*i/nz; w=apw(z) if wf=='apron' else wf; G.append([surf(z,w*(2*j/na-1),off+th,1) for j in range(na+1)])
    lo=[[surf(z0+(z1-z0)*i/nz,(apw(z0+(z1-z0)*i/nz) if wf=='apron' else wf)*(2*j/na-1),off-.014,1) for j in range(na+1)] for i in range(nz+1)]
    V=[[bm.verts.new(p) for p in r] for r in G]; E=[(0,j) for j in range(na+1)]+[(i,na) for i in range(1,nz+1)]+[(nz,j) for j in range(na-1,-1,-1)]+[(i,0) for i in range(nz-1,0,-1)]; D=[bm.verts.new(lo[i][j]) for i,j in E]
    for i in range(nz):
        for j in range(na): bm.faces.new((V[i][j],V[i][j+1],V[i+1][j+1],V[i+1][j]))
    n=len(E)
    for k in range(n): a=E[k]; b=E[(k+1)%n]; bm.faces.new((V[b[0]][b[1]],V[a[0]][a[1]],D[k],D[(k+1)%n]))
    if back:   # the inside of the skirt shows when a leg lifts it
        W=[[bm.verts.new(p) for p in lo[i]] for i in range(back+1)]
        for i in range(back):
            for j in range(na): bm.faces.new((W[i+1][j],W[i+1][j+1],W[i][j+1],W[i][j]))
B_=bmesh.new(); patch(B_,.335,.865,'apron',.012,.012,9,14,2); part('Apron','Team',B_,'wApron')
B_=bmesh.new(); st=(.865-.335)/9; patch(B_,.335+3*st,.335+5*st,1.38*2/7,.030,.008,2,4); part('Pocket','Jacket',B_,'wApron')
def loop(bm,C,n,ra,rb):
    R=[]
    for c in C: o=Vector((c.x,c.y,0)).normalized(); R.append([c+o*(ra*math.cos(2*math.pi*q/n))+Vector((0,0,rb*math.sin(2*math.pi*q/n))) for q in range(n)])
    rings(bm,R+[R[0]]); bmesh.ops.remove_doubles(bm,verts=bm.verts[:],dist=.0001)
B_=bmesh.new(); loop(B_,[surf(.672,2*math.pi*k/20,.012) for k in range(20)],6,.014,.026)
for s in (-1,1): ell(B_,(s*.05,.285,.675),(.058,.022,.036),Matrix.Rotation(s*.35,4,'Y'),8,4); tube(B_,[(s*.012,.285,.665),(s*.035,.292,.60),(s*.045,.285,.54)],[.014,.018,.02],6,1,.5)
ell(B_,(0,.29,.674),(.022,.02,.024),None,6,3); part('Belt','Team',B_,'wMid')
B_=bmesh.new(); loop(B_,[Vector((.138*math.sin(a),-.13*math.cos(a)-.005,1.015-.022*math.cos(a))) for a in [2*math.pi*k/18 for k in range(18)]],8,.040,.044)
ell(B_,(0,-.184,.985),(.038,.03,.034),None,8,4)
for s in (-1,1): tube(B_,[(s*.01,-.187,.975),(s*.045,-.226,.93),(s*.068,-.242,.882)],[.02,.036,.012],8,2,.45)
part('Scarf','Team',B_,'wNeck')
B_=bmesh.new()
for z in (.80,.865):
    for s in (-1,1): dome(B_,surf(z,s*.80,.0),(.02,.017,.02),Matrix.Rotation(s*.80,4,'Z'),8,3)
part('Buttons','Button',B_,'wMid')
# --- one hat per team, so they differ from above too
T=Matrix.Translation(Vector((0,.02,1.50)))@Matrix.Rotation(.07,4,'X')@Matrix.Rotation(.05,4,'Y')
def hat(bm,prof,n,lobes=0,c0=False,c1=True,tilt=0,cx=0):
    Q=T@Matrix.Rotation(tilt,4,'Y'); R=[]
    for r,z,a in prof: R.append([Q@Vector((cx*min(1,z*9)+r*(1+a*math.cos(lobes*2*math.pi*k/n))*math.cos(2*math.pi*k/n),.95*r*(1+a*math.cos(lobes*2*math.pi*k/n))*math.sin(2*math.pi*k/n),z+a*.12*math.cos(lobes*2*math.pi*k/n))) for k in range(n)])
    rings(bm,R,c0,c1)
B_=bmesh.new(); hat(B_,[(.266,.088,0),(.260,.15,0),(.262,.172,.05),(.292,.205,.10),(.302,.26,.13),(.298,.32,.14),(.262,.38,.15),(.195,.425,.15),(.115,.45,.10),(.045,.455,0)],36,6); part('Hat_Toque','Hat',B_,'wHat')
B_=bmesh.new(); hat(B_,[(.25,-.004,0),(.274,.0,0),(.282,.022,0),(.282,.07,0),(.274,.092,0),(.255,.096,0)],24,c1=False); part('Hat_Toque_Band','Team',B_,'wHat')
B_=bmesh.new(); hat(B_,[(.262,.03,0),(.30,.05,0),(.365,.085,0),(.385,.12,0),(.36,.158,0),(.27,.19,0),(.14,.205,0),(.05,.207,0)],26,tilt=.10,cx=.02); tube(B_,[T@Vector((.04,.0,.20)),T@Vector((.035,.0,.24))],[.024,.019],6,1); part('Hat_Beret','Team',B_,'wHat')
B_=bmesh.new(); hat(B_,[(.25,-.012,0),(.274,-.008,0),(.281,.012,0),(.278,.036,0),(.255,.046,0)],24,c1=False); part('Hat_Beret_Band','Hat',B_,'wHat')
# --- skeleton with the names Unity knows
arm=bpy.data.armatures.new('Rig'); rig=bpy.data.objects.new('Rig',arm); bpy.context.collection.objects.link(rig); bpy.context.view_layer.objects.active=rig; bpy.ops.object.mode_set(mode='EDIT')
def bone(n,h,t,p=None):
    b=arm.edit_bones.new(n); b.head=h; b.tail=t; b.roll=0
    if p: b.parent=arm.edit_bones[p]
bone('Root',(0,0,0),(0,.25,0)); bone('Hips',(0,0,.50),(0,0,.61),'Root'); bone('Spine',(0,0,.61),(0,0,.76),'Hips'); bone('Chest',(0,0,.76),(0,0,1.0),'Spine'); bone('Neck',(0,0,1.0),(0,0,1.09),'Chest'); bone('Head',(0,0,1.09),(0,0,1.6),'Neck')
bone('Hat',(0,.02,1.51),(0,.02,1.9),'Head'); bone('Moustache',(0,-.30,1.24),(0,-.40,1.24),'Head'); bone('Mouth',(0,-.262,1.158),(0,-.34,1.158),'Head'); bone('Prop',(0,-.47,.86),(0,-.47,.96),'Chest')
for s,n in ((1,'Left'),(-1,'Right')):
    bone(n+'Shoulder',(s*.04,.01,.93),(s*.17,.01,.93),'Chest'); bone(n+'UpperArm',(s*.17,.01,.93),(s*.42,.022,.93),n+'Shoulder'); bone(n+'LowerArm',(s*.42,.022,.93),(s*.62,.01,.93),n+'UpperArm'); bone(n+'Hand',(s*.62,.01,.93),(s*.80,.01,.93),n+'LowerArm')
    bone(n+'UpperLeg',(s*.115,0,.48),(s*.12,-.014,.28),'Hips'); bone(n+'LowerLeg',(s*.12,-.014,.28),(s*.125,.01,.09),n+'UpperLeg'); bone(n+'Foot',(s*.125,.01,.09),(s*.13,-.115,.03),n+'LowerLeg'); bone(n+'Toes',(s*.13,-.115,.03),(s*.13,-.20,.03),n+'Foot')
    bone(n+'Eyelid',(s*.103,-.246,1.506),(s*.103,-.246,1.60),'Head'); bone(n+'Brow',(s*.105,-.285,1.51),(s*.105,-.285,1.60),'Head')
    for f,y,e,yo in FING: j=.57; bone(n+f+'1',(s*.75,y,.928),(s*(.75+e*1.25*j),y+yo*j,.926),n+'Hand'); bone(n+f+'2',(s*(.75+e*1.25*j),y+yo*j,.926),(s*(.75+e*1.6),y+yo*1.25,.920),n+f+'1')
    a=TB.copy(); b=TB+TD*.060; c=TB+TD*.118
    for v in (a,b,c): v.x*=s
    bone(n+'Thumb1',a,b,n+'Hand'); bone(n+'Thumb2',b,c,n+'Thumb1'); bone(n+'Grip',(s*.730,.01,.890),(s*.730,-.07,.890),n+'Hand')
    # controls: these are what you move, the limbs follow
    bone('CTRL_'+n+'Foot',(s*.125,.01,.09),(s*.125,.21,.09),'Root'); bone('CTRL_'+n+'Knee',(s*.14,-.70,.32),(s*.14,-.80,.32),'Root'); bone('CTRL_'+n+'Hand',(s*.62,.01,.93),(s*.62,.21,.93),'Chest'); bone('CTRL_'+n+'Elbow',(s*.75,.55,.55),(s*.75,.65,.55),'Chest')
for b in arm.edit_bones:
    if b.name.startswith('CTRL_'): b.use_deform=False
bpy.ops.object.mode_set(mode='OBJECT')
def weigh(k,c):
    if k=='wHat': return wHat(c)
    if k=='wLid': return wLid(c)
    if k=='wBrow': return wBrow(c)
    if k=='wMouth': return wMouth(c)
    if k=='wTache': return wTache(c)
    if k=='wTorso': return wTorso(c)
    if k=='wApron': return wApron(c)
    if k=='wLeg': return wLeg(c)
    if k=='wShoe': return wShoe(c)
    if k=='wHead': return wHead(c)
    if k=='wNeck': return wNeck(c)
    if k=='wHand': return wHand(c)
    if k=='wFore': return wFore(c)
    if k=='wMid': return wMid(c)
    if k=='wHeadSkin': return wHeadSkin(c)

bad=0
for o,w in parts:
    g={}
    for v in o.data.vertices:
        d=sorted(((x,k) for k,x in weigh(w,v.co).items() if x>.004),reverse=True)[:4]; t=sum(x for x,k in d)
        for x,k in d:
            if k not in g: g[k]=o.vertex_groups.new(name=k)
            g[k].add([v.index],x/t,'REPLACE')
    bad+=sum(len(p.vertices)!=4 for p in o.data.polygons)
# one mesh for the body, one for each hat
def join(name,objs):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active=objs[0]; bpy.ops.object.join(); o=bpy.context.object; o.name=name; o.data.name=name; o.parent=rig; m=o.modifiers.new('Armature','ARMATURE'); m.object=rig; return o
P=[o for o,w in parts]
body=[o for o in P if not o.name.startswith('Hat_')]; hatA=[o for o in P if o.name.startswith('Hat_Toque')]; hatB=[o for o in P if o.name.startswith('Hat_Beret')]
final=[join('Chef_Body',body),join('Hat_Toque',hatA),join('Hat_Beret',hatB)]
print('NOT QUAD',bad,[(o.name,'verts',len(o.data.vertices),'quads',len(o.data.polygons),'tris',sum(len(p.vertices)-2 for p in o.data.polygons),'uv',len(o.data.uv_layers)) for o in final])

# --- kinematics
def signed(a,b,n):
    x=a.angle(b); return -x if a.cross(b).angle(n)<1 else x
def pole(base,end,p):
    ab,ae=arm.bones[base],arm.bones[end]; pn=(ae.tail_local-ab.head_local).cross(p-ab.head_local); pr=pn.cross(ab.tail_local-ab.head_local); a=ab.x_axis if False else ab.matrix_local.to_3x3().col[0]; x=a.angle(pr)
    return -x if a.cross(pr).dot(ab.tail_local-ab.head_local)<0 else x
PB=rig.pose.bones
for n in ('Left','Right'):
    for up,lo,end,c,k in (('UpperLeg','LowerLeg','Foot','Foot','Knee'),('UpperArm','LowerArm','Hand','Hand','Elbow')):
        i=PB[n+lo].constraints.new('IK'); i.target=rig; i.subtarget='CTRL_'+n+c; i.pole_target=rig; i.pole_subtarget='CTRL_'+n+k; i.chain_count=2; i.iterations=60; i.use_stretch=False; i.pole_angle=pole(n+up,n+lo,arm.bones['CTRL_'+n+k].head_local)
        # hand and foot keep the turn of their control
        r=PB[n+end].constraints.new('CHILD_OF') if False else PB[n+end].constraints.new('COPY_ROTATION'); r.target=rig; r.subtarget='CTRL_'+n+end; r.target_space='CUSTOM' if False else 'WORLD'; r.owner_space='WORLD'
# the control has the same rest turn as the bone it steers, so Copy Rotation is exact
bpy.context.view_layer.objects.active=rig; bpy.ops.object.mode_set(mode='EDIT')
for n in ('Left','Right'):
    for e in ('Foot','Hand'):
        a=arm.edit_bones['CTRL_'+n+e]; b=arm.edit_bones[n+e]; a.tail=a.head+(b.tail-b.head).normalized()*.2; a.roll=b.roll
bpy.ops.object.mode_set(mode='OBJECT')
for b in PB: b.rotation_mode='QUATERNION'
g1=arm.collections.new('Controls'); g2=arm.collections.new('Skeleton')
for b in arm.bones: (g1 if b.name.startswith('CTRL_') or b.name in ('Root','Hips','Spine','Chest','Neck','Head','Prop','Hat') else g2).assign(b)
g3=arm.collections.new('Fingers')
for b in arm.bones:
    if b.name[-1] in '12': g3.assign(b)


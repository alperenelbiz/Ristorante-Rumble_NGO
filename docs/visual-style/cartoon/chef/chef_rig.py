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

# ================= animation, 60 keys a second. The chef looks to -Y, his left is +X
sc=bpy.context.scene; sc.render.fps=60
D=math.pi/180
def rot(x,y,z): return (Matrix.Rotation(z*D,3,'Z')@Matrix.Rotation(y*D,3,'Y')@Matrix.Rotation(x*D,3,'X'))
def V(*a): return Vector(a)
def base():
    d={'hip':V(0,0,-.022),'hipR':V(0,0,0),'spine':V(0,0,0),'chest':V(0,0,0),'neck':V(0,0,0),'head':V(0,0,0),'hat':V(0,0,0),'prop':V(0,0,0),'propR':V(0,0,0),'lid':0.0,'brow':0.0,'browR':0.0,'mouth':0.0,'tache':0.0}
    for s in 'LR': d['f'+s]=V(.13,.01,.09); d['fr'+s]=V(0,0,8); d['toe'+s]=0.0; d['h'+s]=V(.385,-.05,.575); d['hf'+s]=V(.22,-.18,-1); d['hp'+s]=V(-1,-.12,-.1); d['sh'+s]=0.0; d['sp'+s]=0.0; d['el'+s]=V(0,0,0); d['ca'+s]=V(20,16,24); d['cb'+s]=V(26,22,30); d['th'+s]=V(12,14,0)
    return d
def mk(**k):
    d=base()
    for a,v in k.items():
        if a in d: d[a]=v
        else:
            for s in 'LR': d[a+s]=v    # one value for both sides, mirrored
    return d
def mix(a,b,t):
    d={}
    for k,v in a.items(): d[k]=v+(b[k]-v)*t
    return d
def handR(f,p):
    f=f.normalized(); z=-(p-f*p.dot(f)).normalized(); y=z.cross(f); return Matrix((f,y,z)).transposed()
MX=Matrix(((-1,0,0),(0,1,0),(0,0,1)))
def put(n,loc,R3,frame,scale=None):
    b=PB[n]; r=arm.bones[n].matrix_local.to_3x3(); q=(r.transposed()@R3@r).to_quaternion()
    if n in LAST and LAST[n].dot(q)<0: q.negate()
    LAST[n]=q; b.rotation_quaternion=q; b.keyframe_insert('rotation_quaternion',frame=frame)
    if loc is not None: b.location=r.transposed()@loc; b.keyframe_insert('location',frame=frame)
    if scale is not None: b.scale=scale; b.keyframe_insert('scale',frame=frame)
LAST={}
OPEN={'ca':V(-6,-8,-6),'cb':V(2,0,2),'th':V(-8,0,0)}; LOOSE={'ca':V(52,54,56),'cb':V(58,60,62),'th':V(38,34,0)}; PLATE={'ca':V(6,4,8),'cb':V(10,8,14),'th':V(34,-46,0)}; UNDER={'ca':V(4,4,4),'cb':V(4,4,6),'th':V(74,-6,0)}; CLAW={'ca':V(34,30,38),'cb':V(48,44,52),'th':V(22,24,0)}
I3=Matrix.Identity(3)
TAX=Vector((.76,.65,0)).normalized()
TAX2=Matrix.Rotation(-75*D,3,TAX)@Vector((0,-1,0))
# the tip of the thumb bends across to the fingers; below zero it bends over the palm, as on the rim of a plate
def tip(b): return Matrix.Rotation(b*D,3,TAX2) if b>=0 else Matrix.Rotation(-b*D,3,TAX)
def fingers(n,g,ca,cb,th,frame):
    for i in range(3): put(n+FING[i][0]+'1',None,rot(0,g*ca[i],0),frame); put(n+FING[i][0]+'2',None,rot(0,g*cb[i],0),frame)
    for i in (0,1):
        T3=tip(th[1]) if i else rot(0,0,-th[2])@Matrix.Rotation(th[0]*D,3,TAX)
        put(n+'Thumb'+str(i+1),None,T3 if g>0 else MX@T3@MX,frame)
# close the hand until every part of a finger just touches a round handle of this size
def fit(r):
    body=bpy.data.objects['Chef_Body']; gn={v.index:v.name for v in body.vertex_groups}; grp={}
    for v in body.data.vertices:
        if v.co.x>.66 and v.groups:
            w=max((x.weight,gn[x.group]) for x in v.groups)
            if w[0]>.75: grp.setdefault(w[1],[]).append(v.index)
    best={}; cx,cz=.730-r*.6,.890-r
    for a in range(10,106,8):
        for b in range(0,116,8):
            for f,_,_,_ in FING:
                PB['Left'+f+'1'].rotation_mode='QUATERNION'; q=arm.bones['Left'+f+'1'].matrix_local.to_3x3(); PB['Left'+f+'1'].rotation_quaternion=(q.transposed()@rot(0,a,0)@q).to_quaternion(); q=arm.bones['Left'+f+'2'].matrix_local.to_3x3(); PB['Left'+f+'2'].rotation_quaternion=(q.transposed()@rot(0,b,0)@q).to_quaternion()
            bpy.context.view_layer.update(); ev=body.evaluated_get(bpy.context.evaluated_depsgraph_get()); m=ev.to_mesh()
            for f in ('Index','Middle','Little'):
                e=[min(math.hypot(m.vertices[i].co.x-cx,m.vertices[i].co.z-cz) for i in grp['Left'+f+j])-r for j in '12']; sc_=sum(abs(x)+4*max(0,-x-.003) for x in e)+.00005*abs(b-(75 if r<.03 else 45))
                if f not in best or sc_<best[f][0]: best[f]=(sc_,a,b,e)
            ev.to_mesh_clear()
    for b in PB: b.rotation_quaternion=(1,0,0,0)
    q1=arm.bones['LeftThumb1'].matrix_local.to_3x3(); q2=arm.bones['LeftThumb2'].matrix_local.to_3x3()
    for sp in (-20,0,20,40):
        for a in range(4,101,12):
            for b in range(0,91 if r<.03 else 50,15):
                PB['LeftThumb1'].rotation_quaternion=(q1.transposed()@rot(0,0,-sp)@Matrix.Rotation(a*D,3,TAX)@q1).to_quaternion(); PB['LeftThumb2'].rotation_quaternion=(q2.transposed()@tip(b)@q2).to_quaternion()
                bpy.context.view_layer.update(); ev=body.evaluated_get(bpy.context.evaluated_depsgraph_get()); m=ev.to_mesh()
                e=[min(math.hypot(m.vertices[i].co.x-cx,m.vertices[i].co.z-cz) for i in grp['LeftThumb'+j])-r for j in '12']; sc_=sum(abs(x)+4*max(0,-x-.003) for x in e)-.00008*(a+b)
                if 'Thumb' not in best or sc_<best['Thumb'][0]: best['Thumb']=(sc_,a,b,e,sp)
                ev.to_mesh_clear()
    for b in PB: b.rotation_quaternion=(1,0,0,0)
    print('GRIP radius',r,{k:(v[1:3],v[4:],[round(x*1000,1) for x in v[3]]) for k,v in best.items()},'mm off the handle')
    return {'ca':V(*[best[f[0]][1] for f in FING]),'cb':V(*[best[f[0]][2] for f in FING]),'th':V(best['Thumb'][1],best['Thumb'][2],best['Thumb'][4])}
def hands(d,l=None,r=None):
    for s,g in (('L',l),('R',r)):
        if g:
            for k,v in g.items(): d[k+s]=v.copy()
    return d
def key(d,frame):
    put('Hips',d['hip'],rot(*d['hipR']),frame); put('Spine',None,rot(*d['spine']),frame); put('Chest',None,rot(*d['chest']),frame); put('Neck',None,rot(*d['neck']),frame); put('Head',None,rot(*d['head']),frame); put('Hat',None,rot(*d['hat']),frame); put('Prop',d['prop'],rot(*d['propR']),frame)
    put('Moustache',V(0,0,d['tache']),I3,frame); m=d['mouth']; put('Mouth',V(0,0,-.012*m),I3,frame,V(1+.15*m,1,1+1.3*m))
    l=d['lid']; e=V(1+.55*l,1+3.6*l,1+.6*l)
    for s,n in (('L','Left'),('R','Right')):
        g=1 if s=='L' else -1
        put(n+'Eyelid',V(0,0,0),I3,frame,e); put(n+'Brow',V(0,0,.03*d['brow']),rot(0,g*d['browR'],0),frame)
        A=rot(*d['fr'+s]); p=d['f'+s].copy(); H=handR(d['hf'+s],d['hp'+s]); h=d['h'+s].copy(); el=d['el'+s].copy()
        if g<0: A=MX@A@MX; H=MX@H@MX; p.x*=-1; h.x*=-1; el.x*=-1
        put('CTRL_'+n+'Foot',p-V(g*.125,.01,.09),A,frame); put('CTRL_'+n+'Hand',h-V(g*.62,.01,.93),H,frame); put('CTRL_'+n+'Elbow',el,I3,frame); put(n+'Toes',None,rot(-d['toe'+s],0,0),frame); put(n+'Shoulder',None,rot(0,-g*d['sh'+s],-g*d['sp'+s]),frame); fingers(n,g,d['ca'+s],d['cb'+s],d['th'+s],frame)
def wave(x): return math.sin(2*math.pi*x)
def bell(u,a,b): return math.sin(math.pi*max(0,min(1,(u-a)/(b-a))))
# one step cycle. The foot on the ground goes back exactly as fast as the body goes forward, so nothing slides
def gait(ph,T,v,stance,dx,dy,o):
    d=base(); half=v*stance*T/2; sw=1-stance; b=o['bounce']; low=wave(2*(ph-stance/2)+.25)   # 1 in the middle of a step, the body is lowest there
    d['hip']=V(0,o.get('hy',0),o['hz']-b*low)
    for s in 'LR':
        g=1 if s=='L' else -1; q=(ph+(0 if g>0 else o.get('off',.5)))%1; w=o.get('wide',.115); fx=dx*g
        if q<stance: c=half*(1-2*q/stance); z=0; pt=0; toe=0
        else:
            u=(q-stance)/sw; m=o.get('over',.45); h00=2*u**3-3*u*u+1; h10=u**3-2*u*u+u; h01=-2*u**3+3*u*u; h11=u**3-u*u; c=-half*h00+half*h01-m*h10-m*h11
            z=o['lift']*math.sin(math.pi*u**o.get('early',.8)); pt=o['kick']*bell(u,0,.62)-o.get('heel',14)*bell(u,.6,1); toe=.35*o['kick']*bell(u,0,.35); z+=.135*math.sin(max(pt,0)*D)+.10*math.sin(max(-pt,0)*D)
            if dy>0: pt=-pt*.3
        d['f'+s]=V(w+fx*c,.01+dy*c+o.get('hy',0)*.5,.09+z); d['fr'+s]=V(pt,0,o.get('out',6)); d['toe'+s]=toe
        a=wave(ph+(.5 if g>0 else 0)+.25-stance/2)*o['arm']   # the arm swings against its leg
        d['h'+s]=o['hand']+V(-.03*abs(a),-.19*a,.10*a); d['hf'+s]=V(-.12,-1,.25+.7*a); d['hp'+s]=V(-1,-.1,-.15)
    tw=wave(ph+.25-stance/2)*o['twist']; d['hipR']=V(o['lean']*.35*(-1 if dy>0 else 1),dx*o['lean']*.4+2.5*wave(ph-stance/2),-tw*.6); d['spine']=V(o['lean']*.35*(-1 if dy>0 else 1),dx*o['lean']*.4,tw*.6); d['chest']=V(o['lean']*.3*(-1 if dy>0 else 1),0,tw)
    d['neck']=V(-o['lean']*.4*(-1 if dy>0 else 1),0,-tw*.4); d['head']=V(-o['lean']*.4*(-1 if dy>0 else 1)+2.5*low,-dx*o['lean']*.5,-tw*.6); lag=wave(2*(ph-stance/2)+.25-.16)
    d['hat']=V(-3-o['hat']*lag,o['hat']*.6*wave(ph-.1),0); d['tache']=.008*lag; d['brow']=o.get('brow',0); d['browR']=o.get('browR',0); d['mouth']=o.get('mouth',0); return d
RUN={'hz':-.066,'bounce':.026,'lift':.17,'kick':62,'arm':1,'hand':V(.33,-.12,.72),'lean':17,'twist':11,'hat':5,'mouth':.35}
def cycle(name,ph):
    o=dict(RUN)
    if name=='Walk': o.update(hz=-.055,bounce=-.010,lift=.055,kick=26,arm=.55,hand=V(.375,-.06,.60),lean=5,twist=7,hat=3,mouth=0,over=.12); return gait(ph,.5,1.4,.5,0,-1,o)
    if name=='Sneak': o.update(hz=-.125,bounce=.006,lift=.10,kick=20,arm=.35,hand=V(.27,-.24,.80),lean=30,twist=6,hat=2,mouth=0,over=.08,browR=-9,wide=.14); return gait(ph,.8,.9,.5,0,-1,o)
    if name=='Run': return gait(ph,.4,5,1/6,0,-1,o)
    if name=='Sprint': o.update(hz=-.082,bounce=.030,lift=.20,kick=78,arm=1.25,lean=27,twist=15,hat=8,mouth=.8,brow=.5); return gait(ph,.3,8,1/6,0,-1,o)
    if name=='RunBack': o.update(lift=.10,kick=22,arm=.6,lean=9,twist=7); return gait(ph,.4,5,1/6,0,1,o)
    if name[:3]=='Run': k=.70710678; fw=-1 if 'Forward' in name else 1; o.update(lift=.13,kick=34 if fw<0 else 16,arm=.6,lean=12,twist=7,off=.40,wide=.135,over=.3); return gait(ph,.4,5,1/6,k if 'Left' in name else -k,fw*k,o)
    o.update(lift=.09,kick=14,heel=4,arm=.35,lean=9,twist=3,off=.24,wide=.155,over=.25,bounce=.022,out=3); return gait(ph,.4,5,1/6,1 if name=='StrafeLeft' else -1,0,o)
def loops(name,ph):
    w=wave(ph); c=wave(ph+.25)
    if name=='Idle':
        d=mk(chest=V(-1.2+1.3*w,0,0),spine=V(.8*w,1.2*c,0),head=V(1-.9*wave(ph-.08),-1.5*c,5*wave(ph-.12)),hat=V(-1.2*wave(ph-.2),.8*c,0),h=V(.39+.008*w,-.05,.578+.006*w),sh=1.8*w)
        d['hip']=V(.012*c,0,-.028-.005*w); d['hipR']=V(0,-1.2*c,0); d['tache']=.003*w; d['lid']=max(bell(ph,.38,.435),bell(ph,.80,.855)); return d
    if name=='InAir':
        d=mk(hip=V(0,0,.0),spine=V(4,0,0),head=V(-8,0,0),hat=V(-7+2*w,0,0),h=V(.50,-.10,1.05),hf=V(.8,-.25,.75),hp=V(0,-1,.2),sh=14,brow=1.0,mouth=1.0,fr=V(28,0,8)); d['fL']=V(.13,-.07,.215+.012*w); d['fR']=V(.13,.07,.235-.012*w); d['frL']=V(6,0,8); d['frR']=V(48,0,8)
        d['hL']+=V(.02*c,.03*w,.035*w); d['hR']+=V(.02*c,-.03*w,-.035*w); return d
    if name=='Carry': d=mk(**HOLD); d['prop']=V(0,0,.004*w); d['hL']=d['hL']+d['prop']; d['hR']=d['hR']+d['prop']; return d
    if name in ('CarryUnder','CarryHandles'):
        lift=V(0,0,.004*w)
        if name=='CarryUnder':   # made for a box 44 cm wide: the fingers go under it, the thumbs up its sides
            at=V(0,-.445,.745); f=V(-.55,-.80,0).normalized(); p=V(0,0,1); hand=V(.22+.015,at.y+.125,at.z-.042); e=V(.10,-.10,-.05); sp=8
        else:                    # made for handles 48 cm apart: the fists hook over them from above, where the arms reach furthest
            at=V(0,-.45,.80); f=V(-.20,-.20,-1).normalized(); p=(V(-1,0,0)-f*f.dot(V(-1,0,0))).normalized(); hand=V(.24,at.y,at.z)-f*.0992-p*.058; e=V(.15,-.10,.0); sp=30
        d=mk(h=hand+lift,hf=f,hp=p,el=e,sp=sp); d['prop']=at-V(0,-.47,.86)+lift; return d
    if name=='Stir': d=mk(spine=V(7,0,2*w),chest=V(5,0,3*w),head=V(12,3*w,0),hat=V(0,2*wave(ph-.12),0),h=V(.27,-.30,.80)); d['hR']=V(.13-.065*w,-.355-.05*c,.92); d['hfR']=V(-.45,-1,-.05); d['hpR']=V(-1,.45,0); d['hfL']=V(-.3,-1,0); d['hpL']=V(-.8,-.2,.4); return d
HOLD={'h':V(.225,-.325,.815),'hf':V(-.45,-1,.10),'hp':V(-.45,.0,1),'el':V(.1,-.15,-.1),'chest':V(-4,0,0),'head':V(3,0,0)}
def poses(name):
    st=base(); hold=mk(**HOLD)
    if name=='Jump': return [(0,mk(hip=V(0,.01,-.13),spine=V(14,0,0),chest=V(8,0,0),head=V(-12,0,0),h=V(.40,.12,.62),hf=V(.3,.4,-1),lid=.4)),(6,mk(hip=V(0,0,.0),spine=V(-5,0,0),head=V(-10,0,0),hat=V(8,0,0),h=V(.44,-.10,1.12),hf=V(.5,-.2,1),hp=V(0,-1,.2),f=V(.13,.03,.20),fr=V(44,0,8),sh=16,brow=.8,mouth=.6)),(18,loops('InAir',0))]
    if name=='Land': return [(0,loops('InAir',0)),(4,mk(hip=V(0,0,-.165),spine=V(16,0,0),chest=V(8,0,0),head=V(-10,0,0),hat=V(10,0,0),h=V(.46,-.12,.62),hf=V(.6,-.4,-.5),f=V(.165,.0,.09),fr=V(0,0,16),lid=1.0,sh=-6,tache=-.012)),(11,mk(hip=V(0,0,-.012),spine=V(-3,0,0),chest=V(-2,0,0),hat=V(-7,0,0),h=V(.40,-.05,.60),tache=.01,f=V(.145,.01,.09),fr=V(0,0,11))),(18,st)]
    if name=='Chop':
        a=mk(spine=V(8,0,-3),chest=V(6,0,-4),head=V(14,0,3),h=V(.22,-.35,.83)); a['hfL']=V(-.6,-.9,-.15); a['hpL']=V(-.2,0,-1); b=mix(a,a,0); a['hR']=V(.19,-.28,1.02); a['hfR']=V(-.12,-.85,-.35); a['hpR']=V(-1,.1,0); b['hR']=V(.18,-.31,.93); b['hfR']=V(-.12,-.85,-.72); b['hpR']=V(-1,.1,0); b['chest']=V(9,0,-1); b['hat']=V(4,0,0); b['tache']=-.006; return [(0,a),(8,b),(11,b),(24,a)]
    if name=='PickUp': return [(0,st),(12,mk(hip=V(0,.03,-.10),spine=V(20,0,0),chest=V(16,0,0),head=V(-6,0,0),h=V(.21,-.36,.76),hf=V(-.35,-1,-.1),hp=V(-.5,0,1),hat=V(3,0,0))),(16,mk(hip=V(0,.03,-.10),spine=V(20,0,0),chest=V(16,0,0),head=V(-6,0,0),h=V(.20,-.36,.77),hf=V(-.35,-1,-.1),hp=V(-.5,0,1))),(30,hold)]
    if name=='Swing':
        a=mk(hip=V(-.03,.02,-.05),hipR=V(0,0,-18),spine=V(-3,0,-16),chest=V(-4,0,-22),head=V(0,0,38),browR=-14,mouth=.5); a['hR']=V(.36,.02,1.17); a['hfR']=V(-.15,-.85,.5); a['hpR']=V(-1,.15,0); a['hL']=V(.30,-.26,.80); a['hfL']=V(-.4,-.8,.4); a['fL']=V(.14,-.09,.09); a['fR']=V(.14,.08,.09); a['frR']=V(0,0,25)
        b=mk(hip=V(.02,-.06,-.075),hipR=V(6,0,18),spine=V(10,0,16),chest=V(8,0,24),head=V(-8,0,-34),browR=-14,mouth=1.0,hat=V(0,-8,0)); b['hR']=V(.09,-.36,.84); b['hfR']=V(-.25,-.45,-1); b['hpR']=V(-1,.1,.1); b['hL']=V(.38,.08,.70); b['hfL']=V(.2,.3,-1); b['fL']=a['fL']; b['fR']=V(.14,.08,.145); b['frR']=V(20,0,10); return [(0,st),(9,a),(12,a),(17,b),(21,b),(33,st)]
    if name=='Hit': return [(0,st),(4,mk(hip=V(0,.05,-.06),hipR=V(-8,0,0),spine=V(-14,0,8),chest=V(-10,0,10),head=V(-14,0,-12),hat=V(16,0,0),h=V(.47,-.22,.80),hf=V(.5,-.8,.5),hp=V(0,-1,0),lid=1.0,mouth=1.0,brow=.6,browR=12)),(12,mk(hip=V(0,.02,-.05),spine=V(8,0,-3),chest=V(4,0,0),head=V(6,0,0),hat=V(-8,0,0),lid=.6,browR=8)),(22,st)]
    if name=='KnockedOut':
        dn=mk(hip=V(0,.17,-.18),hipR=V(-86,0,0),spine=V(2,0,0),chest=V(0,0,0),neck=V(4,0,0),head=V(3,0,7),h=V(.54,-.01,.80),hf=V(1,.1,-.25),hp=V(0,-1,0),lid=1.0,mouth=1.0,browR=12,f=V(.17,-.20,.175),fr=V(-58,0,28)); up=mix(dn,dn,0); up['hip']=V(0,.17,-.14); up['fL']=V(.17,-.20,.28); up['fR']=V(.17,-.20,.28)
        return [(0,st),(9,mk(hip=V(0,.05,-.10),hipR=V(-22,0,0),spine=V(-12,0,0),chest=V(-8,0,0),head=V(-10,0,0),hat=V(8,0,0),h=V(.50,-.25,.95),hf=V(.5,-.6,.8),hp=V(0,-1,0),mouth=1.0,brow=1.0)),(22,dn),(27,up),(34,dn),(48,dn)]
    if name=='Cheer':
        a=mk(hip=V(0,0,-.10),spine=V(8,0,0),chest=V(4,0,0),head=V(-4,0,0),h=V(.34,-.20,.80),hf=V(-.2,-.6,.8),mouth=.4); b=mk(hip=V(0,0,.13),spine=V(-6,0,0),chest=V(-5,0,0),head=V(-8,0,0),hat=V(6,0,0),h=V(.40,-.08,1.24),hf=V(.35,-.1,1),hp=V(0,-1,0),sh=18,f=V(.15,.02,.25),fr=V(35,0,12),mouth=1.0,brow=.9); return [(0,a),(12,b),(17,b),(27,a),(36,a)]
THIN=fit(.018); THICK=fit(.042)
CYC={'Walk':30,'Run':24,'Sprint':18,'RunBack':24,'StrafeLeft':24,'StrafeRight':24,'RunForwardLeft':24,'RunForwardRight':24,'RunBackLeft':24,'RunBackRight':24,'Sneak':48}; LOOP={'Idle':180,'InAir':36,'Carry':60,'CarryUnder':60,'CarryHandles':60,'Stir':48}; ONE=('Jump','Land','Chop','PickUp','Swing','Hit','KnockedOut','Cheer')
for a in list(bpy.data.actions): bpy.data.actions.remove(a)
N=(None,None); O=(OPEN,OPEN); HANDS={'InAir':O,'Carry':(PLATE,PLATE),'CarryUnder':(UNDER,UNDER),'CarryHandles':(THIN,THIN),'Stir':(CLAW,THIN)}
ONEH={'Jump':[(LOOSE,LOOSE),O,O],'Land':[O,O,N,N],'Chop':[(CLAW,THIN)],'PickUp':[N,O,O,(PLATE,PLATE)],'Swing':[(None,THIN),(LOOSE,THIN),(LOOSE,THIN),(LOOSE,THIN),(LOOSE,THIN),(None,THIN)],'Hit':[N,O,N,N],'KnockedOut':[N,O,N,N,N],'Cheer':[(LOOSE,LOOSE),O,O,(LOOSE,LOOSE),(LOOSE,LOOSE)]}
rig.animation_data_create(); ACT={}
def start(name):
    LAST.clear(); a=bpy.data.actions.new(name); a.use_fake_user=True; rig.animation_data.action=a; ACT[name]=a
for n,l in CYC.items():
    start(n)
    h=None if n=='Walk' else CLAW if n=='Sneak' else LOOSE
    for f in range(l+1): key(hands(cycle(n,(f/l)%1),h,h),f)
for n,l in LOOP.items():
    start(n); step=3 if n=='Idle' else 2
    for f in range(0,l+1,step): key(hands(loops(n,(f/l)%1),*HANDS.get(n,(None,None))),f)
for n in ONE:
    start(n)
    for i,(f,d) in enumerate(poses(n)): key(hands(d,*ONEH[n][min(i,len(ONEH[n])-1)]),f)
for n,h in (('HoldThin',THIN),('HoldThick',THICK)):
    start(n)
    for f in (0,6): key(hands(base(),h,h),f)
for n,a in ACT.items(): a.use_frame_range=True; a.frame_start=0; a.frame_end=a.curve_frame_range[1]; a.use_cyclic=n in CYC or n in LOOP or n in ('Chop','Cheer')
# --- checks: do the limbs reach their control, does a foot slide, does anything go under the floor
SPD={'Walk':(30,1.4,.5,0,-1),'Run':(24,5,1/6,0,-1),'Sprint':(18,8,1/6,0,-1),'RunBack':(24,5,1/6,0,1),'StrafeLeft':(24,5,1/6,1,0),'StrafeRight':(24,5,1/6,-1,0),'Sneak':(48,.9,.5,0,-1)}
body=bpy.data.objects['Chef_Body']
for n,a in ACT.items():
    rig.animation_data.action=a; foot=0;hand=0;slip=0;lowest=9;old={}; end=int(a.frame_end)
    for f in range(0,end+1):
        sc.frame_set(f)
        for s in ('Left','Right'):
            foot=max(foot,(PB[s+'Foot'].head-PB['CTRL_'+s+'Foot'].head).length); hand=max(hand,(PB[s+'Hand'].head-PB['CTRL_'+s+'Hand'].head).length)
            if n in SPD:
                l,v,st,dx,dy=SPD[n]; q=(f/l+(0 if s=='Left' else (.24 if 'Strafe' in n else .5)))%1; p=PB[s+'Foot'].head.copy()
                if s in old and q<=st+1e-6 and q>=1/l-1e-6: slip=max(slip,(p-old[s]+V(dx,dy,0)*v/60).length)
                old[s]=p
        if f%3==0:
            ev=body.evaluated_get(bpy.context.evaluated_depsgraph_get()); m=ev.to_mesh(); lowest=min(lowest,min(v.co.z for v in m.vertices)); ev.to_mesh_clear()
    print(f'{n:12s} {end/60:.2f}s  foot miss {foot*100:.1f}cm  hand miss {hand*100:.1f}cm  slide {slip*1000:.1f}mm/frame  lowest {lowest*100:.1f}cm')
rig.animation_data.action=ACT['Idle']; sc.frame_start=0; sc.frame_end=180; sc.frame_set(0)
bpy.ops.wm.save_as_mainfile(filepath=OUT+'/ChefRig.blend')
bpy.ops.object.select_all(action='DESELECT')
for o in final: o.select_set(True)
rig.select_set(True); rig.animation_data.action=ACT['Idle']; sc.frame_set(0)
rig.data.pose_position='POSE'
for o in final: o.data.materials.clear(); o.data.materials.append(M['Skin'])   # the game uses one material and a palette
bpy.ops.export_scene.fbx(filepath=OUT+'/ChefRig.fbx',use_selection=True,object_types={'ARMATURE','MESH'},add_leaf_bones=False,apply_scale_options='FBX_SCALE_ALL',mesh_smooth_type='OFF',use_armature_deform_only=True,bake_anim=True,bake_anim_use_all_bones=True,bake_anim_use_nla_strips=False,bake_anim_use_all_actions=True,bake_anim_force_startend_keying=True,bake_anim_step=1.0,bake_anim_simplify_factor=0.0)
bpy.ops.wm.open_mainfile(filepath=OUT+'/ChefRig.blend')

# Step 2 of 2: the clips, the checks and the export. Works on what chef_mesh.py made.
import bpy, math
from mathutils import Vector, Matrix
OUT="@OUT@"
rig=bpy.data.objects["Rig"]; arm=rig.data; PB=rig.pose.bones; M=bpy.data.materials
final=[bpy.data.objects[n] for n in ("Chef_Body","Hat_Toque","Hat_Beret")]
FING=(('Index',-.0365,.045,-.014),('Middle',.0111,.062,.0),('Little',.0582,.043,.014))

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
OPEN={'ca':V(-6,-8,-6),'cb':V(2,0,2),'th':V(-8,0,0)}; LOOSE={'ca':V(52,54,56),'cb':V(58,60,62),'th':V(38,34,0)}; PLATE={'ca':V(6,4,8),'cb':V(10,8,14),'th':V(34,-46,0)}; UNDER={'ca':V(4,4,4),'cb':V(4,4,6),'th':V(92,-4,0)}; CUP={'ca':V(44,46,48),'cb':V(40,42,44),'th':V(30,-10,0)}; FLAT={'ca':V(2,0,2),'cb':V(4,4,6),'th':V(6,0,0)}; SIDE={'ca':V(-3,-3,-2),'cb':V(2,2,4),'th':V(14,-6,0)}; CLAW={'ca':V(34,30,38),'cb':V(48,44,52),'th':V(22,24,0)}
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
    if 'world' in d:   # the hands and the item are where they are in the room, however the body bends
        bpy.context.scene.frame_set(frame)   # reads the keys just set; an update alone may still show another frame
        todo=[('Prop',d['world'],I3)]
        for s,n in (('L','Left'),('R','Right')):
            H=handR(d['hf'+s],d['hp'+s]); h=d['h'+s].copy()
            if s=='R': H=MX@H@MX; h.x*=-1
            todo.append(('CTRL_'+n+'Hand',h,H))
        for n,at,T3 in todo:
            b=PB[n]; b.matrix=Matrix.Translation(at)@(T3@arm.bones[n].matrix_local.to_3x3()).to_4x4(); q=b.rotation_quaternion.copy()
            if 'w'+n in LAST and LAST['w'+n].dot(q)<0: q.negate()
            LAST['w'+n]=q; b.rotation_quaternion=q; b.keyframe_insert('location',frame=frame); b.keyframe_insert('rotation_quaternion',frame=frame)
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
    if name[:5]=='Sneak':
        o.update(hz=-.125,bounce=.006,lift=.07,kick=10,heel=4,arm=.2,hand=V(.27,-.24,.80),lean=16,twist=3,hat=2,mouth=0,over=.08,browR=-9,wide=.16)
        if name=='SneakBack': return gait(ph,.8,.9,.5,0,1,o)
        o.update(off=.42,wide=.165,lift=.06); return gait(ph,44/60,.9,.5,1 if name=='SneakLeft' else -1,0,o)
    if name=='Stomp': o.update(hz=-.045,bounce=-.018,lift=.12,kick=20,arm=1.0,hand=V(.36,-.10,.66),lean=9,twist=10,hat=6,mouth=.15,browR=-19,over=.2); return gait(ph,32/60,1.4,.5,0,-1,o)
    if name=='Run': return gait(ph,.4,5,1/6,0,-1,o)
    if name=='Sprint': o.update(hz=-.082,bounce=.030,lift=.20,kick=78,arm=1.25,lean=27,twist=15,hat=8,mouth=.8,brow=.5); return gait(ph,.3,8,1/6,0,-1,o)
    if name=='RunBack': o.update(lift=.10,kick=22,arm=.6,lean=9,twist=7); return gait(ph,.4,5,1/6,0,1,o)
    if name[:3]=='Run': k=.70710678; fw=-1 if 'Forward' in name else 1; o.update(lift=.13,kick=34 if fw<0 else 16,arm=.6,lean=12,twist=7,off=.40,wide=.135,over=.3); return gait(ph,.4,5,1/6,k if 'Left' in name else -k,fw*k,o)
    o.update(lift=.09,kick=14,heel=4,arm=.35,lean=9,twist=3,off=.24,wide=.155,over=.25,bounce=.022,out=3); return gait(ph,.4,5,1/6,1 if name=='StrafeLeft' else -1,0,o)
LOOPS2={'CrouchIdle':120,'Aim':90,'AimUp':90,'AimDown':90,'CarryBag':60,'Steal':52,'Flip':48,'Knead':56,'SitIdle':180,'SitWait':96,'SitEat':78,'Dance':96,'Clap':28,'Sad':150}
def right(d,h,hf,hp): d['hR'],d['hfR'],d['hpR']=h,hf,hp; return d
def left(d,h,hf,hp): d['hL'],d['hfL'],d['hpL']=h,hf,hp; return d
def aim(p,w=0,kick=0):   # p: degrees up. The chest does a third, the arms do the rest around the shoulders
    c=V(0,-.02,.93); q=rot(-p*.68-kick,0,0); d=mk(hip=V(0,.01,-.035),spine=V(2-p*.16-kick*.1,0,0),chest=V(2-p*.16-kick*.12,0,0),head=V(-1-p*.35+kick*.1,0,4),neck=V(0,0,0),browR=-9,lid=.18,sp=26,f=V(.15,.01,.09),fr=V(0,0,14))
    right(d,c+q@(V(.055+.10*max(0,p)/50,-.395+kick*.0022,.015+.002*w)),q@V(.015,-1,.07),q@V(-1,-.015,.0)); left(d,c+q@(V(.075-.10*max(0,p)/50,-.335+kick*.0020,-.035+.002*w)),q@V(-.62,-.78,.12),q@V(-.78,.62,.25)); d['elL']=V(.05,-.2,-.25); d['elR']=V(.12,-.1,-.1); return d
SEAT=.150
def sit(**k):
    d=mk(hip=V(0,.03,SEAT),f=V(.135,-.235,.405),fr=V(-6,0,8),h=V(.235,-.235,.605),hf=V(-.25,-1,-.35),hp=V(-.1,-.3,-1),el=V(.10,0,0))
    for a,v in k.items():
        if a in d: d[a]=v
        else:
            for s in 'LR': d[a+s]=v
    return d
def loops2(name,ph):
    w=wave(ph); c=wave(ph+.25); w2=wave(2*ph); c2=wave(2*ph+.25)
    if name=='CrouchIdle': return mk(hip=V(.006*c,.02,-.135-.004*w),spine=V(14+w,0,0),chest=V(10+w,0,0),head=V(-14,0,9*wave(ph)),browR=-9,h=V(.29,-.22,.70+.004*w),hf=V(-.15,-1,-.35),hp=V(-1,-.1,-.2),f=V(.16,.01,.09),fr=V(0,0,16))
    if name[:3]=='Aim': return aim({'Aim':0,'AimUp':50,'AimDown':-45}[name],w)
    if name=='CarryBag':   # the sack hangs over the left shoulder, the right hand stays free
        d=mk(spine=V(6,-3,0),chest=V(4,-4,0),head=V(-6,4,0)); left(d,V(.185,-.215,1.005+.004*w),V(.25,.35,1),V(-.25,1,-.25)); d['elL']=V(.05,-.55,-.1); d['shL']=8; return d
    if name=='Steal':      # both hands dig in turn: grab from the safe, stuff it into the bag at the side
        a=max(0,w); b=max(0,-w); d=mk(hip=V(.02*c,.02,-.07),spine=V(13,0,7*w),chest=V(9,0,7*w),head=V(2,0,-6*c2),brow=.4*abs(w),mouth=.35+.25*w2,sp=18,browR=-6)
        for s,u in (('L',.5+.5*w),('R',.5-.5*w)): d['world']=V(0,-.47,.86); d['h'+s]=V(.15,-.44,.95)*(u)+V(.31,-.21,.69)*(1-u)+V(0,0,.09*math.sin(math.pi*u)); d['hf'+s]=V(-.2,-1,-.35*u-.7*(1-u)); d['hp'+s]=V(-.8,0,-.6)
        d['hat']=V(2*w2,0,0); return d
    if name=='Flip':       # push the pan forward, jerk it back and up, catch. The palm is up, the handle points away from the body
        k=max(0,wave(ph+.05)); j=bell(ph,.30,.62); q=rot(12*k-26*j,0,0); d=mk(spine=V(5-3*j,0,-4),chest=V(3-4*j,0,-5),head=V(4-10*j,0,4),brow=.7*j,mouth=.5*j,sp=10); right(d,V(.27,-.20-.06*k+.03*j,.90+.07*j),q@V(-.70,-.70,0),q@V(-.15,.15,1)); left(d,V(.27,-.01,.70),V(-.45,-.85,-.35),V(-1,.3,0)); d['elL']=V(.25,.1,.05); d['elR']=V(.25,-.05,-.1); d['hat']=V(-4*j,0,0); return d
    if name=='Knead':
        p=.5+.5*w; d=mk(hip=V(0,.01-.015*p,-.045-.012*p),spine=V(9+5*p,0,3*c),chest=V(7+4*p,0,3*c),head=V(0,0,-3*c),sp=20,lid=.2*p,browR=-5*p,tache=.004*w)
        for s,o in (('L',0),('R',.12)): q=.5+.5*wave(ph-o); d['world']=V(0,-.47,.86); d['h'+s]=V(.115,-.335-.085*q,.965-.035*math.sin(math.pi*q)+.02*(1-q)); d['hf'+s]=V(-.28,-1,-.05-.15*q); d['hp'+s]=V(0,-.35,-1)
        return d
    if name=='SitIdle':
        d=sit(chest=V(-2+1.3*w,0,0),spine=V(-1,0,1.5*c),head=V(2,0,10*wave(ph)+3*w2),hat=V(-w,0,0),lid=max(bell(ph,.30,.35),bell(ph,.72,.77)),tache=.003*w)
        for s,o in (('L',0),('R',.5)): q=wave(2*ph+o); d['f'+s]=V(.135,-.235-.035*q,.405+.010*q*q); d['fr'+s]=V(-6-12*q,0,8)
        return d
    if name=='SitWait':    # drums on the table and kicks the air
        d=sit(chest=V(3,0,-3),spine=V(4,0,-3),head=V(-3,6,-16+9*bell(ph,.45,.95)),browR=-15,lid=.32,mouth=0,hip=V(0,.03,SEAT+.002*wave(4*ph))); t=V(6,6,6); k=max(0,wave(4*ph)); left(d,V(.235,-.375,.815),V(-.45,-1,-.12),V(0,-.15,-1)); right(d,V(.13,-.27,1.035),V(-.42,-.25,.55),V(.0,1,.35)); d['elR']=V(.05,-.55,-.2); d['caL']=V(10+22*max(0,wave(4*ph)),10+22*max(0,wave(4*ph-.12)),10+22*max(0,wave(4*ph-.24))); d['spL']=22
        right(d,V(.20,-.335,.80),V(-.95,-.45,.0),V(0,-.1,-1)); d['fR']=V(.135,-.245-.03*k,.41+.028*k); d['frR']=V(-6-22*k,0,8); return d
    if name=='SitEat':     # fork from the plate to the mouth, then chews
        u=bell(ph,.05,.55); u=u*u*(3-2*u); ch=max(0,(ph-.36)/.64) if ph>.36 else 0; m=.9*bell(ph,.20,.40)+.35*abs(wave(4*ph))*(1 if ph>.40 else 0); d=sit(chest=V(5-3*u,0,0),spine=V(5-2*u,0,0),head=V(9-10*u,0,-2*u),mouth=m,lid=.55*bell(ph,.40,.95),brow=.35*u,tache=.006*wave(4*ph)*(1 if ph>.40 else 0))
        right(d,V(.165,-.375,.850)*(1-u)+V(.165,-.365,1.02)*u,V(-.55,-.85,-.12)*(1-u)+V(-.75,-.10,.62)*u,V(-.75,.55,-.3)*(1-u)+V(-.5,.85,-.45)*u); d['elR']=V(.12,-.15,-.05); left(d,V(.225,-.365,.815),V(-.5,-1,-.1),V(0,-.1,-1)); d['spL']=d['spR']=20; return d
    if name=='Dance':      # steps side to side, arms pump over the head in turn
        b=abs(wave(2*ph)); d=mk(hip=V(.045*w,0,-.075+.05*b),hipR=V(0,-7*w,10*w),spine=V(-2,5*w,-5*w),chest=V(-3,5*w,-8*w),head=V(-5,-8*w,-4*w),hat=V(-5*b+3,7*c,0),mouth=.75,brow=.6,tache=.008*w2)
        for s,g in (('L',1),('R',-1)): q=.5+.5*g*w; d['h'+s]=V(.33,-.16,.84)*(1-q)+V(.34,-.10,1.24)*q; d['hf'+s]=V(-.5,-.75,.4)*(1-q)+V(.15,-.15,1)*q; d['hp'+s]=V(-1,-.3,-.1)*(1-q)+V(-.9,-.6,0)*q; k=max(0,-g*w); d['f'+s]=V(.14,.01-.02*k,.09+.055*k); d['fr'+s]=V(16*k,0,14); d['toe'+s]=0.0
        return d
    if name=='Clap': k=.5+.5*wave(ph+.25); return mk(hip=V(0,0,-.03-.008*k),chest=V(2,0,0),head=V(-3,0,3*w),mouth=.6,brow=.4,h=V(.050+.125*k,-.30,.93),hf=V(-.08-.1*k,-.75,.72),hp=V(-1,-.05,0),sp=10,el=V(.15,0,0))
    if name=='Sad':        # hangs his head, two sobs, looks up once
        b=bell(ph,.10,.24)+bell(ph,.28,.42); up=bell(ph,.55,.92); d=mk(hip=V(0,.015,-.055-.008*w),spine=V(13-5*up-3*b,0,0),chest=V(13-5*up-4*b,0,0),neck=V(10-6*up,0,0),head=V(17-20*up-5*b,0,6*wave(2*ph)*up),lid=.55-.3*up+.4*b,browR=17,brow=.35,mouth=.25+.3*b,hat=V(7,0,0),tache=-.012,h=V(.315,-.13,.60+.012*b),hf=V(.05,-.25,-1),hp=V(-1,.1,-.1)); d['shL']=d['shR']=-7+9*b; return d
def loops(name,ph):
    w=wave(ph); c=wave(ph+.25)
    if name=='Idle':
        d=mk(chest=V(-1.2+1.3*w,0,0),spine=V(.8*w,1.2*c,0),head=V(1-.9*wave(ph-.08),-1.5*c,5*wave(ph-.12)),hat=V(-1.2*wave(ph-.2),.8*c,0),h=V(.39+.008*w,-.05,.578+.006*w),sh=1.8*w)
        d['hip']=V(.012*c,0,-.028-.005*w); d['hipR']=V(0,-1.2*c,0); d['tache']=.003*w; d['lid']=max(bell(ph,.38,.435),bell(ph,.80,.855)); return d
    if name=='InAir':
        d=mk(hip=V(0,0,.0),spine=V(4,0,0),head=V(-8,0,0),hat=V(-7+2*w,0,0),h=V(.50,-.10,1.05),hf=V(.8,-.25,.75),hp=V(0,-1,.2),sh=14,brow=1.0,mouth=1.0,fr=V(28,0,8)); d['fL']=V(.13,-.07,.215+.012*w); d['fR']=V(.13,.07,.235-.012*w); d['frL']=V(6,0,8); d['frR']=V(48,0,8)
        d['hL']+=V(.02*c,.03*w,.035*w); d['hR']+=V(.02*c,-.03*w,-.035*w); return d
    if name=='Carry': d=mk(**HOLD); u=V(0,0,.004*w); d['prop']=u+V(0,-.045,0); d['hL']=d['hL']+u; d['hR']=d['hR']+u; return d
    if name in ('CarryUnder','CarryHandles'):
        lift=V(0,0,.004*w)
        if name=='CarryUnder':   # made for a box 44 cm wide: the fingers go under it, the thumbs up its sides
            at=V(0,-.445,.745); f=V(-.55,-.80,0).normalized(); p=V(0,0,1); hand=V(.22+.015,at.y+.125,at.z-.042); e=V(.10,-.10,-.05); sp=8
        else:                    # made for handles 48 cm apart: the fists hook over them from above, where the arms reach furthest
            at=V(0,-.45,.80); f=V(-.20,-.20,-1).normalized(); p=(V(-1,0,0)-f*f.dot(V(-1,0,0))).normalized(); hand=V(.24,at.y,at.z)-f*.0992-p*.058; e=V(.15,-.10,.0); sp=30
        d=mk(h=hand+lift,hf=f,hp=p,el=e,sp=sp); d['prop']=at-V(0,-.47,.86)+lift; return d
    if name in LOOPS2: return loops2(name,ph)
    if name=='Stir': d=mk(spine=V(7,0,2*w),chest=V(5,0,3*w),head=V(12,3*w,0),hat=V(0,2*wave(ph-.12),0),h=V(.27,-.30,.80)); d['hR']=V(.13-.065*w,-.355-.05*c,.92); d['hfR']=V(-.45,-1,-.05); d['hpR']=V(-1,.45,0); d['hfL']=V(-.3,-1,0); d['hpL']=V(-.8,-.2,.4); return d
HOLD={'h':V(.225,-.370,.815),'hf':V(-.45,-1,.10),'hp':V(-.45,.0,1),'el':V(.1,-.15,-.1),'chest':V(-4,0,0),'head':V(3,0,0)}
def track(keys,f):
    for (a,x),(b,y) in zip(keys,keys[1:]):
        if f<=b: t=max(0,min(1,(f-a)/(b-a))); return x,y,t*t*(3-2*t)
    return keys[-1][1],keys[-1][1],1
# --- taking things and putting them back. Everything is where it is in the room, the item too
FLOOR,COUNTER=0.0,.87
def idlehand(): b=base(); return (b['hL']+V(0,0,-.022),b['hfL'],b['hpL'])
def grips(a,b,t): return {k:a[k]+(b[k]-a[k])*t for k in SIDE}
def take(kind,surface):
    under=kind=='Under'; lowdown=surface==FLOOR; end_,grab=(62,22) if lowdown else (44,16)
    def sq(hz,L,**k): return mk(hip=V(0,.02,hz),hipR=V(.35*L,0,0),spine=V(.35*L,0,0),chest=V(.30*L,0,0),neck=V(-.2*L,0,0),head=V(-.3*L,0,0),sp=20,**k)
    e=V(.10,-.10,-.05) if under else V(.15,-.10,0); sp=8 if under else 30
    end=mk(sp=sp,el=e); lean=-4 if under or lowdown else 2; over=mk(hip=V(0,.02 if lean<0 else 0,-.005),spine=V(lean,0,0),chest=V(lean,0,0),head=V(3,0,0),hat=V(6,0,0),sp=sp,el=e,brow=.5)
    if lowdown:
        low=sq(-.24,65,brow=.3,mouth=.2); hard=sq(-.245,60,browR=-12,lid=.5,tache=.006); mid=sq(-.115,33,browR=-12,mouth=.5); mid['hip'].y=.035
        body=[(0,base()),(18,low),(22,low),(28,hard),(41,mid),(54,over),(62,end)]; rise=[(0,0),(26,0),(54,1),(62,1)]
    else:
        L=4 if under else 8; low=sq(-.03,L,brow=.2); hard=sq(-.045,L,browR=-10,lid=.3); low['spL']=low['spR']=hard['spL']=hard['spR']=34; body=[(0,base()),(13,low),(16,low),(21 if under else 25,hard),(35 if under else 38,over),(44,end)]; rise=[(0,0),(19,0),(38,1),(44,1)] if kind=='Under' else [(0,0),(17,0),(31,1),(44,1)]
    if under: side=(V(.278,.085,.150),V(-.10,-.88,-.42),V(-1,0,0)); last=(V(.235,.125,-.042),V(-.55,-.80,0),V(0,0,1)); g0,g1=SIDE,UNDER; stand=0; top=V(0,-.445,.723 if lowdown else .885); wide=V(.085,.03,.03)
    else:
        f=V(-.20,-.20,-1).normalized(); p=(V(-1,0,0)-f*f.dot(V(-1,0,0))).normalized(); side=last=(V(.24,0,0)-f*.0992-p*.058,f,p); g0=g1=THIN; stand=.11; top=V(0,-.45,.778 if lowdown else .995); wide=V(.05,.02,.07)
    start_=V(0,-.50 if lowdown or not under else -.52,surface+stand); out=[]
    for f in range(0,end_+1,2):
        a,b,t=track(body,f); d=mix(a,b,t)
        if f<=grab:   # wide around the item, then onto it
            at=start_.copy(); a,b,t=track([(0,idlehand()),(grab-6,(start_+side[0]+wide,side[1],side[2])),(grab,(start_+side[0],side[1],side[2]))],f); h,hf,hp=[p+(q-p)*t for p,q in zip(a,b)]; a,b,t=track([(0,grip('L')),(grab-8,OPEN),(grab-2 if under else grab-4,OPEN if not under else g0),(grab,g0)],f)
        else:
            a,b,t=track(rise,f); u=a+(b-a)*t; at=start_.lerp(top,u)+V(0,0 if lowdown or under else (top.y-start_.y)*(min(1,u*2.5)-u),0)+V(0,-.042*math.sin(math.pi*u)**2,0 if lowdown or not under else .03*math.sin(math.pi*min(1,u*1.4))); w=max(0,min(1,(u-.25)/.45)) if lowdown else u; w=w*w*(3-2*w)
            h,hf,hp=[p+(q-p)*w for p,q in zip(side,last)]; h=at+h+(V(.045*math.sin(math.pi*w),0,-.038*math.sin(math.pi*w)) if under else V(0,0,0)); a,b,t=g0,g1,w
        d['world']=at; fg=grips(a,b,t)
        for s in 'LR': d['h'+s]=h.copy(); d['hf'+s]=hf.normalized(); d['hp'+s]=hp.normalized()
        out.append((f,hands(d,fg,fg)))
    return out
def grip(s): b=base(); return {k:b[k+s] for k in SIDE}
# a plate: quick, only the upper body, so it works while walking
def plate(oven):
    h=mk(**HOLD); h['prop']=V(0,-.045,0); P=(PLATE,PLATE); o=(OPEN,OPEN); at=V(0,-.64 if oven else -.56,COUNTER)
    if oven: r=mk(hip=V(0,.0,-.06),spine=V(14,0,0),chest=V(9,0,0),head=V(-8,0,0),lid=.25,sp=30)
    else: r=mk(hip=V(0,.03,-.07),spine=V(9,0,0),chest=V(7,0,0),head=V(2,0,0),hat=V(3,0,0),sp=16)
    # on the table the fingers lie flat under the rim and the wrists stay above the top
    r['world']=at
    for s in 'LR': r['h'+s]=at+V(.232,.145,.040); r['hf'+s]=V(-.42,-1,-.06).normalized(); r['hp'+s]=V(-.30,0,1).normalized()
    w=mix(r,r,0); w['world']=at
    for s in 'LR': w['h'+s]=r['h'+s]+V(.07,.03,.03)
    n,g=(38,18) if oven else (30,14)
    return [(0,hands(base(),grip('L'),grip('L'))),(g-5,hands(w,*o)),(g,hands(r,*P)),(g+3,hands(r,*P)),(n,hands(h,*P))]
TAKES={'TakePlateCounter':('P',0),'TakePlateOven':('P',1),'TakeUnderFloor':('Under',FLOOR),'TakeUnderCounter':('Under',COUNTER),'TakeHandlesFloor':('Handles',FLOOR),'TakeHandlesCounter':('Handles',COUNTER)}
def takes(name):
    k,w=TAKES['Take'+name[4:] if name[:3]!='Put' else 'Take'+name[3:]]; l=plate(w) if k=='P' else take(k,w)
    return l if name[:4]=='Take' else [(l[-1][0]-f,d) for f,d in reversed(l)]
def right_only(d,h,hf,hp): return right(d,h,hf,hp)
# --- the pistol: out of the holster on the right hip, back again, and a new magazine
def pistol(h,pitch):   # where the hand, the middle of its handle, its barrel and its up axis are, all as if it were in the left hand
    q=rot(-pitch,0,0); f=q@V(.015,-1,.07); f.normalize(); p=q@V(-1,-.015,0); p.normalize(); return f,p,h+f*.0992+p*.058,p.cross(f)
def magazine(d,G,b,up,down,back=0,x=0):   # the left fist, this far below the handle
    c=V(-G.x+x,G.y,G.z)-up*down-b*back; p=V(-1,0,0); return left(d,c-b*.0992-p*.058,b,p)
def draw():
    hip=(V(.392,.035,.715),V(-.06,-.10,-1).normalized(),V(-1,0,.06).normalized()); N=(None,OPEN); T=(None,THIN)
    a=mk(spine=V(2,-3,-6),chest=V(2,-3,-8),head=V(5,0,16),browR=-6,lid=.15,shR=3.0); a['shL']=0.0; b=mix(a,a,0); c=mix(a,a,0); e=aim(0)
    right(a,hip[0]+V(.04,0,.045),hip[1],hip[2]); right(b,*hip); right(c,hip[0]+V(.015,-.02,.17),V(-.05,-.55,-.85).normalized(),hip[2]); a['elR']=b['elR']=c['elR']=V(.10,.35,.05)
    m=mix(e,e,0); right(m,V(.17,-.33,.88),V(-.02,-1,-.12).normalized(),V(-1,0,0)); left(m,V(.15,-.27,.80),V(-.6,-.8,.1),V(-.8,.6,.2)); m['elR']=V(.12,.05,0)
    return [(0,base(),(None,None)),(7,a,N),(10,b,T),(12,b,T),(17,c,T),(23,m,(OPEN,THIN)),(30,e,(CUP,THIN))]
def reload():
    e=aim(0); T=THIN; h=V(.10,-.30,.865); f,p,G,up=pistol(h,32); W=(None,THIN)
    def gun(dz=0,**k): d=mk(spine=V(3,0,0),chest=V(4,0,0),head=V(11,0,3),sp=18,lid=.2,browR=-5,**k); right(d,h+V(0,0,dz),f,p); d['elR']=V(.14,-.05,-.1); return d
    out_=magazine(gun(),G,f,up,.10,0,.10); belt=gun(); left(belt,V(.36,-.12,.70),V(-.15,-.35,-1).normalized(),V(-1,0,.1).normalized()); belt['spine']=V(3,2,5); belt['head']=V(12,0,14); belt['elL']=V(.12,.25,0)
    under=magazine(gun(),G,f,up,.20); near=magazine(gun(),G,f,up,.135); push=magazine(gun(.022,mouth=.3),G+V(0,0,.022),f,up,.100); push['hat']=V(-3,0,0); fell=gun(-.012); fell=magazine(fell,G,f,up,.13,0,.05)
    def rack(back):
        d=gun(mouth=.35); c=V(-G.x,G.y,G.z)+up*.088+f*(.055-back); hf=V(-1,0,0); return left(d,c-hf*.085+up*.030,hf,-up)
    over=rack(0); over['hL']=over['hL']+up*.05+V(.05,0,0)
    return [(0,e,(CUP,T)),(9,out_,(OPEN,T)),(13,fell,(OPEN,T)),(25,belt,(T,T)),(28,belt,(T,T)),(39,under,(T,T)),(44,near,(T,T)),(48,push,(T,T)),(51,push,(OPEN,T)),(58,over,(OPEN,T)),(62,rack(0),(CUP,T)),(68,rack(.055),(CUP,T)),(72,over,(OPEN,T)),(84,e,(CUP,T))]
def ones(name):
    if name=='Draw': return [(f,hands(mix(d,d,0),*h)) for f,d,h in draw()]
    if name=='Holster': return [(30-f,hands(mix(d,d,0),*h)) for f,d,h in reversed(draw())]
    if name=='Reload': return [(f,hands(mix(d,d,0),*h)) for f,d,h in reload()]
    st=base(); L=(LOOSE,LOOSE); N_=(None,None); O=(OPEN,OPEN); T=(None,THIN); out=None
    if name=='Shoot': out=[(0,aim(0),T),(2,aim(0,0,11),T),(5,aim(0,0,4),T),(12,aim(0),T)]; out=[(f,d,(CUP,THIN)) for f,d,_ in out]
    if name=='Deposit':     # swings the sack from the shoulder and empties it in front
        bag=loops2('CarryBag',0); a=mk(hip=V(0,.03,-.06),spine=V(-4,-3,-14),chest=V(-4,-3,-16),head=V(0,0,20),browR=-8); left(a,V(.24,-.05,1.08),V(.3,.3,1),V(-.3,1,-.2)); right(a,V(.30,-.20,.80),V(-.5,-.8,.2),V(-.6,.2,-.6)); a['elL']=V(.1,-.4,.1)
        b=mk(hip=V(0,-.01,-.09),spine=V(16,0,8),chest=V(12,0,9),head=V(-2,0,-8),mouth=.4); left(b,V(.10,-.40,.90),V(-.25,-1,-.35),V(-.9,.2,.3)); right(b,V(.17,-.38,.80),V(-.6,-1,.1),V(-.5,-.1,1)); e=mix(b,b,0); e['hL']=b['hL']+V(0,.015,.06); e['hat']=V(4,0,0); out=[(0,bag,(THIN,None)),(9,a,(THIN,OPEN)),(17,b,(THIN,CUP)),(21,e,(THIN,CUP)),(25,b,(THIN,CUP)),(29,e,(THIN,CUP)),(33,b,(THIN,CUP)),(46,st,N_)]
    if name=='GetUp':
        dn=[d for f,d in poses('KnockedOut')][-1]; a=mk(hip=V(0,.13,-.30),hipR=V(-34,0,0),spine=V(16,0,0),chest=V(14,0,0),head=V(6,0,-9),f=V(.17,-.26,.09),fr=V(-4,0,16),h=V(.36,.14,.70),hf=V(.4,.35,-1),hp=V(-.3,.9,-.2),lid=.8,mouth=.3,hat=V(-6,0,0)); m=mk(hip=V(0,.10,-.175),hipR=V(-24,0,0),spine=V(26,0,0),chest=V(20,0,0),head=V(-6,0,2),f=V(.165,-.17,.09),fr=V(0,0,16),h=V(.34,-.02,.62),hf=V(0,-.4,-1),hp=V(-.8,0,-.6),lid=.6,mouth=.3); b=mk(hip=V(0,.045,-.15),hipR=V(-4,0,0),spine=V(24,0,0),chest=V(12,0,0),head=V(-10,0,8),f=V(.15,-.06,.09),fr=V(0,0,16),h=V(.30,-.24,.64),hf=V(-.2,-1,-.4),hp=V(-.8,0,-.6),lid=.5,browR=6); s1=mk(hip=V(0,0,-.005),spine=V(-5,0,0),chest=V(-3,0,0),head=V(-3,0,-14),hat=V(8,0,0),lid=.9,f=V(.14,0,.09),h=V(.41,-.09,.62)); s2=mix(s1,s1,0); s2['head']=V(0,0,14); s2['lid']=.2
        a['fL']=V(.17,-.24,.10); out=[(0,dn,O),(16,a,O),(20,a,O),(28,m,L),(35,b,L),(44,s1,N_),(53,s2,N_),(62,st,N_)]
    if name=='Throw':       # over the shoulder, for burnt food and the bin
        a=mk(hip=V(0,.03,-.05),hipR=V(0,0,-12),spine=V(-5,0,-12),chest=V(-5,0,-14),head=V(2,0,26),lid=.2); right(a,V(.27,.02,1.13),V(.05,.35,1),V(-.3,-1,.2)); left(a,V(.24,-.30,.88),V(-.2,-1,.3),V(-1,.1,-.2)); b=mk(hip=V(0,-.03,-.06),hipR=V(0,0,12),spine=V(12,0,13),chest=V(9,0,16),head=V(-6,0,-22),mouth=.5); right(b,V(.13,-.38,1.02),V(-.1,-1,-.1),V(-.1,-.2,-1)); left(b,V(.36,.02,.68),V(.2,.1,-1),V(-1,0,0)); c=mix(b,b,0); c['hR']=V(.12,-.30,.76); c['hfR']=V(-.2,-.7,-.8); out=[(0,st,N_),(11,a,(None,CUP)),(14,a,(None,CUP)),(19,b,O),(24,c,O),(38,st,N_)]
    if name=='Deny':        # wrong dish: shakes the head, wags both hands
        q=mk(hip=V(0,.01,-.03),chest=V(-3,0,0),h=V(.23,-.31,.93),hf=V(.1,-.25,1),hp=V(0,-1,-.1),lid=.55,browR=-6,head=V(2,0,0)); a=mix(q,q,0); b=mix(q,q,0); a['head']=V(3,0,24); b['head']=V(3,0,-24)
        for s,g in (('L',1),('R',-1)): a['h'+s]=V(.23-.07*g,-.31,.93); b['h'+s]=V(.23+.07*g,-.31,.93); a['hf'+s]=V(-.3*g,-.25,1); b['hf'+s]=V(.3*g,-.25,1)
        out=[(0,st,N_),(8,a,(FLAT,FLAT)),(15,b,(FLAT,FLAT)),(22,a,(FLAT,FLAT)),(29,b,(FLAT,FLAT)),(40,st,N_)]
    if name=='Wave':
        q=mk(head=V(-3,5,0),mouth=.7,brow=.5,chest=V(-2,3,0),shR=12.0); q['shL']=0.0; a=mix(q,q,0); b=mix(q,q,0); right(a,V(.40,-.12,1.20),V(-.45,-.1,1),V(0,-1,-.1)); right(b,V(.44,-.12,1.17),V(.55,-.1,1),V(0,-1,-.1)); f=(None,OPEN); out=[(0,st,N_),(10,a,f),(17,b,f),(24,a,f),(31,b,f),(38,a,f),(52,st,N_)]
    if name=='Fidget':      # looks around, then twirls the moustache
        a=mk(head=V(0,0,28),chest=V(0,0,6),hat=V(0,-3,0)); b=mk(head=V(0,0,-26),chest=V(0,0,-6),hat=V(0,3,0)); c=mk(head=V(-3,-5,-6),brow=.7,lid=.35,tache=.004); right(c,V(.235,-.335,1.055),V(-.45,-.15,1),V(-.7,.6,.2)); d=mix(c,c,0); d['hR']=V(.255,-.325,1.075); d['hfR']=V(-.25,-.05,1); d['tache']=.014; g=(None,CUP); out=[(0,st,N_),(20,a,N_),(38,a,N_),(58,b,N_),(74,b,N_),(94,c,g),(103,d,g),(112,c,g),(121,d,g),(130,c,g),(152,st,N_)]
    if name in ('SitDown','StandUp'):   # starts in front of the chair, hops up and back onto it
        s0=mix(st,st,0); F=V(0,-.40,0)
        for d in (s0,): d['hip']=d['hip']+F; d['fL']=d['fL']+F; d['fR']=d['fR']+F
        c=mix(s0,s0,0); c['hip']=V(0,-.37,-.12); c['spine']=V(15,0,0); c['chest']=V(8,0,0); c['head']=V(-10,0,0); c['hL']=c['hR']=V(.40,.12,.62); j=sit(hip=V(0,-.14,.225),spine=V(10,0,0),chest=V(4,0,0),head=V(-6,0,0),f=V(.14,-.33,.30),fr=V(16,0,10),h=V(.43,.02,.80),hf=V(.5,-.1,-.6),mouth=.5,brow=.6,hat=V(-8,0,0)); l=sit(hip=V(0,.03,SEAT-.022),spine=V(3,0,0),chest=V(3,0,0),hat=V(8,0,0),lid=.8,tache=-.01); out=[(0,s0,N_),(9,c,O),(19,j,O),(26,l,N_),(40,loops2('SitIdle',0),N_)]
        if name=='StandUp': out=[(40-f,d,h) for f,d,h in reversed(out)]
    if name=='SitOrder':
        s0=loops2('SitIdle',0); a=sit(chest=V(-4,3,0),head=V(-4,4,6),mouth=.8,brow=.7,sp=6); right(a,V(.30,-.13,1.23),V(.0,-.1,1),V(0,-1,-.1)); a['shR']=14; b=mix(a,a,0); b['hR']=V(.28,-.17,1.21); b['mouth']=.2; b['head']=V(-1,2,-6); POINT={'ca':V(-4,84,84),'cb':V(0,80,80),'th':V(52,30,0)}; g=(None,POINT); out=[(0,s0,N_),(12,a,g),(20,b,g),(27,a,g),(34,b,g),(41,a,g),(58,s0,N_)]
    if name=='SitHappy':    # rubs his belly
        s0=loops2('SitIdle',0); a=sit(spine=V(-7,0,0),chest=V(-7,0,0),head=V(-9,0,6),lid=.75,mouth=.55,brow=.6,tache=.010,h=V(.235,-.300,.665),hf=V(-1,-.35,.0),hp=V(-.35,1,0)); b=mix(a,a,0); b['hR']=V(.225,-.300,.745); b['hL']=V(.24,-.295,.62); b['head']=V(-9,0,-6); g=(FLAT,FLAT); out=[(0,s0,N_),(13,a,g),(23,b,g),(33,a,g),(43,b,g),(53,a,g),(70,s0,N_)]
    if name=='SitAngry':    # both fists on the table
        s0=loops2('SitIdle',0); a=sit(spine=V(-3,0,0),chest=V(-4,0,0),head=V(-7,0,0),browR=-20,mouth=.9,h=V(.24,-.27,.985),hf=V(-.25,-.8,.55),hp=V(-1,0,.1)); b=sit(spine=V(9,0,0),chest=V(7,0,0),head=V(-9,0,0),browR=-20,mouth=.5,h=V(.205,-.385,.875),hf=V(-.25,-1,.0),hp=V(-1,.2,0),hat=V(9,0,0),hip=V(0,.03,SEAT+.012)); out=[(0,s0,N_),(9,a,L),(14,b,L),(17,b,L),(26,a,L),(31,b,L),(34,b,L),(56,s0,N_)]
    return [(f,hands(mix(d,d,0),*h)) for f,d,h in out]
ONES=('Draw','Holster','Reload','Shoot','Deposit','GetUp','Throw','Deny','Wave','Fidget','SitDown','StandUp','SitOrder','SitHappy','SitAngry')
UPPER=('Draw','Holster','Reload','TakePlateCounter','PutPlateCounter','TakePlateOven','PutPlateOven','Flip','Knead','Throw','Deposit','Deny','Wave','Fidget')
def poses(name):
    l=poses_(name)
    if name in UPPER:
        for f,d in l: d['hip']=V(0,0,-.022); d['hipR']=V(0,0,0)
    return l
def poses_(name):
    if name in ONES: return ones(name)
    if name[:4]=='Take' or name[:3]=='Put': return takes(name)
    st=base(); hold=mk(**HOLD)
    if name=='Jump': return [(0,mk(hip=V(0,.01,-.13),spine=V(14,0,0),chest=V(8,0,0),head=V(-12,0,0),h=V(.40,.12,.62),hf=V(.3,.4,-1),lid=.4)),(6,mk(hip=V(0,0,.0),spine=V(-5,0,0),head=V(-10,0,0),hat=V(8,0,0),h=V(.44,-.10,1.12),hf=V(.5,-.2,1),hp=V(0,-1,.2),f=V(.13,.03,.20),fr=V(44,0,8),sh=16,brow=.8,mouth=.6)),(18,loops('InAir',0))]
    if name=='Land': return [(0,loops('InAir',0)),(4,mk(hip=V(0,0,-.165),spine=V(16,0,0),chest=V(8,0,0),head=V(-10,0,0),hat=V(10,0,0),h=V(.46,-.12,.62),hf=V(.6,-.4,-.5),f=V(.165,.0,.09),fr=V(0,0,16),lid=1.0,sh=-6,tache=-.012)),(11,mk(hip=V(0,0,-.012),spine=V(-3,0,0),chest=V(-2,0,0),hat=V(-7,0,0),h=V(.40,-.05,.60),tache=.01,f=V(.145,.01,.09),fr=V(0,0,11))),(18,st)]
    if name=='Chop':
        a=mk(spine=V(8,0,-3),chest=V(6,0,-4),head=V(14,0,3),h=V(.22,-.35,.83)); a['hfL']=V(-.6,-.9,-.15); a['hpL']=V(-.2,0,-1); b=mix(a,a,0); a['hR']=V(.19,-.28,1.02); a['hfR']=V(-.12,-.85,-.35); a['hpR']=V(-1,.1,0); b['hR']=V(.18,-.31,.93); b['hfR']=V(-.12,-.85,-.72); b['hpR']=V(-1,.1,0); b['chest']=V(9,0,-1); b['hat']=V(4,0,0); b['tache']=-.006; return [(0,a),(8,b),(11,b),(24,a)]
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
CYC={'Walk':30,'Run':24,'Sprint':18,'RunBack':24,'StrafeLeft':24,'StrafeRight':24,'RunForwardLeft':24,'RunForwardRight':24,'RunBackLeft':24,'RunBackRight':24,'Sneak':48,'SneakBack':48,'SneakLeft':44,'SneakRight':44,'Stomp':32}; LOOP={**LOOPS2,'Idle':180,'InAir':36,'Carry':60,'CarryUnder':60,'CarryHandles':60,'Stir':48}; ONE=('Jump','Land','Chop','Swing','Hit','KnockedOut','Cheer')+tuple(TAKES)+tuple('Put'+k[4:] for k in TAKES)+ONES
for a in list(bpy.data.actions): bpy.data.actions.remove(a)
N=(None,None); O=(OPEN,OPEN); HANDS={'Aim':(CUP,THIN),'AimUp':(CUP,THIN),'AimDown':(CUP,THIN),'CarryBag':(THIN,None),'Steal':(CUP,CUP),'Flip':(LOOSE,THIN),'Knead':(CUP,CUP),'SitEat':(FLAT,THIN),'SitWait':(None,FLAT),'Dance':(LOOSE,LOOSE),'Clap':(FLAT,FLAT),'CrouchIdle':(CLAW,CLAW),'InAir':O,'Carry':(PLATE,PLATE),'CarryUnder':(UNDER,UNDER),'CarryHandles':(THIN,THIN),'Stir':(CLAW,THIN)}
ONEH={'Jump':[(LOOSE,LOOSE),O,O],'Land':[O,O,N,N],'Chop':[(CLAW,THIN)],'Swing':[(None,THIN),(LOOSE,THIN),(LOOSE,THIN),(LOOSE,THIN),(LOOSE,THIN),(None,THIN)],'Hit':[N,O,N,N],'KnockedOut':[N,O,N,N,N],'Cheer':[(LOOSE,LOOSE),O,O,(LOOSE,LOOSE),(LOOSE,LOOSE)]}
rig.animation_data_create(); ACT={}
def start(name):
    LAST.clear(); a=bpy.data.actions.new(name); a.use_fake_user=True; rig.animation_data.action=a; ACT[name]=a
for n,l in CYC.items():
    start(n)
    h=None if n=='Walk' else CLAW if n[:5]=='Sneak' else LOOSE
    for f in range(l+1): key(hands(cycle(n,(f/l)%1),h,h),f)
for n,l in LOOP.items():
    start(n); step=3 if n=='Idle' else 2
    for f in range(0,l+1,step): key(hands(loops(n,(f/l)%1),*HANDS.get(n,(None,None))),f)
for n in ONE:
    start(n)
    for i,(f,d) in enumerate(poses(n)): key(hands(d,*(ONEH[n][min(i,len(ONEH[n])-1)] if n in ONEH else (None,None))),f)
for n,h in (('HoldThin',THIN),('HoldThick',THICK)):
    start(n)
    for f in (0,6): key(hands(base(),h,h),f)
for n,a in ACT.items(): a.use_frame_range=True; a.frame_start=0; a.frame_end=a.curve_frame_range[1]; a.use_cyclic=n in CYC or n in LOOP or n in ('Chop','Cheer')
# --- checks: do the limbs reach their control, does a foot slide, does anything go under the floor
SPD={'Walk':(30,1.4,.5,0,-1),'Run':(24,5,1/6,0,-1),'Sprint':(18,8,1/6,0,-1),'RunBack':(24,5,1/6,0,1),'StrafeLeft':(24,5,1/6,1,0),'StrafeRight':(24,5,1/6,-1,0),'Sneak':(48,.9,.5,0,-1),'SneakBack':(48,.9,.5,0,1),'SneakLeft':(44,.9,.5,1,0),'SneakRight':(44,.9,.5,-1,0),'Stomp':(32,1.4,.5,0,-1)}
body=bpy.data.objects['Chef_Body']
for n,a in ACT.items():
    rig.animation_data.action=a; foot=0;hand=0;slip=0;lowest=9;old={}; end=int(a.frame_end)
    for f in range(0,end+1):
        sc.frame_set(f)
        for s in ('Left','Right'):
            foot=max(foot,(PB[s+'Foot'].head-PB['CTRL_'+s+'Foot'].head).length); hand=max(hand,(PB[s+'Hand'].head-PB['CTRL_'+s+'Hand'].head).length)
            if n in SPD:
                l,v,st,dx,dy=SPD[n]; q=(f/l+(0 if s=='Left' else (.24 if 'Strafe' in n else .42 if n in ('SneakLeft','SneakRight') else .5)))%1; p=PB[s+'Foot'].head.copy()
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

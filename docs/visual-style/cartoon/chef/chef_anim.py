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
OPEN={'ca':V(-6,-8,-6),'cb':V(2,0,2),'th':V(-8,0,0)}; LOOSE={'ca':V(52,54,56),'cb':V(58,60,62),'th':V(38,34,0)}; PLATE={'ca':V(6,4,8),'cb':V(10,8,14),'th':V(34,-46,0)}; UNDER={'ca':V(4,4,4),'cb':V(4,4,6),'th':V(92,-4,0)}; SIDE={'ca':V(-3,-3,-2),'cb':V(2,2,4),'th':V(14,-6,0)}; CLAW={'ca':V(34,30,38),'cb':V(48,44,52),'th':V(22,24,0)}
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
        bpy.context.view_layer.update(); todo=[('Prop',d['world'],I3)]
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
def track(keys,f):
    for (a,x),(b,y) in zip(keys,keys[1:]):
        if f<=b: t=max(0,min(1,(f-a)/(b-a))); return x,y,t*t*(3-2*t)
    return keys[-1][1],keys[-1][1],1
LIFT,GRAB=62,22
def lift():
    def sq(hz,L,**k): return mk(hip=V(0,.02,hz),hipR=V(.35*L,0,0),spine=V(.35*L,0,0),chest=V(.30*L,0,0),neck=V(-.2*L,0,0),head=V(-.3*L,0,0),f=V(.13,.01,.09),sp=20,**k)
    end=mk(sp=8,el=V(.10,-.10,-.05)); low=sq(-.24,65,brow=.3,mouth=.2); hard=sq(-.245,60,browR=-12,lid=.5,tache=.006); mid=sq(-.115,33,browR=-12,mouth=.5); mid['hip'].y=.035; over=mk(hip=V(0,.02,-.005),spine=V(-4,0,0),chest=V(-4,0,0),head=V(3,0,0),hat=V(6,0,0),sp=8,el=V(.10,-.10,-.05),brow=.5)
    body=[(0,base()),(18,low),(GRAB,low),(28,hard),(41,mid),(54,over),(LIFT,end)]
    side=(V(.278,.085,.150),V(-.10,-.88,-.42),V(-1,0,0)); under=(V(.235,.125,-.042),V(-.55,-.80,0),V(0,0,1))
    idle=base(); floor=V(0,-.50,0); top=V(0,-.445,.723); out=[]
    for f in range(0,LIFT+1,2):
        a,b,t=track(body,f); d=mix(a,b,t)
        if f<=GRAB:   # from beside the body, wide around the item, then onto its sides
            at=floor.copy(); a,b,t=track([(0,(idle['hL']+V(0,0,-.022),idle['hfL'],idle['hpL'])),(16,(floor+side[0]+V(.085,.03,.03),side[1],side[2])),(GRAB,(floor+side[0],side[1],side[2]))],f); h,hf,hp=[p+(q-p)*t for p,q in zip(a,b)]; a,b,t=track([(0,{k:idle[k+'L'] for k in SIDE}),(14,OPEN),(GRAB,SIDE)],f)
        else:
            a,b,t=track([(0,0),(26,0),(54,1),(LIFT,1)],f); u=a+(b-a)*t; at=floor.lerp(top,u)+V(0,-.042*math.sin(math.pi*u)**2,0); w=max(0,min(1,(u-.25)/.45)); w=w*w*(3-2*w)
            h,hf,hp=[p+(q-p)*w for p,q in zip(side,under)]; h=at+h+V(.045*math.sin(math.pi*w),0,-.038*math.sin(math.pi*w)); a,b,t=SIDE,UNDER,w
        fg={k:a[k]+(b[k]-a[k])*t for k in SIDE}; d['world']=at
        for s in 'LR': d['h'+s]=h.copy(); d['hf'+s]=hf.normalized(); d['hp'+s]=hp.normalized()
        out.append((f,hands(d,fg,fg)))
    return out
def poses(name):
    if name=='Lift': return lift()
    if name=='SetDown': return [(LIFT-f,d) for f,d in reversed(lift())]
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
CYC={'Walk':30,'Run':24,'Sprint':18,'RunBack':24,'StrafeLeft':24,'StrafeRight':24,'RunForwardLeft':24,'RunForwardRight':24,'RunBackLeft':24,'RunBackRight':24,'Sneak':48}; LOOP={'Idle':180,'InAir':36,'Carry':60,'CarryUnder':60,'CarryHandles':60,'Stir':48}; ONE=('Jump','Land','Chop','PickUp','Swing','Hit','KnockedOut','Cheer','Lift','SetDown')
for a in list(bpy.data.actions): bpy.data.actions.remove(a)
N=(None,None); O=(OPEN,OPEN); HANDS={'InAir':O,'Carry':(PLATE,PLATE),'CarryUnder':(UNDER,UNDER),'CarryHandles':(THIN,THIN),'Stir':(CLAW,THIN)}
ONEH={'Lift':[N],'SetDown':[N],'Jump':[(LOOSE,LOOSE),O,O],'Land':[O,O,N,N],'Chop':[(CLAW,THIN)],'PickUp':[N,O,O,(PLATE,PLATE)],'Swing':[(None,THIN),(LOOSE,THIN),(LOOSE,THIN),(LOOSE,THIN),(LOOSE,THIN),(None,THIN)],'Hit':[N,O,N,N],'KnockedOut':[N,O,N,N,N],'Cheer':[(LOOSE,LOOSE),O,O,(LOOSE,LOOSE),(LOOSE,LOOSE)]}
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

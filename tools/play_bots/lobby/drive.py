import json, os, re, subprocess, sys, time, shutil, plistlib
L=os.environ['RR_WORK']+'/lobby' # start with run.sh
SET=dict([a.split('=') for a in ['Set.PhaseSettings.dayPhaseDuration=45','Set.PhaseSettings.nightPhaseDuration=20','Set.PhaseSettings.startCountdown=3','Set.PhaseSettings.minPlayersToStart=2','Set.MatchSettings.maxRounds=1','Set.MatchSettings.returnDelay=6','Set.PhaseSettings.giveUpWaitingAfter=25']])
class Fail(Exception): pass
class Run:
    def __init__(s,name,build,**over):
        s.out=f'{L}/out/{name}'; shutil.rmtree(s.out,ignore_errors=True); os.makedirs(s.out,mode=0o700); s.build=build; s.p={}; s.n={}; s.set={**SET,**over}; s.t0=time.time(); s.notes=[]
    def say(s,t): t=f'{time.time()-s.t0:6.1f}s {t}'; print(t,flush=True); s.notes.append(t)
    def start(s,i,prefix=(),env=()):
        app=f'{s.out}/{i}.app'
        if not os.path.exists(app):
            subprocess.run(['cp','-Rc',f'{L}/builds/{s.build}/RRLobby.app',app],check=True)
            pl=app+'/Contents/Info.plist'; d=plistlib.load(open(pl,'rb')); d['CFBundleIdentifier']=f'local.rr.lobby.{i}'; plistlib.dump(d,open(pl,'wb'))
            subprocess.run(['codesign','-s','-','-f','--deep',app],check=True,capture_output=True)
        for f in (f'cmd-{i}',f'state-{i}'):
            if os.path.exists(f'{s.out}/{f}'): os.remove(f'{s.out}/{f}')
        if os.path.exists(f'{s.out}/{i}.jsonl'): os.rename(f'{s.out}/{i}.jsonl',f'{s.out}/{i}.{int(time.time())}.jsonl')
        s.n[i]=0
        s.p[i]=subprocess.Popen([*prefix,app+'/Contents/MacOS/RRLobby','-batchmode','-nographics','-NSAppSleepDisabled','YES','-logFile',f'{s.out}/{i}.log','-play',f'ID={i}',f'OUT={s.out}','MISCHIEF=0']+[f'{k}={v}' for k,v in s.set.items()],env={**os.environ,'RR_PROFILE':f'lobbytest_{i}',**dict(env)},stdout=subprocess.DEVNULL,stderr=subprocess.DEVNULL)
    def st(s,i):
        for _ in range(50):
            try: return json.load(open(f'{s.out}/state-{i}'))
            except (FileNotFoundError,ValueError): time.sleep(.02)
        return {}
    def cmd(s,i,line,quiet=False):
        with open(f'{s.out}/cmd-{i}','a') as f: f.write(line+'\n')
        s.n[i]+=1; k=s.n[i]; end=time.time()+8
        while time.time()<end:
            for l in open(f'{s.out}/{i}.jsonl',errors='replace'):
                if '"k":"cmd"' in l:
                    e=json.loads(l)
                    if e['n']==k:
                        if not quiet or not e['answer'].startswith('ok'): s.say(f'{i}: {line} -> {e["answer"]}')
                        return e['answer']
            if s.p[i].poll() is not None: return 'gone'
            time.sleep(.1)
        s.say(f'{i}: {line} -> NO ANSWER'); return 'none'
    def wait(s,i,test,what,limit=30,soft=False):
        t=time.time()
        while time.time()-t<limit:
            e=s.st(i)
            if e and test(e): s.say(f'{i}: {what} after {time.time()-t:.1f} s'); return e
            if s.p[i].poll() is not None: break
            time.sleep(.1)
        s.say(f'BUG? {i}: not "{what}" in {limit} s; shows {json.dumps(s.st(i))}')
        if not soft: raise Fail(what)
    def show(s,i): e=s.st(i); s.say(f'{i}: '+json.dumps({k:e[k] for k in e if k not in('w','done') and e[k] not in('',False,0)})); return e
    def signed(s,i): return s.wait(i,lambda e:e['scene']=='MainMenu' and e['signedIn'],'signed in',30)
    def browser(s,i): s.cmd(i,'click MainMenuUI.playButton'); s.wait(i,lambda e:'LobbyBrowserUI' in e['ui'] and e['menuOn'],'lobby browser')
    def create(s,i,name,n=2):
        s.cmd(i,'click LobbyBrowserUI.createLobbyButton'); s.cmd(i,'type CreateLobbyUI.lobbyNameInput '+name); s.cmd(i,f'slider CreateLobbyUI.maxPlayersSlider {n}'); s.cmd(i,'click CreateLobbyUI.createButton')
        s.wait(i,lambda e:e['members']==1 and e['ui']=='LobbyRoomUI','own lobby room'); s.cmd(i,'savecode',True)
    def bycode(s,i): s.cmd(i,'typecode'); s.cmd(i,'click LobbyBrowserUI.joinByCodeButton')
    def ready(s,ids):
        for i in ids: s.cmd(i,'click LobbyRoomUI.readyButton')
    def go(s,h,cl):
        s.wait(h,lambda e:e['canStart'],'start button on'); s.cmd(h,'click LobbyRoomUI.startGameButton')
        s.wait(h,lambda e:e['scene']=='Game' and e['player'],'host in the game',40)
        for c in cl: s.wait(c,lambda e:e['scene']=='Game' and e['player'],'client in the game',40)
        s.wait(h,lambda e:e['connected']==1+len(cl) and e['game']=='DayPhase','first day',20)
    def end(s):
        try:
            for i in s.p:
                if s.p[i].poll() is None:
                    e=s.st(i)
                    if e.get('lobby') and e.get('ui')=='LobbyRoomUI': s.cmd(i,'click LobbyRoomUI.leaveButton')
            time.sleep(1.5)
            for i in s.p:
                if s.p[i].poll() is None: s.cmd(i,'quit',True)
            time.sleep(4)
        finally:
            for q in s.p.values():
                if q.poll() is None: s.say(f'pid {q.pid} did not quit'); q.kill()
            for f in os.listdir(s.out):
                p=f'{s.out}/{f}'
                if f=='code': os.remove(p)
                elif f.endswith('.app'): shutil.rmtree(p)
                elif f.endswith('.log'):
                    t=open(p,errors='replace').read(); open(p,'w').write(re.sub(r'(?i)(code: |signed in as: )\S+',r'\1***',t))
            open(f'{s.out}/notes.txt','w').write('\n'.join(s.notes))
            s.errors()
    def errors(s):
        for f in sorted(os.listdir(s.out)):
            if f.endswith('.jsonl'):
                for l in open(f'{s.out}/{f}',errors='replace'):
                    try: e=json.loads(l)
                    except ValueError: continue
                    if e['k']=='log' and e['type']!='Log': print(f'  {f} {e["w"]-s.t0:.1f}s {e["type"]}: {e["text"][:220]} | '+' < '.join(x for x in e.get('stack','').split('\n')[:5] if 'Debug' not in x)[:260])
                    if e['k'] in('boterror','problem'): print(f'  {f} {json.dumps(e)[:300]}')
def turn(fn,*a,**k):
    r=Run(*a,**k)
    try: fn(r)
    except Fail as e: r.say(f'stopped at {e}')
    except Exception as e: r.say(f'driver {type(e).__name__} {e}')
    finally: r.end()

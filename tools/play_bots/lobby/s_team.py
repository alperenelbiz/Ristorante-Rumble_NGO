from drive import *
N='TEST bots do not join'
def team(r):
    ids='hct'
    for i in ids: r.start(i)
    for i in ids: r.signed(i); r.browser(i)
    r.create('h',N,4)
    for i in 'ct': r.bycode(i); r.wait(i,lambda e:e['ui']=='LobbyRoomUI','in the room',10)
    r.wait('h',lambda e:e['members']==3,'host sees all',8); r.ready(ids)
    r.wait('h',lambda e:e['canStart'],'start button on',10); r.cmd('h','click LobbyRoomUI.startGameButton')
    r.wait('h',lambda e:e['game']=='Starting','countdown',60)
    for i in ids: r.wait(i,lambda e:e['player'] and e['team']>=0,'has a team',5); e=r.st(i); r.say(f"{i}: team {e['team']} x {e['x']} camera {e['cam']} HUD {e['shownTeam']} looks {e['looks']}")
    gone=[i for i in 'ct' if r.st(i)['team']==1][0]; stay=[i for i in 'ct' if i!=gone][0]
    t=time.time(); r.cmd(gone,'endsession')
    for i in ('h',stay): r.wait(i,lambda e:e['notice']!='','notice',8); r.say(f"{i}: notice {r.st(i)['notice']!r}")
    r.wait(stay,lambda e:e['team']==1,'blue now',5); time.sleep(1)
    for i in ('h',stay): e=r.st(i); r.say(f"{i}: team {e['team']} x {e['x']} camera {e['cam']} HUD {e['shownTeam']} looks {e['looks']} game {e['game']}")
    r.wait('h',lambda e:e['game']=='DayPhase','first day',40); r.say(f'day {time.time()-t:.1f} s after the leave (countdown 8)')
    r.wait(stay,lambda e:e['game']=='DayPhase','first day too',5); r.show(stay)
    r.wait(gone,lambda e:e['mainPanel'] and not e['lobby'],'leaver in the main menu',15)
    r.cmd('h','endmatch')
    for i in ('h',stay): r.wait(i,lambda e:e['ui']=='LobbyRoomUI' and e['members']==2,'back in the room',25)
turn(team,'team',sys.argv[1],**{'Set.PhaseSettings.startCountdown':'8'})

from drive import *
N='TEST bots do not join'
inroom=lambda n:(lambda e:e['scene']=='MainMenu' and e['ui']=='LobbyRoomUI' and e['members']==n)
def play(r,h,cl,first=None):
    al=[h,*cl]
    for i in al: r.wait(i,lambda e:e['canReady'],'ready button on',10)
    r.ready(al); r.wait(h,lambda e:e['canStart'],'start button on',10); r.cmd(h,'click LobbyRoomUI.startGameButton')
    r.wait(h,lambda e:e['scene']=='Game' and e['player'],'host in the game',40)
    for c in cl: r.wait(c,lambda e:e['scene']=='Game' and e['player'],'client in the game',40)
    for i in al:
        e=r.wait(i,lambda e:e['game']=='Starting' and e['values'],'countdown',20); r.say(f"{i}: team {e['team']} round {e['round']} {e['values']}")
    r.wait(h,lambda e:e['game']=='DayPhase' and e['connected']==len(al),'day',20)
def over(r,al):
    for i in al: r.wait(i,lambda e:e['game']=='GameOver','match over',110); r.say(f"{i}: end {r.st(i)['values']}")
def room(r,al,n):
    for i in al: e=r.wait(i,inroom(n),f'back in the room with {n} members',25); r.say(f"{i}: status '{e['status']}' rows {e['rows']} canStart {e['canStart']} host {e['host']}")
def run(r):
    for i in 'hct': r.start(i)
    for i in 'hct': r.signed(i); r.browser(i)
    r.create('h',N,4)
    for i in 'ct': r.bycode(i); r.wait(i,lambda e:e['ui']=='LobbyRoomUI','in the room',10)
    r.wait('h',lambda e:e['members']==3,'host sees all',8)
    r.say('=== match 1, c crashes'); play(r,'h','ct'); time.sleep(8); r.cmd('c','die')
    over(r,'ht'); room(r,'ht',3)
    r.wait('h',lambda e:'Coming back' in e['rows'],'c is shown as coming back',5,soft=True)
    for i in 'ht': r.wait(i,lambda e:e['canReady'],'ready button on',10); 
    r.ready('ht'); time.sleep(3); e=r.st('h'); r.say(f"h: with c missing canStart {e['canStart']} rows {e['rows']}")
    r.wait('h',lambda e:e['members']==2,'c is removed',30); r.wait('h',lambda e:e['canStart'],'then the start button is on',6); r.ready('ht')
    r.start('c'); r.signed('c'); r.browser('c'); r.cmd('h','savecode',True); r.bycode('c'); r.wait('c',inroom(3),'c joins the same room again',12)
    r.wait('h',lambda e:e['members']==3,'host sees c',8)
    r.say('=== match 2'); play(r,'h','ct'); over(r,'hct'); room(r,'hct',3)
    r.say('=== match 3, the host leaves on the result screen'); play(r,'h','ct'); over(r,'hct'); r.cmd('h','click MatchEndView.menuButton')
    e=r.wait('h',lambda e:e['scene']=='MainMenu' and e['mainPanel'],'host in the main menu',15); r.say(f"h: status '{e['status']}' lobby '{e['lobby']}'")
    room(r,'ct',2)
    n='c' if r.st('c')['host'] else 't'; o='t' if n=='c' else 'c'
    r.say(f'new host is {n}')
    for i in 'ct': r.wait(i,lambda e:e['canReady'],'ready button on',10)
    r.say('=== the new host crashes in the room'); r.cmd(n,'die'); r.wait(o,lambda e:e['lobby']=='','the other leaves the dead room',70); r.show(o)
    r.start(n); r.signed(n); r.cmd(n,'leaveall'); time.sleep(3)
turn(run,'room',sys.argv[1])

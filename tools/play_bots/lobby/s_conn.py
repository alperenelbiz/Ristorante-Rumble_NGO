from drive import *
N='TEST bots do not join'
def conn(r):
    for i in 'hct': r.start(i)
    for i in 'hct': r.signed(i); r.browser(i)
    r.create('h',N,4)
    for i in 'ct': r.bycode(i); r.wait(i,lambda e:e['ui']=='LobbyRoomUI','in the room',10)
    r.wait('h',lambda e:e['members']==3,'host sees all',8)
    for k in range(int(sys.argv[2]) if len(sys.argv)>2 else 6):
        r.say(f'=== round {k}')
        for i in 'hct': r.wait(i,lambda e:e['scene']=='MainMenu' and e['canReady'] and e['members']==3,'ready button on',20)
        r.ready('hct'); r.wait('h',lambda e:e['canStart'],'start button on',10); r.cmd('h','click LobbyRoomUI.startGameButton')
        r.wait('h',lambda e:e['scene']=='Game' and e['player'],'host in the game',40)
        for c in 'ct': r.wait(c,lambda e:e['scene']=='Game' and e['player'],'client in the game',40)
        r.wait('h',lambda e:e['game']=='DayPhase','day',20); r.cmd('h','endmatch')
turn(conn,'conn',sys.argv[1],**{'Set.MatchSettings.returnDelay':'1'})

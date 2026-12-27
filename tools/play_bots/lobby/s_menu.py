from drive import *
N='TEST bots do not join'
menu=lambda e:e['scene']=='MainMenu' and e['mainPanel'] and not e['lobby']
def join(r,h,c):
    r.cmd(h,'savecode',True); r.bycode(c); r.wait(c,lambda e:e['ui']=='LobbyRoomUI' and e['members']==2,'in the room',10); r.wait(h,lambda e:e['members']==2 and e['canReady'],'host sees the client',8)
def play(r,h,c): r.wait(c,lambda e:e['canReady'],'can get ready',10); r.ready([h,c]); r.go(h,[c])
def rest(r):
    for i in 'hc': r.start(i)
    for i in 'hc': r.signed(i); r.browser(i)
    r.say('--- client leaves through the menu in the match'); r.create('h',N,3); join(r,'h','c'); play(r,'h','c')
    r.cmd('c','endsession'); r.wait('c',menu,'main menu, no lobby',15); r.show('c')
    r.wait('h',lambda e:e['game']=='GameOver','match ends',40); r.wait('h',lambda e:e['ui']=='LobbyRoomUI' and e['members']==1,'room, alone',20)
    r.say('--- host leaves through the menu in the match'); r.browser('c'); join(r,'h','c'); play(r,'h','c')
    r.cmd('h','endsession'); r.wait('h',menu,'main menu, no lobby',15); r.wait('c',menu,'main menu, no lobby',20); r.show('c')
    r.say('--- match can not start'); r.browser('h'); r.browser('c'); r.create('h',N,3); join(r,'h','c'); r.wait('c',lambda e:e['canReady'],'can get ready'); r.ready('hc')
    r.wait('h',lambda e:e['canStart'],'start button on'); r.cmd('h','click LobbyRoomUI.startGameButton'); r.wait('h',lambda e:e['game']=='Starting','countdown',60)
    r.cmd('c','endsession'); r.wait('c',menu,'main menu, no lobby',15); r.wait('h',menu,'main menu, no lobby',50); r.show('h')
    r.say('--- host crashes in the match'); r.browser('h'); r.browser('c'); r.create('h',N,3); join(r,'h','c'); play(r,'h','c')
    r.cmd('h','die'); r.wait('c',menu,'main menu, no lobby',25); r.show('c')
    r.start('h'); r.signed('h'); r.cmd('h','leaveall'); time.sleep(3)
turn(rest,'menu',sys.argv[1],**{'Set.PhaseSettings.startCountdown':'5'})

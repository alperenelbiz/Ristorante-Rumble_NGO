from drive import *
def loop(r):
    N='TEST bots do not join'
    for i in 'hc': r.start(i)
    for i in 'hc': r.signed(i); r.browser(i)
    for k,drops in enumerate([1,2,0,0,0,0,0]):
        r.say(f'--- round {k}, forced drops {drops}')
        if k: r.browser('h'); r.browser('c')
        r.create('h',N,2); r.bycode('c'); r.wait('h',lambda e:e['members']==2,'host sees the client',10)
        if drops: r.cmd('c',f'dropjoin {drops}')
        r.ready('hc'); r.wait('h',lambda e:e['canStart'],'start button on'); r.cmd('h','click LobbyRoomUI.startGameButton'); r.wait('h',lambda e:e['scene']=='Game' and e['player'],'host in the game',40)
        if drops==2:
            r.wait('c',lambda e:e['scene']=='MainMenu' and e['mainPanel'],'menu after two failures',30); r.show('c')
            r.wait('h',lambda e:e['scene']=='MainMenu' and e['mainPanel'],'host back',60); r.show('h'); continue
        r.wait('c',lambda e:e['scene']=='Game' and e['player'],'client in the game',40)
        r.wait('h',lambda e:e['connected']==2 and e['game']=='DayPhase','first day',20)
        if k<6:
            r.cmd('h','endsession'); 
            for i in 'hc': r.wait(i,lambda e:e['scene']=='MainMenu' and e['mainPanel'],'menu',20)
turn(loop,'loop',sys.argv[1])

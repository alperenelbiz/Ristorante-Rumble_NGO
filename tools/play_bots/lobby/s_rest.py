from drive import *
def gone(r,i):
    t=time.time()
    while r.p[i].poll() is None and time.time()-t<10: time.sleep(.1)
    r.say(f'{i}: process gone after {time.time()-t:.1f} s' if r.p[i].poll() is not None else f'BUG? {i}: still runs 10 s after closing')
def again(r,i): r.start(i); r.signed(i); r.browser(i)
def join(r,h,c):
    r.cmd(h,'savecode',True); r.bycode(c); r.wait(c,lambda e:e['ui']=='LobbyRoomUI' and e['members']==2,'in the room',10); r.wait(h,lambda e:e['members']==2,'host sees the client',8)
def match(r,h,c):
    r.ready([h,c]); r.go(h,[c]); r.show(c)
def rest(r):
    N='TEST bots do not join'
    for i in 'hc': r.start(i)
    for i in 'hc': r.signed(i); r.cmd(i,'leaveall'); time.sleep(1); r.browser(i)
    r.say('--- client closes the program in the room'); r.create('h',N,3); join(r,'h','c')
    r.cmd('c','quit'); gone(r,'c'); r.wait('h',lambda e:e['members']==1,'the client is gone from the room',8,soft=True)
    r.say('--- client crashes in the room and comes back by code'); again(r,'c')
    r.bycode('c'); r.wait('c',lambda e:e['ui']=='LobbyRoomUI','in the room',10); r.wait('h',lambda e:e['members']==2,'host sees the client',8)
    r.cmd('c','die'); gone(r,'c'); again(r,'c')
    r.say('--- host closes the program in the room')
    r.bycode('c'); r.wait('c',lambda e:e['ui']=='LobbyRoomUI','in the room',10); r.show('c')
    r.cmd('h','quit'); gone(r,'h'); ok=r.wait('c',lambda e:e['host'] and e['members']==1,'the client is the host now',8,soft=True)
    if not ok: r.cmd('c','click LobbyRoomUI.leaveButton'); r.wait('c',lambda e:'LobbyBrowserUI' in e['ui'],'browser'); r.create('c',N,2)
    r.say('--- client closes the program in the match'); again(r,'h'); join(r,'c','h'); match(r,'c','h')
    r.cmd('h','quit'); gone(r,'h'); r.wait('c',lambda e:e['connected']==1,'host notices',15); r.wait('c',lambda e:e['game']=='GameOver','match ends',40); r.wait('c',lambda e:e['scene']=='MainMenu' and e['mainPanel'],'menu',15); r.show('c')
    r.say('--- host closes the program in the match'); again(r,'h'); r.browser('c'); r.create('c',N,2); join(r,'c','h'); match(r,'c','h')
    r.cmd('c','quit'); gone(r,'c'); r.wait('h',lambda e:e['scene']=='MainMenu' and e['mainPanel'],'menu',20); r.show('h')
    r.say('--- host crashes in the match'); again(r,'c'); r.browser('h'); r.create('h',N,2); join(r,'h','c'); match(r,'h','c')
    r.cmd('h','die'); gone(r,'h'); r.wait('c',lambda e:e['scene']=='MainMenu' and e['mainPanel'],'menu',20); r.show('c'); r.start('h'); r.signed('h'); r.cmd('h','leaveall'); time.sleep(2)
turn(rest,'rest',sys.argv[1])

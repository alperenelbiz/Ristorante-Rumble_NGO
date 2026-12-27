from drive import *
import socket, threading
PORT=int(os.environ.get('RR_PORT',17900))+390
PROFILE='(version 1)(allow default)(deny network-outbound (remote ip "*:*"))(allow network-outbound (remote ip "localhost:*"))'
def proxy():
    srv=socket.create_server(('127.0.0.1',PORT)); 
    def pump(a,b):
        try:
            while d:=a.recv(65536): b.sendall(d)
        except OSError: pass
        for x in(a,b):
            try: x.shutdown(socket.SHUT_RDWR)
            except OSError: pass
    def one(c):
        head=b''
        while b'\r\n\r\n' not in head: 
            d=c.recv(4096)
            if not d: return
            head+=d
        host,port=head.split()[1].decode().rsplit(':',1)
        if not host.endswith('.unity.com') and not host.endswith('.unity3d.com'): c.close(); return
        u=socket.create_connection((host,int(port))); c.sendall(b'HTTP/1.1 200 OK\r\n\r\n')
        threading.Thread(target=pump,args=(c,u),daemon=True).start(); pump(u,c)
    def loop():
        while True: c,_=srv.accept(); threading.Thread(target=one,args=(c,),daemon=True).start()
    threading.Thread(target=loop,daemon=True).start()
def off(r):
    r.start('h',prefix=['sandbox-exec','-p',PROFILE],env={'HTTPS_PROXY':f'http://127.0.0.1:{PORT}','https_proxy':f'http://127.0.0.1:{PORT}'})
    r.wait('h',lambda e:e['scene']=='MainMenu' and e['mainPanel'],'menu',20); time.sleep(4); r.show('h')
    r.browser('h'); r.wait('h',lambda e:e['status'],'message without internet',40); r.show('h')
    r.cmd('h','click LobbyBrowserUI.createLobbyButton'); r.cmd('h','type CreateLobbyUI.lobbyNameInput TEST bots do not join'); r.cmd('h','click CreateLobbyUI.createButton')
    r.wait('h',lambda e:e['status'].startswith('Could not create') and e['menuOn'],'message for creating without internet',40)
    r.say('--- internet comes back'); proxy()
    r.cmd('h','click CreateLobbyUI.cancelButton'); r.wait('h',lambda e:'LobbyBrowserUI' in e['ui'],'browser'); r.wait('h',lambda e:e['signedIn'],'signed in by itself',30,soft=True); r.show('h')
turn(off,'offline',sys.argv[1])

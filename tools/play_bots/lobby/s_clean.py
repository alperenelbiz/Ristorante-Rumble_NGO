from drive import *
def clean(r):
    for i in 'hct': r.start(i); r.signed(i)
    time.sleep(5)
    for i in 'hct': r.cmd(i,'leaveall')
    time.sleep(42)
turn(clean,'clean',sys.argv[1])

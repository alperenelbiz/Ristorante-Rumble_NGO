from drive import *
def probe(r):
    r.start('h'); r.signed('h'); r.browser('h'); r.create('h','TEST bots do not join',2); r.cmd('h','probe'); time.sleep(12)
turn(probe,'probe',sys.argv[1])

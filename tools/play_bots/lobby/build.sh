#!/bin/zsh
# build.sh <checkout> <name>: the game with its real menu, each process with its own sign-in profile (RR_PROFILE)
source ${0:A:h}/../common.sh; [ -n "$2" ] || die "build.sh <checkout> <name>"; W=${1:A}; B=$RR_WORK/lobby/builds/$2; outside $W $RR_WORK $RR_SLOTS; find_unity $W; mkdir -p $B
patch_copy(){ rm "${1:?}"/Assets/_Play/SettingsRun.cs # belongs to the bots without a lobby
python3 -I - $1 <<'X'
import sys,re
p=sys.argv[1]+'/Assets/Scripts/Lobby/LobbyManager.cs'; s=open(p).read()
s,n=re.subn(r'#if UNITY_EDITOR\s+if \(ParrelSync.*?#endif','options.SetProfile(Environment.GetEnvironmentVariable("RR_PROFILE") ?? throw new Exception("no test profile"));',s,flags=re.S)
assert n==1; open(p,'w').write(s)
X
}
build_player $W $B/RRLobby.app $B/build.log $BOTS/bot $BOTS/systems $BOTS/lobby/bot

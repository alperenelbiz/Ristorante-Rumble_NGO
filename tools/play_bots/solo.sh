#!/bin/zsh
# solo.sh <checkout> <folder> [APP=<RRPlay.app>]
# Makes a folder in which one person can play against robots, without the lobby:
#   <folder>/start.sh        you against one robot
#   <folder>/start.sh 4      you and a robot against two
# The folder needs neither the checkout nor Unity afterwards. APP= uses a build of play.sh.
source ${0:A:h}/common.sh; [ -n "$2" ] || die "solo.sh <checkout> <folder> [APP=<RRPlay.app>]"; W=${1:A}; O=${2:A}; outside $W $O
APP=${3#APP=}; [ -n "$APP" ] || { APP=$($BOTS/play.sh $W $O 2 BUILD_ONLY=1 | tail -1) }
[ -d "$APP" ] || die "no build: $APP"
find_unity $W; mkdir -p $O; [ -e $O/RRPlay.app ] && die "$O already has a game"
A=$O/RRPlay.app; cp -Rc $APP $A || exit 1; put_bots $W $A $O/bot.rsp || exit 1; rm $O/bot.rsp
cp $BOTS/solo_start.sh $O/start.sh; chmod +x $O/start.sh; echo "ready: $O/start.sh"

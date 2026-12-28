#!/bin/zsh
# start.sh [players=2] [NAME=value ...]   One person against robots. solo.sh puts this file next to the game.
#   2 = you against one robot, 3 or 4 = more robots. You are always red.
#   Set.<Asset>.<field>=value changes a setting for this match, for example Set.PhaseSettings.dayPhaseDuration=60
#   BACKGROUND=1   the window does not come to the front (for checks)
D=${0:A:h}; A=$D/RRPlay.app; N=2; [[ "$1" == <-> ]] && { N=$1; shift }
(( N >= 2 && N <= 4 )) || { echo "2 to 4 players"; exit 1 }
O=$D/runs/$(date +%m%d-%H%M%S); mkdir -p $O; typeset -a PIDS; PORT=$((18400 + RANDOM % 300)); FRONT=()
ALL=(OUT=$O PORT=$PORT ROUNDS=99 MISCHIEF=0 SEED=$RANDOM Set.PhaseSettings.minPlayersToStart=$N)
for a in "$@"; do [ $a = BACKGROUND=1 ] && FRONT=(-g) || ALL+=($a); done
stopall(){ for p in $PIDS; do kill $p 2>/dev/null; done }; trap stopall EXIT; trap 'exit 1' INT TERM
for ((i=1; i<N; i++)); do
  $A/Contents/MacOS/RRPlay -batchmode -nographics -NSAppSleepDisabled YES -logFile $O/p$i.log -play ID=p$i ROLE=client $ALL >/dev/null 2>&1 & PIDS+=($!)
done
echo "The game opens now. It ends when you close it, or after the match."
open $FRONT -W -n -a $A --args -NSAppSleepDisabled YES -screen-fullscreen 0 -screen-width 1440 -screen-height 900 -logFile $O/you.log -play ID=p0 ROLE=host HUMAN=1 $ALL
echo "Finished. Logs: $O"

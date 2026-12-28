#!/bin/zsh
# play.sh <checkout> <outdir> [players=4] [rounds=2] [NAME=value ...]
# Builds the checkout as a macOS player, lets robots play it over 127.0.0.1 and checks what every computer saw.
#   SEED=1  DAY=60 NIGHT=30 START=3 TRANS=3 (seconds)   Set.<Asset>.<field>=value changes any settings asset
#   LATE=1-DayPhase:15          the last player joins 15 s after that phase started ("none": from the start)
#   LEAVE=loot:quit             the player before that leaves with stolen money (quit = clean, kill = crash,
#                               1-DayPhase:20:quit = at a time, none)
#   REJOIN=2-DayPhase:8         and somebody new joins in that place (none)
#                               any-GameOver:2:quit = 2 s after the match ended, loading:quit = while the game loads
#   ALONE=1                     with LEAVE at a time: whoever is alone in a team leaves, not a fixed player
#   HOSTLEAVE=any-GameOver:2:quit   the host closes the session (quit) or crashes (kill)
#   MATCHES=2                   play again from the menu afterwards; MIN=2 players to start; MAXTIME=200 seconds
#   PAUSE=1 PAUSE_OVER=1        every bot opens the pause menu once a phase, and once over the end of a phase
#   MODE=settings FULLSCREEN=1  no match: changes the settings screen, restarts, crashes, restarts and compares
#   LATENCY=60 JITTER=10 LOSS=2 one way milliseconds and percent, both directions, for all clients
#   GFX=1  GFX_FPS=60          player p1 has a window and takes pictures (0 = nobody, p0 = the host, who is always red); GFX_FPS=-1 is what the game does
#   WIN=1280x720                size of that window
#   APP=<RRPlay.app>            use this build, MISCHIEF=0.12 how often bots try things that must fail
#   NOLOCK=1 PORT=17995         only for balance.sh, which takes the turn itself and starts small runs side by side
#   BUILD_ONLY=1                stop after the build
source ${0:A:h}/common.sh; [ -n "$2" ] || die "play.sh <checkout> <outdir> [players] [rounds] [NAME=value ...]"; W=${1:A}; O=${2:A}; shift 2; outside $W $O $RR_WORK $RR_SLOTS
N=4; R=2
[[ "$1" == <-> ]] && { N=$1; shift }
[[ "$1" == <-> ]] && { R=$1; shift }
typeset -A V; V=(SEED 1 DAY 60 NIGHT 30 START 3 TRANS 3 LATE none LEAVE none REJOIN none HOSTLEAVE none MATCHES 1 MAXTIME 0 LATENCY 0 JITTER 0 LOSS 0 GFX 1 GFX_FPS 60 HEADLESS_FPS 60 WIN 1280x720)
for a in "$@"; do V[${a%%=*}]=${a#*=}; done
(( N > 4 )) && { echo "at most 4 players on this computer"; exit 1 }
find_unity $W; mkdir -p $O $RR_WORK/builds
[ -e $O/result.txt ] || [ -e $O/p0.jsonl ] && { echo "$O already has a run"; exit 1 }

# ---- build once per state of the checkout
if [ -z "$V[APP]" ]; then
  BUILT=$(git -C $W rev-parse --short HEAD) # what is built now: the checkout may move on while this run waits
  HASH=$( (cd $W && find Assets Packages ProjectSettings -type f ! -path 'Assets/Tests/*' -print0 | sort -z | xargs -0 shasum; shasum < $BOTS/bot/Boot.cs; shasum < $BOTS/bot/Editor/PlayBuild.cs) | shasum | cut -c1-12)
  B=$RR_WORK/builds/$(basename $W)-$HASH; V[APP]=$B/RRPlay.app
  grep -q "^$(basename $B) " $RR_WORK/builds/commits.txt 2>/dev/null || echo "$(basename $B) $BUILT" >> $RR_WORK/builds/commits.txt
  exec 6>$RR_WORK/build.lock; lockf 6 # two runs of the same version must not build it twice
  if [ ! -f $B/ok ]; then mkdir -p $B; build_player $W $V[APP] $B/build.log $BOTS/bot && touch $B/ok || exit 1; fi
  exec 6>&-
fi
[ -n "$V[BUILD_ONLY]" ] && { echo $V[APP]; exit 0 }

# ---- today's robots into a copy of the build
A=$O/RRPlay.app; cp -Rc $V[APP] $A || exit 1; M=$A/Contents/Resources/Data/Managed
src=($BOTS/bot/*.cs); for f in $BOTS/systems/*.cs(N); do grep -rqE "class $(basename $f .cs)\b" $W/Assets/Scripts && src+=($f); done
cat > $O/bot.rsp <<X
-target:library -nologo -nostdlib -noconfig -langversion:latest -nowarn:0618,0649,1701,1702 -out:$M/RR.Play.dll
$(for d in $M/*.dll; do [ $(basename $d) = RR.Play.dll ] || echo "-r:\"$d\""; done)
$(for f in $src; do echo "\"$f\""; done)
X
$DOTNET $CSC @$O/bot.rsp | grep -E 'error' | sort -u | head -30
[ $pipestatus[1] = 0 ] || exit 1
codesign -s - -f --deep $A 2>/dev/null

# ---- play
[ -n "$V[NOLOCK]" ] || { source $BOTS/ticket.sh; take_turn $O }; mkdir -p $O; PORT=${V[PORT]:-$((RR_PORT + RANDOM % 90))}; typeset -a PIDS
stopall(){ for p in $PIDS; do kill -0 $p 2>/dev/null && kill $p 2>/dev/null; done; sleep 1; for p in $PIDS; do kill -0 $p 2>/dev/null && kill -9 $p 2>/dev/null; done }
trap 'stopall; exit 1' INT TERM; trap stopall EXIT
CP=$PORT
if [ $V[LATENCY] != 0 ] || [ $V[LOSS] != 0 ] || [ $V[JITTER] != 0 ]; then CP=$((PORT + 100))
  python3 -I $BOTS/proxy.py $CP $PORT $V[LATENCY] $V[JITTER] $V[LOSS] $V[SEED] > $O/proxy.txt 2>&1 & PIDS+=($!); fi
ALL=(); for k in ${(k)V}; do [[ $k = (LATE|LEAVE|REJOIN|HOSTLEAVE|MAXTIME|APP|GFX|START|DAY|NIGHT|TRANS) ]] || ALL+=("$k=$V[$k]"); done
[ -f $W/Assets/Data/Settings/MatchSettings.asset ] && [ -z "$V[Set.MatchSettings.maxRounds]" ] && ALL+=(Set.MatchSettings.maxRounds=$R)
FIRST=$N; [ $V[LATE] = none ] || FIRST=$((N-1))
ALL+=(OUT=$O ROUNDS=$R Set.PhaseSettings.dayPhaseDuration=$V[DAY] Set.PhaseSettings.nightPhaseDuration=$V[NIGHT] Set.PhaseSettings.startCountdown=$V[START] Set.PhaseSettings.transitionDuration=$V[TRANS] Set.PhaseSettings.minPlayersToStart=${V[MIN]:-$FIRST})
run(){ local id=$1; shift; local g=(-batchmode -nographics -NSAppSleepDisabled YES); [ $id = ${V[GFX]/#%1/p1} ] && g=(-NSAppSleepDisabled YES -screen-fullscreen 0 -screen-width ${V[WIN]%x*} -screen-height ${V[WIN]#*x})
  if [ $g[1] != -batchmode ]; then # in the background, so that the window does not take the keyboard and the pointer from whoever works here
    open -g -n -a $A --args $g -logFile $O/$id.log -play ID=$id "$@" $ALL; local q=; while [ -z "$q" ]; do sleep 0.2; q=$(pgrep -f "^$A/Contents/MacOS/RRPlay.*-logFile $O/$id.log " | head -1); (( ++OPENED > 100 )) && break; done
    PIDS+=($q); echo "$id $q" >> $O/pids.txt; return; fi
  $A/Contents/MacOS/RRPlay $g -logFile $O/$id.log -play ID=$id "$@" $ALL >/dev/null 2>&1 & PIDS+=($!); echo "$id $!" >> $O/pids.txt }
BC=$(awk -v b=$(basename $(dirname $V[APP])) '$1==b{print $2}' $RR_WORK/builds/commits.txt 2>/dev/null)
print -l "checkout=$W commit=${BC:-unknown} players=$N rounds=$R" ${(kv)V} > $O/config.txt
T0=$SECONDS
if [ "$V[MODE]" = settings ]; then
  for step in 1 2 3; do $A/Contents/MacOS/RRPlay -NSAppSleepDisabled YES -logFile $O/settings$step.log -play OUT=$O STEP=$step ID=s FULLSCREEN=${V[FULLSCREEN]:-0} MODE=settings >/dev/null 2>&1 & PIDS=($!)
    for i in $(seq 60); do kill -0 $PIDS[1] 2>/dev/null || break; sleep 1; done; stopall; done
  trap - EXIT; rm -rf "${A:?}"; for f in $O/settings?.jsonl; do echo "== $f"; grep -v '"type":"Log"' $f | cut -c1-600; done | tee $O/result.txt; exit 0; fi
x=(); [ $V[HOSTLEAVE] != none ] && x+=(LEAVE=$V[HOSTLEAVE])
run p0 ROLE=host PORT=$PORT $x
for ((i=1; i<N; i++)); do x=(); [ $i = $((N-1)) ] && [ $V[LATE] != none ] && x+=(JOIN=$V[LATE])
  L=$((N-1)); [ $V[LATE] = none ] || L=$((N-2)); { [ $i = $L ] || [ "$V[ALONE]" = 1 ] } && [ $V[LEAVE] != none ] && { x+=(LEAVE=$V[LEAVE]); LP=$i }
  run p$i ROLE=client PORT=$CP $x; done
MAX=$((V[MATCHES] * (60 + R * (V[DAY] + V[NIGHT] + V[TRANS])) + 90)); (( V[MAXTIME] > 0 )) && MAX=$V[MAXTIME]; RJ=0
while kill -0 $PIDS[1] 2>/dev/null || { [ $CP != $PORT ] && kill -0 $PIDS[2] 2>/dev/null }; do
  sleep 1; (( (SECONDS - T0) % 10 == 0 )) && echo "$(date +%s) $(sysctl -n vm.loadavg) unity=$(ps ax -o command | grep -c 'MacOS/Unity .*-projectPath')" >> $O/load.txt
  if [ -n "$LP" ] && [ $V[REJOIN] != none ] && [ $RJ = 0 ] && grep -q '"k":"leaver"' $O/p$LP.jsonl 2>/dev/null; then RJ=1; sleep 1; run p${LP}b ROLE=client PORT=$CP JOIN=$V[REJOIN]; fi
  host=$(awk '$1=="p0"{print $2}' $O/pids.txt); kill -0 $host 2>/dev/null || { for i in $(seq 40); do sleep 1; a=0; for q in $PIDS; do kill -0 $q 2>/dev/null && a=1; done; [ $a = 0 ] && break; done; break }
  (( SECONDS - T0 > MAX )) && { echo "TIMEOUT after $MAX s" | tee $O/timeout.txt; break }
done
stopall; trap - EXIT; rm -rf "${A:?}"
echo "played $((SECONDS-T0)) s"
python3 -I $BOTS/check.py $O | tee $O/result.txt
for d in $O/m*(N/); do cp $O/config.txt $O/load.txt $d/; python3 -I $BOTS/check.py $d | tee $d/result.txt; done

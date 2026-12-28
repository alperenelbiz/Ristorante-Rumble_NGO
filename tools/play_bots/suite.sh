#!/bin/zsh
# suite.sh <checkout> <outdir> [scenario ...]: the scenarios one after another. Without names all of them, that takes hours
source ${0:A:h}/common.sh; [ -n "$2" ] || die "suite.sh <checkout> <outdir> [scenario ...]"; W=$1; O=$2; shift 2; p(){ local n=$1; shift; echo "##### $n $@"; $BOTS/play.sh $W $O/$n $@ > $O/$n.txt 2>&1; grep -q '^===' $O/$n.txt || tail -5 $O/$n.txt; sed -n '/^===/,/^--- notes/p' $O/$n.txt | grep -v notes; }
mkdir -p $O
[ -z "$1" ] || { for s in $@; do ONLY+=" $s "; done }
r(){ [ -z "$ONLY" ] || [[ "$ONLY" == *" $1 "* ]] && p $@ }
r full 4 2 LATE=1-DayPhase:22 LEAVE=loot:quit REJOIN=2-DayPhase:12 Set.MatchSettings.returnDelay=6
r crash 4 2 SEED=2 LATE=1-NightPhase:10 LEAVE=loot:kill REJOIN=2-DayPhase:12 LATENCY=60 JITTER=10 LOSS=2 Set.MatchSettings.returnDelay=6
r lastquit 2 2 SEED=3 DAY=30 NIGHT=20 LEAVE=1-DayPhase:8:quit Set.MatchSettings.returnDelay=5 GFX=0
r lastkill 2 2 SEED=3 DAY=40 NIGHT=30 LEAVE=1-DayPhase:8:kill Set.MatchSettings.returnDelay=5 GFX=0
r again 3 1 SEED=4 DAY=30 NIGHT=20 MATCHES=2 Set.MatchSettings.returnDelay=5
r hostquit 3 1 SEED=5 DAY=20 NIGHT=15 HOSTLEAVE=any-GameOver:1.5:quit GFX=0
r hostkill 2 1 SEED=5 DAY=20 NIGHT=15 HOSTLEAVE=any-GameOver:1.5:kill GFX=0
r earlyleave 3 1 SEED=6 DAY=20 NIGHT=15 LEAVE=any-GameOver:1.5:quit GFX=0
r loading 2 1 SEED=7 DAY=20 NIGHT=15 LEAVE=loading:quit GFX=0 MAXTIME=75 Set.PhaseSettings.giveUpWaitingAfter=10
r loading3 3 1 SEED=7 DAY=25 NIGHT=15 LEAVE=loading:quit GFX=0 MIN=2 MAXTIME=120 Set.PhaseSettings.giveUpWaitingAfter=10
r countdown 2 1 SEED=7 DAY=20 NIGHT=15 START=5 LEAVE=1-Starting:1.5:quit GFX=0 MAXTIME=75 Set.PhaseSettings.giveUpWaitingAfter=10
r countdown3 3 1 SEED=7 DAY=30 NIGHT=15 START=5 MIN=2 LEAVE=1-Starting:1.5:quit GFX=0 MAXTIME=120 Set.PhaseSettings.giveUpWaitingAfter=10
r alone 3 1 SEED=7 DAY=30 NIGHT=15 START=5 MIN=2 ALONE=1 LEAVE=1-Starting:1.5:quit GFX=0 MAXTIME=120 Set.PhaseSettings.giveUpWaitingAfter=10
r storm 4 1 SEED=8 DAY=8 NIGHT=5 START=1 TRANS=1 MATCHES=8 LATENCY=80 JITTER=20 Set.MatchSettings.returnDelay=1 GFX=0
r thief 2 1 SEED=9 DAY=8 NIGHT=60 SPRINT=1 MISCHIEF=0 Set.NightPhaseSettings.nightlyStealShare=1 Set.NightPhaseSettings.tripStealShare=0.05
r thiefwalk 2 1 SEED=9 DAY=8 NIGHT=60 SPRINT=0 MISCHIEF=0 GFX=0 Set.NightPhaseSettings.nightlyStealShare=1 Set.NightPhaseSettings.tripStealShare=0.05
r walls 4 1 SEED=10 DAY=60 NIGHT=40 MISCHIEF=0.5 GFX=0 Set.NightPhaseSettings.nightlyStealShare=1 Set.NightPhaseSettings.tripStealShare=0.05
r pause 3 1 SEED=11 DAY=30 NIGHT=25 PAUSE=1 PAUSE_OVER=1 MATCHES=2 Set.MatchSettings.returnDelay=5
r hostleaves 3 1 SEED=12 DAY=25 NIGHT=15 HOSTLEAVE=1-DayPhase:12:quit MATCHES=2 Set.MatchSettings.returnDelay=5 GFX=0
r pause2 2 1 SEED=12 DAY=30 NIGHT=25 PAUSE=1 PAUSE_OVER=1 Set.MatchSettings.returnDelay=5
r settings 1 1 MODE=settings FULLSCREEN=1
r duel 4 2 SEED=13 Set.DayPhaseSettings.startingMoney=650 DAY=40 NIGHT=20 DUEL=1 Set.ShopSettings.startingStock=1 Set.ShopSettings.morningStock=1 Set.MatchSettings.returnDelay=5
r poor 4 1 SEED=14 DAY=60 NIGHT=20 MISCHIEF=0.3 LATENCY=60 JITTER=15 GFX=0 Set.ShopSettings.startingStock=0 Set.ShopSettings.morningStock=1 Set.ShopSettings.packSize=20 Set.MatchSettings.returnDelay=5
r notices 4 2 SEED=15 DAY=20 NIGHT=60 START=5 LATENCY=50 MISCHIEF=0 Set.NightPhaseSettings.nightlyStealShare=1 Set.NightPhaseSettings.tripStealShare=0.1 Set.MatchSettings.returnDelay=5
r lastchance 4 4 SEED=16 DAY=40 NIGHT=25 MISCHIEF=0 SHOT_EVERY=5 Set.MatchSettings.reputationToWin=52 Set.MatchSettings.returnDelay=5
r lastchance43 4 4 SEED=16 DAY=40 NIGHT=25 MISCHIEF=0 SHOT_EVERY=5 WIN=1024x768 Set.MatchSettings.reputationToWin=52 Set.MatchSettings.returnDelay=5
r lastchancered 4 4 SEED=17 DAY=40 NIGHT=25 MISCHIEF=0 SHOT_EVERY=5 GFX=p0 Set.MatchSettings.reputationToWin=52 Set.MatchSettings.returnDelay=5
r economy1 4 7 SEED=21 DAY=120 NIGHT=60 START=5 MISCHIEF=0
r economy2 4 7 SEED=22 DAY=120 NIGHT=60 START=5 MISCHIEF=0 GFX=0
r economy3 2 7 SEED=23 DAY=120 NIGHT=60 START=5 MISCHIEF=0 GFX=0
r fight 4 2 SEED=31 DAY=20 NIGHT=60 HUNTERS=1 BOOST_FROM=100 Set.MatchSettings.returnDelay=5
r fightlag 4 2 SEED=32 DAY=20 NIGHT=60 HUNTERS=1 BOOST_FROM=100 LATENCY=50 LOSS=2 GFX=0 Set.MatchSettings.returnDelay=5
r fightlag2 4 2 SEED=33 DAY=20 NIGHT=60 HUNTERS=1 BOOST_FROM=100 LATENCY=100 JITTER=20 LOSS=2 GFX=0 Set.MatchSettings.returnDelay=5
r carrysmoke 4 1 SEED=40 DAY=60 NIGHT=10 GFX=1 MISCHIEF=0.1 Set.MatchSettings.returnDelay=5
r carrylag 4 1 SEED=41 DAY=90 NIGHT=20 GFX=0 MISCHIEF=0.2 LATENCY=60 JITTER=15 LOSS=2 LEAVE=1-DayPhase:40:kill Set.ShopSettings.startingStock=1 Set.ShopSettings.morningStock=1 Set.MatchSettings.returnDelay=5
# the same four full days with and without carrying, one bot alone, one against one, two against two
for n in 1 2 4; do for c in 1 0; do
  r carry$n-$c $n 4 SEED=42 DAY=120 NIGHT=5 START=5 MISCHIEF=0 GFX=0 MIN=$n Set.ShopSettings.carryIngredients=$c Set.MatchSettings.emptyTeamTimeout=9999 Set.MatchSettings.reputationToWin=1000 Set.NightPhaseSettings.nightlyStealShare=0
done; done
true

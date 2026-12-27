#!/bin/zsh
# balance.sh <checkout> <outdir>: four full days, carrying as in the game, 1 vs 1 and 2 vs 2, two seeds, about 28 minutes.
# 5 s nights, no theft, no early win: only the kitchen counts. balance.py <outdir> reads the result.
source ${0:A:h}/common.sh; [ -n "$2" ] || die "balance.sh <checkout> <outdir>"; W=$1; O=$2; mkdir -p $O; PT=$((RR_PORT + 300)); source $BOTS/ticket.sh
$BOTS/play.sh $W $O/build BUILD_ONLY=1 | tee $O/build.txt; [ $pipestatus[1] = 0 ] || exit 1; APP=$(tail -1 $O/build.txt)
one(){ (( PT += 1 )); $BOTS/play.sh $W $O/b$1-c1-s$2 $1 4 SEED=$2 DAY=120 NIGHT=5 START=5 MISCHIEF=0 GFX=0 MIN=$1 NOLOCK=1 PORT=$PT APP=$APP Set.MatchSettings.emptyTeamTimeout=9999 Set.MatchSettings.reputationToWin=1000 Set.NightPhaseSettings.nightlyStealShare=0 > $O/b$1-c1-s$2.txt 2>&1 & }
take_turn "balance 1v1"; one 2 42; one 2 43; wait; end_turn; echo "1v1 done"
take_turn "balance 2v2 a"; one 4 42; wait; end_turn; echo "2v2 a done"
take_turn "balance 2v2 b"; one 4 43; wait; end_turn; echo "all done"

#!/bin/zsh
# run.sh <scenario> <build name>, for example: run.sh s_main.py mine
source ${0:A:h}/../common.sh; source $BOTS/ticket.sh; [ -n "$2" ] || die "run.sh <scenario> <build name>"
export RR_PORT; mkdir -p $RR_WORK/lobby/out; cd $BOTS/lobby; take_turn "lobby $1"; python3 $@ 2>&1 | tee $RR_WORK/lobby/out/$1-$2.txt

# Sourced after common.sh: "take_turn" waits for the right to run players on this Mac, first come, first served. "end_turn" gives it back.
# A ticket is $RR_QUEUE/<number>.<pid> with the start time of that process, so a dead process (or a reused pid) is skipped.
# The turn ends by itself when the process ends.
take_turn(){
  local n f p; mkdir -p $RR_QUEUE
  exec 5>$RR_QUEUE/.lock; lockf 5
  n=$(( $(cat $RR_QUEUE/.last 2>/dev/null || echo 0) + 1 )); echo $n > $RR_QUEUE/.last
  TICKET=$RR_QUEUE/$(printf %08d $n).$$; ps -o lstart= -p $$ > $TICKET; echo "${1:-$PWD}" >> $TICKET
  exec 5>&-
  while :; do
    f=""
    for p in $(ls $RR_QUEUE | sort); do
      [ "$RR_QUEUE/$p" = "$TICKET" ] && break
      if [ "$(ps -o lstart= -p ${p#*.} 2>/dev/null)" = "$(head -1 $RR_QUEUE/$p 2>/dev/null)" ] && [ -s $RR_QUEUE/$p ]; then f=$p; break; fi
      rm -f "${RR_QUEUE:?}"/"${p:?}"
    done
    [ -z "$f" ] && break
    sleep 1
  done
}
end_turn(){ [ -n "$TICKET" ] && rm -f "${TICKET:?}"; TICKET= }

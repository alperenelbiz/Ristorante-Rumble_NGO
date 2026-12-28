# Sourced by all scripts: the settings, and how a checkout becomes a player. Every RR_ name can be set from outside.
BOTS=${${(%):-%x}:A:h}
: ${RR_WORK:="$HOME/Library/Caches/rr-play-bots"}; export RR_WORK=${RR_WORK:A} # project copies, builds, queue; about 5 GB, outside the repository
RR_SLOTS=${${RR_SLOTS:-$RR_WORK}:A}                               # slot1 (and slot2, if you make that folder): the project copies Unity opens
RR_QUEUE=${${RR_QUEUE:-$RR_WORK/queue}:A}                         # who may run players now
RR_PORT=${RR_PORT:-17900}                                         # first UDP port, up to 400 above it are used
die(){ echo "$@" >&2; exit 1 }

# outside <checkout> <folder>...: logs and builds must not end up in a repository, and a path with a space breaks the start
outside(){ local w=$1 d r; shift
  [ -d $w/Assets ] && [ -f $w/ProjectSettings/ProjectVersion.txt ] || die "$w is not a checkout of the game"
  for d in $@; do [[ $d = *' '* ]] && die "no spaces, please: $d"; for r in $w ${BOTS:h:h}; do [[ $d/ = $r/* ]] && die "$d is inside the checkout $r"; done; done; return 0 }

# find_unity <checkout>: RR_UNITY=<Unity.app>, or the version the project asks for
find_unity(){ local v=$(awk '/^m_EditorVersion:/{print $2}' $1/ProjectSettings/ProjectVersion.txt)
  U=${RR_UNITY:-/Applications/Unity/Hub/Editor/$v/Unity.app}
  [ -x $U/Contents/MacOS/Unity ] || die "no Unity at $U, set RR_UNITY=/path/to/Unity.app"
  CSC=$(find $U/Contents -path '*/Roslyn/bincore/csc.dll' | head -1); DOTNET=$(find $U/Contents -type f -name dotnet -perm +111 | head -1)
  [ -n "$CSC" ] && [ -n "$DOTNET" ] || die "no C# compiler inside $U" }

# build_player <checkout> <app> <log> <bot folder>...: Unity never opens the checkout, only a copy, and the bots exist only there.
# When a function patch_copy is defined, it gets the copy before Unity does.
build_player(){ local w=$1 app=$2 log=$3 n=0 p x=0 t=$SECONDS f; shift 3; mkdir -p $RR_SLOTS && : >> $RR_SLOTS/slot1.lock || die "cannot write to $RR_SLOTS"
  exec 7>$RR_SLOTS/slot1.lock 8>$RR_SLOTS/slot2.lock; echo "waiting for a project copy"
  while [ $n = 0 ]; do if lockf -t 0 7 2>/dev/null; then n=1; elif [ -d $RR_SLOTS/slot2 ] && lockf -t 0 8 2>/dev/null; then n=2; else sleep 2; fi; done
  p=$RR_SLOTS/slot$n; echo "building in slot$n (the first time Unity imports everything, that takes a while)"
  rsync -a --checksum --delete --exclude=/Library --exclude=/Temp --exclude=/Logs --exclude=/UserSettings --exclude=/.git $w/ $p/
  mkdir -p $p/Assets/_Play; for f in $@; do rsync -a $f/ $p/Assets/_Play/; done
  if (( $+functions[patch_copy] )); then patch_copy $p; x=$?; fi
  [ $x = 0 ] && { RR_PLAY_APP=$app $U/Contents/MacOS/Unity -batchmode -nographics -quit -projectPath $p -buildTarget StandaloneOSX -executeMethod PlayBuild.Go -logFile $log 6>&- 7>&- 8>&-; x=$? }
  exec 7>&- 8>&- # the next build removes the bots from the copy again (rsync --delete)
  grep '^OUT ' $log; echo "build exit $x after $((SECONDS-t)) s"
  [ $x = 0 ] || grep -hE 'error CS|Shader error|Error building|Exception:' $log | sort -u | cut -c1-300 | head -20
  return $x }

# put_bots <checkout> <app> <rsp file>: compiles today's robots into a copy of a build
put_bots(){ local w=$1 a=$2 rsp=$3 M=$2/Contents/Resources/Data/Managed f d src
src=($BOTS/bot/*.cs); for f in $BOTS/systems/*.cs(N); do grep -rqE "class $(basename $f .cs)\b" $w/Assets/Scripts && src+=($f); done
cat > $rsp <<X
-target:library -nologo -nostdlib -noconfig -langversion:latest -nowarn:0618,0649,1701,1702 -out:$M/RR.Play.dll
$(for d in $M/*.dll; do [ $(basename $d) = RR.Play.dll ] || echo "-r:\"$d\""; done)
$(for f in $src; do echo "\"$f\""; done)
X
$DOTNET $CSC @$rsp | grep -E 'error' | sort -u | head -30
[ $pipestatus[1] = 0 ] || return 1
codesign -s - -f --deep $a 2>/dev/null }

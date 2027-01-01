#!/usr/bin/env bash
# Open access: starts the development build with an empty data folder and opens everything a player can reach.
# Nothing may need earlier results, a finished setup or an unlock. Usage: tests/open.sh   (build with ./b.sh first)
cd "$(dirname "$0")/.."; t=$(mktemp -d); w=$(cygpath -m "$t"); bad=0
run() { n=$1; shift; while [ "$(jobs -rp | wc -l)" -ge 4 ]; do wait -n; done; part "$n" "$@" & }
# The limit only catches a part that hangs. Four at a time, because more of them slow each other down.
part() { n=$1; shift; mkdir -p "$t/$n"; timeout ${T:-170} ./g.sh --headless --audio-driver Dummy -- --data "$w/$n" --windowed --shots "$w/$n-pictures" "$@" >"$t/$n.txt" 2>&1; echo "exit $?" >>"$t/$n.txt"; }
run hardmix pilot audio=map.customs.hear-trail,expert,3 click=Start until=AudioResultsScreen has=Full
run pages links=page links=map links=site links=op links=env links=audiosec links=team links=game links=routine links=maphub links=comms links=fiveround links=quiz links=rehearse links=sense links=round links=practice links=siege link=sixth link=siege/sixth
run plans links=plan
run callouts links=callouts links=preset
run drills links=drill links=audio
run hardaim pilot play=r6siege.two_heights,adv,short,auto until=ResultsScreen has=Full play=map.financial.burst,adv,short,auto until=ResultsScreen has=Full
run hardaudio pilot audio=blindturn,expert,3 click=Start until=AudioResultsScreen has=Full
run boards boards=aim boards=know boards=sixth
run boardsear boards=ear boards=map
run words "search=Clubhouse CCTV defence" "search=Oregon basement attack" "search=Chalet operator recommendations" "search=Bank five stack" "search=Vertical audio training" "search=Siege hard breach" "search=Flank watch" "search=Ace Clubhouse" "search=Border professional strategies" "search=CS2 footstep training" "search=Valorant crosshair placement" "search=free roam" "search=strategy editor" "search=map editor" "search=benchmarks"
wait
for n in pages plans callouts drills boards boardsear words hardaim hardaudio hardmix; do echo "== $n"; grep -E "^(links|search|PASS|FAIL|exit)" "$t/$n.txt" | cut -c1-260; e=$(grep -cE "no page|no result|cannot start|nothing in|SCRIPT ERROR|Exception|ERROR:.*(Null|Invalid)" "$t/$n.txt"); [ "$e" = 0 ] || { grep -E "no page|no result|cannot start|nothing in|SCRIPT ERROR|Exception" "$t/$n.txt" | head -8 | cut -c1-240; bad=1; }; grep -qE "missing [1-9]|^FAIL" "$t/$n.txt" && bad=1; grep -q "^exit 0" "$t/$n.txt" || bad=1; done
[ $bad = 0 ] && echo "OPEN ACCESS OK" || { echo "OPEN ACCESS FAILED"; exit 1; }

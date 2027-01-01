#!/usr/bin/env bash
# Siege coverage: starts every Siege exercise through every way a player can start it, in the development build, and writes down
# the environment it opens. One that opens anywhere but on a Siege map is a failure. Writes docs/SIEGE_COVERAGE.md.
# Usage: tests/siege.sh [how many at once]   (build with ./b.sh first)
cd "$(dirname "$0")/.."; t=$(mktemp -d); w=$(cygpath -m "$t"); at=${1:-3}; n=8; bad=0
one() { mkdir -p "$t/$1-$2"; timeout 300 ./g.sh --headless --audio-driver Dummy -- --data "$w/$1-$2" --windowed --shots "$w/$1-$2-p" profile=r6siege "siegecov=$1,$w/$1-$2.jsonl,$2/$3" >"$t/$1-$2.txt" 2>&1; echo "exit $?" >>"$t/$1-$2.txt"; }
for p in "aim 0 1" "shared 0 1" "maps 0 1" "routines 0 1" "links 0 2" "links 1 2" $(seq -f "ear=%g=$n" 0 $((n-1))); do one ${p//=/ } & while [ "$(jobs -rp | wc -l)" -ge "$at" ]; do wait -n; done; done; wait
for f in "$t"/*-*.txt; do b=$(basename "$f" .txt); grep -q "^exit 0" "$f" && [ -s "$t/$b.jsonl" ] || { echo "FAIL part $b did not finish"; tail -3 "$f" | cut -c1-200; bad=1; }; done
cat "$t"/*.jsonl > "$t/all.jsonl"; ./g.sh --headless --audio-driver Dummy -- --data "$w/rep" --windowed --shots "$w/rep-p" "siegerep=$w/all.jsonl,$(cygpath -m "$PWD")/docs/SIEGE_COVERAGE.md" 2>&1 | grep -E "^(say|siege|FAIL|[0-9])" | cut -c1-300
head -14 docs/SIEGE_COVERAGE.md | cut -c1-240; grep -q "FAIL" docs/SIEGE_COVERAGE.md && bad=1; [ $bad = 0 ] && echo "SIEGE COVERAGE OK" || { echo "SIEGE COVERAGE FAILED"; exit 1; }

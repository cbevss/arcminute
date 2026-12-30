#!/usr/bin/env bash
# Writes the packs from the given scripts, rebuilds the checker once and checks every named pack side by side.
# usage: tools/author/go.sh "a1.py a2.py" pack...     (VERBOSE=1 lists passing drills too)
cd "$(dirname "$0")/../.."; export ARC_PACKS="$(pwd -W)/data/packs"; for f in $1; do (cd tools/author && python "$f") || exit 1; done; shift
(cd cli && dotnet build -c Release -v q 2>&1 | grep -E " error " | head -5); T=$(mktemp -d)
for p in "$@"; do dotnet cli/bin/Release/net8.0/arcminute-tool.dll content --pack $p -v > $T/$p & done; wait
for p in "$@"; do if [ -n "$VERBOSE" ]; then cat $T/$p; else grep -v "^ok" $T/$p | grep -v " 0 problems"; fi | cut -c1-220; done; cat $T/* | grep "drills," | awk '{d+=$1; r+=$3; p+=$5} END {print d" drills, "r" runs, "p" problems"}'

#!/usr/bin/env bash
# Development build of the game, with short error lines. Ends with "BUILD OK" only when the compiler succeeded.
cd "$(dirname "$0")"; out=$(dotnet build game -v q "$@" 2>&1); code=$?
echo "$out" | grep -E "error|warning CS|Elapsed" | sed -E 's/ \[[^]]*\]$//; s/^.*[\\]([A-Za-z0-9]+\.cs\()/\1/' | sort -u | head -${N:-70}
[ $code -eq 0 ] && echo "BUILD OK" || { echo "BUILD FAILED"; exit 1; }
